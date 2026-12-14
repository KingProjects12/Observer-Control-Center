using Observer.ControlCenter.Widgets;

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

var first = new WidgetInstance { Kind = WidgetKind.Collection, MonitorId = "A", Size = new(2, 1) };
var next = new WidgetInstance { Kind = WidgetKind.Routers, MonitorId = "A", Column = 1 };
Check(!WidgetGrid.CanPlace(next, new[] { first }, 10, 8), "Overlap rejected");
Check(WidgetGrid.CanPlace(next with { Column = 4 }, new[] { first }, 10, 8), "Adjacent allowed");
Check(WidgetGrid.CanPlace(next with { MonitorId = "B" }, new[] { first }, 10, 8), "Independent monitors");
Check(!WidgetGrid.CanPlace(next with { Column = 8, Size = new(2, 1) }, new[] { first }, 10, 8), "Bounds checked");
Check(!WidgetGrid.CanPlace(next with { Size = new(4, 4) }, new[] { first }, 10, 8), "Unsupported size rejected");
Check(!WidgetGrid.TryMove(first with { Locked = true }, 2, 1, new(2, 2), "A", new[] { first }, 10, 8, out _), "Locked move rejected");
Check(WidgetGrid.TryMove(first, 2, 1, new(2, 2), "A", new[] { first }, 10, 8, out var moved) && moved.Id == first.Id, "Move keeps identity");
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
    var snapped = WidgetGrid.NearestFree(original, 40, 30, occupied, 10, 8);
    Check(snapped == (original with { Column = 6, Row = 6 }), "Snap fits full footprint at edge");
    var adjacent = WidgetGrid.NearestFree(original, 2, 1, occupied, 10, 8);
    Check(adjacent != null && WidgetGrid.CanPlace(adjacent, occupied, 10, 8) &&
        adjacent != original, "Nearest free footprint around neighbor");
    Check(WidgetGrid.NearestFree(original with { Locked = true }, 3, 3, occupied, 10, 8) == null, "Locked drag");
    Check(WidgetGrid.NearestFree(original, 0, 0, occupied, 1, 1) == null, "No fitting footprint");
    WidgetLayoutStore.Save(path, restored with { Widgets = new() { snapped!, neighbor } });
    var afterRestart = WidgetLayoutStore.Load(path);
    Check(afterRestart.Widgets.SequenceEqual(new[] { snapped!, neighbor }) &&
        !afterRestart.IslandItems[WidgetKind.Collection], "Committed drag restores coordinates, identity and settings");
    var old = layout with { SchemaVersion = 1, Widgets = new() { first with { Column = 2, Row = 1, Locked = true }, next with { Column = 4, Row = 1 } } };
    string oldJson = System.Text.Json.JsonSerializer.Serialize(old);
    File.WriteAllText(path, oldJson);
    var converted = WidgetLayoutStore.Load(path);
    Check(converted.SchemaVersion == 2 && converted.Widgets.Count == 2, "Read legacy layout");
    Check(converted.Widgets[0] == (old.Widgets[0] with { Column = 4, Row = 2 }) &&
        converted.Widgets[1] == (old.Widgets[1] with { Column = 8, Row = 2 }), "Keep physical bounds, identity and lock");
    Check(!converted.IslandItems[WidgetKind.Collection] && converted.Panels[WidgetKind.Collection] == PanelPlacement.Widget, "Keep panel settings");
    Check(File.ReadAllText(path) == oldJson, "Opening an older layout leaves it untouched");
    WidgetLayoutStore.Save(path, converted);
    Check(File.ReadAllText(path + ".v1.bak") == oldJson, "Keep the exact legacy file");
    Check(WidgetLayoutStore.Load(path).Widgets.SequenceEqual(converted.Widgets), "Coordinates convert only once");
    var odd = first with { Column = 1, Row = 1 };
    Check(WidgetGrid.CanPlace(odd, Array.Empty<WidgetInstance>(), 5, 3), "Half-step fits at edge");
    Check(!WidgetGrid.CanPlace(odd with { Column = 2 }, Array.Empty<WidgetInstance>(), 5, 3), "Half-step overhang rejected");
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
