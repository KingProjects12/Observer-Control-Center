using System.Text.Json;

namespace Observer.ControlCenter.Widgets;

public enum WidgetKind { Routers, Collection, Connections, Tcp, Traffic, Issues, Log, Updates }
public enum PanelPlacement { Main, Widget, Both, Hidden }

public readonly record struct WidgetSize(int Columns, int Rows)
{
    // A card size is expressed in the original 166-DIP units.
    internal const int StepsPerUnit = 2;
    internal int GridColumns => Columns * StepsPerUnit;
    internal int GridRows => Rows * StepsPerUnit;
    internal static readonly WidgetSize[] Choices = {new(1,1),new(2,1),new(1,2),new(2,2),new(3,2),new(2,3)};
    public bool IsSupported => (Columns, Rows) is
        (1, 1) or (2, 1) or (1, 2) or (2, 2) or (3, 2) or (2, 3);
}

public sealed record WidgetAppearance
{
    public string? Title { get; init; }
    public string? ThemeId { get; init; }
    public string? Accent { get; init; }
    public string? Background { get; init; }
    public string? FontFamily { get; init; }
    public int TextScale { get; init; } = 100;
    public int Opacity { get; init; } = 85;
    public int CornerRadius { get; init; } = 24;
    public bool Glow { get; init; }
    public bool Animations { get; init; } = true;
    public bool ShowTitle { get; init; } = true;
    public bool ShowControls { get; init; } = true;

    public WidgetAppearance Normalize() => this with
    {
        Title = Clean(Title, 80), ThemeId = Clean(ThemeId, 64),
        FontFamily = Clean(FontFamily, 80),
        Accent = NormalizeColor(Accent), Background = NormalizeColor(Background),
        TextScale = Math.Clamp(TextScale, 75, 150),
        Opacity = Math.Clamp(Opacity, 15, 100),
        CornerRadius = Math.Clamp(CornerRadius, 0, 36)
    };

    private static string? Clean(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim()[..Math.Min(value.Trim().Length, max)];

    private static string? NormalizeColor(string? value) =>
        value is { Length: 7 } && value[0] == '#' && value.Skip(1).All(Uri.IsHexDigit)
            ? value.ToUpperInvariant() : null;
}

public sealed record WidgetInstance
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public WidgetKind Kind { get; init; }
    public string MonitorId { get; init; } = "";
    public int Column { get; init; }
    public int Row { get; init; }
    public WidgetSize Size { get; init; } = new(1, 1);
    public bool Locked { get; init; }
    public WidgetAppearance Appearance { get; init; } = new();
}

public sealed record WidgetLayout
{
    public const int CurrentVersion = 2;
    public int SchemaVersion { get; init; } = CurrentVersion;
    public List<WidgetInstance> Widgets { get; init; } = new();
    public Dictionary<WidgetKind, PanelPlacement> Panels { get; init; } = new();
    public Dictionary<WidgetKind, bool> IslandItems { get; init; } = new();

    // A missing widget must not remove the only access to its module.
    public PanelPlacement EffectivePlacement(WidgetKind kind)
    {
        var requested = Panels.GetValueOrDefault(kind, PanelPlacement.Main);
        if (!Enum.IsDefined(requested)) return PanelPlacement.Main;
        return requested == PanelPlacement.Widget && !Widgets.Any(w => w.Kind == kind)
            ? PanelPlacement.Main : requested;
    }
}

public static class WidgetGrid
{
    public static bool CanPlace(WidgetInstance candidate, IEnumerable<WidgetInstance> existing,
        int columns, int rows)
    {
        if (string.IsNullOrWhiteSpace(candidate.MonitorId) || candidate.Id == Guid.Empty ||
            !Enum.IsDefined(candidate.Kind) || !candidate.Size.IsSupported ||
            columns <= 0 || rows <= 0 || candidate.Column < 0 || candidate.Row < 0 ||
            candidate.Column > columns - candidate.Size.GridColumns ||
            candidate.Row > rows - candidate.Size.GridRows) return false;

        return !existing.Any(w => w.Id != candidate.Id && w.MonitorId == candidate.MonitorId &&
            (long)candidate.Column < (long)w.Column + w.Size.GridColumns &&
            (long)candidate.Column + candidate.Size.GridColumns > w.Column &&
            (long)candidate.Row < (long)w.Row + w.Size.GridRows &&
            (long)candidate.Row + candidate.Size.GridRows > w.Row);
    }

