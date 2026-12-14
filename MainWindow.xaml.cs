using System.Collections.ObjectModel;
using System.Data;
using System.Net.Sockets;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;
using Observer.ControlCenter.Models;
using Observer.ControlCenter.Services;

namespace Observer.ControlCenter;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<TrafficDevice> _devices = [];
    private readonly ObservableCollection<ConsoleEntry> _consoleItems = [];
    private readonly ObservableCollection<TopBar> _bars = [];
    private MiniIslandWindow? _island;
    private DataTable? _connections;
    private string _page = "overview";
    private string _reportPath = "";
    private bool _purple;
    private readonly bool _offlineUiCheck;
    private int _glassMode;
    private bool _windowTransitionBusy;

    public MainWindow() : this(false) { }

    internal MainWindow(bool offlineUiCheck)
    {
        _offlineUiCheck=offlineUiCheck;
        InitializeComponent();
        LogList.ItemsSource = _consoleItems;
        LogList.Columns[0].Header = T("Time","Время");
        LogList.Columns[1].Header = T("Category","Категория");
        LogList.Columns[2].Header = T("Message","Сообщение");
        TrafficGrid.ItemsSource = _devices;
        TopBars.ItemsSource = _bars;
        RefreshThemeSelection();
        FooterVersionText.Text = (UiText.IsRussian ? $"OBSERVER {GitHubReleaseClient.AppVersionText}  •  ТОЛЬКО РАЗРЕШЁННЫЕ СЕТИ" : $"OBSERVER {GitHubReleaseClient.AppVersionText}  •  AUTHORIZED NETWORKS ONLY");
        AddLog($"SYSTEM  //  Observer {GitHubReleaseClient.AppVersionText}");
        AddLog(UiText.T("READ-ONLY // Keenetic NAT / VPN / TOP Traffic collector. Credentials are not stored.", "READ-ONLY // Сбор NAT / VPN / TOP Traffic. Пароли не сохраняются."));
        InitializeModules();
        ShowPage("overview");
        if (!offlineUiCheck) { StartUpdateChecks(); InitializeWidgets(); }
        PreviewKeyDown += (_, e) => { if (e.Key == Key.F1) { e.Handled = true; Help_Click(this, new RoutedEventArgs()); } };
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var file = ReportLocator.FindLatest("08_Top_Traffic.csv");
        if (file != null) LoadTraffic(file,false);
        else AddLog(UiText.T("No local 08_Top_Traffic.csv. Collect traffic or import a report.", "Нет локальных 08_Top_Traffic.csv. Соберите трафик или импортируйте отчёт."));
        if(ReportLocator.FindLatest("07_Office_To_Connections.csv") is string nat) { LoadConnections(nat); _analyzer?.SetInput(nat); }
        ShowPage("overview");
        await WindowMotion.FadeAsync(this, 1, 280);
    }

    private void AddLog(string message)
    {
        var category=ConsoleEntry.Classify(message);
        var entry = new ConsoleEntry(message, category);
        _consoleItems.Add(entry);
        BottomStatus.Text = message;
        BottomStatus.Foreground=entry.Color;
        if(LogCount!=null)LogCount.Text=_consoleItems.Count+" "+T("events","событий");
    }

    private void ConsoleScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.OriginalSource is ScrollViewer scroll && e.ExtentHeightChange > 0 &&
            e.VerticalChange == 0 && scroll.VerticalOffset + e.ViewportHeight >= e.ExtentHeight - e.ExtentHeightChange - 1)
            scroll.ScrollToEnd();
    }

    private void LoadTraffic(string file,bool navigate=true)
    {
        try
        {
            var data = CsvTableReader.ReadTraffic(file);
            _devices.Clear();
            foreach (var record in data) _devices.Add(record);
            _reportPath = file;
            SearchBox.Clear();
            var bytes = data.Sum(x => (decimal)x.TotalBytes);
            KpiDevices.Text = data.Count.ToString(CultureInfo.InvariantCulture);
            KpiTraffic.Text = FormatBytes(bytes);
            KpiActive.Text = data.Count(x => x.TotalBytes > 0).ToString(CultureInfo.InvariantCulture);
            var max = data.Count == 0 ? 1L : Math.Max(1, data.Max(x => x.TotalBytes));
            _bars.Clear();
            foreach (var device in data.Take(10))
            {
                _bars.Add(new TopBar
                {
                    Name = device.Name,
                    Value = device.Total,
                    Width = Math.Clamp(260.0 * device.TotalBytes / max, 2, 260)
                });
            }
            PageSubtitle.Text = Path.GetFileName(Path.GetDirectoryName(file)) + "  •  " + (data.FirstOrDefault()?.Window ?? UiText.T("unknown window", "неизвестное окно"));
            _island?.SetSummary(data.Count, UiText.T("●  Local statistics loaded", "●  Локальная статистика загружена"));
            AddLog((UiText.IsRussian ? $"CSV IMPORT  //  {data.Count} устройств; {FormatBytes(bytes)}; источник={Path.GetFileName(file)}" : $"CSV IMPORT  //  {data.Count} devices; {FormatBytes(bytes)}; source={Path.GetFileName(file)}"));
            _trafficReport=file;
            if(navigate)ShowPage("traffic");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            MessageBox.Show(ex.Message, UiText.T("TOP TRAFFIC import", "Импорт TOP TRAFFIC"), MessageBoxButton.OK, MessageBoxImage.Warning);
            AddLog("CSV ERROR  //  " + ex.GetType().Name);
        }
    }

    private static string FormatBytes(decimal b)
    {
        const decimal MiB = 1024 * 1024, GiB = MiB * 1024;
        if (b < 1024) return b.ToString("0") + T(" B"," Б");
        if (b < MiB) return (b / 1024).ToString("0.#") + T(" KiB"," КиБ");
        return b >= GiB ? (b / GiB).ToString("0.##") + T(" GiB"," ГиБ")
            : (b / MiB).ToString("0.##") + T(" MiB"," МиБ");
    }

    private void ShowPage(string page)
    {
        _page = page;
        DisplayLegacyReport();
        RefreshNavigationSelection();
        bool showConnections = page == "connections";
        TrafficGrid.Visibility = showConnections ? Visibility.Collapsed : Visibility.Visible;
        ConnectionsGrid.Visibility = showConnections ? Visibility.Visible : Visibility.Collapsed;
        DashboardTableToggle.Content=showConnections?T("Top devices","Топ устройств"):T("Network results","Результаты сети");
        if (page == "connections")
        {
            PageTitle.Text = UiText.T("CONNECTIONS / WHO → WHERE", "СОЕДИНЕНИЯ / WHO → WHERE");
            TableTitle.Text = UiText.T("OBSERVED CONNECTIONS", "НАБЛЮДАЕМЫЕ СОЕДИНЕНИЯ");
            TableHint.Text = _connections == null ? UiText.T("Load 01_All_Connections.csv from v1.9.1", "Загрузи 01_All_Connections.csv из v1.9.1") : (UiText.IsRussian ? $"Строк: {_connections.Rows.Count}" : $"Rows: {_connections.Rows.Count}");
        }
        else
        {
            PageTitle.Text = page == "traffic" ? UiText.T("TOP TRAFFIC / NETWORK ANALYTICS", "ТОП ТРАФИКА / СЕТЕВАЯ АНАЛИТИКА") : UiText.T("NETWORK OVERVIEW", "ОБЗОР СЕТИ");
            TableTitle.Text = UiText.T("Top devices", "Топ устройств");
            TableHint.Text = UiText.T("Volume for the selected Keenetic monitor window", "Объём за выбранное окно монитора Keenetic");
        }
        UpdateDashboardTableVisibility();
        AnimateWorkspacePage();
    }

    // Short, unobtrusive page transition; no delays or blocking of networking/UI commands.
    // Kept separate from the island Show/Hide transition to prevent stale animation clocks.
    private void AnimateWorkspacePage()
    {
        if (!IsLoaded || !SystemParameters.ClientAreaAnimation) return;
        WorkspacePanel.BeginAnimation(OpacityProperty, null);
        WorkspacePanel.Opacity = 1;
        WorkspacePanel.BeginAnimation(OpacityProperty, new DoubleAnimation
        {
            From = 0.94,
            To = 1.0,
            Duration = TimeSpan.FromMilliseconds(120),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        });

        if (WorkspacePanel.RenderTransform is TranslateTransform offset)
        {
            offset.BeginAnimation(TranslateTransform.YProperty, null);
            offset.Y = 0;
            offset.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation
            {
                From = 2,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(120),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop
            });
        }
    }

    private void Overview_Click(object sender, RoutedEventArgs e) => ShowPage("overview");
    private void Traffic_Click(object sender, RoutedEventArgs e) => ShowPage("traffic");
    private void Connections_Click(object sender, RoutedEventArgs e)
    {
        if (_connections == null)
        {
            string? path = ReportLocator.FindLatest("01_All_Connections.csv");
            if (path != null) LoadConnections(path);
            else AddLog(UiText.T("No 01_All_Connections.csv. Import the file manually.", "Нет 01_All_Connections.csv. Импортируй файл вручную."));
        }
        ShowPage("connections");
    }

    private void LoadConnections(string file)
    {
        try
        {
            _connections = CsvTableReader.ReadTable(file);
            _networkReport=file;
            ConnectionsGrid.ItemsSource = _connections.DefaultView;
            AddLog((UiText.IsRussian ? $"CONNECTIONS  //  {_connections.Rows.Count} строк; {Path.GetFileName(file)}" : $"CONNECTIONS  //  {_connections.Rows.Count} rows; {Path.GetFileName(file)}"));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            AddLog("CONNECTIONS ERROR  //  " + ex.Message);
        }
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        using var selected = BeginNavigationAction(NavImport);
        var fileDialog = new OpenFileDialog
        {
            Title = UiText.T("Import Keenetic Observer report", "Импортировать отчёт Keenetic Observer"),
            Filter = UiText.T("CSV (*.csv)|*.csv|All files (*.*)|*.*", "CSV (*.csv)|*.csv|Все файлы (*.*)|*.*"),
            CheckFileExists = true,
            InitialDirectory = Directory.Exists(ReportLocator.ResultsRoot) ? ReportLocator.ResultsRoot
                : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (fileDialog.ShowDialog(this) != true) return;
        if (!Path.GetFileName(fileDialog.FileName).StartsWith("08_Top_Traffic", StringComparison.OrdinalIgnoreCase))
        {
            LoadConnections(fileDialog.FileName);
            ShowPage("connections");
        }
        else LoadTraffic(fileDialog.FileName);
    }

    private async void Reports_Click(object sender, RoutedEventArgs e)
    {
        using var selected = BeginNavigationAction(NavReports);
        if (!Directory.Exists(ReportLocator.ResultsRoot))
        {
            AddLog(UiText.T("REPORTS  //  report folder has not been created", "REPORTS  //  папка отчётов ещё не создана"));
            return;
        }
        var folder = _reportPath.Length > 0 && File.Exists(_reportPath) ? Path.GetDirectoryName(_reportPath) : ReportLocator.ResultsRoot;
        Process.Start(new ProcessStartInfo("explorer.exe")
        {
            Arguments = $"\"{folder}\"", UseShellExecute = true
        });
        AddLog(UiText.T("REPORTS  //  opened local data folder", "REPORTS  //  открыта папка с локальными данными"));
        // Explorer is independent: brief visual acknowledgement, not a modal lifetime.
        await Task.Delay(650);
    }

    private async void RouterCheck_Click(object sender, RoutedEventArgs e)
    {
        var address = _collector?.Address??RouterIP.Text.Trim();
        AddLog(UiText.T("HEALTH  //  checking exactly two TCP ports on the managed address: 80 / 443", "HEALTH  //  проверка ровно двух TCP-портов управляемого адреса: 80 / 443"));
        try
        {
            string result = await RouterHealthProbe.CheckAsync(address);
            AddLog("HEALTH  //  " + result + UiText.T("  (not an API authentication check)", "  (это не проверка авторизации API)"));
        }
        catch (Exception ex) when (ex is ArgumentException or SocketException)
        {
            AddLog("HEALTH ERROR  //  " + ex.Message);
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        string phrase = SearchBox.Text.Trim();
        if(_connections!=null){var escaped=phrase.Replace("'","''").Replace("[","[[]").Replace("%","[%]").Replace("*","[*]");_connections.DefaultView.RowFilter=phrase.Length==0?"":string.Join(" OR ",_connections.Columns.Cast<System.Data.DataColumn>().Select(c=>"CONVERT(["+c.ColumnName.Replace("\\","\\\\").Replace("]","\\]")+"], 'System.String') LIKE '%"+escaped+"%'"));}
        if (TrafficGrid?.ItemsSource == null) return;
        var view = CollectionViewSource.GetDefaultView(TrafficGrid.ItemsSource);
        view.Filter = x => x is TrafficDevice r && (phrase.Length == 0 ||
            r.Name.Contains(phrase, StringComparison.OrdinalIgnoreCase) ||
            r.IP.Contains(phrase, StringComparison.OrdinalIgnoreCase) ||
            r.MAC.Contains(phrase, StringComparison.OrdinalIgnoreCase));
    }

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        _purple = !_purple;
        AppearanceTheme.Apply(AppearanceTheme.Current.Id,_purple,_glassMode);
        AddLog(UiText.T("THEME  //  accent: ", "THEME  //  акцент: ") + (_purple ? "lavender" : "cyan"));
    }

    private void RefreshThemeSelection()
    {
        ThemeClassicButton.Tag=AppearanceTheme.Current.Id=="classic"?"selected":null;
        ThemeSignalButton.Tag=AppearanceTheme.IsSignal?"selected":null;
        HeaderVersionText.Text=$"v{GitHubReleaseClient.AppVersionText}";
        HeaderSnow.SetSnowRequested(AppearanceTheme.Current.HasSnow&&AppearanceTheme.SnowEnabled&&!_offlineUiCheck);
    }
    private void ChangeAppearance(bool signal)
    {
        AppearanceTheme.Apply(signal,_purple,_glassMode,persist:!_offlineUiCheck);
        RefreshThemeSelection();
    }
    private void SelectTheme(string id)
    {
        _purple=false;
        AppearanceTheme.Apply(id,false,_glassMode,persist:!_offlineUiCheck);
        RefreshThemeSelection();
    }
    private void SetThemeSnow(bool enabled)
    {
        AppearanceTheme.SetSnow(enabled,persist:!_offlineUiCheck);
        RefreshThemeSelection();
    }
    private void ClassicTheme_Click(object sender,RoutedEventArgs e)=>ChangeAppearance(false);
    private void SignalTheme_Click(object sender,RoutedEventArgs e)=>ChangeAppearance(true);

    private void CopyAllLogs_Click(object sender, RoutedEventArgs e)
    {
        if (_consoleItems.Count == 0) return;
        try
        {
            // Copy all session events, including their timestamps and original order.
            Clipboard.SetText(string.Join(Environment.NewLine, _consoleItems.Select(x => x.Formatted)));
            BottomStatus.Text = (UiText.IsRussian ? $"LOG COPY  //  скопировано {_consoleItems.Count} строк; выбранные ячейки можно скопировать через Ctrl+C" : $"LOG COPY  //  copied {_consoleItems.Count} lines; select cells and press Ctrl+C");
        }
        catch (System.Runtime.InteropServices.ExternalException ex)
        {
            AddLog(UiText.T("COPY ERROR  //  clipboard is currently unavailable: ", "COPY ERROR  //  буфер обмена сейчас недоступен: ") + ex.Message);
        }
    }

    private void Glass_Click(object sender, RoutedEventArgs e)
    {
        // Keep the black backing nearly opaque to suppress wallpaper detail.
        // Translucent internal layers retain the glass appearance; matte mode is fully opaque.
        _glassMode = (_glassMode + 1) % 3;
        (byte alpha, string label) = _glassMode switch
        {
            1 => ((byte)249, UiText.T("MAXIMUM", "МАКСИМУМ")),
            2 => ((byte)255, UiText.T("MATTE", "МАТОВО")),
            _ => ((byte)253, UiText.T("TRANSLUCENT", "ПРОЗРАЧНО"))
        };
        AppearanceTheme.Apply(AppearanceTheme.Current.Id,_purple,_glassMode);
        GlassModeButton.Content = UiText.T("✦   Glass: ", "✦   Стекло: ") + label;
        AddLog(UiText.T("SYSTEM  //  main window transparency: ", "SYSTEM  //  прозрачность основного окна: ") + label);
    }

    private void CornerResizeGrip_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (WindowState != WindowState.Normal) return;
        Width = Math.Max(MinWidth, Width + e.HorizontalChange);
        Height = Math.Max(MinHeight, Height + e.VerticalChange);
    }

    private bool _temporaryExportIsland;
    private string? ExportLabel => _analyzer?.ExportLabel ?? _copyLabel;

    private MiniIslandWindow EnsureIsland()
    {
        if (_island != null) return _island;
        _island = new MiniIslandWindow(this);
        _island.Closed += (_, _) => _island = null;
        return _island;
    }

    private void SyncExportIsland()
    {
        if (_offlineUiCheck || _windowTransitionBusy) return;
        string? label = ExportLabel;
        if (label == null && _island == null) return;
        var island = EnsureIsland();
        island.SetExport(label);
        RefreshWidgetIsland(_collector?.IsBusy == true || _analyzer?.IsBusy == true);
        if (label != null && IsVisible && !island.IsVisible)
        {
            _temporaryExportIsland = true;
            island.ShowDuringExport();
        }
        else if (label == null && _temporaryExportIsland)
        {
            _temporaryExportIsland = false;
            island.Hide();
        }
    }

    private async void Island_Click(object sender, RoutedEventArgs e)
    {
        if (_windowTransitionBusy || !IsVisible) return;
        _windowTransitionBusy = true;
        BtnIsland.IsEnabled = false;
        try
        {
            EnsureIsland();
            _temporaryExportIsland = false;
            RefreshUpdateBanner();
            UpdateModuleSummary();
            await WindowMotion.FadeAsync(this, 0, 140);
            Hide();
            await EnsureIsland().ShowAnimatedAsync();
        }
        finally
        {
            BtnIsland.IsEnabled = true;
            _windowTransitionBusy = false;
            SyncExportIsland();
        }
    }

    // Always restore to a maximized console. The island must disappear first;
    // otherwise its Topmost window remains visible over the application.
    internal async Task RestoreFromIslandAsync()
    {
        if (_windowTransitionBusy) return;
        _windowTransitionBusy = true;
        try
        {
            if (_island is { IsVisible: true })
                await _island.HideAnimatedAsync();

            BeginAnimation(OpacityProperty, null);
            Opacity = 0;
            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;
            Show();
            WindowState = WindowState.Maximized;
            Activate();
            await WindowMotion.FadeAsync(this, 1, 185);
        }
        finally
        {
            _windowTransitionBusy = false;
            SyncExportIsland();
        }
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (e.ClickCount >= 2) { ToggleMaximize(); return; }
        try { DragMove(); } catch (InvalidOperationException) { }
    }
    private void ToggleMaximize() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Maximize_Click(object sender, RoutedEventArgs e) => ToggleMaximize();
    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Exit_Click(object sender, RoutedEventArgs e) => Close();
    protected override void OnClosed(EventArgs e)
    {
        _widgetDesktop?.Dispose();
        _collector?.ClearSecrets();_moduleTimer.Stop();
        _updateShutdown.Cancel();
        _updateTimer.Stop();
        _updateNotice?.Close();
        _updateShutdown.Dispose();
        _island?.Close();
        base.OnClosed(e);
    }
}
