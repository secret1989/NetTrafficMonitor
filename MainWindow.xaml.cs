using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using NetTrafficMonitor.Helpers;
using NetTrafficMonitor.Models;
using NetTrafficMonitor.Services;
using Application = System.Windows.Application;
using Brush = System.Windows.Media.Brush;
using Clipboard = System.Windows.Clipboard;
using MessageBox = System.Windows.MessageBox;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;

namespace NetTrafficMonitor;

public partial class MainWindow : Window
{
    private readonly NetworkMonitorService _monitor = new();
    private readonly SystemMetricsService _systemMetrics = new();
    private readonly DailyTrafficService _dailyTraffic = new();
    private readonly PingService _pingService = new();
    private readonly ObservableCollection<ProcessTrafficItem> _liveItems = [];
    private readonly Dictionary<int, ProcessTrafficItem> _liveByPid = [];
    private readonly ObservableCollection<SrumAppUsageItem> _historyItems = [];
    private readonly ObservableCollection<DailyUsageRow> _dailyRows = [];
    private readonly Queue<double> _dlGraphSamples = new();
    private readonly Queue<double> _ulGraphSamples = new();
    private string? _lastDailyAlertKey;
    private string? _lastMonthlyAlertKey;

    public sealed record DailyUsageRow(string Date, string BytesText);
    private readonly ICollectionView _liveView;
    private readonly ICollectionView _historyView;
    private readonly DispatcherTimer _timer;
    private readonly DispatcherTimer _saveDebounceTimer;
    private readonly FloatingWidgetWindow _floatingWidget;
    private readonly EdgeDockWindow _edgeDock;
    private readonly TrayIconManager _trayManager;
    private AppSettings _settings;
    private DateTime _lastTick = DateTime.UtcNow;
    private bool _allowExit;
    private bool _syncingToggles;
    private int _tickCount;
    private int? _historyLoadedCount;
    private string? _historyError;
    private bool _historyAutoLoaded;

    public MainWindow(bool startMinimized = false)
    {
        _syncingToggles = true;
        _settings = SettingsService.Load();
        ThemeService.ApplyTheme(_settings.AppTheme);
        LocalizationService.SetLanguage(_settings.Language);
        StartupService.SyncExePathIfEnabled();

        InitializeComponent();
        SourceInitialized += (_, _) => UpdateGlobalHotkey();
        StateChanged += MainWindow_StateChanged;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
        bool autoStartEnabled = StartupService.IsAutoStartEnabled();
        _monitor.IncludeLoopback = _settings.IncludeLoopback;

        _floatingWidget = new FloatingWidgetWindow();
        _floatingWidget.ApplySettings(_settings);
        _floatingWidget.OpenMainRequested += () => Dispatcher.Invoke(RestoreFromTray);
        _floatingWidget.HideWidgetRequested += () => Dispatcher.Invoke(() => SetWidgetVisible(false));
        _floatingWidget.ExitRequested += () => Dispatcher.Invoke(ExitApplication);
        _floatingWidget.PositionChanged += (left, top) =>
        {
            _settings.WidgetLeft = left;
            _settings.WidgetTop = top;
            SettingsService.Save(_settings);
        };
        _floatingWidget.LockChanged += locked => Dispatcher.Invoke(() =>
        {
            _settings.LockWidgetPosition = locked;
            _syncingToggles = true;
            ChkLockWidgetPos.IsChecked = locked;
            _syncingToggles = false;
            _floatingWidget.ApplySettings(_settings);
            SettingsService.Save(_settings);
        });
        if (_settings.ShowFloatingWidget)
        {
            _floatingWidget.Show();
        }

        _edgeDock = new EdgeDockWindow();
        _edgeDock.SetSavedTop(_settings.EdgeDockTop);
        _edgeDock.OpenMainRequested += () => Dispatcher.Invoke(RestoreFromTray);
        _edgeDock.TogglePauseRequested += () => Dispatcher.Invoke(() => BtnPause_Click(BtnPause, new RoutedEventArgs()));
        _edgeDock.VerticalPositionChanged += top =>
        {
            _settings.EdgeDockTop = top;
            SettingsService.Save(_settings);
        };
        if (_settings.ShowEdgeDock)
        {
            _edgeDock.Show();
        }

        _trayManager = new TrayIconManager(widgetVisible: _settings.ShowFloatingWidget, edgeDockVisible: _settings.ShowEdgeDock, autoStartEnabled: autoStartEnabled);
        _trayManager.ShowMainRequested += () => Dispatcher.Invoke(RestoreFromTray);
        _trayManager.ToggleWidgetRequested += visible => Dispatcher.Invoke(() => SetWidgetVisible(visible));
        _trayManager.ToggleEdgeDockRequested += visible => Dispatcher.Invoke(() => SetEdgeDockVisible(visible));
        _trayManager.ToggleAutoStartRequested += enabled => Dispatcher.Invoke(() => ApplyAutoStart(enabled));
        _trayManager.ExitRequested += () => Dispatcher.Invoke(ExitApplication);

        _saveDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _saveDebounceTimer.Tick += (_, _) =>
        {
            _saveDebounceTimer.Stop();
            SettingsService.Save(_settings);
        };

        _monitor.Start();
        SyncSettingsToUi(autoStartEnabled);
        PopulateAdapters();
        ApplyLanguage();
        _syncingToggles = false;

        _liveView = CollectionViewSource.GetDefaultView(_liveItems);
        _liveView.Filter = FilterLiveItem;
        _liveView.SortDescriptions.Add(new SortDescription(nameof(ProcessTrafficItem.TotalCombinedBytes), ListSortDirection.Descending));
        GridLive.ItemsSource = _liveView;

        _historyView = CollectionViewSource.GetDefaultView(_historyItems);
        _historyView.Filter = FilterHistoryItem;
        GridHistory.ItemsSource = _historyView;
        GridDailyHistory.ItemsSource = _dailyRows;
        RefreshDailyHistoryTable();

        TxtLiveDownload.Text = FormatHelper.FormatSpeed(0, _settings.SpeedInBits);
        TxtLiveUpload.Text = FormatHelper.FormatSpeed(0, _settings.SpeedInBits);
        GraphBorder.Visibility = _settings.ShowSpeedGraph ? Visibility.Visible : Visibility.Collapsed;
        PingCardBorder.Visibility = _settings.ShowPing ? Visibility.Visible : Visibility.Collapsed;

        if (!_monitor.IsRunning && !string.IsNullOrEmpty(_monitor.LastError))
        {
            StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentRed");
            StatusBadgeText.Text = LocalizationService.T("StatusError");
            TxtFooter.Text = _monitor.LastError;
        }

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _timer.Tick += Timer_Tick;
        _timer.Start();

        Closing += MainWindow_Closing;
    }

