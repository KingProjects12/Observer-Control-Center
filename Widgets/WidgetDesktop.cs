using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Observer.ControlCenter.Services;
namespace Observer.ControlCenter.Widgets;

internal sealed class WidgetDesktop : IDisposable
{
    internal const double Cell=166d/WidgetSize.StepsPerUnit, Gap=8;
    private readonly MainWindow _main;
    private readonly Dictionary<Guid,(Window Window,WidgetCard Card)> _windows=new();
    private readonly string _path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ObserverControlCenter.FineGridPreview","widgets.json");
    internal WidgetLayout Layout {get;private set;}
    private bool _editing;
    internal static Rect Area=>SystemParameters.WorkArea;
    internal static int Columns=>Math.Max(1,(int)(Area.Width/Cell));
    internal static int Rows=>Math.Max(1,(int)(Area.Height/Cell));
    internal WidgetDesktop(MainWindow main)
    {
        _main = main;
        var stable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ObserverControlCenter", "widgets.json");
        Layout = WidgetLayoutStore.Load(File.Exists(_path) ? _path : stable);
    }
    internal static string Title(WidgetKind k)=>k switch
    {
        WidgetKind.Routers=>UiText.T("Routers","Роутеры"),WidgetKind.Collection=>UiText.T("Collection","Сбор NAT"),
        WidgetKind.Connections=>UiText.T("Connections","Соединения"),WidgetKind.Tcp=>"TCP",WidgetKind.Traffic=>UiText.T("Traffic","Трафик"),
        WidgetKind.Issues=>UiText.T("Issues","Проблемы"),WidgetKind.Log=>"CMD",_=>UiText.T("Updates","Обновления")
    };
    internal bool HidesMain(WidgetKind k)
    {
        var mode=Layout.EffectivePlacement(k);
        return mode==PanelPlacement.Hidden||mode==PanelPlacement.Widget&&Layout.Widgets.Any(w=>w.Kind==k&&_windows.ContainsKey(w.Id));
    }
    internal bool HasCollectionControls=>Layout.EffectivePlacement(WidgetKind.Collection)==PanelPlacement.Widget&&Layout.Widgets.Any(w=>w.Kind==WidgetKind.Collection&&w.Size.Columns>=2&&w.Size.Rows>=2&&w.Appearance.ShowControls&&_windows.ContainsKey(w.Id));
    internal void ShowMainLog(){Layout.Panels[WidgetKind.Log]=PanelPlacement.Both;Persist();}
    internal void Restore()
    {
        if(_editing)return;
        CloseWindows();var valid=new List<WidgetInstance>();
        foreach(var w in Layout.Widgets)
        {
            var candidate=w with{MonitorId="primary"};
            if(!WidgetGrid.CanPlace(candidate,valid,Columns,Rows))continue;
            valid.Add(candidate);Create(candidate);
        }
        _main.WidgetLayoutChanged();
    }
    private void Create(WidgetInstance w)
    {
        var card=new WidgetCard(w,_main.WidgetCommand);
        var win=new Window{Title=Title(w.Kind),WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Topmost=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=Area.Left+w.Column*Cell+Gap/2,Top=Area.Top+w.Row*Cell+Gap/2,Width=w.Size.GridColumns*Cell-Gap,Height=w.Size.GridRows*Cell-Gap,Content=card};
        var menu=new ContextMenu();
        void Item(string text,Action action){var item=new MenuItem{Header=text};item.Click+=(_,_)=>action();menu.Items.Add(item);}
        Item(UiText.T("Configure widget…","Настроить виджет…"),()=>Configure(w,win));
        var sizes = new MenuItem { Header = UiText.T("Size", "Размер") };
        foreach (var size in WidgetSize.Choices)
        {
            var item = new MenuItem { Header = $"{size.Columns} × {size.Rows}" };
            sizes.Items.Add(item);
            menu.Opened += (_, _) => {
                item.IsChecked = w.Size == size;
                item.IsEnabled = !w.Locked && WidgetGrid.CanPlace(w with { Size=size }, Layout.Widgets, Columns, Rows);
            };
            item.Click += (_, _) => {
                if (WidgetGrid.TryMove(w,w.Column,w.Row,size,w.MonitorId,Layout.Widgets,Columns,Rows,out var resized)) Replace(resized);
            };
        }
        menu.Items.Add(sizes);
        var opacity = new MenuItem { Header = UiText.T("Opacity", "Непрозрачность") };
        foreach (var percent in new[] { 55, 70, 85, 100 })
        {
            var item = new MenuItem { Header = $"{percent}%", IsChecked = w.Appearance.Opacity == percent };
            item.Click += (_, _) => Replace(w with { Appearance = w.Appearance with { Opacity = percent } });
            opacity.Items.Add(item);
        }
        menu.Items.Add(opacity);
        Item(UiText.T("Edit layout / size…","Изменить размещение / размер…"),Edit);
        Item(UiText.T("Lock / unlock position","Закрепить / открепить"),()=>Replace(w with{Locked=!w.Locked}));
        Item(UiText.T("Remove widget","Удалить виджет"),()=>{Layout.Widgets.RemoveAll(x=>x.Id==w.Id);Persist();Restore();});
        var open=new MenuItem{Header=UiText.T("Open module","Открыть модуль")};open.Click+=async (_,_)=>await _main.WidgetCommand(w.Kind,"open");menu.Items.Add(open);
        card.Focusable = true;
        _ = new DesktopPlacement(win, card, () => w,
            () => Layout.Widgets.Select(item => item with { MonitorId = "primary" }),
            next =>
            {
                var index = Layout.Widgets.FindIndex(item => item.Id == w.Id);
                if (index < 0 || Layout.Widgets[index].Locked) return;
                var updated = Layout with { Widgets = Layout.Widgets.ToList() };
                updated.Widgets[index] = next;
                if (!Persist(updated)) return;
                Layout = updated;
                w = next;
                win.Left = Area.Left + next.Column * Cell + Gap / 2;
                win.Top = Area.Top + next.Row * Cell + Gap / 2;
            });
        card.ContextMenu=menu;win.Closed+=(_,_)=>_windows.Remove(w.Id);
        _windows[w.Id]=(win,card);card.Update(_main.ReadWidget(w.Kind));win.Show();
        if(w.Appearance.Animations&&SystemParameters.ClientAreaAnimation)win.BeginAnimation(Window.OpacityProperty,new DoubleAnimation(.65,1,TimeSpan.FromMilliseconds(150)){FillBehavior=FillBehavior.Stop});
    }
    private void Configure(WidgetInstance w,Window owner)
    {
        var dialog=new WidgetOptionsWindow(w,_main.ReadWidget(w.Kind)){Owner=owner};
        if(dialog.ShowDialog()==true)Replace(dialog.Result);
    }
    private void Replace(WidgetInstance w)
    {
        var i = Layout.Widgets.FindIndex(x => x.Id == w.Id);
        if (i < 0) return;
        var updated = Layout with { Widgets = Layout.Widgets.ToList() };
        updated.Widgets[i] = w;
        if (!Persist(updated)) return;
        Layout = updated;
        Restore();
    }
    private bool Persist(WidgetLayout? updated = null)
    {
        try{WidgetLayoutStore.Save(_path,updated ?? Layout); return true;}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException){MessageBox.Show(UiText.T("Could not save widget layout: ","Не удалось сохранить виджеты: ")+ex.Message); return false;}
    }
    internal void Edit()
    {
        if(_editing)return;_editing=true;
        try
        {
            CloseWindows();var dialog=new WidgetEditorWindow(Layout,_main.ReadWidget);
            if(_main.IsVisible&&_main.WindowState!=WindowState.Minimized)dialog.Owner=_main;
            if(dialog.ShowDialog()==true){Layout=dialog.Result;Persist();}
        }
        finally{_editing=false;Restore();}
    }
    internal void Refresh(){foreach(var w in Layout.Widgets)if(_windows.TryGetValue(w.Id,out var win))win.Card.Update(_main.ReadWidget(w.Kind));}
    private void CloseWindows(){foreach(var w in _windows.Values.ToArray())w.Window.Close();_windows.Clear();}
    public void Dispose()=>CloseWindows();
}
