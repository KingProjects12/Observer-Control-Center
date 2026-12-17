using KeeneticObserver;
using Observer.ControlCenter.Services;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Threading.Channels;

internal sealed record Activity(string id, string command, string state, string stage = "", int done = 0, int total = 0, string error = "");
internal sealed record Receipt(string path, int csvFiles, string? workbook, string? workbookError);
internal sealed record RouterRow(string name, string status, string observations, string selected="", string samples="");
internal sealed partial class Workspace
{
    internal static readonly string[] Commands = ["snapshot", "reports.refresh", "reports.select", "filters.save",
        "export.csv", "export.analysis", "result.reveal", "operation.cancel",
        "analysis.run", "analysis.compare", "analysis.tcp", "table.page", "traffic.open", "flow.import",
        "collection.nat", "collection.retry", "collection.traffic", "router.probe", "report.reveal",
        "widgets.refresh", "widgets.target", "widgets.change", "settings.save", "updates.check", "router.health",
        "journal.clear", "reports.folder", "settings.protocol", "analysis.clear"];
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
    private long sequence, reportRevision;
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
        lock (gate) return new { sequence, reportRevision, routers, source, filter, natFilter, readError, activity, receipt,
            themes, reportViews, settings = new { theme=themeId, snow, language, https=useHttps, autoCheck=stableUpdates.AutoCheck },
            version=GitHubReleaseClient.AppVersionText, updateStatus, releaseNotes,
            trafficTotal, trafficBars, deviceCount=traffic.Count, activeDevices=traffic.Count(d=>d.TotalBytes>0),
            trafficWindow=Clip(traffic.FirstOrDefault()?.Window??"",120), connectionCount, selectedCount, checkResult,
            layout=desktop.Snapshot, analysis=AnalysisSummary(), trafficFile, reportFile, retryCount=lastBatch?.Statuses.Count(row => row.Status != "COMPLETE") ?? 0,
            journal=journal.ToArray(), history=history.ToArray() };
    }
    private static string Clip(string value, int length) => value.Length > length ? value[..length] : value;
    private string FilterPath(bool nat) => Path.Combine(profile, nat ? "nat-network-filters.txt" : "analysis-network-filters.txt");
    private static string ReadSetting(string path)
    {
        if (!File.Exists(path)) return "";
        if (new FileInfo(path).Length > 32768) throw new InvalidDataException(UiText.T("Check the size of the filter file.","Проверьте размер файла фильтров."));
        return File.ReadAllText(path).Trim();
    }
    private void Refresh()
    {
        tableData = null;
        reportRevision++;
        ReadProtocol();
        try
        {
            string? file = ReportLocator.FindLatest("00_Router_Status.csv");
            routers = file == null ? [] : AccessAnalyzer.ReadCsv(file).Where(r => !string.IsNullOrEmpty(r.GetValueOrDefault("Router")))
                .Select(r=>new RouterRow(Clip(r["Router"],160),Clip(r.GetValueOrDefault("Status",""),100),
                    Clip(r.GetValueOrDefault("AllRows",""),40),Clip(r.GetValueOrDefault("OfficeRows",""),40))).Take(100).ToArray();
            selectedCount = routers.Length==0 ? null : routers.Sum(r=>int.TryParse(r.selected,out var count)?count:0);
            if (!sourceSelected || !File.Exists(source))
            {
                string path = ReportLocator.FindLatest("01_All_Connections.csv") ?? ReportLocator.FindLatest("07_Office_To_Connections.csv") ?? "";
                SelectSource(path,false);
            }
            var refreshedFilter = ReadSetting(FilterPath(false));
            if (filter != refreshedFilter) InvalidateAnalysis();
            filter = refreshedFilter; natFilter = ReadSetting(FilterPath(true)); readError = "";
            if (!File.Exists(trafficFile)) trafficSelected = false;
            LoadTraffic(trafficSelected ? trafficFile : ReportLocator.FindLatest("08_Top_Traffic.csv") ?? "");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or FormatException)
        { readError = e.Message; }
        Notify();
    }
    private static string LocalCsv(string path)
    {
        if (path.Length < 4 || !char.IsAsciiLetter(path[0]) || path[1]!=':' || path[2]!='\\' ||
            path.AsSpan(2).Contains(':') || !Path.GetExtension(path).Equals(".csv",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(UiText.T("Select a local CSV.","Выберите локальный файл CSV."));
        return Path.GetFullPath(path);
    }
    private static string ReadArg(JsonObject data, string key) => data[key]?.GetValue<string>() ?? "";
    private void InvalidateAnalysis()
    {
        analysisResult = null;
        if (activity?.command=="export.analysis" && running==null) { activity=null; receipt=null; }
    }

    private object SaveFilter(JsonObject data)
    {
        string kind=ReadArg(data,"kind");
        if (kind is not ("nat" or "analysis")) throw new ArgumentException(UiText.T("Unknown filter.","Неизвестный фильтр."));
        string text=ReadArg(data,"text");
        if (text.Length>16384) throw new ArgumentException(UiText.T("The list of networks is too long.","Слишком длинный список сетей."));
        string normalized=NetworkFilters.Parse(text).Text;
        bool nat=kind=="nat";
        string previous=data["previous"]?.GetValue<string>() ?? (nat ? natFilter : filter);
        string target=FilterPath(nat);
        Directory.CreateDirectory(profile);
        using var mutex = new Mutex(false, @"Local\ObserverControlCenter.Qt28.Filters");
        try { if (!mutex.WaitOne(2000)) throw new IOException(UiText.T("Filters are busy. Try again.","Фильтры заняты. Повторите действие.")); }
        catch (AbandonedMutexException) { }
        try
        {
            string stage=target+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllText(stage,normalized);
                if (ReadSetting(target)!=previous)
                    throw new InvalidOperationException(UiText.T("Filters changed in another window. Refresh the data before saving.",
                        "Фильтры изменены в другом окне. Обновите данные перед сохранением."));
                File.Move(stage,target,true);
            }
            finally { if(File.Exists(stage)) File.Delete(stage); }
            if (nat) natFilter=normalized;
            else if (filter!=normalized) { filter=normalized; InvalidateAnalysis(); reportRevision++; }
            Notify();
            return new {kind, value=normalized};
        }
        finally { mutex.ReleaseMutex(); }
    }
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
                    if (!File.Exists(reportFile) && !Directory.Exists(reportFile)) throw new FileNotFoundException(UiText.T("The report is unavailable.","Отчёт недоступен."));
                    ShellResult.Show(reportFile); return new { opened = true };
                case "journal.clear": journal.Clear(); Notify(); return new { accepted = true };
                case "reports.folder":
                    if (!Directory.Exists(ReportLocator.ResultsRoot)) throw new DirectoryNotFoundException(UiText.T("There are no saved reports yet.","Пока нет сохранённых отчётов."));
                    ShellResult.Show(ReportLocator.ResultsRoot); return new { opened = true };
                case "operation.cancel":
                    if (activity?.id != ReadArg(data,"operationId") || running == null) throw new InvalidOperationException(UiText.T("The operation has already finished.","Операция уже завершена."));
                    running.Cancel(); return new { accepted=true };
                case "result.reveal":
                    var file = receipt?.path;
                    if (file == null || (!File.Exists(file) && !Directory.Exists(file)))
                    {
                        receipt=null; Notify();
                        throw new FileNotFoundException(UiText.T("The file was moved or deleted.","Файл перемещён или удалён."));
                    }
                    ShellResult.Show(file); return new { opened=true };
            }
            if (running != null) throw new InvalidOperationException(UiText.T("Wait for the current operation to finish.","Дождитесь текущей операции."));
            if (command == "reports.refresh") { Refresh(); return Snapshot(); }
            if (command == "settings.save") return SavePreferences(data);
            if (command == "settings.protocol") return SaveProtocol(data);
            if (command == "analysis.clear") { InvalidateAnalysis(); reportRevision++; Notify(); return new { accepted=true }; }
            if (command == "updates.check") return CheckReleases();
            if (command == "reports.select")
            {
                var file = LocalCsv(ReadArg(data,"path"));
                if (!File.Exists(file)) throw new FileNotFoundException(UiText.T("CSV not found.","CSV не найден."));
                SelectSource(file,true); Log(UiText.T("Selected ","Выбран ") + Path.GetFileName(file)); Notify(); return Snapshot();
            }
            if (command == "filters.save") return SaveFilter(data);
            if (command is not ("export.csv" or "export.analysis")) return StartModule(command, data);
            string input = command=="export.csv" && ReadArg(data,"view")=="traffic" ? trafficFile : source;
            string networks = filter;
            var analysis = analysisResult;
            if ((command == "export.csv" || analysis == null) && !File.Exists(input))
                throw new FileNotFoundException(UiText.T("Choose an existing CSV.","Выберите существующий CSV."));
            string output = command == "export.csv" ? LocalCsv(ReadArg(data,"path")) :
                Path.Combine(ReportLocator.ResultsRoot, "Access_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+"_"+Guid.NewGuid().ToString("N")[..8]);
            if (StringComparer.OrdinalIgnoreCase.Equals(input,output)) throw new ArgumentException(UiText.T("Choose a different destination file.","Выберите другой файл назначения."));
            receipt = null;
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
                    progress(UiText.T("Analyzing","Анализ"),0,0);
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
        Log(command + UiText.T(" · started"," · запуск"));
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
                    result.SetResult();
                    EnsureSelection(path);
                }
                finally { CoUninitialize(); }
            }
            catch (Exception ex) { result.TrySetException(ex); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        result.Task.WaitAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult();
    }

    // On a cold Explorer start the folder can open before its rows are populated.
    // Only repair an empty selection in that exact view. Never replace a user's selection.
    private static void EnsureSelection(string path)
    {
        var type = Type.GetTypeFromProgID("Shell.Application");
        if (type == null) return;
        dynamic shell = Activator.CreateInstance(type)!;
        string? directory = Path.GetDirectoryName(path);
        for (int attempt=0; attempt<12; ++attempt)
        {
            Thread.Sleep(150);
            foreach (dynamic window in shell.Windows())
            {
                try
                {
                    if (window.Busy) continue;
                    dynamic view = window.Document;
                    dynamic folder = view.Folder;
                    if (!StringComparer.OrdinalIgnoreCase.Equals((string)folder.Self.Path,directory)) continue;
                    if (view.SelectedItems().Count != 0) return;
                    dynamic item = folder.ParseName(Path.GetFileName(path));
                    if (item is not null && StringComparer.OrdinalIgnoreCase.Equals((string)item.Path,path))
                        view.SelectItem(item,1 | 8 | 16);
                }
                catch (Exception e) when (e is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
                { /* Explorer may close or navigate while its contents load. */ }
            }
        }
    }
}
