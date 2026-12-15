using System.Windows;
using System.Windows.Controls;
using Observer.ControlCenter.Services;
using Observer.ControlCenter.Widgets;

namespace Observer.ControlCenter;
public partial class MainWindow
{
    private WidgetDesktop? _widgetDesktop;
    private void InitializeWidgets()
    {
        _widgetDesktop=new WidgetDesktop(this);
        Loaded+=(_,_)=>_widgetDesktop?.Restore();
    }
    private void OpenWidgetEditor()
    {
        if(_offlineUiCheck)return;
        _widgetDesktop ??=new WidgetDesktop(this);
        _widgetDesktop.Edit();
    }
    internal bool WidgetIslandEnabled(WidgetKind kind)=>_widgetDesktop?.Layout.IslandItems.GetValueOrDefault(kind,true)??true;
    private void RefreshWidgetIsland(bool busy)
    {
        if (ExportLabel != null && _collector != null && WidgetIslandEnabled(WidgetKind.Collection))
        {
            string detail = _collector.RouterCount > 0 ? $"{_collector.Processed}/{_collector.RouterCount}" : T("No collection yet", "Сбор ещё не запускался");
            _island?.SetOperation(_collector.IsBusy ? _collector.OperationName : T("Routers", "Роутеры"), detail, true);
            return;
        }
        var kind=_lastWasCollection?WidgetKind.Collection:WidgetKind.Connections;
        bool show=WidgetIslandEnabled(kind);
        _island?.SetOperation(show?_islandOperation:"",show?_islandDetail:"",busy);
    }
    internal void WidgetLayoutChanged(){ReflowPanels();UpdateModuleSummary();RefreshUpdateBanner();}
    private void ApplyWidgetPlacement()
    {
        if(_widgetDesktop==null)return;
        bool home=_module==""&&_page=="overview";
        bool Hide(WidgetKind kind)=>_widgetDesktop.HidesMain(kind);
        LogPanel.Visibility=!home&&!Hide(WidgetKind.Log)?Visibility.Visible:Visibility.Collapsed;
        if(!home&&Hide(WidgetKind.Log))ConsoleRow.Height=GridLength.Auto;
        var kinds=new[]{WidgetKind.Routers,WidgetKind.Connections,WidgetKind.Tcp,WidgetKind.Issues};
        int visible=0;
        for(int i=0;i<kinds.Length&&i<SessionMetrics.Children.Count;i++)
        {
            bool show=!Hide(kinds[i]);SessionMetrics.Children[i].Visibility=show?Visibility.Visible:Visibility.Collapsed;
            if(show)visible++;
        }
        SessionMetrics.Columns=Math.Max(1,visible);
        SessionPanel.Visibility=!home&&visible>0?Visibility.Visible:Visibility.Collapsed;
        OperationPanel.Visibility=_module!=""&&HasActiveOperation&&!_widgetDesktop.HasCollectionControls?Visibility.Visible:Visibility.Collapsed;
    }
    internal WidgetReading ReadWidget(WidgetKind kind)
    {
        string none=T("No data yet","Пока нет данных"),value="—",detail=none,extra="";
        var c=_collector;var a=_analyzer;
        bool has=c?.RouterCount>0, busy=HasActiveOperation;double? progress=null;
        switch(kind)
        {
            case WidgetKind.Routers:
                busy = c?.IsNatRunning == true;
                value = T("Ready", "Готово");
                detail = T("No collection yet", "Сбор ещё не запускался");
                if(has){value=c!.Processed+" / "+c.RouterCount;detail=busy ? T("Collecting snapshots","Идёт сбор снимков") : T("Routers processed","Обработано роутеров");extra=T("Failed: ","Ошибок: ")+c.FailedCount+" · "+T("Partial: ","Частично: ")+c.PartialCount;progress=busy?(double)c.Processed/c.RouterCount:null;}break;
            case WidgetKind.Collection:
                value=busy?T("Running","В процессе"):T("Ready","Готово");detail=_islandOperation;extra=_islandDetail;
                if(c?.IsNatRunning==true&&c.RouterCount>0){progress=(double)c.Processed/c.RouterCount;value=c.Processed+"/"+c.RouterCount;}break;
            case WidgetKind.Connections:
                if(has){value=c!.OfficeCount.ToString();detail=T("Selected NAT observations","Отобрано наблюдений NAT");}
                else if(_connections!=null){value=_connections.Rows.Count.ToString();detail=T("Rows in loaded CSV","Строк в загруженном CSV");}break;
            case WidgetKind.Tcp:
                if(a?.OpenTcp is int n){value=n.ToString();detail=T("Open checked TCP endpoints","Открытые проверенные TCP");}else detail=T("Run TCP checks in the module","Выполните проверку TCP в модуле");break;
            case WidgetKind.Traffic:
                if(_devices.Count>0){value=FormatBytes(_devices.Sum(d=>(decimal)d.TotalBytes));detail=T("Volume / saved report","Объём / сохранённый отчёт");extra=_devices.FirstOrDefault()?.Window??"";}break;
            case WidgetKind.Issues:
                if(has){value=(c!.FailedCount+c.PartialCount).ToString();detail=T("Failed / partial collection","Ошибки / неполный сбор");extra=c.FailedCount+" / "+c.PartialCount;}break;
            case WidgetKind.Log:
                value=_consoleItems.Count.ToString();detail=T("Session events","События сессии");extra=string.Join("\n",_consoleItems.TakeLast(3).Select(e=>e.Time+" "+e.Category+" "+(e.Message.Length>90?e.Message[..90]+"…":e.Message)));break;
            case WidgetKind.Updates:
                value=GitHubReleaseClient.AppVersionText;detail=_updateMessage;break;
        }
        return new WidgetReading(WidgetDesktop.Title(kind),value,detail,extra,progress,busy);
    }
    internal async Task WidgetCommand(WidgetKind kind,string action)
    {
        if(_offlineUiCheck)return;
        if(action=="stop"){ModuleStop_Click(this,new RoutedEventArgs());return;}
        if(!IsVisible||WindowState==WindowState.Minimized)await RestoreFromIslandAsync();
        if(action=="start")
        {
            if(HasActiveOperation||_collector==null)return;
            ShowModule("routers");await _collector.StartWidgetNatAsync();return;
        }
        if(kind==WidgetKind.Updates){ShowUpdateCenter();return;}
        if(kind==WidgetKind.Log){ShowModule("routers");_logExpanded=true;LogList.Visibility=Visibility.Visible;_widgetDesktop?.ShowMainLog();ReflowPanels();return;}
        ShowModule(kind switch{WidgetKind.Collection or WidgetKind.Routers=>"routers",WidgetKind.Connections=>"connections",WidgetKind.Tcp=>"tcp",WidgetKind.Traffic=>"traffic",_=>"issues"});Activate();
    }
    internal bool WidgetSmoke()
    {
        foreach(var k in Enum.GetValues<WidgetKind>())
        {
            var w=new WidgetInstance{Kind=k,MonitorId="primary",Size=new(2,1)};
            var card=new WidgetCard(w,(_,_)=>Task.CompletedTask);card.Update(ReadWidget(k));card.Measure(new Size(324,158));card.Arrange(new Rect(0,0,324,158));
            if(card.Child==null)return false;
        }
        var editor=new WidgetEditorWindow(new WidgetLayout(),ReadWidget);
        editor.Measure(new Size(1100,700));editor.Arrange(new Rect(0,0,1100,700));editor.Close();
        return ReadWidget(WidgetKind.Updates).Value=="2.7.3";
    }
}
