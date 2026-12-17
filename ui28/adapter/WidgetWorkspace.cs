using Observer.ControlCenter.Services;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Observer.ControlCenter.Widgets;

internal sealed class WidgetWorkspace
{
    private readonly string path;
    private WidgetLayout layout = new();
    private string stamp = "new";
    private int screenColumns = 1, screenRows = 1;
    internal bool Editing { get; private set; }
    private static readonly JsonSerializerOptions web = new(JsonSerializerDefaults.Web);
    internal object Snapshot { get; private set; } = new { };
    internal WidgetWorkspace(string file) { path = file; Load(); }

    private string Fingerprint()
    {
        if (!File.Exists(path)) return "new";
        using var file = File.OpenRead(path);
        if (file.Length > 1024 * 1024) throw new InvalidDataException(UiText.T("The layout file is too large.","Слишком большой файл раскладки."));
        return Convert.ToHexString(SHA256.HashData(file));
    }

    internal void Load(JsonObject? screen = null)
    {
        if (screen != null) (screenColumns,screenRows) = Bounds(screen);
        if (Editing) { Describe(""); return; }
        string issue = "";
        try
        {
            var initial = Fingerprint();
            var candidate = WidgetLayoutStore.Load(path);
            if (initial != Fingerprint()) throw new IOException(UiText.T("Another window has changed the layout.","Раскладка изменена другим окном."));
            // The stable reader tolerates broken records. Preserve those on disk until repaired.
            if (initial != "new")
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object ||
                    (root.TryGetProperty("SchemaVersion", out var version) &&
                     (!version.TryGetInt32(out int schema) || schema is not (1 or WidgetLayout.CurrentVersion))) ||
                    (root.TryGetProperty("Widgets", out var cards) && cards.GetArrayLength() != candidate.Widgets.Count))
                    throw new InvalidDataException(UiText.T("This layout is damaged or from a different version. Saving is disabled.","Раскладка повреждена или относится к другой версии. Запись отключена."));
            }
            stamp = initial;
            layout = candidate;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            stamp = "unreadable";
            issue = ex.Message;
        }
        Describe(issue);
    }

    private void Describe(string issue)
    {
        Snapshot = new {
            stamp, issue, editing = Editing,
            cards = layout.Widgets.Select(w => new {
                id = w.Id, kind = w.Kind.ToString(), column = w.Column, row = w.Row,
                columns = w.Size.Columns, rows = w.Size.Rows, locked = w.Locked,
                appearance = JsonSerializer.SerializeToNode(w.Appearance, web),
                sizes = WidgetSize.Choices.Where(size => WidgetGrid.CanPlace(w with { Size=size },
                    layout.Widgets,screenColumns,screenRows)).Select(size => $"{size.Columns} × {size.Rows}").ToArray()
            }).ToArray(),
            panels = layout.Panels.ToDictionary(p => p.Key.ToString(), p => p.Value.ToString()),
            island = layout.IslandItems.ToDictionary(p => p.Key.ToString(), p => p.Value)
        };
    }

    private static string Text(JsonObject d, string key) => d[key]?.GetValue<string>() ?? "";
    private static int Int(JsonObject d, string key, int fallback = 0) => d[key]?.GetValue<int>() ?? fallback;
    private WidgetInstance Get(JsonObject d)
    {
        if (!Guid.TryParse(Text(d, "id"), out var id)) throw new ArgumentException(UiText.T("Unknown card.","Неизвестная карточка."));
        return layout.Widgets.FirstOrDefault(w => w.Id == id) ?? throw new InvalidOperationException(UiText.T("This card has been removed.","Карточка была удалена."));
    }
    private static (int cols, int rows) Bounds(JsonObject d)
    {
        int c = Int(d, "screenColumns"), r = Int(d, "screenRows");
        if (c is < 1 or > 256 || r is < 1 or > 256) throw new ArgumentException(UiText.T("The desktop work area is unavailable.","Недоступна рабочая область монитора."));
        return (c,r);
    }
    private WidgetInstance? Nearest(JsonObject d, WidgetInstance w)
    {
        var (cols, rows) = Bounds(d);
        return WidgetGrid.NearestFree(w, d["x"]?.GetValue<double>() ?? w.Column, d["y"]?.GetValue<double>() ?? w.Row,
            layout.Widgets, cols, rows);
    }
    internal object Target(JsonObject d)
    {
        var w = Get(d);
        var dest = Nearest(d,w);
        string request=Text(d,"request");
        if (request.Length > 128) throw new ArgumentException(UiText.T("Invalid placement request.","Недопустимый запрос позиции."));
        return new { id = w.Id, request, valid = dest != null, column = dest?.Column, row = dest?.Row };
    }
    internal void Change(JsonObject d)
    {
        using var mutex = new Mutex(false, @"Local\ObserverControlCenter.Qt28.WidgetLayout");
        try { if (!mutex.WaitOne(2000)) throw new IOException(UiText.T("The layout is busy. Try again.","Раскладка занята. Повторите действие.")); }
        catch (AbandonedMutexException) { }
        try
        {
            string action = Text(d,"action");
            if (action == "discard") { Editing = false; Load(d); return; }
            if (!Editing) Load(d);
            if (stamp != Text(d,"stamp") || stamp == "unreadable")
                throw new InvalidOperationException(UiText.T("The layout has changed. Check it before editing.","Раскладка изменилась. Проверьте её перед редактированием."));
            if (action == "begin") { Editing = true; Describe(""); return; }
            if (action == "commit" && !Editing) throw new InvalidOperationException(UiText.T("Open the layout editor first.","Откройте редактор раскладки."));
            var next = layout with { Widgets = layout.Widgets.ToList(), Panels = new(layout.Panels), IslandItems = new(layout.IslandItems) };
            if (action == "clear" && Editing) next.Widgets.Clear();
            else if (action is "add" or "panel" or "island")
            {
                if (!Enum.TryParse<WidgetKind>(Text(d,"kind"),out var kind) || !Enum.IsDefined(kind))
                    throw new ArgumentException(UiText.T("Unknown widget.","Неизвестный виджет."));
                if (action == "add")
                {
                    if (next.Widgets.Count >= 128) throw new InvalidOperationException(UiText.T("The layout already has 128 cards.","В раскладке уже 128 карточек."));
                    var card = new WidgetInstance { Kind = kind, MonitorId = "primary", Size = new(Int(d,"columns",1),Int(d,"rows",1)) };
                    next.Widgets.Add(Nearest(d,card) ?? throw new InvalidOperationException(UiText.T("No free space for this size.","Нет свободного места для этого размера.")));
                }
                else if (action == "island") next.IslandItems[kind] = d["enabled"]?.GetValue<bool>() ?? true;
                else
                {
                    if (!Enum.TryParse<PanelPlacement>(Text(d,"placement"),out var pnl) || !Enum.IsDefined(pnl))
                        throw new ArgumentException(UiText.T("Unknown placement.","Неизвестное размещение."));
                    next.Panels[kind] = pnl;
                }
            }
            else if (action != "commit")
            {
                var current = Get(d);
                var index = next.Widgets.FindIndex(w => w.Id == current.Id);
                switch (action)
                {
                    case "remove": next.Widgets.RemoveAt(index); break;
                    case "lock": next.Widgets[index] = current with { Locked = !current.Locked }; break;
                    case "move":
                        next.Widgets[index] = Nearest(d,current) ?? throw new InvalidOperationException(UiText.T("The position is locked or unavailable.","Позиция закреплена или недоступна."));
                        break;
                    case "size":
                        var (cols,rows) = Bounds(d);
                        if (!WidgetGrid.TryMove(current,current.Column,current.Row,new(Int(d,"columns"),Int(d,"rows")),
                                current.MonitorId,next.Widgets,cols,rows,out var resized))
                            throw new InvalidOperationException(UiText.T("The new size does not fit or the position is locked.","Размер не помещается или позиция закреплена."));
                        next.Widgets[index] = resized;
                        break;
                    case "appearance":
                        var change = d["values"] as JsonObject ?? throw new ArgumentException(UiText.T("No appearance settings provided.","Нет параметров оформления."));
                        var settings = JsonSerializer.SerializeToNode(current.Appearance, web)!.AsObject();
                        foreach (var pair in change)
                        {
                            if (!settings.ContainsKey(pair.Key)) throw new ArgumentException(UiText.T("Unknown appearance setting.","Неизвестный параметр оформления."));
                            settings[pair.Key] = pair.Value?.DeepClone();
                        }
                        next.Widgets[index] = current with { Appearance = settings.Deserialize<WidgetAppearance>(web)!.Normalize() };
                        break;
                    default: throw new NotSupportedException(UiText.T("Unknown widget action.","Неизвестное действие с виджетом."));
                }
            }
            if (Editing && action != "commit") { layout = next; Describe(""); return; }
            if (stamp != Fingerprint()) throw new IOException(UiText.T("Another instance has already saved the layout.","Другой экземпляр уже сохранил раскладку."));
            WidgetLayoutStore.Save(path,next);
            Editing = false;
            Load();
        }
        finally { mutex.ReleaseMutex(); }
    }
}
