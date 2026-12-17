using KeeneticObserver;
using Observer.ControlCenter.Services;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Threading.Channels;

internal sealed record Activity(string id, string command, string state, string stage = "", int done = 0, int total = 0, string error = "");
internal sealed record Receipt(string path, int csvFiles, string? workbook, string? workbookError);
internal sealed record RouterRow(string name, string status, string observations);
internal sealed partial class Workspace
{
    internal static readonly string[] Commands = ["snapshot", "reports.refresh", "reports.select", "filters.save",
        "export.csv", "export.analysis", "result.reveal", "operation.cancel",
        "analysis.run", "analysis.compare", "analysis.tcp", "table.page", "traffic.open", "flow.import",
        "collection.nat", "collection.retry", "collection.traffic", "router.probe", "report.reveal",
        "widgets.refresh", "widgets.target", "widgets.change", "settings.save", "updates.check", "router.health"];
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

    private readonly WidgetWorkspace desktop;
    internal Workspace()
    {
        desktop = new WidgetWorkspace(Path.Combine(profile, "widgets.json"));
        ReadPreferences();
        Refresh();
    }
    private void Notify() { sequence++; Changed.Writer.TryWrite(true); }
    private void Log(string text)
    {
        journal.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + Clip(text, 360));
        if (journal.Count > 80) journal.RemoveAt(0);
    }
    internal object Snapshot()
    {
        lock (gate) return new { sequence, routers, source, filter, natFilter, readError, activity, receipt,
            themes, settings = new { theme=themeId, snow, language, autoCheck=stableUpdates.AutoCheck },
            version=GitHubReleaseClient.AppVersionText, updateStatus, releaseNotes,
            layout=desktop.Snapshot, analysis=AnalysisSummary(), trafficFile, reportFile, retryCount=lastBatch?.Statuses.Count(row => row.Status != "COMPLETE") ?? 0,
            journal=journal.ToArray(), history=history.ToArray() };
    }
    private static string Clip(string value, int length) => value.Length > length ? value[..length] : value;
    private string FilterPath(bool nat) => Path.Combine(profile, nat ? "nat-network-filters.txt" : "analysis-network-filters.txt");
    private static string ReadSetting(string path) => File.Exists(path) ? File.ReadAllText(path).Trim() : "";
    private void Refresh()
    {
        try
        {
            string? file = ReportLocator.FindLatest("00_Router_Status.csv");
            routers = file == null ? [] : AccessAnalyzer.ReadCsv(file).Where(r => !string.IsNullOrEmpty(r.GetValueOrDefault("Router")))
                .Select(r=>new RouterRow(Clip(r["Router"],160),Clip(r.GetValueOrDefault("Status",""),100),Clip(r.GetValueOrDefault("AllRows",""),40))).Take(100).ToArray();
            if (!File.Exists(source)) source = ReportLocator.FindLatest("01_All_Connections.csv") ?? ReportLocator.FindLatest("07_Office_To_Connections.csv") ?? "";
            var refreshedFilter = ReadSetting(FilterPath(false));
            if (filter != refreshedFilter) analysisResult = null;
            filter = refreshedFilter; natFilter = ReadSetting(FilterPath(true)); readError = "";
            if (!File.Exists(trafficFile)) trafficFile = ReportLocator.FindLatest("08_Top_Traffic.csv") ?? "";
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
                case "widgets.target": return desktop.Target(data);
                case "widgets.refresh": desktop.Load(data); Notify(); return new { accepted = true };
                case "widgets.change":
                    try { desktop.Change(data); }
                    finally { Notify(); }
                    return new { accepted = true };
                case "table.page": return TablePage(data);
                case "report.reveal":
                    if (!File.Exists(reportFile) && !Directory.Exists(reportFile)) throw new FileNotFoundException("Отчёт недоступен.");
                    ShellResult.Show(reportFile); return new { opened = true };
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
            if (command == "settings.save") return SavePreferences(data);
            if (command == "updates.check") return CheckReleases();
            if (command == "reports.select")
            {
                var file = LocalCsv(ReadArg(data,"path"));
                if (!File.Exists(file)) throw new FileNotFoundException("CSV не найден.");
                source=file; analysisResult=null; Log("Выбран " + Path.GetFileName(file)); Notify(); return Snapshot();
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
                if (kind=="nat") natFilter=normalized;
                else { filter=normalized; analysisResult=null; }
                Notify(); return Snapshot();
            }
            if (command is not ("export.csv" or "export.analysis")) return StartModule(command, data);
            string input = source, networks = filter;
            var analysis = analysisResult;
            if ((command == "export.csv" || analysis == null) && !File.Exists(input))
                throw new FileNotFoundException("Выберите существующий CSV.");
            string output = command == "export.csv" ? LocalCsv(ReadArg(data,"path")) :
                Path.Combine(ReportLocator.ResultsRoot, "Access_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+"_"+Guid.NewGuid().ToString("N")[..8]);
            if (StringComparer.OrdinalIgnoreCase.Equals(input,output)) throw new ArgumentException("Выберите другой файл назначения.");
            return Start(command, (ct, progress) =>
            {
                Receipt saved;
                if (command == "export.csv")
                {
                    DashboardCsvExport.CopyReport(input, output, new InlineProgress(n => progress("CSV",n,100)), ct);
                    saved = new Receipt(output,1,null,null);
                }
                else
                {
                    progress("Анализ",0,0);
                    var result = analysis ?? AnalyzeFiles([input],networks,ct);
                    var files = Engine.SaveAccessReport(output,result,ct,progress);
                    saved = new Receipt(files.WorkbookPath ?? output,files.CsvFiles,files.WorkbookPath,files.WorkbookError);
                }
                lock(gate) receipt = saved;
                return saved.workbookError;
            });
        }
    }
    private sealed class InlineProgress(Action<int> update) : IProgress<int> { public void Report(int value) => update(value); }
    private object Start(string command, Func<CancellationToken,Action<string,int,int>,string?> execute)
    {
        var cts = new CancellationTokenSource();
        running = cts;
        var job = new Activity(Guid.NewGuid().ToString("N"),command,"running");
        activity = job;
        Log(command + " · запуск");
        Notify();
        pending = Task.Run(() =>
        {
            string state = "complete", error = "";
            void Progress(string stage, int done, int total)
            {
                lock (gate) { activity = job with { stage=Clip(stage,300), done=done, total=total }; Notify(); }
            }
            try
            {
                var warning = execute(cts.Token, Progress);
                if (warning != null) { state = "partial"; error = warning; }
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested) { state = "cancelled"; }
            catch (Exception ex) { state = "error"; error = ex.Message; }
            finally
            {
                lock (gate)
                {
                    activity = job with { state=state, error=Clip(error,600) };
                    history.Enqueue(activity);
                    while(history.Count>32) history.Dequeue();
                    running=null;
                    Log(command+" · "+state);
                    Notify();
                }
                cts.Dispose();
            }
        });
        return new { operationId=job.id };
    }
    internal Task Stop() { lock(gate){running?.Cancel();return pending;} }
}

internal static class ShellResult
{
    [DllImport("ole32.dll")] static extern int CoInitializeEx(IntPtr reserved, uint flags);
    [DllImport("ole32.dll")] static extern void CoUninitialize();
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int SHParseDisplayName(string name,IntPtr ctx,out IntPtr item,uint attrs,out uint actual);
    [DllImport("shell32.dll",ExactSpelling=true)] static extern int SHOpenFolderAndSelectItems(IntPtr item,uint count,IntPtr children,uint flags);
    internal static void Show(string path)
    {
        if (Directory.Exists(path))
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true});
            return;
        }
        // The adapter runs on a pool thread. Shell selection needs an initialized COM apartment.
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                Marshal.ThrowExceptionForHR(CoInitializeEx(IntPtr.Zero, 2));
                try
                {
                    Marshal.ThrowExceptionForHR(SHParseDisplayName(path,IntPtr.Zero,out var item,0,out _));
                    try { Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(item,0,IntPtr.Zero,0)); }
                    finally { Marshal.FreeCoTaskMem(item); }
                }
                finally { CoUninitialize(); }
                result.SetResult();
            }
            catch (Exception ex) { result.SetException(ex); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        result.Task.WaitAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult();
    }
}