    // Search by distance to the unsnapped top-left corner. Row order breaks ties consistently.
    public static WidgetInstance? NearestFree(WidgetInstance current, double x, double y,
        IEnumerable<WidgetInstance> existing, int columns, int rows)
    {
        if (current.Locked || !double.IsFinite(x) || !double.IsFinite(y)) return null;
        var neighbors = existing.ToArray();
        double best = double.PositiveInfinity;
        WidgetInstance? target = null;
        for (int row = 0; row <= rows - current.Size.GridRows; row++)
        {
            for (int col = 0; col <= columns - current.Size.GridColumns; col++)
            {
                double dx = col - x, dy = row - y;
                double distance = dx * dx + dy * dy;
                if (distance >= best || !TryMove(current, col, row, current.Size, current.MonitorId,
                    neighbors, columns, rows, out var candidate)) continue;
                target = candidate;
                best = distance;
            }
        }
        return target;
    }

    public static bool TryMove(WidgetInstance current, int column, int row, WidgetSize size,
        string monitorId, IEnumerable<WidgetInstance> existing, int columns, int rows,
        out WidgetInstance result)
    {
        result = current;
        if (current.Locked) return false;
        var proposed = current with { Column = column, Row = row, Size = size, MonitorId = monitorId };
        if (!CanPlace(proposed, existing, columns, rows)) return false;
        result = proposed;
        return true;
    }
}

public static class WidgetLayoutStore
{
    // Separate file from credentials and reports. Unknown schemas are not overwritten.
    public static WidgetLayout Load(string path)
    {
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 1024 * 1024) return new();
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.ValueKind != JsonValueKind.Object) return new();
            var data = document.RootElement.Deserialize<WidgetLayout>();
            if (data is null || data.SchemaVersion is not (1 or WidgetLayout.CurrentVersion)) return new();
            bool legacy = !document.RootElement.TryGetProperty(nameof(WidgetLayout.SchemaVersion), out _) || data.SchemaVersion == 1;
            var widgets = new List<WidgetInstance>();
            var ids = new HashSet<Guid>();
            foreach (var saved in data.Widgets ?? new())
            {
                if (saved is null) continue;
                var w = saved;
                if (legacy)
                {
                    const int max = int.MaxValue / WidgetSize.StepsPerUnit;
                    if (saved.Column < 0 || saved.Row < 0 || saved.Column > max || saved.Row > max) continue;
                    w = saved with { Column = saved.Column * WidgetSize.StepsPerUnit, Row = saved.Row * WidgetSize.StepsPerUnit };
                }
                if (!WidgetGrid.CanPlace(w, widgets, int.MaxValue, int.MaxValue) ||
                    !ids.Add(w.Id)) continue;
                widgets.Add(w with { Appearance = (w.Appearance ?? new()).Normalize() });
                if (widgets.Count >= 128) break;
            }
            return data with
            {
                SchemaVersion = WidgetLayout.CurrentVersion,
                Widgets = widgets,
                Panels = (data.Panels ?? new()).Where(p => Enum.IsDefined(p.Key) && Enum.IsDefined(p.Value))
                    .ToDictionary(p => p.Key, p => p.Value),
                IslandItems = (data.IslandItems ?? new()).Where(p => Enum.IsDefined(p.Key))
                    .ToDictionary(p => p.Key, p => p.Value)
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
            or System.Security.SecurityException or NotSupportedException) { return new(); }
    }

    public static void Save(string path, WidgetLayout layout)
    {
        if (layout.SchemaVersion != WidgetLayout.CurrentVersion) throw new InvalidDataException("Unsupported widget layout schema.");
        if (File.Exists(path))
        {
            try
            {
                using var existing = JsonDocument.Parse(File.ReadAllText(path));
                if (existing.RootElement.ValueKind != JsonValueKind.Object)
                    throw new JsonException("Expected a widget layout object.");
                if (existing.RootElement.TryGetProperty(nameof(WidgetLayout.SchemaVersion), out var v) &&
                    (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var version) ||
                     version is not (1 or WidgetLayout.CurrentVersion)))
                    throw new InvalidDataException("Existing widget layout schema is unsupported.");
                if (!existing.RootElement.TryGetProperty(nameof(WidgetLayout.SchemaVersion), out var schema) || schema.GetInt32() == 1)
                {
                    string backup = path + ".v1.bak";
                    if (!File.Exists(backup)) File.Copy(path, backup);
                }
            }
            catch (JsonException)
            {
                // Preserve malformed settings before replacing them with a working layout.
                File.Copy(path, path + "." + Guid.NewGuid().ToString("N") + ".corrupt");
            }
        }
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var temp = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(layout, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, fullPath, overwrite: true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
