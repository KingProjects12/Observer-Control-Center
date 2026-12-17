using KeeneticObserver;
using Observer.ControlCenter.Models;
using Observer.ControlCenter.Services;

internal sealed partial class Workspace
{
    private List<TrafficDevice> traffic = [];
    private string? trafficTotal;
    private object[] trafficBars = [];
    private int? connectionCount;
    private int? selectedCount;
    private string checkResult = "";
    private bool sourceSelected;
    private bool trafficSelected;
    private object[] reportViews = [];

    // Restrict the picker to the existing 2.7.3 CSV views in the current report folders.
    private void ReadViews()
    {
        string? nat=Path.GetDirectoryName(source), top=Path.GetDirectoryName(trafficFile);
        (string file,string en,string ru)[] views=[
            ("07_Office_To_Connections.csv", "Selected destinations", "Выбранные назначения"),
            ("00_Router_Status.csv", "Router status", "Статус роутеров"),
            ("05_Office_Related.csv", "Related to selected networks", "Связанные с выбранными сетями"),
            ("01_All_Connections.csv", "All connections", "Все соединения"),
            ("02_Target_Connections.csv", "Target connections", "Целевые соединения"),
            ("06_Office_Related_Links.csv", "Selected network links", "Связи выбранных сетей"),
            ("03_Source_To_Destination.csv", "Source to destination", "Источник → назначение"),
            ("04_Clients.csv", "Clients", "Клиенты"),
            ("02_Other_Connections.csv", "Other connections", "Прочие соединения"),
            ("08_Top_Traffic.csv", "TOP Traffic", "ТОП трафика"),
            ("09_Traffic_Comparison.csv", "Traffic comparison", "Сравнение трафика"),
            ("10_Traffic_Flags.csv", "Traffic flags", "Признаки для проверки")
        ];
        var choices=new List<object>();
        foreach (var (file,en,ru) in views)
        {
            bool trafficReport=file.StartsWith("08_") || file.StartsWith("09_") || file.StartsWith("10_");
            string? folder=trafficReport ? top : nat;
            if (string.IsNullOrEmpty(folder)) continue;
            string path=Path.Combine(folder,file);
            if (File.Exists(path)) choices.Add(new {path, name=UiText.T(en,ru), traffic=file=="08_Top_Traffic.csv"});
        }
        reportViews=choices.ToArray();
    }

    private static string FormatBytes(decimal value)
    {
        const decimal kiB = 1024, miB = kiB * kiB, giB = miB * kiB;
        if (value < kiB) return value.ToString("0") + UiText.T(" B"," Б");
        if (value < miB) return (value / kiB).ToString("0.#") + UiText.T(" KiB"," КиБ");
        return value >= giB ? (value / giB).ToString("0.##") + UiText.T(" GiB"," ГиБ")
            : (value / miB).ToString("0.##") + UiText.T(" MiB"," МиБ");
    }

    private void LoadTraffic(string path)
    {
        List<TrafficDevice> devices = string.IsNullOrEmpty(path) ? [] : CsvTableReader.ReadTraffic(path);
        trafficFile = path;
        ReadViews();
        traffic = devices;
        trafficTotal = devices.Count == 0 ? null : FormatBytes(devices.Sum(d => (decimal)d.TotalBytes));
        var peak = devices.Count == 0 ? 1 : Math.Max(1,devices[0].TotalBytes);
        trafficBars = devices.Take(10).Select(d => new {
            name = Clip(string.IsNullOrWhiteSpace(d.Name) ? d.IP : d.Name,90), ip = Clip(d.IP,60),
            value = Clip(d.Total,40), fraction = (double)d.TotalBytes / peak
        }).ToArray();
    }

    private void SelectSource(string path, bool explicitlySelected, int? rowCount = null)
    {
        if (source!=path || explicitlySelected)
        {
            reportRevision++;
            if (activity?.command.StartsWith("export.",StringComparison.Ordinal)==true && running==null)
            { receipt=null; activity=null; }
        }
        source = path;
        ReadViews();
        sourceSelected = explicitlySelected;
        analysisResult = null;
        tableData = null;
        connectionCount = rowCount;
    }

    private void BeginRouterStatus(string[] targets, BatchNatResult? previous)
    {
        var waiting = previous?.Statuses.ToDictionary(row => row.Router,
            row => new RouterRow(row.Router,row.Status,row.AllRows,row.OfficeRows), StringComparer.OrdinalIgnoreCase)
            ?? new Dictionary<string,RouterRow>(StringComparer.OrdinalIgnoreCase);
        foreach (var target in targets) waiting[target] = new RouterRow(target,"NOT_STARTED","","");
        lock (gate) { routers = waiting.Values.ToArray(); Notify(); }
    }

    // Only relay the collector's status fields. Raw HTTP diagnostics stay in its existing report.
    private void RouterProgress(string message, Action<string,int,int> progress)
    {
        int end = message.IndexOf(']');
        if (!message.StartsWith('[') || end < 2) return;
        string address = message[1..end], text = message[(end+1)..].Trim();
        lock (gate)
        {
            int index = Array.FindIndex(routers, r => r.name == address);
            if (index < 0) return;
            var router = routers[index];
            string status;
            if (text=="START") status="CHECKING";
            else if (text.StartsWith("CONNECTED")) status="CONNECTED";
            else if (text.Contains("POST /auth status=200")) status="AUTH OK";
            else if (text.StartsWith("Снимок "))
            {
                status="COLLECTING";
                router=router with {samples=Clip(text.Split(' ').ElementAtOrDefault(1)??"",20)};
            }
            else if (text.StartsWith("COMPLETE | SELECTED ") || text.StartsWith("PARTIAL | SELECTED "))
            {
                status=text.Split('|')[0].Trim();
                router=router with {selected=Clip(text.Split(' ').Last(),20)};
            }
            else if (text.StartsWith("FAILED:") || text=="CANCELLED") status=Clip(text,80);
            else return;
            var updated = routers.ToArray();
            updated[index] = router with {status=status};
            routers = updated;
            int done = routers.Count(r => r.status is "COMPLETE" or "PARTIAL" or "CANCELLED" || r.status.StartsWith("FAILED"));
            Log(address+" · "+status);
            progress(UiText.T("Collecting NAT","Сбор NAT"),done,routers.Length);
        }
    }

    private void FinishBatch(BatchNatResult batch)
    {
        lastBatch = batch;
        var samples = routers.ToDictionary(r => r.name,r => r.samples,StringComparer.OrdinalIgnoreCase);
        routers = batch.Statuses.Select(r => new RouterRow(r.Router,r.Status,r.AllRows,r.OfficeRows,
            samples.GetValueOrDefault(r.Router,""))).ToArray();
        selectedCount = batch.OfficeCount;
        SelectSource(Path.Combine(batch.Folder,"01_All_Connections.csv"),true,batch.AllRows.Count);
        reportFile = File.Exists(batch.Excel) ? batch.Excel : batch.Folder;
    }
}
