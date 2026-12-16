using KeeneticObserver;
using Observer.ControlCenter.Services;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Threading.Channels;

internal sealed record Activity(string id, string command, string state, string stage = "", int done = 0, int total = 0, string error = "");
internal sealed record Receipt(string path, int csvFiles, string? workbook, string? workbookError);
internal sealed record RouterRow(string name, string status, string observations);
internal sealed class Workspace
{
    internal static readonly string[] Commands = ["snapshot", "reports.refresh", "reports.select", "filters.save",
        "export.csv", "export.analysis", "result.reveal", "operation.cancel"];
    private readonly object gate = new();
    private readonly List<string> journal = [];
    private readonly Queue<Activity> history = new();
    private readonly string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ObserverControlCenter");
    private RouterRow[] routers = [];
    private string source = "", filter = "", natFilter = "", readError = "";
    private Activity? activity;
    private Receipt? receipt;
    private CancellationTokenSource? running;
    private Task pending = Task.CompletedTask;
    private long sequence;
    internal readonly Channel<bool> Changed = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode=BoundedChannelFullMode.DropOldest });

    internal Workspace() { Refresh(); }
    private void Notify() { sequence++; Changed.Writer.TryWrite(true); }
    private void Log(string text)
    {
        journal.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + text);
        if (journal.Count > 80) journal.RemoveAt(0);
    }
    internal object Snapshot()
    {
        lock (gate) return new { sequence, routers, source, filter, natFilter, readError, activity, receipt,
            journal=journal.ToArray(), history=history.ToArray() };
    }
    private string FilterPath(bool nat) => Path.Combine(profile, nat ? "nat-network-filters.txt" : "analysis-network-filters.txt");
    private static string ReadSetting(string path) => File.Exists(path) ? File.ReadAllText(path).Trim() : "";
    private void Refresh()
    {
        try
        {
            string? file = ReportLocator.FindLatest("00_Router_Status.csv");
            routers = file == null ? [] : AccessAnalyzer.ReadCsv(file).Where(r => !string.IsNullOrEmpty(r.GetValueOrDefault("Router")))
                .Select(r=>new RouterRow(r["Router"],r.GetValueOrDefault("Status",""),r.GetValueOrDefault("AllRows",""))).Take(100).ToArray();
            if (!File.Exists(source)) source = ReportLocator.FindLatest("01_All_Connections.csv") ?? ReportLocator.FindLatest("07_Office_To_Connections.csv") ?? "";
            filter = ReadSetting(FilterPath(false)); natFilter = ReadSetting(FilterPath(true)); readError = "";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or FormatException)
        { readError = e.Message; }
        Notify();
    }
    private static string LocalCsv(string path)
    {
        if (path.Length < 4 || !char.IsAsciiLetter(path[0]) || path[1]!=':' || path[2]!='\\' ||
            path.AsSpan(2).Contains(':') || !Path.GetExtension(path).Equals(".csv",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Выберите локальный файл CSV.");
        return Path.GetFullPath(path);
    }
    private static string ReadArg(JsonObject data, string key) => data[key]?.GetValue<string>() ?? "";
    internal object Execute(string command, JsonObject data)
    {
        lock(gate)
        {
            switch(command)
            {
                case "snapshot": return Snapshot();
                case "reports.refresh": Refresh(); return Snapshot();
                case "operation.cancel":
                    if (activity?.id != ReadArg(data,"operationId") || running == null) throw new InvalidOperationException("Операция уже завершена.");
                    running.Cancel(); return new { accepted=true };
                case "result.reveal":
                    var file = receipt?.path;
                    if (file == null || (!File.Exists(file) && !Directory.Exists(file))) throw new FileNotFoundException("Результат удалён или перемещён.");
                    ShellResult.Show(file); return new { opened=true };
            }
            if (running != null) throw new InvalidOperationException("Дождитесь текущей операции.");
            if (command == "reports.select")
            {
                var file = LocalCsv(ReadArg(data,"path"));
                if (!File.Exists(file)) throw new FileNotFoundException("CSV не найден.");
                source=file; Log("Выбран " + Path.GetFileName(file)); Notify(); return Snapshot();
            }
            if (command == "filters.save")
            {
                var kind = ReadArg(data,"kind");
                if (kind is not ("nat" or "analysis")) throw new ArgumentException("Неизвестный фильтр.");
                var normalized = NetworkFilters.Parse(ReadArg(data,"text")).Text;
                Directory.CreateDirectory(profile);
                var target = FilterPath(kind=="nat");
                var stage = target+"."+Guid.NewGuid().ToString("N")+".tmp";
                try { File.WriteAllText(stage,normalized); File.Move(stage,target,true); }
                finally { if(File.Exists(stage)) File.Delete(stage); }
                if (kind=="nat") natFilter=normalized; else filter=normalized;
                Notify(); return Snapshot();
            }
            if (command is not ("export.csv" or "export.analysis")) throw new NotSupportedException("Неизвестная команда.");
            string input = source, networks=filter;
            if (!File.Exists(input)) throw new FileNotFoundException("Выберите существующий CSV.");
            string output = command=="export.csv" ? LocalCsv(ReadArg(data,"path")) :
                Path.Combine(ReportLocator.ResultsRoot, "Access_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+"_"+Guid.NewGuid().ToString("N")[..8]);
            if (StringComparer.OrdinalIgnoreCase.Equals(input,output)) throw new ArgumentException("Выберите другой файл назначения.");
            var cts = new CancellationTokenSource();
            running = cts;
            var job = new Activity(Guid.NewGuid().ToString("N"),command,"running");
            activity=job; Log("Экспорт начат"); Notify();
            pending=Task.Run(()=>Export(job,input,output,networks,cts));
            return new { operationId=job.id };
        }
    }
    private sealed class InlineProgress(Action<int> update) : IProgress<int> { public void Report(int value)=>update(value); }
    private void Export(Activity job,string input,string output,string networks,CancellationTokenSource cts)
    {
        void Progress(string stage,int done,int total)
        { lock(gate) { activity=job with {stage=stage,done=done,total=total}; Notify(); } }
        Receipt? result=null; string state="complete", error="";
        try
        {
            if (job.command=="export.csv")
            {
                DashboardCsvExport.CopyReport(input,output,new InlineProgress(n=>Progress("CSV",n,100)),cts.Token);
                result=new Receipt(output,1,null,null);
            }
            else
            {
                Progress("Анализ",0,0);
                var analysis=AccessAnalyzer.Analyze([input],networks,cts.Token);
                var failed=analysis.Audit.FirstOrDefault(row=>row.Result.StartsWith("ERROR",StringComparison.Ordinal));
                if(failed!=null) throw new InvalidDataException(failed.Result);
                var saved=Engine.SaveAccessReport(output,analysis,cts.Token,Progress);
                result=new Receipt(saved.WorkbookPath ?? output,saved.CsvFiles,saved.WorkbookPath,saved.WorkbookError);
                if(saved.WorkbookError!=null){state="partial";error=saved.WorkbookError;}
            }
        }
        catch(OperationCanceledException) {state="cancelled";}
        catch(Exception ex) {state="error";error=ex.Message;}
        finally
        {
            lock(gate)
            {
                if(result!=null)receipt=result;
                activity=job with {state=state,error=error}; history.Enqueue(activity);
                while(history.Count>32)history.Dequeue();
                running=null;Log("Экспорт: "+state);Notify();
            }
            cts.Dispose();
        }
    }
    internal Task Stop() { lock(gate){running?.Cancel();return pending;} }
}

internal static class ShellResult
{
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int SHParseDisplayName(string name,IntPtr ctx,out IntPtr item,uint attrs,out uint actual);
    [DllImport("shell32.dll",ExactSpelling=true)] static extern int SHOpenFolderAndSelectItems(IntPtr item,uint count,IntPtr children,uint flags);
    internal static void Show(string path)
    {
        if (Directory.Exists(path))
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true});
            return;
        }
        Marshal.ThrowExceptionForHR(SHParseDisplayName(path,IntPtr.Zero,out var item,0,out _));
        try { Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(item,0,IntPtr.Zero,0)); }
        finally { Marshal.FreeCoTaskMem(item); }
    }
}
