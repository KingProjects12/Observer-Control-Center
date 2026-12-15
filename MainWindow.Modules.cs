using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Observer.ControlCenter.Services;
using Observer.ControlCenter.Models;
namespace Observer.ControlCenter;
public partial class MainWindow
{
    private LegacyCollectorPanel? _collector;
    private AccessAnalyzerPanel? _analyzer;
    private readonly List<(Button Button, TextBlock Hint, TextBlock Arrow)> _navigationTiles = new();
    private readonly Dictionary<string,Button> _moduleButtons=new();
    private readonly Dictionary<string,string> _moduleTitles=new();
    private readonly TextBlock[] _sessionValues=new TextBlock[4];
    private DataGrid? _issuesGrid;
    private DockPanel? _issuesPanel;
    private TextBlock? _issuesEmpty;
    private string _issueSignature="";
    private Button? _retryIssues;
    private string _module="";
    private string? _trafficReport,_networkReport;
    private bool _tableExpanded=true,_logExpanded=false,_moduleExpanded=true;
    private readonly Dictionary<string,bool> _moduleExpansion=new();
    private readonly DispatcherTimer _moduleTimer=new(){Interval=TimeSpan.FromSeconds(1)};
    private DateTime? _moduleStarted;
    private string _lastModuleLog="";
    private static string T(string en,string ru)=>UiText.T(en,ru);
    private static System.Windows.Shapes.Path Glyph(string geometry,string brushKey,double size=32)
    {
        var p=new System.Windows.Shapes.Path{Data=Geometry.Parse(geometry),Width=size,Height=size,Stretch=Stretch.Uniform,StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,VerticalAlignment=VerticalAlignment.Center};
        p.SetResourceReference(System.Windows.Shapes.Path.StrokeProperty,brushKey);return p;
    }
    private void InitializeModules()
    {
        RevealExportedCsv.Content = T("Show in folder", "Показать в папке");
        BtnSettings.ToolTip=T("Application settings","Настройки приложения");
        DashboardTagline.Text=T("Unified network data collection and analytics.","Единый центр сбора и анализа сетевых данных.");
        DashboardExport.Content=T("↓ Export CSV","↓ Экспорт CSV");
        ClearDashboardLog.Content=T("Clear","Очистить");
        LogCount.Text=_consoleItems.Count+" "+T("events","событий");
        NavOverview.Content=T("Home","Главная");
        var definitions=new[]{
            ("routers","M2,16 L2,25 L30,25 L30,16 Z M7,16 L7,5 M25,16 L25,5 M5,4 A2,2 0 1 0 9,4 A2,2 0 1 0 5,4 M23,4 A2,2 0 1 0 27,4 A2,2 0 1 0 23,4 M7,21 L9,21 M13,21 L15,21 M19,21 L21,21","Routers","Роутеры","Collect NAT snapshots","Снимки NAT с роутеров"),
            ("connections","M16,7 L6,24 L26,24 Z M12,5 A4,4 0 1 0 20,5 A4,4 0 1 0 12,5 M2,25 A4,4 0 1 0 10,25 A4,4 0 1 0 2,25 M22,25 A4,4 0 1 0 30,25 A4,4 0 1 0 22,25","Connections","Соединения","Review network access","Анализ доступа к сети"),
            ("tcp","M16,2 L28,7 L26,20 Q23,28 16,31 Q9,28 6,20 L4,7 Z M16,11 L16,20 M12,16 L20,16","TCP","TCP","Observed port checks","Проверка портов и сервисов"),
            ("traffic","M4,27 L4,18 L9,18 L9,27 Z M13,27 L13,11 L18,11 L18,27 Z M22,27 L22,3 L27,3 L27,27 Z","Traffic","Трафик","Compare device traffic","Трафик по устройствам"),
            ("issues","M16,3 L30,28 L2,28 Z M16,12 L16,19 M16,23 L16,24","Issues","Проблемы","Errors and timeouts","Ошибки и предупреждения")};
        foreach(var (id,geometry,en,ru,subEn,subRu) in definitions)
        {
            var b=new Button{Style=(Style)FindResource("ModuleTileButton"),Margin=new Thickness(0,0,id=="issues"?0:8,0),Padding=new Thickness(12,12,12,12),MinHeight=62,ToolTip=T(subEn,subRu)};
            b.SetResourceReference(Control.BackgroundProperty,"Module_"+id+"_Bg");b.SetResourceReference(Control.BorderBrushProperty,"Module_"+id+"_Fg");
            var row=new DockPanel{LastChildFill=true};var icon=Glyph(geometry,"Module_"+id+"_Fg",26);icon.Margin=new Thickness(0,0,12,0);DockPanel.SetDock(icon,Dock.Left);row.Children.Add(icon);
            var content=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            var title=new TextBlock{Text=T(en,ru),FontSize=16,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis};title.SetResourceReference(TextBlock.ForegroundProperty,"TextMain");content.Children.Add(title);
            var hint=new TextBlock{Text=T(subEn,subRu),FontSize=12,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,4,0,0)};hint.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");content.Children.Add(hint);row.Children.Add(content);
            var arrow=new TextBlock{Text="›",FontSize=20,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)};
            arrow.SetResourceReference(TextBlock.ForegroundProperty,"Module_"+id+"_Fg");DockPanel.SetDock(arrow,Dock.Right);row.Children.Insert(1,arrow);
            _navigationTiles.Add((b,hint,arrow));
            System.Windows.Automation.AutomationProperties.SetAutomationId(b, "Module_" + id);
            b.Content=row;b.Click+=(_,_)=>{if(_module==id)ToggleModule();else ShowModule(id);};ModuleTiles.Children.Add(b);_moduleButtons.Add(id,b);_moduleTitles[id]=T(en,ru);
        }
        SessionTitle.Text=T("Session results","Результаты сессии");SessionHint.Text=T("Actual observations","Фактические наблюдения");
        var metrics=new[]{("routers",T("Routers","Роутеров")),("connections",T("Selected observations","Отобрано наблюдений")),("tcp",T("Reachable TCP","Доступных TCP")),("issues",T("Failed / partial","Ошибки / частично"))};
        for(int i=0;i<metrics.Length;i++)
        {
            var (id,label)=metrics[i];var panel=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            panel.Children.Add(new TextBlock{Text=label,FontSize=12,TextTrimming=TextTrimming.CharacterEllipsis});
            var value=new TextBlock{Text="—",FontSize=24,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,4,0,0)};value.SetResourceReference(TextBlock.ForegroundProperty,"Module_"+id+"_Fg");panel.Children.Add(value);_sessionValues[i]=value;
            var metric=new DockPanel{Margin=new Thickness(6,2,5,2)};
            var icon=Glyph(definitions.First(d=>d.Item1==id).Item2,"Module_"+id+"_Fg",29);icon.Margin=new Thickness(0,0,10,0);DockPanel.SetDock(icon,Dock.Left);metric.Children.Add(panel);SessionMetrics.Children.Add(metric);
        }
        TrafficStatusColumn.Header=T("Status","Статус");
        _collector=new LegacyCollectorPanel(RouterIP.Text,vpn:true,embedded:true,offline:_offlineUiCheck);
        _analyzer=new AccessAnalyzerPanel(embedded:true);
        _analyzer.ExportChanged += SyncExportIsland;
        _collector.LogLine+=ModuleLog;_analyzer.LogLine+=ModuleLog;
        _collector.StateChanged+=UpdateModuleSummary;_analyzer.StateChanged+=UpdateModuleSummary;
        _collector.NatReady+=(file,target)=>{_reportPath=file;_analyzer.SetInput(file,target);UpdateModuleSummary();};
        _collector.ReportReady+=(file,traffic)=>{if(traffic)LoadTraffic(file,false);else LoadConnections(file);UpdateModuleSummary();};
        _collector.NavigateAccess+=()=>ShowModule("connections");
        _collector.CsvSelected+=path=>{if(Path.GetFileName(path).StartsWith("08_Top_Traffic",StringComparison.OrdinalIgnoreCase))LoadTraffic(path);else{LoadConnections(path);ShowPage("connections");}_reportPath=path;};
        _issuesPanel=new DockPanel{Margin=new Thickness(12)};
        var issuesHeader=new StackPanel{Margin=new Thickness(0,0,0,12)};DockPanel.SetDock(issuesHeader,Dock.Top);_issuesPanel.Children.Add(issuesHeader);
        issuesHeader.Children.Add(new TextBlock{Text=T("Collection diagnostics","Диагностика сбора"),FontSize=21,FontWeight=FontWeights.SemiBold});
        var issueHint=new TextBlock{Text=T("Failed or incomplete NAT collections. Retry only the affected routers.","Неудачные или незавершённые сборы NAT. Повторяются только проблемные роутеры."),TextWrapping=TextWrapping.Wrap,FontSize=13,Margin=new Thickness(0,5,0,10)};issueHint.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");issuesHeader.Children.Add(issueHint);
        _retryIssues=new Button{Content=T("↻ Retry incomplete","↻ Повторить проблемные"),Style=(Style)FindResource("AccentButton"),HorizontalAlignment=HorizontalAlignment.Left,IsEnabled=false};
        _retryIssues.Click+=async (_,_)=>{ShowModule("routers");await _collector.RetryAsync();};issuesHeader.Children.Add(_retryIssues);
        var issueTable=new Grid();_issuesPanel.Children.Add(issueTable);
        _issuesGrid=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,FontSize=14,RowHeight=36,ColumnHeaderHeight=36};
        foreach(var (key,label) in new[]{("Router",T("Router","Роутер")),("Kind",T("Category","Категория")),("Status",T("Status / reason","Статус / причина")),("Samples",T("Snapshots","Снимки")),("Office",T("Selected rows","Отобрано строк"))})
        {
            var col=new DataGridTextColumn{Header=label,Binding=new System.Windows.Data.Binding(key),Width=new DataGridLength(key=="Status"?2:1,DataGridLengthUnitType.Star)};
            if(key=="Status"){var style=new Style(typeof(TextBlock));style.Setters.Add(new Setter(TextBlock.ForegroundProperty,new System.Windows.Data.Binding(key){Converter=new StatusBrushConverter()}));col.ElementStyle=style;}
            _issuesGrid.Columns.Add(col);
        }
        issueTable.Children.Add(_issuesGrid);
        _issuesEmpty=new TextBlock{FontSize=15,TextWrapping=TextWrapping.Wrap,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Center,IsHitTestVisible=false,Margin=new Thickness(20)};_issuesEmpty.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");issueTable.Children.Add(_issuesEmpty);
        ModuleStop.Content=T("Stop","Стоп");ModuleCollapse.Content="⌃";LogToggle.Content=_logExpanded?"⌃":"⌄";
        _moduleTimer.Tick+=(_,_)=>UpdateModuleSummary();_moduleTimer.Start();UpdateModuleSummary();
    }
    private void ModuleLog(string message){_lastModuleLog=message;AddLog(message);UpdateModuleSummary();}
    private void ShowModule(string id){_page="overview";DisplayModule(id);RefreshNavigationSelection();}
    private void DisplayModule(string id)
    {
        if(_collector==null||_analyzer==null)return;
        _module=id;ModuleSurface.Visibility=Visibility.Visible;OldKpiPanel.Visibility=OldReportPanel.Visibility=OldConnectionHeader.Visibility=Visibility.Collapsed;
        SessionPanel.Visibility=LogPanel.Visibility=OperationPanel.Visibility=Visibility.Visible;
        _moduleExpanded=!_moduleExpansion.TryGetValue(id,out bool expanded)||expanded;
        ModuleHost.Visibility=_moduleExpanded?Visibility.Visible:Visibility.Collapsed;
        ModuleCollapse.Content=_moduleExpanded?"⌃":"⌄";
        ModuleHeading.Text=_moduleTitles[id];
        LogList.Visibility=_logExpanded?Visibility.Visible:Visibility.Collapsed;
        foreach(var pair in _moduleButtons)pair.Value.Tag=pair.Key==id?"selected":null;
        if(id=="routers"||id=="traffic"){_collector.SetMode(id=="traffic"?"traffic":"nat");ModuleHost.Content=_collector;}
        else if(id=="issues")ModuleHost.Content=_issuesPanel;
        else{_analyzer.SetTcpMode(id=="tcp");ModuleHost.Content=_analyzer;}
        ReflowPanels();
        UpdateModuleSummary();
        if(IsLoaded&&SystemParameters.ClientAreaAnimation)ModuleSurface.BeginAnimation(OpacityProperty,new DoubleAnimation(.94,1,TimeSpan.FromMilliseconds(120)){FillBehavior=FillBehavior.Stop});
    }
    private void DisplayLegacyReport()
    {
        if(_collector==null)return;
        _module="";ModuleSurface.Visibility=OperationPanel.Visibility=OldKpiPanel.Visibility=OldConnectionHeader.Visibility=Visibility.Collapsed;
        bool home=_page=="overview";
        OldReportPanel.Visibility=LogPanel.Visibility=SessionPanel.Visibility=home?Visibility.Collapsed:Visibility.Visible;
        LogList.Visibility=_logExpanded?Visibility.Visible:Visibility.Collapsed;
        foreach(var pair in _moduleButtons)pair.Value.Tag=!home&&pair.Key==_page?"selected":null;
        UpdateDashboardTableVisibility();ReflowPanels();
    }
    private void UpdateDashboardTableVisibility()
    {
        if(_module!="")return;
        TrafficGrid.Visibility=_tableExpanded&&_page!="connections"?Visibility.Visible:Visibility.Collapsed;
        ConnectionsGrid.Visibility=_tableExpanded&&_page=="connections"?Visibility.Visible:Visibility.Collapsed;
        DashboardCollapse.Content=_tableExpanded?"⌃":"⌄";ReflowPanels();
    }
    private void ModuleCollapse_Click(object sender,RoutedEventArgs e)=>ToggleModule();
    private void ToggleModule()
    {
        if(_module=="")return;
        _moduleExpanded=!_moduleExpanded;_moduleExpansion[_module]=_moduleExpanded;
        ModuleHost.Visibility=_moduleExpanded?Visibility.Visible:Visibility.Collapsed;
        ModuleCollapse.Content=_moduleExpanded?"⌃":"⌄";ReflowPanels();
    }
    private void DashboardCollapse_Click(object sender,RoutedEventArgs e){_tableExpanded=!_tableExpanded;UpdateDashboardTableVisibility();}
    private void SessionToggle_Click(object sender,RoutedEventArgs e){SessionMetrics.Visibility=SessionMetrics.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;SessionHint.Visibility=SessionMetrics.Visibility;SessionToggle.Content=SessionMetrics.Visibility==Visibility.Visible?"⌃":"⌄";ReflowPanels();}
    private void LogToggle_Click(object sender,RoutedEventArgs e){_logExpanded=!_logExpanded;LogList.Visibility=_logExpanded?Visibility.Visible:Visibility.Collapsed;LogToggle.Content=_logExpanded?"⌃":"⌄";ReflowPanels();}
    private void ReflowPanels()
    {
        bool home=_module==""&&_page=="overview";
        // The launch menu becomes a compact navigation strip inside a module.
        HomeButton.Content = T("Modules", "Модули");
        HomeButton.Visibility = home ? Visibility.Collapsed : Visibility.Visible;
        foreach (var (button, hint, arrow) in _navigationTiles)
        {
            hint.Visibility = arrow.Visibility = home ? Visibility.Visible : Visibility.Collapsed;
            button.Padding = home ? new Thickness(16,8,16,8) : new Thickness(12,4,8,4);
            button.MinHeight = home ? 64 : 44;
        }
        ModuleTiles.Columns = home ? 1 : 5;
        ModuleTiles.MaxWidth = home ? 620 : double.PositiveInfinity;
        ModuleTiles.VerticalAlignment = home ? VerticalAlignment.Center : VerticalAlignment.Top;
        Grid.SetRowSpan(ModuleTiles, home ? 5 : 1);
        foreach (var (id, button) in _moduleButtons)
            button.Margin = home ? new Thickness(0, 3, 0, 3) : new Thickness(0, 0, id == "issues" ? 0 : 6, 0);
        bool workExpanded=!home&&(_module!=""?_moduleExpanded:_tableExpanded);
        ApplyWidgetPlacement();
        bool logExpanded=!home&&_logExpanded&&LogPanel.Visibility==Visibility.Visible;
        WorkRow.Height=workExpanded?new GridLength(logExpanded?2.5:1,GridUnitType.Star):GridLength.Auto;
        ConsoleRow.Height=logExpanded?new GridLength(1,GridUnitType.Star):GridLength.Auto;
        // Keep collapsed cards at header height even when no other content is expanded.
        if(!workExpanded&&!logExpanded)ConsoleRow.Height=new GridLength(1,GridUnitType.Star);
        ModuleSurface.VerticalAlignment=_moduleExpanded?VerticalAlignment.Stretch:VerticalAlignment.Top;
        OldReportPanel.VerticalAlignment=!_tableExpanded&&_module==""?VerticalAlignment.Top:VerticalAlignment.Stretch;
        LogPanel.VerticalAlignment=logExpanded?VerticalAlignment.Stretch:VerticalAlignment.Top;
    }
    private void DashboardTableToggle_Click(object sender,RoutedEventArgs e){_tableExpanded=true;if(_page=="connections")ShowPage("overview");else Connections_Click(sender,e);}
    private async void DashboardExport_Click(object sender,RoutedEventArgs e)=>await ExportDashboardAsync();
    private void ClearDashboardLog_Click(object sender,RoutedEventArgs e){_consoleItems.Clear();LogCount.Text="0 "+T("events","событий");}
    private void DashboardActions_Click(object sender,RoutedEventArgs e)
    {
        var menu=new ContextMenu{PlacementTarget=(UIElement)sender,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
        void Item(string label,RoutedEventHandler handler){var item=new MenuItem{Header=label};item.Click+=handler;menu.Items.Add(item);}
        Item(T("Import CSV","Импорт CSV"),Import_Click);
        Item(T("Export displayed report CSV","Экспорт текущего CSV"),async (_,_)=>await ExportDashboardAsync());
        Item(T("Open report folder","Открыть папку отчётов"),Reports_Click);
        menu.IsOpen=true;
    }
    private CancellationTokenSource? _copyCts;
    private string? _copyLabel;
    private string? _lastExportedCsv;

    private async Task ExportDashboardAsync()
    {
        if (_copyCts != null) return;
        var file=_page=="connections"?_networkReport:_trafficReport;
        if(file==null||!File.Exists(file)){MessageBox.Show(this,T("No report loaded.","Отчёт не загружен."));return;}
        var dialog=new Microsoft.Win32.SaveFileDialog{Filter="CSV (*.csv)|*.csv",FileName=Path.GetFileName(file)};
        if(dialog.ShowDialog(this)!=true)return;
        var destination = Path.GetFullPath(dialog.FileName);
        if (string.Equals(Path.GetFullPath(file), destination, StringComparison.OrdinalIgnoreCase)) return;
        using var cts = new CancellationTokenSource();
        _copyCts = cts;
        _copyLabel = "CSV";
        SyncExportIsland();
        var progress = new Progress<int>(percent =>
        {
            if (!ReferenceEquals(_copyCts, cts)) return;
            _copyLabel = $"CSV  {percent}%";
            SyncExportIsland();
        });
        string? failure = null;
        try
        {
            await Task.Run(() => CopyReport(file, destination, progress, cts.Token));
            _lastExportedCsv = destination;
            CsvReceiptText.Text = T("Last saved CSV: ", "Последний сохранённый CSV: ") + Path.GetFileName(destination);
            CsvReceiptText.ToolTip = destination;
            RevealExportedCsv.IsEnabled = true;
            CsvReceipt.Visibility = Visibility.Visible;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { failure = ex.Message; }
        finally { _copyCts = null; _copyLabel = null; SyncExportIsland(); }
        if (failure != null) MessageBox.Show(this, failure);
    }

    private void RevealExportedCsv_Click(object sender, RoutedEventArgs e)
    {
        if (!File.Exists(_lastExportedCsv))
        {
            CsvReceiptText.Text = T("File moved or deleted: ", "Файл перемещён или удалён: ") + Path.GetFileName(_lastExportedCsv);
            RevealExportedCsv.IsEnabled = false;
            return;
        }

        try
        {
            Marshal.ThrowExceptionForHR(SHParseDisplayName(_lastExportedCsv!, IntPtr.Zero, out var item, 0, out _));
            try { Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(item, 0, IntPtr.Zero, 0)); }
            finally { Marshal.FreeCoTaskMem(item); }
        }
        catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            MessageBox.Show(this, ex.Message);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHParseDisplayName(string name, IntPtr bindContext, out IntPtr item, uint attributes, out uint actualAttributes);

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int SHOpenFolderAndSelectItems(IntPtr item, uint count, IntPtr children, uint flags);

    private static void CopyReport(string source, string destination, IProgress<int> progress, CancellationToken token)
    {
        string stage = Path.Combine(Path.GetDirectoryName(destination)!, Path.GetRandomFileName());
        using var input = File.OpenRead(source);
        var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (output)
            {
                long total = input.Length;
                byte[] buffer = new byte[128 * 1024];
                int last = -1, count;
                while ((count = input.Read(buffer)) != 0)
                {
                    token.ThrowIfCancellationRequested();
                    output.Write(buffer, 0, count);
                    int percent = (int)(100d * input.Position / total);
                    if (percent != last) { progress.Report(percent); last = percent; }
                }
            }
            token.ThrowIfCancellationRequested();
            File.Move(stage, destination, overwrite:true);
        }
        finally { File.Delete(stage); }
    }
    private void SettingsMenu_Click(object sender,RoutedEventArgs e)
    {
        var menu=new ContextMenu{PlacementTarget=(UIElement)sender,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
        void Item(string label,RoutedEventHandler handler){var item=new MenuItem{Header=label};item.Click+=handler;menu.Items.Add(item);}
        Item(T("Desktop widgets…","Виджеты рабочего стола…"),(_,_)=>OpenWidgetEditor());
        Item(T("Themes…","Темы…"),(_,_)=>new ThemeSettingsWindow(SelectTheme,SetThemeSnow){Owner=this}.ShowDialog());
        Item(T("Change accent","Сменить акцент"),Theme_Click);
        if(AppearanceTheme.Current.Id=="classic")Item(T("Glass opacity","Прозрачность стекла"),Glass_Click);
        menu.Items.Add(new Separator());
        Item(T("Module selection","Выбор модуля"),Overview_Click);Item(T("Import CSV","Импорт CSV"),Import_Click);Item(T("Reports","Отчёты"),Reports_Click);
        Item(T("Check router TCP 80/443","Проверка TCP роутера 80/443"),RouterCheck_Click);
        Item(T("Help / F1","Справка / F1"),Help_Click);
        menu.IsOpen=true;
    }
    private string _islandOperation = "";
    private string _islandDetail = "";
    private bool _lastWasCollection;
    private bool _lastOperationWasExport;
    private void UpdateModuleSummary()
    {
        if(_collector==null||_analyzer==null)return;
        bool collect=_collector.IsBusy,analyze=_analyzer.IsBusy,busy=collect||analyze;
        _collector.IsEnabled=!analyze;_analyzer.IsEnabled=!collect;
        if (busy && (collect || _analyzer.ExportLabel == null))
        {
            _lastWasCollection = collect;
            _islandOperation = collect ? _collector.OperationName : _analyzer.OperationName;
            _islandDetail = collect && _collector.IsNatRunning && _collector.RouterCount > 0
                ? $"{_collector.Processed}/{_collector.RouterCount}" : T("Running","В процессе");
        }
        else if (!busy && _moduleStarted.HasValue && !_lastOperationWasExport)
        {
            _islandDetail = _lastWasCollection ? _collector.Outcome : _analyzer.LastStatus.Split(':')[0];
        }
        _lastOperationWasExport = _analyzer.ExportLabel != null;
        RefreshWidgetIsland(busy);
        if(busy&&_moduleStarted==null)_moduleStarted=DateTime.Now;
        if(!busy)_moduleStarted=null;
        OperationPanel.Visibility=_module!=""&&busy?Visibility.Visible:Visibility.Collapsed;
        ModuleStop.IsEnabled=busy;ModuleProgress.IsIndeterminate=analyze||(collect&&(!_collector.IsNatRunning||_collector.RouterCount==0));
        ModuleProgress.Maximum=Math.Max(1,_collector.RouterCount);ModuleProgress.Value=_collector.Processed;
        _sessionValues[0].Text=_collector.RouterCount==0?"—":_collector.Processed+"/"+_collector.RouterCount;
        _sessionValues[1].Text=_collector.RouterCount==0?"—":_collector.OfficeCount.ToString();
        _sessionValues[2].Text=_analyzer.OpenTcp?.ToString()??"—";
        _sessionValues[3].Text=_collector.RouterCount==0?"—":_collector.FailedCount+"/"+_collector.PartialCount;
        ModuleSummary.Text=_analyzer.ExportLabel is { } export ? _analyzer.OperationName+" · "+export : busy?_islandOperation+" · "+_islandDetail:T("Ready","Готово");
        ModuleProgressText.Text=(busy?(DateTime.Now-_moduleStarted!.Value).ToString(@"hh\:mm\:ss")+"  •  ":"")+_lastModuleLog;
        if(_issuesGrid!=null&&_issuesEmpty!=null)
        {
            var issues=_collector.Issues;var signature=string.Join("|",issues.Select(r=>r.ToString()));
            if(signature!=_issueSignature){_issueSignature=signature;_issuesGrid.ItemsSource=issues;}
            _issuesEmpty.Visibility=issues.Length==0?Visibility.Visible:Visibility.Collapsed;
            _issuesEmpty.Text=_collector.RouterCount==0?T("No NAT run yet. Start collection in Routers.","Сбор NAT ещё не запускался. Начните в разделе «Роутеры»."):T("No incomplete routers currently recorded.","Нет зафиксированных незавершённых роутеров.");
        }
        if(_retryIssues!=null)_retryIssues.IsEnabled=_collector.CanRetry&&!analyze;
        ApplyWidgetPlacement();
        _widgetDesktop?.Refresh();
    }
    private void ModuleStop_Click(object sender,RoutedEventArgs e){_collector?.Stop();_analyzer?.Stop();}
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (_copyCts != null) { _copyCts.Cancel(); e.Cancel = true; }
        if(_collector?.IsBusy==true||_analyzer?.IsBusy==true){ModuleStop_Click(this,new RoutedEventArgs());e.Cancel=true;AddLog(T("STOP: operation is finishing; close again when idle.","СТОП: завершаю операцию; закройте окно после остановки."));}
        base.OnClosing(e);
    }
    internal bool ConsoleSmoke()
    {
        AddLog("WARNING retention marker");
        for (int i = 0; i < 350; i++) AddLog($"INFO {i}");
        return LogList.Columns.Count == 3 && _consoleItems.Any(e => e.Message == "WARNING retention marker")
            && _consoleItems.Last().Formatted.EndsWith("INFO 349", StringComparison.Ordinal);
    }

    internal bool ModuleSmoke()
    {
        if(_collector==null||_analyzer==null)return false;
        ShowPage("overview");
        if(ModuleTiles.Columns!=1||LogPanel.Visibility!=Visibility.Collapsed||OldReportPanel.Visibility!=Visibility.Collapsed||SessionPanel.Visibility!=Visibility.Collapsed||RetiredSidebar.Visibility!=Visibility.Collapsed)return false;
        ShowModule("routers");
        if(!_collector.VerifyStatusTableRefresh() || !_collector.EmbeddedActionsVisible())return false;
        bool expanded=_logExpanded;LogToggle_Click(this,new RoutedEventArgs());
        if(LogList.Visibility!=(expanded?Visibility.Collapsed:Visibility.Visible)||ConsoleRow.Height.IsAuto!=expanded)return false;
        LogToggle_Click(this,new RoutedEventArgs());
        foreach(string id in new[]{"routers","traffic","connections","tcp","issues","routers"})
        {
            ShowModule(id);
            if(ModuleTiles.Columns!=5||!Equals(_moduleButtons[id].Tag,"selected")||ModuleHost.Content==null||ModuleSurface.Visibility!=Visibility.Visible||LogPanel.Visibility!=Visibility.Visible)return false;
            if((id=="routers"||id=="traffic")&&!ReferenceEquals(ModuleHost.Content,_collector))return false;
            if((id=="connections"||id=="tcp")&&!ReferenceEquals(ModuleHost.Content,_analyzer))return false;
        }
        if(!_logExpanded)LogToggle_Click(this,new RoutedEventArgs());
        ModuleCollapse_Click(this,new RoutedEventArgs());
        if(!WorkRow.Height.IsAuto||ModuleHost.Visibility!=Visibility.Collapsed)return false;
        ShowModule("tcp");ShowModule("routers");
        if(ModuleHost.Visibility!=Visibility.Collapsed||!WorkRow.Height.IsAuto)return false;
        ModuleCollapse_Click(this,new RoutedEventArgs());
        if(!WorkRow.Height.IsStar||ModuleHost.Visibility!=Visibility.Visible)return false;
        if(!_logExpanded)LogToggle_Click(this,new RoutedEventArgs());
        LogToggle_Click(this,new RoutedEventArgs());
        if(!ConsoleRow.Height.IsAuto||!WorkRow.Height.IsStar)return false;
        if(expanded)LogToggle_Click(this,new RoutedEventArgs());
        ShowPage("overview");
        return !ModuleStop.IsEnabled&&_moduleButtons.Count==5&&LogPanel.Visibility==Visibility.Collapsed&&OldReportPanel.Visibility==Visibility.Collapsed;
    }
}