    private void SystemEvents_UserPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if (_settings.AppTheme == AppThemeMode.AutoWindows &&
            e.Category is Microsoft.Win32.UserPreferenceCategory.General or Microsoft.Win32.UserPreferenceCategory.Color or Microsoft.Win32.UserPreferenceCategory.VisualStyle)
        {
            Dispatcher.BeginInvoke(() => ThemeService.ApplyTheme(AppThemeMode.AutoWindows));
        }
    }

    public void AllowSessionExit()
    {
        _allowExit = true;
        if (_saveDebounceTimer.IsEnabled)
        {
            _saveDebounceTimer.Stop();
            SettingsService.Save(_settings);
        }
        _dailyTraffic.Save();
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (!_allowExit)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        UnregisterGlobalHotkey();
        Microsoft.Win32.SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;

        _timer.Stop();
        if (_saveDebounceTimer.IsEnabled)
        {
            _saveDebounceTimer.Stop();
            SettingsService.Save(_settings);
        }
        _dailyTraffic.Save();
        _monitor.Dispose();
        _trayManager.Dispose();
        _floatingWidget.Close();
        _edgeDock.Close();
    }

    private const int HotkeyId = 9001;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint VkN = 0x4E;
    private const int WmHotkey = 0x0312;
    private HwndSource? _hwndSource;
    private bool _hotkeyRegistered;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private void UpdateGlobalHotkey()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;

        if (_hwndSource == null)
        {
            _hwndSource = HwndSource.FromHwnd(hwnd);
            _hwndSource?.AddHook(WndProcHook);
        }

        if (_settings.EnableGlobalHotkey && !_hotkeyRegistered)
        {
            _hotkeyRegistered = RegisterHotKey(hwnd, HotkeyId, ModControl | ModAlt, VkN);
        }
        else if (!_settings.EnableGlobalHotkey && _hotkeyRegistered)
        {
            UnregisterHotKey(hwnd, HotkeyId);
            _hotkeyRegistered = false;
        }
    }

    private void UnregisterGlobalHotkey()
    {
        if (_hotkeyRegistered)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero) UnregisterHotKey(hwnd, HotkeyId);
            _hotkeyRegistered = false;
        }
        _hwndSource?.RemoveHook(WndProcHook);
        _hwndSource = null;
    }

    private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            if (IsVisible && WindowState != WindowState.Minimized)
                Hide();
            else
                RestoreFromTray();
            handled = true;
        }
        return IntPtr.Zero;
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Maximized)
        {
            WindowOuterBorder.CornerRadius = new CornerRadius(0);
            WindowOuterBorder.BorderThickness = new Thickness(0);
            WindowOuterBorder.Padding = new Thickness(7);
            BtnWinMax.Content = "❐";
        }
        else
        {
            WindowOuterBorder.CornerRadius = new CornerRadius(12);
            WindowOuterBorder.BorderThickness = new Thickness(1);
            WindowOuterBorder.Padding = new Thickness(0);
            BtnWinMax.Content = "□";
        }
    }

    private void BtnWinMin_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void BtnWinMax_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void BtnWinClose_Click(object sender, RoutedEventArgs e) => Close();

    public void RestoreFromTrayExternal() => RestoreFromTray();

    private void RestoreFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        Activate();
    }

    private void ExitApplication()
    {
        _allowExit = true;
        Close();
        Application.Current.Shutdown();
    }

    private void SetWidgetVisible(bool visible)
    {
        if (_trayManager == null || _floatingWidget == null) return;

        _settings.ShowFloatingWidget = visible;
        SettingsService.Save(_settings);

        _syncingToggles = true;
        ChkFloatingWidget.IsChecked = visible;
        ChkSettingsShowWidget.IsChecked = visible;
        _syncingToggles = false;
        _trayManager.SetWidgetChecked(visible);

        if (visible)
        {
            if (!_floatingWidget.IsVisible) _floatingWidget.Show();
            _floatingWidget.EnsureTopmost();
        }
        else
        {
            if (_floatingWidget.IsVisible) _floatingWidget.Hide();
        }
    }

    private void SetEdgeDockVisible(bool visible)
    {
        if (_trayManager == null || _edgeDock == null) return;

        _settings.ShowEdgeDock = visible;
        SettingsService.Save(_settings);

        _syncingToggles = true;
        ChkShowEdgeDock.IsChecked = visible;
        _syncingToggles = false;
        _trayManager.SetEdgeDockChecked(visible);

        if (visible)
        {
            _edgeDock.PositionAtRightEdge();
            if (!_edgeDock.IsVisible) _edgeDock.Show();
        }
        else
        {
            if (_edgeDock.IsVisible) _edgeDock.Hide();
        }
    }

    private void ApplyAutoStart(bool enabled)
    {
        var (success, error) = StartupService.SetAutoStart(enabled);
        bool actualState = success ? enabled : StartupService.IsAutoStartEnabled();

        _syncingToggles = true;
        ChkAutoStart.IsChecked = actualState;
        ChkSettingsAutoStart.IsChecked = actualState;
        _syncingToggles = false;
        _trayManager.SetAutoStartChecked(actualState);

        if (!success)
        {
            MessageBox.Show(string.Format(LocalizationService.T("AutoStartErrMsg"), error), LocalizationService.T("ErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
        else
        {
            TxtFooter.Text = actualState
                ? LocalizationService.T("AutoStartOnMsg")
                : LocalizationService.T("AutoStartOffMsg");
        }
    }

    private void SyncSettingsToUi(bool autoStartEnabled)
    {
        bool prev = _syncingToggles;
        _syncingToggles = true;

        ChkAutoStart.IsChecked = autoStartEnabled;
        ChkSettingsAutoStart.IsChecked = autoStartEnabled;
        ChkFloatingWidget.IsChecked = _settings.ShowFloatingWidget;
        ChkSettingsShowWidget.IsChecked = _settings.ShowFloatingWidget;
        ChkShowEdgeDock.IsChecked = _settings.ShowEdgeDock;
        ChkLoopback.IsChecked = _settings.IncludeLoopback;
        ChkSettingsLoopback.IsChecked = _settings.IncludeLoopback;
        ChkSpeedInBits.IsChecked = _settings.SpeedInBits;
        ChkShowCpuInWidget.IsChecked = _settings.ShowCpuInWidget;
        ChkShowRamInWidget.IsChecked = _settings.ShowRamInWidget;
        ChkShowTotalInWidget.IsChecked = _settings.ShowTotalInWidget;
        ChkLockWidgetPos.IsChecked = _settings.LockWidgetPosition;
        ChkClickThroughWidget.IsChecked = _settings.ClickThroughWidget;
        ChkEnableHotkey.IsChecked = _settings.EnableGlobalHotkey;

        CmbLanguage.SelectedIndex = _settings.Language.ToLowerInvariant() switch
        {
            "en" => 1,
            "ckb" => 2,
            _ => 0
        };
        CmbAppTheme.SelectedIndex = (int)_settings.AppTheme;
        CmbWidgetLayout.SelectedIndex = (int)_settings.WidgetLayout;
        CmbWidgetBgMode.SelectedIndex = (int)_settings.WidgetBackground;
        CmbWidgetTextColor.SelectedIndex = (int)_settings.WidgetTextColor;
        PanelCustomBg.Visibility = _settings.WidgetBackground == WidgetBackgroundMode.CustomColor
            ? Visibility.Visible
            : Visibility.Collapsed;
        TxtCustomBgHex.Text = _settings.WidgetCustomBgHex;

        SldFontSize.Value = _settings.WidgetFontSize;
        TxtFontSizeVal.Text = $"{_settings.WidgetFontSize:F0}";
        SldSpacing.Value = _settings.WidgetSpacing;
        TxtSpacingVal.Text = $"{_settings.WidgetSpacing:F0}";
        SldOpacity.Value = Math.Round(_settings.WidgetOpacity * 100);
        TxtOpacityVal.Text = $"{SldOpacity.Value:F0}%";

        ChkShowSpeedGraph.IsChecked = _settings.ShowSpeedGraph;
        ChkShowPing.IsChecked = _settings.ShowPing;
        TxtDailyLimitGb.Text = _settings.DailyLimitGb.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        TxtMonthlyLimitGb.Text = _settings.MonthlyLimitGb.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        _syncingToggles = prev;
    }

    private void SettingsControl_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncingToggles || _floatingWidget == null) return;

        bool showWidget = ChkSettingsShowWidget.IsChecked == true;
        bool includeLoopback = ChkSettingsLoopback.IsChecked == true;

        _settings.WidgetLayout = (WidgetLayoutMode)Math.Max(0, CmbWidgetLayout.SelectedIndex);
        _settings.WidgetBackground = (WidgetBackgroundMode)Math.Max(0, CmbWidgetBgMode.SelectedIndex);
        _settings.WidgetTextColor = (WidgetTextColorMode)Math.Max(0, CmbWidgetTextColor.SelectedIndex);
        string rawHex = TxtCustomBgHex.Text.Trim();
        if (System.Text.RegularExpressions.Regex.IsMatch(rawHex, "^#([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$"))
        {
            _settings.WidgetCustomBgHex = rawHex;
        }
        _settings.WidgetFontSize = SldFontSize.Value;
        _settings.WidgetSpacing = SldSpacing.Value;
        _settings.WidgetOpacity = SldOpacity.Value / 100.0;
        _settings.IncludeLoopback = includeLoopback;
        _settings.SpeedInBits = ChkSpeedInBits.IsChecked == true;
        _settings.ShowSpeedGraph = ChkShowSpeedGraph.IsChecked == true;
        _settings.ShowPing = ChkShowPing.IsChecked == true;
        _settings.EnableGlobalHotkey = ChkEnableHotkey.IsChecked == true;
        UpdateGlobalHotkey();
        if (double.TryParse(TxtDailyLimitGb.Text.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double dLim) && dLim >= 0)
            _settings.DailyLimitGb = dLim;
        if (double.TryParse(TxtMonthlyLimitGb.Text.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double mLim) && mLim >= 0)
            _settings.MonthlyLimitGb = mLim;

        GraphBorder.Visibility = _settings.ShowSpeedGraph ? Visibility.Visible : Visibility.Collapsed;
        PingCardBorder.Visibility = _settings.ShowPing ? Visibility.Visible : Visibility.Collapsed;
        _settings.ShowCpuInWidget = ChkShowCpuInWidget.IsChecked == true;
        _settings.ShowRamInWidget = ChkShowRamInWidget.IsChecked == true;
        _settings.ShowTotalInWidget = ChkShowTotalInWidget.IsChecked == true;
        _settings.LockWidgetPosition = ChkLockWidgetPos.IsChecked == true;
        _settings.ClickThroughWidget = ChkClickThroughWidget.IsChecked == true;

        PanelCustomBg.Visibility = _settings.WidgetBackground == WidgetBackgroundMode.CustomColor
            ? Visibility.Visible
            : Visibility.Collapsed;
        TxtFontSizeVal.Text = $"{_settings.WidgetFontSize:F0}";
        TxtSpacingVal.Text = $"{_settings.WidgetSpacing:F0}";
        TxtOpacityVal.Text = $"{SldOpacity.Value:F0}%";

        _monitor.IncludeLoopback = includeLoopback;
        _syncingToggles = true;
        ChkLoopback.IsChecked = includeLoopback;
        _syncingToggles = false;

        _floatingWidget.ApplySettings(_settings);
        foreach (var live in _liveItems)
            live.SpeedInBits = _settings.SpeedInBits;
        SetWidgetVisible(showWidget);
        SetEdgeDockVisible(ChkShowEdgeDock.IsChecked == true);
        _saveDebounceTimer.Stop();
        _saveDebounceTimer.Start();
    }

    private void PopulateAdapters()
    {
        if (CmbAdapter.IsDropDownOpen) return;

        bool prev = _syncingToggles;
        _syncingToggles = true;
        CmbAdapter.Items.Clear();
        CmbAdapter.Items.Add(new System.Windows.Controls.ComboBoxItem { Content = LocalizationService.T("AllAdapters"), Tag = string.Empty });
        int selectedIdx = 0;
        bool foundSelected = string.IsNullOrEmpty(_settings.SelectedAdapterId);

        foreach (var (id, name) in NetworkMonitorService.GetActiveAdapters())
        {
            int idx = CmbAdapter.Items.Add(new System.Windows.Controls.ComboBoxItem { Content = name, Tag = id });
            if (string.Equals(id, _settings.SelectedAdapterId, StringComparison.OrdinalIgnoreCase))
            {
                selectedIdx = idx;
                foundSelected = true;
            }
        }

        if (!foundSelected && !string.IsNullOrEmpty(_settings.SelectedAdapterId))
        {
            selectedIdx = CmbAdapter.Items.Add(new System.Windows.Controls.ComboBoxItem
            {
                Content = $"{_settings.SelectedAdapterId} {LocalizationService.T("DisconnectedAdapter")}",
                Tag = _settings.SelectedAdapterId
            });
        }

        CmbAdapter.SelectedIndex = selectedIdx;
        ChkShowSpeedGraph.IsChecked = _settings.ShowSpeedGraph;
        ChkShowPing.IsChecked = _settings.ShowPing;
        TxtDailyLimitGb.Text = _settings.DailyLimitGb.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        TxtMonthlyLimitGb.Text = _settings.MonthlyLimitGb.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        _syncingToggles = prev;
    }

    private void CmbAppTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingToggles || _floatingWidget == null) return;
        _settings.AppTheme = (AppThemeMode)Math.Max(0, CmbAppTheme.SelectedIndex);
        ThemeService.ApplyTheme(_settings.AppTheme);
        SettingsService.Save(_settings);
    }

    private void CmbAdapter_DropDownOpened(object? sender, EventArgs e)
    {
        PopulateAdapters();
    }

    private void CmbAdapter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingToggles || _floatingWidget == null) return;
        if (CmbAdapter.SelectedItem is System.Windows.Controls.ComboBoxItem item && item.Tag is string id)
        {
            _settings.SelectedAdapterId = id;
            _dailyTraffic.ResetBaseline();
            SettingsService.Save(_settings);
        }
    }

    private void CmbLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingToggles || _floatingWidget == null) return;
        string lang = CmbLanguage.SelectedIndex switch
        {
            1 => "en",
            2 => "ckb",
            _ => "fa"
        };
        _settings.Language = lang;
        LocalizationService.SetLanguage(lang);
        SettingsService.Save(_settings);
        ApplyLanguage();
    }

    private void ApplyLanguage()
    {
        Title = LocalizationService.T("WindowTitle");
        BtnWinMin.ToolTip = LocalizationService.T("WinMinTip");
        BtnWinMax.ToolTip = LocalizationService.T("WinMaxTip");
        BtnWinClose.ToolTip = LocalizationService.T("WinCloseTip");
        TxtSubtitle.Text = LocalizationService.T("Subtitle");
        ChkFloatingWidget.Content = LocalizationService.T("ChkFloatingWidget");
        ChkAutoStart.Content = LocalizationService.T("ChkAutoStart");
        StatusBadgeText.Text = _monitor.IsRunning
            ? LocalizationService.T("StatusRunning")
            : (_monitor.IsPaused ? LocalizationService.T("StatusPaused") : LocalizationService.T("StatusError"));

        LblCardLiveDl.Text = LocalizationService.T("CardLiveDl");
        LblCardLiveUl.Text = LocalizationService.T("CardLiveUl");
        LblCardSessionTotal.Text = LocalizationService.T("CardSessionTotal");
        LblCardSystemBoot.Text = LocalizationService.T("CardSystemBoot");
        LblCardCpu.Text = LocalizationService.T("CardCpu");
        LblCardRam.Text = LocalizationService.T("CardRam");
        LblCardPing.Text = LocalizationService.T("CardPing");
        LblCardToday.Text = LocalizationService.T("CardToday");
        LblCardMonth.Text = LocalizationService.T("CardMonth");
        LblGraphTitle.Text = LocalizationService.T("GraphTitle");
        TxtGraphDlBadge.Text = LocalizationService.T("GraphDlBadge");
        TxtGraphUlBadge.Text = LocalizationService.T("GraphUlBadge");
        LblDailyHistoryTitle.Text = LocalizationService.T("DailyHistoryTitle");
        ColDailyDate.Header = LocalizationService.T("ColDailyDate");
        ColDailyUsage.Header = LocalizationService.T("ColDailyUsage");

        TabLive.Header = LocalizationService.T("TabLive");
        TabHistory.Header = LocalizationService.T("TabHistory");
        TabSettings.Header = LocalizationService.T("TabSettings");

        TxtSearchHint.Text = LocalizationService.T("SearchHint");
        TxtHistorySearchHint.Text = LocalizationService.T("SearchHint");
        SearchLiveWrap.ToolTip = LocalizationService.T("SearchTooltip");
        SearchHistoryWrap.ToolTip = LocalizationService.T("SearchHint");
        ChkLoopback.Content = LocalizationService.T("ChkLoopback");
        BtnPause.Content = _monitor.IsPaused ? LocalizationService.T("BtnResume") : LocalizationService.T("BtnPause");
        BtnReset.Content = LocalizationService.T("BtnReset");
        BtnExportCsv.Content = LocalizationService.T("BtnExportCsv");

        ColLiveApp.Header = LocalizationService.T("ColApp");
        ColLiveDlSpeed.Header = LocalizationService.T("ColDlSpeed");
        ColLiveUlSpeed.Header = LocalizationService.T("ColUlSpeed");
        ColLiveTotalDl.Header = LocalizationService.T("ColTotalDl");
        ColLiveTotalUl.Header = LocalizationService.T("ColTotalUl");
        ColLiveTotalAll.Header = LocalizationService.T("ColHistTotal");
        ColLivePath.Header = LocalizationService.T("ColPath");

        MenuViewConnections.Header = LocalizationService.T("MenuViewConnections");
        MenuKillProcess.Header = LocalizationService.T("MenuKill");
        MenuOpenLocation.Header = LocalizationService.T("MenuOpenLoc");
        MenuCopyPath.Header = LocalizationService.T("MenuCopyPath");

        BtnExportHistoryCsv.Content = LocalizationService.T("BtnExportHistoryCsv");

        TxtHistoryStatus.Text = _historyError != null
            ? string.Format(LocalizationService.T("HistoryErrorMsg"), _historyError)
            : _historyLoadedCount.HasValue
                ? string.Format(LocalizationService.T("HistoryLoadedMsg"), _historyLoadedCount.Value)
                : LocalizationService.T("HistoryPrompt");
        BtnLoadHistory.Content = LocalizationService.T("BtnLoadHistory");
        ColHistApp.Header = LocalizationService.T("ColHistApp");
        ColHistRx.Header = LocalizationService.T("ColHistRx");
        ColHistTx.Header = LocalizationService.T("ColHistTx");
        ColHistTotal.Header = LocalizationService.T("ColHistTotal");
        ColHistAppId.Header = LocalizationService.T("ColHistAppId");

        LblSettingsWidgetTitle.Text = LocalizationService.T("SettingsWidgetTitle");
        ChkSettingsShowWidget.Content = LocalizationService.T("SettingsShowWidget");
        ChkShowEdgeDock.Content = LocalizationService.T("SettingsShowEdgeDock");
        ChkShowCpuInWidget.Content = LocalizationService.T("SettingsShowCpu");
        ChkShowRamInWidget.Content = LocalizationService.T("SettingsShowRam");
        ChkShowTotalInWidget.Content = LocalizationService.T("SettingsShowTotal");
        ChkLockWidgetPos.Content = LocalizationService.T("SettingsLockPos");
        ChkClickThroughWidget.Content = LocalizationService.T("SettingsClickThrough");
        LblSettingsLayout.Text = LocalizationService.T("SettingsLayoutLabel");
        CmbLayoutTwoByTwo.Content = LocalizationService.T("LayoutTwoByTwo");
        CmbLayoutHorizontal.Content = LocalizationService.T("LayoutHorizontal");
        CmbLayoutVertical.Content = LocalizationService.T("LayoutVertical");

        LblSettingsBg.Text = LocalizationService.T("SettingsBgLabel");
        CmbBgTransparent.Content = LocalizationService.T("BgTransparent");
        CmbBgAuto.Content = LocalizationService.T("BgAutoTaskbar");
        CmbBgCustom.Content = LocalizationService.T("BgCustom");
        CmbBgGlass.Content = LocalizationService.T("BgModernGlass");
        CmbBgCyber.Content = LocalizationService.T("BgCyberDark");
        LblCustomHex.Text = LocalizationService.T("CustomHexLabel");
        BtnColorDark.Content = LocalizationService.T("ColorDark");
        BtnColorNavy.Content = LocalizationService.T("ColorNavy");
        BtnColorBlue.Content = LocalizationService.T("ColorBlue");
        BtnColorLight.Content = LocalizationService.T("ColorLight");

        LblSettingsTextColor.Text = LocalizationService.T("SettingsTextColorLabel");
        CmbTextAuto.Content = LocalizationService.T("TextAuto");
        CmbTextLight.Content = LocalizationService.T("TextLight");
        CmbTextDark.Content = LocalizationService.T("TextDark");

        LblSettingsFontSize.Text = LocalizationService.T("SettingsFontSize");
        LblSettingsSpacing.Text = LocalizationService.T("SettingsSpacing");
        LblSettingsOpacity.Text = LocalizationService.T("SettingsOpacity");
        BtnResetWidgetPos.Content = LocalizationService.T("BtnResetWidgetPos");

        LblSettingsGeneralTitle.Text = LocalizationService.T("SettingsGeneralTitle");
        LblSettingsLanguage.Text = LocalizationService.T("SettingsLanguageLabel");
        LblSettingsTheme.Text = LocalizationService.T("SettingsThemeLabel");
        CmbThemeAuto.Content = LocalizationService.T("ThemeAuto");
        CmbThemeDark.Content = LocalizationService.T("ThemeDark");
        CmbThemeLight.Content = LocalizationService.T("ThemeLight");
        CmbThemeOcean.Content = LocalizationService.T("ThemeOcean");
        CmbThemeEmerald.Content = LocalizationService.T("ThemeEmerald");
        CmbThemePurple.Content = LocalizationService.T("ThemePurple");
        CmbThemeAmoled.Content = LocalizationService.T("ThemeAmoled");
        CmbThemeNordic.Content = LocalizationService.T("ThemeNordic");
        LblSettingsAdapter.Text = LocalizationService.T("SettingsAdapterLabel");
        if (CmbAdapter.Items.Count > 0 && CmbAdapter.Items[0] is System.Windows.Controls.ComboBoxItem allItem)
            allItem.Content = LocalizationService.T("AllAdapters");
        ChkSettingsAutoStart.Content = LocalizationService.T("SettingsAutoStart");
        ChkSettingsLoopback.Content = LocalizationService.T("SettingsLoopback");
        ChkSpeedInBits.Content = LocalizationService.T("SettingsSpeedBits");
        ChkShowSpeedGraph.Content = LocalizationService.T("SettingsShowGraph");
        ChkShowPing.Content = LocalizationService.T("SettingsShowPing");
        ChkEnableHotkey.Content = LocalizationService.T("SettingsHotkey");
        LblDailyLimit.Text = LocalizationService.T("SettingsDailyLimit");
        LblMonthlyLimit.Text = LocalizationService.T("SettingsMonthlyLimit");
        TxtSettingsInfoNote.Text = LocalizationService.T("SettingsInfoNote");
        BtnInstallWindows.Content = InstallerService.IsInstalled()
            ? LocalizationService.T("BtnInstallDone")
            : LocalizationService.T("BtnInstallWindows");
        BtnResetDaily.Content = LocalizationService.T("BtnResetDaily");
        BtnResetAllSettings.Content = LocalizationService.T("BtnResetAll");

        TxtFooter.Text = LocalizationService.T("FooterDefault");

        _trayManager.RefreshLanguage();
        _floatingWidget.RefreshLanguage();
        _edgeDock.RefreshLanguage(_monitor.IsPaused);

        RefreshComboSelectionText(CmbWidgetLayout);
        RefreshComboSelectionText(CmbWidgetBgMode);
        RefreshComboSelectionText(CmbWidgetTextColor);
        RefreshComboSelectionText(CmbAppTheme);
        RefreshComboSelectionText(CmbAdapter);
    }

    private void RefreshComboSelectionText(System.Windows.Controls.ComboBox cmb)
    {
        bool prev = _syncingToggles;
        _syncingToggles = true;
        int idx = cmb.SelectedIndex;
        cmb.SelectedIndex = -1;
        cmb.SelectedIndex = idx;
        ChkShowSpeedGraph.IsChecked = _settings.ShowSpeedGraph;
        ChkShowPing.IsChecked = _settings.ShowPing;
        TxtDailyLimitGb.Text = _settings.DailyLimitGb.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        TxtMonthlyLimitGb.Text = _settings.MonthlyLimitGb.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        _syncingToggles = prev;
    }

    private void ChkSettingsAutoStart_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncingToggles) return;
        ApplyAutoStart(ChkSettingsAutoStart.IsChecked == true);
    }

    private void BtnPresetColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string hex)
        {
            TxtCustomBgHex.Text = hex;
        }
    }

    private void BtnResetWidgetPos_Click(object sender, RoutedEventArgs e)
    {
        _floatingWidget.ResetPosition();
        _edgeDock.PositionAtRightEdge(resetToCenter: true);
        _settings.EdgeDockTop = null;
        SettingsService.Save(_settings);
        TxtFooter.Text = LocalizationService.T("WidgetPosResetMsg");
    }

    private void MainTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source == MainTabs && TabHistory.IsSelected)
        {
            RefreshDailyHistoryTable();
            if (!_historyAutoLoaded && BtnLoadHistory.IsEnabled)
            {
                _historyAutoLoaded = true;
                BtnLoadHistory_Click(BtnLoadHistory, new RoutedEventArgs());
            }
        }
    }

    private void BtnInstallWindows_Click(object sender, RoutedEventArgs e)
    {
        var (success, error) = InstallerService.Install();
        if (success)
        {
            BtnInstallWindows.Content = LocalizationService.T("BtnInstallDone");
            TxtFooter.Text = LocalizationService.T("InstallSuccessMsg");
            MessageBox.Show(LocalizationService.T("InstallSuccessMsg"), LocalizationService.T("InfoTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
        else
        {
            MessageBox.Show(string.Format(LocalizationService.T("InstallErrMsg"), error), LocalizationService.T("ErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BtnResetDaily_Click(object sender, RoutedEventArgs e)
    {
        var confirm = MessageBox.Show(
            LocalizationService.T("ConfirmResetDailyMsg"),
            LocalizationService.T("ConfirmResetDailyTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        _dailyTraffic.ClearHistory();
        TxtTodayTraffic.Text = "0 B";
        TxtMonthTraffic.Text = "0 B";
        RefreshDailyHistoryTable();
        TxtFooter.Text = LocalizationService.T("DailyResetDoneMsg");
    }

    private void BtnResetAllSettings_Click(object sender, RoutedEventArgs e)
    {
        _settings = new AppSettings();
        ThemeService.ApplyTheme(_settings.AppTheme);
        LocalizationService.SetLanguage(_settings.Language);
        SettingsService.Save(_settings);
        _monitor.IncludeLoopback = _settings.IncludeLoopback;
        _floatingWidget.ApplySettings(_settings);
        _floatingWidget.ResetPosition();
        SyncSettingsToUi(StartupService.IsAutoStartEnabled());
        GraphBorder.Visibility = _settings.ShowSpeedGraph ? Visibility.Visible : Visibility.Collapsed;
        PingCardBorder.Visibility = _settings.ShowPing ? Visibility.Visible : Visibility.Collapsed;
        PopulateAdapters();
        ApplyLanguage();
        SetWidgetVisible(_settings.ShowFloatingWidget);
        SetEdgeDockVisible(_settings.ShowEdgeDock);
        TxtFooter.Text = LocalizationService.T("SettingsResetMsg");
    }

    private void ChkFloatingWidget_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncingToggles) return;
        SetWidgetVisible(ChkFloatingWidget.IsChecked == true);
    }

    private void ChkAutoStart_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncingToggles) return;
        ApplyAutoStart(ChkAutoStart.IsChecked == true);
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        double elapsedSec = Math.Max(0.2, (now - _lastTick).TotalSeconds);
        _lastTick = now;

        var snapshot = _monitor.SnapshotCounters();
        double totalDlSpeed = 0;
        double totalUlSpeed = 0;
        long totalSessionBytes = _monitor.ArchivedSessionBytes;
        bool listChanged = false;
        var activePids = new HashSet<int>(snapshot.Count);

        foreach (var c in snapshot)
        {
            activePids.Add(c.ProcessId);
            long dlDelta = Interlocked.Exchange(ref c.IntervalDownloadBytes, 0);
            long ulDelta = Interlocked.Exchange(ref c.IntervalUploadBytes, 0);
            long dlTotal = Interlocked.Read(ref c.TotalDownloadBytes);
            long ulTotal = Interlocked.Read(ref c.TotalUploadBytes);

            double dlSpeed = dlDelta / elapsedSec;
            double ulSpeed = ulDelta / elapsedSec;

            totalDlSpeed += dlSpeed;
            totalUlSpeed += ulSpeed;
            totalSessionBytes += dlTotal + ulTotal;

            if (!_liveByPid.TryGetValue(c.ProcessId, out var item))
            {
                item = new ProcessTrafficItem
                {
                    ProcessId = c.ProcessId,
                    ProcessName = c.ProcessName,
                    ExecutablePath = c.ExecutablePath,
                    Icon = c.Icon,
                    SpeedInBits = _settings.SpeedInBits
                };
                _liveByPid[c.ProcessId] = item;
                _liveItems.Add(item);
                listChanged = true;
            }
            else
            {
                if (item.Icon != c.Icon && c.Icon != null) item.Icon = c.Icon;
                if (item.ExecutablePath != c.ExecutablePath && !string.IsNullOrEmpty(c.ExecutablePath))
                    item.ExecutablePath = c.ExecutablePath;
                if (item.ProcessName != c.ProcessName && !string.IsNullOrEmpty(c.ProcessName))
                    item.ProcessName = c.ProcessName;
            }

            item.SpeedInBits = _settings.SpeedInBits;
            item.DownloadBytesPerSec = dlSpeed;
            item.UploadBytesPerSec = ulSpeed;
            item.TotalDownloadBytes = dlTotal;
            item.TotalUploadBytes = ulTotal;
            item.IsActive = dlDelta > 0 || ulDelta > 0;
        }

        // Remove dead processes pruned by NetworkMonitorService to prevent unbounded list growth.
        for (int i = _liveItems.Count - 1; i >= 0; i--)
        {
            var existing = _liveItems[i];
            if (!activePids.Contains(existing.ProcessId))
            {
                _liveByPid.Remove(existing.ProcessId);
                _liveItems.RemoveAt(i);
                listChanged = true;
            }
        }

        TxtLiveDownload.Text = FormatHelper.FormatSpeed(totalDlSpeed, _settings.SpeedInBits);
        TxtLiveUpload.Text = FormatHelper.FormatSpeed(totalUlSpeed, _settings.SpeedInBits);
        TxtSessionTotal.Text = FormatHelper.FormatBytes(totalSessionBytes);

        var (sysRx, sysTx) = NetworkMonitorService.GetSystemAdapterTotals(_settings.SelectedAdapterId);
        TxtSystemBootTotal.Text = $"↓ {FormatHelper.FormatBytes(sysRx)}  |  ↑ {FormatHelper.FormatBytes(sysTx)}";

        var (cpuPct, ramPct, usedGb, totalGb) = _systemMetrics.Sample();
        TxtCpuUsage.Text = $"{cpuPct:0}%";
        TxtRamUsage.Text = $"{ramPct:0}% ({usedGb:0.0} / {totalGb:0.0} GB)";

        var adapterMap = NetworkMonitorService.GetAdapterTotalsWithType(_settings.SelectedAdapterId);
        var (todayBytes, monthBytes, wifiToday, wiredToday) = _dailyTraffic.UpdateWithType(adapterMap);
        TxtTodayTraffic.Text = FormatHelper.FormatBytes(todayBytes);
        TxtTodayTraffic.ToolTip = $"Wi-Fi: {FormatHelper.FormatBytes(wifiToday)}  |  LAN/Other: {FormatHelper.FormatBytes(wiredToday)}";
        TxtMonthTraffic.Text = FormatHelper.FormatBytes(monthBytes);

        if (_settings.ShowSpeedGraph)
            UpdateSpeedGraph(totalDlSpeed, totalUlSpeed);

        CheckDataLimits(todayBytes, monthBytes);

        if (_settings.ShowPing && _tickCount % 3 == 0)
            _ = UpdatePingAsync();

        if (TabHistory.IsSelected && _tickCount % 10 == 0)
            RefreshDailyHistoryTable();

        if (!_monitor.IsRunning && !_monitor.IsPaused)
        {
            StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentRed");
            StatusBadgeText.Text = LocalizationService.T("StatusError");
            if (!string.IsNullOrEmpty(_monitor.LastError))
                TxtFooter.Text = _monitor.LastError;
        }

        _floatingWidget.UpdateMetrics(totalDlSpeed, totalUlSpeed, cpuPct, ramPct, todayBytes);
        _edgeDock.UpdateData(totalDlSpeed, totalUlSpeed, cpuPct, ramPct, _pingService.LastLatencyMs, todayBytes, monthBytes, _settings.SpeedInBits, _monitor.IsPaused, _liveItems);
        _trayManager.UpdateSpeed(totalDlSpeed, totalUlSpeed, _settings.SpeedInBits);

        _tickCount++;
        // Refresh sorting only on list changes or every 3s when user is not hovering/scrolling the grid.
        if (listChanged || (_tickCount % 3 == 0 && !GridLive.IsMouseOver))
        {
            var selected = GridLive.SelectedItem;
            _liveView.Refresh();
            if (selected != null) GridLive.SelectedItem = selected;
        }
    }

    private void GraphBorder_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_settings?.ShowSpeedGraph == true && _dlGraphSamples.Count > 0)
        {
            RedrawSpeedGraph();
        }
    }

    private void UpdateSpeedGraph(double dlSpeed, double ulSpeed)
    {
        const int maxSamples = 60;
        _dlGraphSamples.Enqueue(dlSpeed);
        _ulGraphSamples.Enqueue(ulSpeed);
        while (_dlGraphSamples.Count > maxSamples) _dlGraphSamples.Dequeue();
        while (_ulGraphSamples.Count > maxSamples) _ulGraphSamples.Dequeue();

        RedrawSpeedGraph();
    }

    private void RedrawSpeedGraph()
    {
        const int maxSamples = 60;
        double maxVal = 1024.0;
        foreach (var v in _dlGraphSamples) if (v > maxVal) maxVal = v;
        foreach (var v in _ulGraphSamples) if (v > maxVal) maxVal = v;

        TxtGraphPeak.Text = $"Peak: {FormatHelper.FormatSpeed(maxVal, _settings.SpeedInBits)}";

        double w = Math.Max(200, GraphDlLine.Parent is FrameworkElement fe && fe.ActualWidth > 20 ? fe.ActualWidth : 600);
        double h = Math.Max(36, GraphDlLine.Parent is FrameworkElement fe2 && fe2.ActualHeight > 20 ? fe2.ActualHeight : 50);

        var dlPts = BuildGraphPoints(_dlGraphSamples, maxVal, w, h, maxSamples);
        var ulPts = BuildGraphPoints(_ulGraphSamples, maxVal, w, h, maxSamples);
        GraphDlLine.Points = dlPts;
        GraphUlLine.Points = ulPts;
        GraphDlFill.Points = BuildAreaPoints(dlPts, h);
        GraphUlFill.Points = BuildAreaPoints(ulPts, h);
    }

    private static PointCollection BuildAreaPoints(PointCollection linePts, double height)
    {
        var area = new PointCollection(linePts.Count + 2);
        if (linePts.Count == 0) return area;
        area.Add(new System.Windows.Point(linePts[0].X, height));
        foreach (var pt in linePts) area.Add(pt);
        area.Add(new System.Windows.Point(linePts[^1].X, height));
        return area;
    }

    private static PointCollection BuildGraphPoints(Queue<double> samples, double maxVal, double width, double height, int maxSamples)
    {
        var pts = new PointCollection(samples.Count);
        int count = samples.Count;
        if (count == 0) return pts;

        double stepX = width / Math.Max(1, maxSamples - 1);
        int startOffset = maxSamples - count;
        int i = 0;
        foreach (double val in samples)
        {
            double x = (startOffset + i) * stepX;
            double ratio = Math.Clamp(val / maxVal, 0, 1);
            double y = height - (ratio * (height - 4)) - 2;
            pts.Add(new System.Windows.Point(x, y));
            i++;
        }
        return pts;
    }

    private async Task UpdatePingAsync()
    {
        long ms = await _pingService.ProbeAsync();
        await Dispatcher.BeginInvoke(() =>
        {
            if (ms < 0)
            {
                TxtLivePing.Text = LocalizationService.T("PingOffline");
                TxtLivePing.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "AccentRed");
            }
            else
            {
                TxtLivePing.Text = $"{ms} ms";
                string key = ms < 80 ? "AccentGreen" : (ms < 160 ? "AccentAmber" : "AccentRed");
                TxtLivePing.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, key);
            }
        });
    }

    private void RefreshDailyHistoryTable()
    {
        _dailyRows.Clear();
        foreach (var (date, bytesText, _) in _dailyTraffic.GetRecentDays(30))
        {
            _dailyRows.Add(new DailyUsageRow(date, bytesText));
        }
    }

    private void CheckDataLimits(long todayBytes, long monthBytes)
    {
        const double bytesPerGb = 1024.0 * 1024.0 * 1024.0;

        if (_settings.DailyLimitGb > 0 && todayBytes >= _settings.DailyLimitGb * bytesPerGb)
        {
            string todayKey = DateTime.Now.ToString("yyyy-MM-dd");
            if (_lastDailyAlertKey != todayKey)
            {
                _lastDailyAlertKey = todayKey;
                _trayManager.ShowNotification(
                    LocalizationService.T("LimitAlertTitle"),
                    string.Format(LocalizationService.T("DailyLimitReachedMsg"), _settings.DailyLimitGb),
                    isWarning: true);
            }
        }

        if (_settings.MonthlyLimitGb > 0 && monthBytes >= _settings.MonthlyLimitGb * bytesPerGb)
        {
            string monthKey = DateTime.Now.ToString("yyyy-MM");
            if (_lastMonthlyAlertKey != monthKey)
            {
                _lastMonthlyAlertKey = monthKey;
                _trayManager.ShowNotification(
                    LocalizationService.T("LimitAlertTitle"),
                    string.Format(LocalizationService.T("MonthlyLimitReachedMsg"), _settings.MonthlyLimitGb),
                    isWarning: true);
            }
        }
    }

    private bool FilterLiveItem(object obj)
    {
        if (obj is not ProcessTrafficItem item) return false;
        string q = TxtSearchLive.Text.Trim();
        if (string.IsNullOrEmpty(q)) return true;

        return item.ProcessName.Contains(q, StringComparison.OrdinalIgnoreCase)
               || item.ProcessId.ToString().Contains(q, StringComparison.OrdinalIgnoreCase)
               || item.ExecutablePath.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private bool FilterHistoryItem(object obj)
    {
        if (obj is not SrumAppUsageItem item) return false;
        string q = TxtSearchHistory.Text.Trim();
        if (string.IsNullOrEmpty(q)) return true;

        return item.AppName.Contains(q, StringComparison.OrdinalIgnoreCase)
               || item.RawAppId.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private void SearchLiveWrap_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        => TxtSearchLive.Focus();

    private void SearchHistoryWrap_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        => TxtSearchHistory.Focus();

    private void TxtSearchLive_TextChanged(object sender, TextChangedEventArgs e) => _liveView.Refresh();
    private void TxtSearchHistory_TextChanged(object sender, TextChangedEventArgs e) => _historyView.Refresh();

    private void ChkLoopback_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncingToggles) return;
        bool include = ChkLoopback.IsChecked == true;
        _monitor.IncludeLoopback = include;
        _settings.IncludeLoopback = include;
        _syncingToggles = true;
        ChkSettingsLoopback.IsChecked = include;
        _syncingToggles = false;
        SettingsService.Save(_settings);
    }

    private void BtnPause_Click(object sender, RoutedEventArgs e)
    {
        _monitor.IsPaused = !_monitor.IsPaused;
        if (_monitor.IsPaused)
        {
            BtnPause.Content = LocalizationService.T("BtnResume");
            StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentAmber");
            StatusBadgeText.Text = LocalizationService.T("StatusPaused");
        }
        else
        {
            BtnPause.Content = LocalizationService.T("BtnPause");
            StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentGreen");
            StatusBadgeText.Text = LocalizationService.T("StatusRunning");
        }
    }

    private void BtnReset_Click(object sender, RoutedEventArgs e)
    {
        _monitor.ResetCounters();
        _liveItems.Clear();
        _liveByPid.Clear();
        TxtLiveDownload.Text = FormatHelper.FormatSpeed(0, _settings.SpeedInBits);
        TxtLiveUpload.Text = FormatHelper.FormatSpeed(0, _settings.SpeedInBits);
        TxtSessionTotal.Text = "0 B";
    }

    private void BtnExportCsv_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "CSV Files (*.csv)|*.csv",
            FileName = $"NetTraffic_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
        };
        if (dlg.ShowDialog() != true) return;

        var sb = new StringBuilder();
        sb.AppendLine("ProcessName,PID,DownloadBytesPerSec,UploadBytesPerSec,TotalDownloadBytes,TotalUploadBytes,ExecutablePath");
        foreach (var item in _liveItems)
        {
            string name = item.ProcessName.Replace("\"", "\"\"");
            string path = item.ExecutablePath.Replace("\"", "\"\"");
            sb.AppendLine($"\"{name}\",{item.ProcessId},{item.DownloadBytesPerSec:F0},{item.UploadBytesPerSec:F0},{item.TotalDownloadBytes},{item.TotalUploadBytes},\"{path}\"");
        }
        try
        {
            File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
            TxtFooter.Text = string.Format(LocalizationService.T("CsvSavedMsg"), dlg.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show(string.Format(LocalizationService.T("FileSaveErrMsg"), ex.Message), LocalizationService.T("ErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void BtnLoadHistory_Click(object sender, RoutedEventArgs e)
    {
        BtnLoadHistory.IsEnabled = false;
        TxtHistoryStatus.Text = LocalizationService.T("HistoryLoading");
        try
        {
            var (items, error) = await SrumHistoryService.LoadHistoryAsync();
            _historyItems.Clear();
            foreach (var item in items)
                _historyItems.Add(item);

            _historyError = error;
            _historyLoadedCount = error == null ? items.Count : null;

            TxtHistoryStatus.Text = error == null
                ? string.Format(LocalizationService.T("HistoryLoadedMsg"), items.Count)
                : string.Format(LocalizationService.T("HistoryErrorMsg"), error);
        }
        finally
        {
            BtnLoadHistory.IsEnabled = true;
        }
    }

    private void BtnExportHistoryCsv_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "CSV Files (*.csv)|*.csv",
            FileName = $"NetTraffic_History_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
        };
        if (dlg.ShowDialog() != true) return;

        var sb = new StringBuilder();
        sb.AppendLine("--- Daily Traffic (Last 30 Days) ---");
        sb.AppendLine("Date,TotalBytes,Formatted");
        foreach (var (date, bytesText, bytes) in _dailyTraffic.GetRecentDays(30))
        {
            sb.AppendLine($"{date},{bytes},\"{bytesText}\"");
        }

        sb.AppendLine();
        sb.AppendLine("--- Windows SRUM App Usage ---");
        sb.AppendLine("AppName,BytesReceived,BytesSent,TotalBytes,RawAppId");
        foreach (var item in _historyItems)
        {
            string name = item.AppName.Replace("\"", "\"\"");
            string appId = item.RawAppId.Replace("\"", "\"\"");
            sb.AppendLine($"\"{name}\",{item.BytesReceived},{item.BytesSent},{item.TotalBytes},\"{appId}\"");
        }

        try
        {
            File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
            TxtFooter.Text = string.Format(LocalizationService.T("CsvSavedMsg"), dlg.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show(string.Format(LocalizationService.T("FileSaveErrMsg"), ex.Message), LocalizationService.T("ErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void GridLive_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (GetSelectedLiveItem() != null)
            OpenConnectionsForSelected();
    }

    private void MenuViewConnections_Click(object sender, RoutedEventArgs e) => OpenConnectionsForSelected();

    private void OpenConnectionsForSelected()
    {
        var item = GetSelectedLiveItem();
        if (item == null || item.ProcessId <= 0) return;

        var win = new ConnectionsWindow(item.ProcessId, item.ProcessName)
        {
            Owner = this
        };
        win.Show();
    }

    private void GridLive_PreviewMouseRightButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        DependencyObject? dep = e.OriginalSource as DependencyObject;
        while (dep != null && dep is not System.Windows.Controls.DataGridRow)
        {
            dep = System.Windows.Media.VisualTreeHelper.GetParent(dep);
        }
        if (dep is System.Windows.Controls.DataGridRow row)
        {
            row.IsSelected = true;
            GridLive.SelectedItem = row.Item;
        }
    }

    private static readonly HashSet<string> CriticalProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "csrss", "lsass", "lsaiso", "winlogon", "smss", "services", "wininit", "dwm",
        "system", "idle", "registry", "secure system", "memory compression", "svchost", "fontdrvhost", "sihost"
    };

    private ProcessTrafficItem? GetSelectedLiveItem() => GridLive.SelectedItem as ProcessTrafficItem;

    private void MenuKillProcess_Click(object sender, RoutedEventArgs e)
    {
        var item = GetSelectedLiveItem();
        if (item == null) return;

        if (item.ProcessId <= 4 ||
            item.ProcessId == Environment.ProcessId ||
            CriticalProcessNames.Contains(item.ProcessName))
        {
            MessageBox.Show(LocalizationService.T("CriticalProcessMsg"), LocalizationService.T("ErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var confirm = MessageBox.Show(
            string.Format(LocalizationService.T("ConfirmKillMsg"), item.ProcessName, item.ProcessId),
            LocalizationService.T("ConfirmKillTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            using var proc = Process.GetProcessById(item.ProcessId);
            proc.Kill(entireProcessTree: true);
            TxtFooter.Text = string.Format(LocalizationService.T("ProcessKilledMsg"), item.ProcessName, item.ProcessId);
        }
        catch (Exception ex)
        {
            MessageBox.Show(string.Format(LocalizationService.T("KillErrorMsg"), ex.Message), LocalizationService.T("ErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void MenuOpenLocation_Click(object sender, RoutedEventArgs e)
    {
        var item = GetSelectedLiveItem();
        if (item == null || string.IsNullOrWhiteSpace(item.ExecutablePath) || !File.Exists(item.ExecutablePath))
        {
            MessageBox.Show(LocalizationService.T("NoPathMsg"), LocalizationService.T("InfoTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"/select,\"{item.ExecutablePath}\"",
            UseShellExecute = true
        });
    }

    private void MenuCopyPath_Click(object sender, RoutedEventArgs e)
    {
        var item = GetSelectedLiveItem();
        if (item != null && !string.IsNullOrWhiteSpace(item.ExecutablePath))
        {
            try
            {
                Clipboard.SetText(item.ExecutablePath);
                TxtFooter.Text = string.Format(LocalizationService.T("PathCopiedMsg"), item.ExecutablePath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(LocalizationService.T("ClipboardErrMsg"), ex.Message), LocalizationService.T("ErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
