using Observer.ControlCenter.Widgets;

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

var first = new WidgetInstance { Kind = WidgetKind.Collection, MonitorId = "A", Size = new(2, 1) };
var next = new WidgetInstance { Kind = WidgetKind.Routers, MonitorId = "A", Column = 1 };
Check(!WidgetGrid.CanPlace(next, new[] { first }, 5, 4), "Overlap rejected");
Check(WidgetGrid.CanPlace(next with { Column = 2 }, new[] { first }, 5, 4), "Adjacent allowed");
Check(WidgetGrid.CanPlace(next with { MonitorId = "B" }, new[] { first }, 5, 4), "Independent monitors");
Check(!WidgetGrid.CanPlace(next with { Column = 4, Size = new(2, 1) }, new[] { first }, 5, 4), "Bounds checked");
Check(!WidgetGrid.CanPlace(next with { Size = new(4, 4) }, new[] { first }, 5, 4), "Unsupported size rejected");
Check(!WidgetGrid.TryMove(first with { Locked = true }, 2, 1, new(2, 2), "A", new[] { first }, 5, 4, out _), "Locked move rejected");
Check(WidgetGrid.TryMove(first, 2, 1, new(2, 2), "A", new[] { first }, 5, 4, out var moved) && moved.Id == first.Id, "Move keeps identity");
var layout = new WidgetLayout { Widgets = new() { first with { Appearance = new() { Accent = "#aabbcc", Opacity = 999 } } }, Panels = new() { [WidgetKind.Collection] = PanelPlacement.Widget, [WidgetKind.Log] = PanelPlacement.Widget }, IslandItems = new() { [WidgetKind.Collection] = false } };
Check(layout.EffectivePlacement(WidgetKind.Collection) == PanelPlacement.Widget, "Widget mode");
Check(layout.EffectivePlacement(WidgetKind.Log) == PanelPlacement.Main, "Missing widget fallback");
var path = Path.Combine(Path.GetTempPath(), "observer-widget-test-" + Guid.NewGuid().ToString("N"), "layout.json");
try
{
    WidgetLayoutStore.Save(path, layout);
    var restored = WidgetLayoutStore.Load(path);
    Check(restored.Widgets.Count == 1 && restored.Widgets[0].Id == first.Id, "Round trip");
    Check(restored.Widgets[0].Appearance.Accent == "#AABBCC" && restored.Widgets[0].Appearance.Opacity == 100, "Appearance normalized");
    Check(!restored.IslandItems[WidgetKind.Collection], "Island setting restored");
    var neighbor = next with { Column = 2, Row = 1 };
    var original = restored.Widgets.Single();
    var occupied = new[] { original, neighbor };
    var snapped = WidgetGrid.NearestFree(original, 40, 30, occupied, 5, 4);
    Check(snapped == (original with { Column = 3, Row = 3 }), "Snap fits full footprint at edge");
    var adjacent = WidgetGrid.NearestFree(original, 2, 1, occupied, 5, 4);
    Check(adjacent != null && WidgetGrid.CanPlace(adjacent, occupied, 5, 4) &&
        adjacent != original, "Nearest free footprint around neighbor");
    Check(WidgetGrid.NearestFree(original with { Locked = true }, 3, 3, occupied, 5, 4) == null, "Locked drag");
    Check(WidgetGrid.NearestFree(original, 0, 0, occupied, 1, 1) == null, "No fitting footprint");
    WidgetLayoutStore.Save(path, restored with { Widgets = new() { snapped!, neighbor } });
    var afterRestart = WidgetLayoutStore.Load(path);
    Check(afterRestart.Widgets.SequenceEqual(new[] { snapped!, neighbor }) &&
        !afterRestart.IslandItems[WidgetKind.Collection], "Committed drag restores coordinates, identity and settings");
    File.WriteAllText(path, "{\"SchemaVersion\":99}");
    Check(WidgetLayoutStore.Load(path).Widgets.Count == 0, "Unknown schema fallback");
    try { WidgetLayoutStore.Save(path, layout); throw new Exception("Future schema overwritten"); }
    catch (InvalidDataException) { }
    File.WriteAllText(path, "not json");
    Check(WidgetLayoutStore.Load(path).Widgets.Count == 0, "Corrupt layout fallback");
    WidgetLayoutStore.Save(path, layout);
    Check(WidgetLayoutStore.Load(path).Widgets.Count == 1, "Corrupt layout can recover");
    Check(Directory.GetFiles(Path.GetDirectoryName(path)!, "*.corrupt").Length == 1, "Corrupt file preserved");
}
finally { Directory.Delete(Path.GetDirectoryName(path)!, recursive: true); }
Console.WriteLine("PASS: widget layout, movement, independent appearance, placement fallback, persistence.");
