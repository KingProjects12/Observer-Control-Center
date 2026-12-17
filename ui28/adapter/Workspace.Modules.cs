using System.Data;
using System.Text.Json.Nodes;
using KeeneticObserver;
using Observer.ControlCenter.Services;

internal sealed partial class Workspace
{
    private AccessAnalysis? analysisResult;
    private BatchNatResult? lastBatch;
    private string trafficFile = "", reportFile = "";

    private object? AnalysisSummary() => analysisResult is not { } a ? null : new {
        destinations=a.Endpoints.Count, sources=a.Sources.Count, files=a.Audit.Count, changes=a.Changes.Count,
        openTcp=a.Endpoints.Count(e=>e.TcpStatus=="TCP OPEN"), udp=a.Endpoints.Count(e=>e.Protocol=="UDP"),
        canCheckTcp=NetworkFilters.Parse(a.Target).SupportsTcpCheck && a.Endpoints.Any(e => e.Protocol=="TCP")
    };

    private static string[] Files(JsonObject args,string key)
    {
        if (args[key] is not JsonArray list || list.Count is 0 or >100) throw new ArgumentException(UiText.T("Select 1–100 CSV files.","Выберите от 1 до 100 CSV."));
        return list.Select(node => LocalCsv(node?.GetValue<string>() ?? "")).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static AccessAnalysis AnalyzeFiles(string[] files,string networks,CancellationToken ct)
    {
        var value = AccessAnalyzer.Analyze(files,networks,ct);
        if (value.Audit.All(a => a.Result.StartsWith("ERROR",StringComparison.Ordinal)))
            throw new InvalidDataException(value.Audit.FirstOrDefault()?.Result ?? UiText.T("No input data.","Нет исходных данных."));
        return value;
    }

    private object StartModule(string command,JsonObject args)
    {
        if (command == "router.health")
        {
            string address = ReadArg(args,"address").Trim();
            return Start(command,(ct,progress) => {
                ct.ThrowIfCancellationRequested();
                var result = RouterHealthProbe.CheckAsync(address).GetAwaiter().GetResult();
                ct.ThrowIfCancellationRequested();
                lock(gate) { checkResult=result; Log(result); }
                return null;
            });
        }
        if (command == "traffic.open")
        {
            var path=LocalCsv(ReadArg(args,"path"));
            LoadTraffic(path);
            trafficSelected=true; reportRevision++; Notify(); return Snapshot();
        }
        if (command is "analysis.run" or "analysis.compare")
        {
            var first=Files(args,"files");
            var second=command=="analysis.compare" ? Files(args,"later") : Array.Empty<string>();
            string networks=filter;
            analysisResult=null;
            receipt=null;
            return Start(command,(ct,progress) => {
                progress(UiText.T("Analyzing CSV","Анализ CSV"),0,0);
                var combined=AnalyzeFiles(first.Concat(second).ToArray(),networks,ct);
                if (second.Length > 0)
                {
                    progress(UiText.T("Comparing periods","Сравнение периодов"),0,0);
                    AccessAnalyzer.Compare(combined,AnalyzeFiles(first,networks,ct),AnalyzeFiles(second,networks,ct));
                }
                lock(gate) { SelectSource(first[0],true); analysisResult=combined; }
                return combined.Audit.FirstOrDefault(a=>a.Result.StartsWith("ERROR",StringComparison.Ordinal))?.Result;
            });
        }
        if (command=="analysis.tcp")
        {
            var result=analysisResult ?? throw new InvalidOperationException(UiText.T("Analyze a CSV first.","Сначала выполните анализ CSV."));
            if (args["confirmed"]?.GetValue<bool>() != true) throw new ArgumentException(UiText.T("Confirm the test of observed TCP destinations.","Подтвердите проверку наблюдавшихся TCP-назначений."));
            if (!NetworkFilters.Parse(result.Target).SupportsTcpCheck) throw new InvalidOperationException(UiText.T("Specify a single /24–/32 network.","Укажите одну сеть /24–/32."));
            return Start(command,(ct,progress) => {
                AccessAnalyzer.CheckTcp(result,ct,text=>progress(text,0,0)).GetAwaiter().GetResult();
                return null;
            });
        }
        if (command=="flow.import")
        {
            var path=LocalCsv(ReadArg(args,"path"));
            string target=natFilter;
            return Start(command,(ct,progress) => {
                Engine.SetTargetSubnet(target);
                var imp=CentralFlowImporter.Import(path,msg=>progress(msg,0,0),ct);
                lock(gate) {
                    SelectSource(Path.Combine(imp.Folder,"01_All_Connections.csv"),true,imp.All.Count);
                    reportFile=File.Exists(imp.Excel)?imp.Excel:imp.Folder;
                    selectedCount=imp.Target.Count;
                }
                return imp.Partial ? imp.Status : null;
            });
        }
        if (command is not ("collection.nat" or "collection.retry" or "collection.traffic" or "router.probe"))
            throw new NotSupportedException(UiText.T("Unknown command.","Неизвестная команда."));
        return Collect(command,args);
    }

    private object Collect(string command,JsonObject data)
    {
        bool https=data["https"]?.GetValue<bool>() ?? true, vpn=data["vpn"]?.GetValue<bool>() ?? true;
        var prior=command=="collection.retry" ? lastBatch ?? throw new InvalidOperationException(UiText.T("No previous collection.","Нет предыдущего сбора.")) : null;
        string[] routers=prior==null ? BatchNatCollector.ParseAddresses(ReadArg(data,"addresses"),https,vpn || command=="router.probe")
            : prior.Statuses.Where(row=>row.Status!="COMPLETE").Select(row=>row.Router).ToArray();
        if (routers.Length==0) throw new InvalidOperationException(UiText.T("All routers have finished.","Все роутеры завершили сбор."));
        if ((command is "collection.traffic" or "router.probe") && routers.Length!=1)
            throw new ArgumentException(UiText.T("Select one router for this action.","Для этого действия выберите один роутер."));
        if (vpn || command=="router.probe")
            foreach (var router in routers) RemoteVpn.RequirePrivateTarget(Engine.ParseRouterUri(router,https));
        if (command=="router.probe")
        {
            var uri=Engine.ParseRouterUri(routers[0],https);
            return Start(command,(ct,progress) => {
                ct.ThrowIfCancellationRequested();
                var result=RemoteVpn.ProbeTcp(uri,6000);
                ct.ThrowIfCancellationRequested();
                RemoteVpn.WriteProbeDiagnostic(uri,result);
                if (!result.Reachable) throw new IOException(result.Error);
                lock(gate) {
                    checkResult=$"TCP · {uri.Host} · {result.ElapsedMilliseconds} ms · {result.LocalAddress} · {result.NetworkAdapter}";
                    Log(checkResult);
                }
                return null;
            });
        }
        if (!https && data["allowHttp"]?.GetValue<bool>()!=true)
            throw new InvalidOperationException(UiText.T("Confirm HTTP over a trusted network.","Подтвердите передачу по HTTP в доверенной сети."));
        string login=ReadArg(data,"user").Trim(), password=ReadArg(data,"password");
        var overrides=new Dictionary<string,(string User,string Secret)>(StringComparer.OrdinalIgnoreCase);
        if (data["credentials"] is JsonArray credentials)
        {
            if (credentials.Count>100) throw new ArgumentException(UiText.T("Too many credentials.","Слишком много учётных записей."));
            foreach (var entry in credentials.OfType<JsonObject>())
            {
                string address=ReadArg(entry,"router");
                if (!routers.Contains(address,StringComparer.OrdinalIgnoreCase)) continue;
                var user=ReadArg(entry,"user").Trim(); var secret=ReadArg(entry,"password");
                if (user.Length==0 || secret.Length==0) throw new ArgumentException(UiText.T("Enter the router username and password.","Введите логин и пароль роутера."));
                overrides[address]=(user,secret);
            }
        }
        if ((login.Length==0 || password.Length==0) && routers.Any(address=>!overrides.ContainsKey(address)))
            throw new ArgumentException(UiText.T("Enter a username and password.","Введите логин и пароль."));
        var samples=data["samples"]?.GetValue<int>() ?? 3; var interval=data["interval"]?.GetValue<int>() ?? 5;
        var period=data["period"]?.GetValue<int>() ?? 0;
        if (samples is <1 or >12 || interval is <1 or >60 || period is <0 or >3) throw new ArgumentException(UiText.T("Invalid period or interval.","Недопустимый период или интервал."));
        var target=natFilter;
        if (prior!=null && prior.Target!=NetworkFilters.Parse(target).Text) throw new InvalidOperationException(UiText.T("Use the original filters to retry.","Для повтора укажите исходные фильтры."));
        (string User,string Secret) Credentials(string address) => overrides.TryGetValue(address,out var pair)?pair:(login,password);
        return Start(command,(ct,progress) => {
            // The services retain their own diagnostics; never record credentials or raw authentication replies here.
            void LogProgress(string line)
            {
                if (command=="collection.traffic") progress(UiText.T("Collecting traffic","Сбор трафика"),0,0);
                else RouterProgress(line,progress);
            }
            try
            {
                if (command=="collection.traffic")
                {
                    var user=Credentials(routers[0]);
                    var result=TrafficMonitor.Run(routers[0],user.User,user.Secret,https,vpn,period,ct,LogProgress);
                    lock(gate) { LoadTraffic(result.Csv); trafficSelected=true; reportFile=File.Exists(result.Excel)?result.Excel:result.Csv; }
                    return File.Exists(result.Excel) ? null : UiText.T("CSV saved. The Excel workbook is unavailable.","Сохранён CSV. Книга Excel недоступна.");
                }
                Engine.SetTargetSubnet(target);
                BeginRouterStatus(routers,prior);
                var batch=BatchNatCollector.Run(routers,login,password,https,vpn,samples,interval,ReportLocator.ResultsRoot,ct,LogProgress,
                    (address,token,report) => {
                        var user=Credentials(address);
                        return Engine.Run(false,address,user.User,user.Secret,https,samples,interval,token,report,vpn);
                    },prior);
                lock(gate) FinishBatch(batch);
                ct.ThrowIfCancellationRequested();
                return batch.Complete==batch.Statuses.Length?null:UiText.T($"Completed {batch.Complete} of {batch.Statuses.Length}.",$"Завершено {batch.Complete} из {batch.Statuses.Length}.");
            }
            finally { overrides.Clear(); password=""; }
        });
    }

    private DateTime tableStamp; private string tablePath="";
    private DataTable? tableData;
    private object TablePage(JsonObject args)
    {
        string view=ReadArg(args,"view"), query=ReadArg(args,"query").Trim();
        int offset=Math.Max(0,args["offset"]?.GetValue<int>() ?? 0);
        string[] columns; IEnumerable<string[]> rows;
        int? knownTotal=null;
        if (view == "traffic")
        {
            columns=["Rank","Name","IP","MAC","Download","Upload","Total","TotalBytes","Status","Window"];
            rows=traffic.Select(d=>new[]{d.Rank.ToString(),d.Name,d.IP,d.MAC,d.Download,d.Upload,d.Total,d.TotalBytes.ToString(),d.Status,d.Window});
        }
        else if (view == "csv")
        {
            string path=source;
            if (!File.Exists(path)) { columns=[]; rows=[]; }
            else
            {
                var stamp=File.GetLastWriteTimeUtc(path);
                if (tableData==null || path!=tablePath || stamp!=tableStamp)
                { tableData=CsvTableReader.ReadTable(path); tablePath=path; tableStamp=stamp; }
                var table=tableData;
                if (connectionCount!=table.Rows.Count) { connectionCount=table.Rows.Count; Notify(); }
                columns=table.Columns.Cast<DataColumn>().Select(c=>c.ColumnName).ToArray();
                if (query.Length==0) knownTotal=table.Rows.Count;
                var records=knownTotal.HasValue
                    ? Enumerable.Range(Math.Min(offset,table.Rows.Count),Math.Clamp(table.Rows.Count-offset,0,25)).Select(i=>table.Rows[i])
                    : table.Rows.Cast<DataRow>();
                rows=records.Select(r=>columns.Select(col=>r[col]?.ToString() ?? "").ToArray());
            }
        }
        else
        {
            var a=analysisResult;
            if (running!=null && activity?.command=="analysis.tcp") throw new InvalidOperationException(UiText.T("A check is still running.","Проверка ещё выполняется."));
            (columns,rows)=view switch {
                "endpoints" or "tcp" => (new[]{"IP","Port","Protocol","Observations","Sources","Routers","TCP","Service","Review","CheckedAt","FirstSeen","LastSeen","CheckDetail"},
                    (a?.Endpoints ?? []).Where(r=>view!="tcp" || r.Protocol=="TCP")
                        .Select(r=>new[]{r.IP,r.Port,r.Protocol,r.Observations,r.Sources,r.Routers,r.TcpStatus,r.ServiceHint,r.Review,r.CheckedAt,r.FirstSeen,r.LastSeen,r.CheckDetail})),
                "sources" => (new[]{"Router","SourceIP","SourceName","SourceMAC","DestinationIP","Port","Protocol","Observations","FirstSeen","LastSeen"},
                    (a?.Sources ?? []).Select(r=>new[]{r.Router,r.SourceIP,r.SourceName,r.SourceMAC,r.DestinationIP,r.DestinationPort,r.Protocol,r.Observations,r.FirstSeen,r.LastSeen})),
                "changes" => (new[]{"IP","Port","Protocol","Earlier","Later","Change"},(a?.Changes ?? []).Select(r=>new[]{r.IP,r.Port,r.Protocol,r.Earlier,r.Later,r.Change})),
                "sourceChanges" => (new[]{"Router","SourceIP","DestinationIP","Port","Protocol","Earlier","Later","Change"},(a?.SourceChanges ?? []).Select(r=>new[]{r.Router,r.SourceIP,r.DestinationIP,r.DestinationPort,r.Protocol,r.Earlier,r.Later,r.Change})),
                "audit" => (new[]{"File","Result","Read","Accepted","Duplicate","Outside","Invalid","Unsupported"},
                    (a?.Audit ?? []).Select(r=>new[]{r.File,r.Result,r.Rows,r.Accepted,r.Duplicate,r.ReverseOrOutside,r.Invalid,r.Unsupported})),
                _ => throw new ArgumentException(UiText.T("Unknown table.","Неизвестная таблица."))
            };
        }
        if (query.Length>0) rows=rows.Where(row=>row.Any(cell=>cell.Contains(query,StringComparison.OrdinalIgnoreCase)));
        // Page columns too. A wide quoted CSV with non-ASCII cells must fit in one v1 frame.
        int col=Math.Clamp(args["column"]?.GetValue<int>() ?? 0,0,Math.Max(0,columns.Length-1));
        var data=new List<string[]>(); int total=0;
        foreach(var row in rows) {
            if ((knownTotal.HasValue || total>=offset) && data.Count<25) data.Add(row.Skip(col).Take(10).Select(v=>Clip(v,256)).ToArray());
            total++;
        }
        total=knownTotal??total;
        return new {view, query=Clip(query,256), offset, column=col, total, columnCount=columns.Length,
            columns=columns.Skip(col).Take(10).Select(v=>Clip(v,128)).ToArray(), rows=data, request=Clip(ReadArg(args,"request"),128)};
    }
}
