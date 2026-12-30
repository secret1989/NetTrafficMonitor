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
    private bool _isHiddenForFullscreen;
    private int _consecutivePingFails;
    private int _consecutivePingSuccesses;
    private bool _wasOffline;
    private DateTime _lastNetAlertUtc = DateTime.MinValue;
    private const int OfflineFailThreshold = 5;
    private const int OnlineSuccessThreshold = 2;
    private static readonly TimeSpan NetAlertCooldown = TimeSpan.FromSeconds(60);
    private readonly Dictionary<string, DateTime> _spikeAlertCooldown = new(StringComparer.OrdinalIgnoreCase);
    private string? _availableUpdateVersion;
    private string? _availableUpdateUrl;
    private string? _availableDownloadUrl;
    private bool _isUpdating;

    public sealed record DailyUsageRow(string Date, string BytesText);
    public sealed record BlockedAppRow(string Name, string FullPath, string UnblockLabel, bool HasTimeLeft, string TimeLeftText);
    public sealed record DayBarItem(string DayLabel, double BarHeight, string TooltipText);
    private readonly ObservableCollection<BlockedAppRow> _blockedRows = [];
    private readonly ObservableCollection<DayBarItem> _chart7Days = [];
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
        SourceInitialized += (_, _) =>
        {
            UpdateGlobalHotkey();
            System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome
            {
                CaptionHeight = 40,
                ResizeBorderThickness = new Thickness(6),
                GlassFrameThickness = new Thickness(0, 0, 0, 1),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            });
            UpdateGlassBackdrop();
        };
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
        _floatingWidget.WidgetSkinSelected += skin => Dispatcher.Invoke(() =>
        {
            _settings.WidgetBackground = skin;
            _syncingToggles = true;
            CmbWidgetBgMode.SelectedIndex = (int)skin;
            PanelCustomBg.Visibility = _settings.WidgetBackground == WidgetBackgroundMode.CustomColor ? Visibility.Visible : Visibility.Collapsed;
            _syncingToggles = false;
            _floatingWidget.ApplySettings(_settings);
            SettingsService.Save(_settings);
        });
        _floatingWidget.AppThemeSelected += theme => Dispatcher.Invoke(() =>
        {
            _settings.AppTheme = theme;
            ThemeService.ApplyTheme(_settings.AppTheme);
            UpdateGlassBackdrop();
            _syncingToggles = true;
            CmbAppTheme.SelectedIndex = (int)theme;
            _syncingToggles = false;
            _floatingWidget.ApplySettings(_settings);
            SettingsService.Save(_settings);
        });
        if (_settings.ShowFloatingWidget)
        {
            _floatingWidget.Show();
        }

        _edgeDock = new EdgeDockWindow();
        _edgeDock.SetSavedPosition(_settings.EdgeDockTop, _settings.EdgeDockOnLeft);
        _edgeDock.ApplySkin(_settings.EdgeDockTheme);
        _edgeDock.OpenMainRequested += () => Dispatcher.Invoke(RestoreFromTray);
        _edgeDock.TogglePauseRequested += () => Dispatcher.Invoke(() => BtnPause_Click(BtnPause, new RoutedEventArgs()));
        _edgeDock.CycleSkinRequested += () => Dispatcher.Invoke(() =>
        {
            int next = ((int)_settings.EdgeDockTheme + 1) % 6;
            _settings.EdgeDockTheme = (EdgeDockSkin)next;
            _edgeDock.ApplySkin(_settings.EdgeDockTheme);
            _syncingToggles = true;
            CmbEdgeDockSkin.SelectedIndex = next;
            _syncingToggles = false;
            SettingsService.Save(_settings);
        });
        _edgeDock.DockPositionChanged += (top, onLeft) =>
        {
            _settings.EdgeDockTop = top;
            _settings.EdgeDockOnLeft = onLeft;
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
        FirewallService.RefreshBlockedPaths();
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
        Chart7DaysItems.ItemsSource = _chart7Days;
        ListBlockedApps.ItemsSource = _blockedRows;
        RefreshDailyHistoryTable();
        RefreshBlockedAppsUi();

        TxtLiveDownload.Text = FormatHelper.FormatSpeed(0, _settings.SpeedInBits);
        TxtLiveUpload.Text = FormatHelper.FormatSpeed(0, _settings.SpeedInBits);
        GraphBorder.Visibility = _settings.ShowSpeedGraph ? Visibility.Visible : Visibility.Collapsed;
        if (_settings.ShowSpeedGraph && _dlGraphSamples.Count > 0)
            RedrawSpeedGraph();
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

        _ = CheckForUpdatesAsync(silent: true);

        Closing += MainWindow_Closing;
    }

    private void SystemEvents_UserPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if (_settings.AppTheme == AppThemeMode.AutoWindows &&
            e.Category is Microsoft.Win32.UserPreferenceCategory.General or Microsoft.Win32.UserPreferenceCategory.Color or Microsoft.Win32.UserPreferenceCategory.VisualStyle)
        {
            Dispatcher.BeginInvoke(() =>
            {
                ThemeService.ApplyTheme(AppThemeMode.AutoWindows);
                UpdateGlassBackdrop();
            });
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
        _systemMetrics.Dispose();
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

    private static readonly Geometry MaximizeIconGeometry = Geometry.Parse("M 2,0.5 L 8,0.5 A 1.5,1.5 0 0 1 9.5,2 L 9.5,8 A 1.5,1.5 0 0 1 8,9.5 L 2,9.5 A 1.5,1.5 0 0 1 0.5,8 L 0.5,2 A 1.5,1.5 0 0 1 2,0.5 Z");
    private static readonly Geometry RestoreIconGeometry = Geometry.Parse("M 1.8,2.5 L 6.2,2.5 A 1.3,1.3 0 0 1 7.5,3.8 L 7.5,8.2 A 1.3,1.3 0 0 1 6.2,9.5 L 1.8,9.5 A 1.3,1.3 0 0 1 0.5,8.2 L 0.5,3.8 A 1.3,1.3 0 0 1 1.8,2.5 Z M 2.5,2.5 L 2.5,1.8 A 1.3,1.3 0 0 1 3.8,0.5 L 8.2,0.5 A 1.3,1.3 0 0 1 9.5,1.8 L 9.5,6.2 A 1.3,1.3 0 0 1 8.2,7.5 L 7.5,7.5");

    private void MainWindow_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (ActionButtonsPanel == null || MainTabs == null) return;
        bool narrow = ActualWidth < 840;
        if (narrow)
        {
            ActionButtonsPanel.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
            ActionButtonsPanel.Margin = new Thickness(0, 44, 0, 0);
            MainTabs.Padding = new Thickness(0, 36, 0, 0);
        }
        else
        {
            ActionButtonsPanel.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
            ActionButtonsPanel.Margin = new Thickness(0, 5, 0, 0);
            MainTabs.Padding = new Thickness(0);
        }
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Maximized)
        {
            WindowOuterBorder.Padding = new Thickness(7);
            IconWinMax.Data = RestoreIconGeometry;
        }
        else
        {
            WindowOuterBorder.Padding = new Thickness(0);
            IconWinMax.Data = MaximizeIconGeometry;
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
        CmbGraphStyle.SelectedIndex = (int)_settings.GraphStyle;
        CmbEdgeDockSkin.SelectedIndex = (int)_settings.EdgeDockTheme;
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
        ChkAutoHideFullscreen.IsChecked = _settings.AutoHideInFullscreen;
        ChkAlertDisconnect.IsChecked = _settings.AlertOnDisconnect;
        TxtDailyLimitGb.Text = _settings.DailyLimitGb.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        TxtMonthlyLimitGb.Text = _settings.MonthlyLimitGb.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        TxtSpikeAlertMBps.Text = _settings.SpikeAlertMBps.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        _syncingToggles = prev;
    }

    private void SettingsControl_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncingToggles || _floatingWidget == null) return;

        bool showWidget = ChkSettingsShowWidget.IsChecked == true;
        bool includeLoopback = ChkSettingsLoopback.IsChecked == true;

        _settings.WidgetLayout = (WidgetLayoutMode)Math.Max(0, CmbWidgetLayout.SelectedIndex);
        _settings.EdgeDockTheme = (EdgeDockSkin)Math.Max(0, CmbEdgeDockSkin.SelectedIndex);
        _edgeDock.ApplySkin(_settings.EdgeDockTheme);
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
        _settings.GraphStyle = (SpeedGraphStyle)Math.Max(0, CmbGraphStyle.SelectedIndex);
        _settings.ShowPing = ChkShowPing.IsChecked == true;
        _settings.EnableGlobalHotkey = ChkEnableHotkey.IsChecked == true;
        UpdateGlobalHotkey();
        _settings.AutoHideInFullscreen = ChkAutoHideFullscreen.IsChecked == true;
        if (!_settings.AutoHideInFullscreen && _isHiddenForFullscreen)
            RestoreFromFullscreen();
        _settings.AlertOnDisconnect = ChkAlertDisconnect.IsChecked == true;
        if (double.TryParse(TxtDailyLimitGb.Text.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double dLim) && dLim >= 0)
            _settings.DailyLimitGb = dLim;
        if (double.TryParse(TxtMonthlyLimitGb.Text.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double mLim) && mLim >= 0)
            _settings.MonthlyLimitGb = mLim;
        if (double.TryParse(TxtSpikeAlertMBps.Text.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double spikeLim) && spikeLim >= 0)
            _settings.SpikeAlertMBps = spikeLim;

        GraphBorder.Visibility = _settings.ShowSpeedGraph ? Visibility.Visible : Visibility.Collapsed;
        if (_settings.ShowSpeedGraph && _dlGraphSamples.Count > 0)
            RedrawSpeedGraph();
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
        _syncingToggles = prev;
    }

    private void UpdateGlassBackdrop()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        bool isLight = _settings.AppTheme == AppThemeMode.Light
                       || _settings.AppTheme == AppThemeMode.LiquidGlass
                       || (_settings.AppTheme == AppThemeMode.AutoWindows && ThemeService.IsWindowsAppsLightTheme());
        GlassBackdropHelper.ConfigureWindow(hwnd, isLight);
    }

    private void CmbAppTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingToggles || _floatingWidget == null) return;
        _settings.AppTheme = (AppThemeMode)Math.Max(0, CmbAppTheme.SelectedIndex);
        ThemeService.ApplyTheme(_settings.AppTheme);
        UpdateGlassBackdrop();
        _floatingWidget.ApplySettings(_settings);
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
        MenuToggleBlock.Header = LocalizationService.T("MenuBlockApp");
        MenuTimedBlockSub.Header = LocalizationService.T("MenuTimedBlockSub");
        MenuTimed15m.Header = LocalizationService.T("Timed15m");
        MenuTimed30m.Header = LocalizationService.T("Timed30m");
        MenuTimed60m.Header = LocalizationService.T("Timed60m");
        BtnBackToLive.Content = LocalizationService.T("BtnBackToLive");
        LblBlockedPanelTitle.Text = LocalizationService.T("BlockedPanelTitle");
        BtnAddBlockedExe.Content = LocalizationService.T("BtnAddBlockedExe");
        BtnOpenWfMsc.Content = LocalizationService.T("BtnOpenWfMsc");
        BtnUnblockAll.Content = LocalizationService.T("BtnUnblockAll");
        TxtBlockedEmpty.Text = LocalizationService.T("BlockedEmptyMsg");
        LblChart7Days.Text = LocalizationService.T("LblChart7Days");
        var flow = LocalizationService.IsEnglish
            ? System.Windows.FlowDirection.LeftToRight
            : System.Windows.FlowDirection.RightToLeft;
        PanelBlockedApps.FlowDirection = flow;
        BtnBlockedApps.FlowDirection = flow;
        BtnGamingMode.FlowDirection = flow;
        BtnBackToLive.FlowDirection = flow;
        BtnAddBlockedExe.FlowDirection = flow;
        BtnOpenWfMsc.FlowDirection = flow;
        BtnUnblockAll.FlowDirection = flow;
        RefreshGamingButtonUi();
        RefreshBlockedAppsUi();
        if (GridLive.ContextMenu != null)
        {
            GridLive.ContextMenu.FlowDirection = LocalizationService.IsEnglish
                ? System.Windows.FlowDirection.LeftToRight
                : System.Windows.FlowDirection.RightToLeft;
        }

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
        LblEdgeDockSkin.Text = LocalizationService.T("SettingsEdgeDockSkinLabel");
        CmbEdgeSkinAuto.Content = LocalizationService.T("EdgeSkinAuto");
        CmbEdgeSkinGlass.Content = LocalizationService.T("EdgeSkinGlass");
        CmbEdgeSkinCyber.Content = LocalizationService.T("EdgeSkinCyber");
        CmbEdgeSkinAurora.Content = LocalizationService.T("EdgeSkinAurora");
        CmbEdgeSkinLight.Content = LocalizationService.T("EdgeSkinLight");
        CmbEdgeSkinLiquidGlass.Content = LocalizationService.T("EdgeSkinLiquidGlass");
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
        CmbBgLiquidGlass.Content = LocalizationService.T("BgLiquidGlass");
        CmbBgDarkPill.Content = LocalizationService.T("BgDarkPill");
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
        CmbThemeLiquidGlass.Content = LocalizationService.T("ThemeLiquidGlass");
        LblSettingsAdapter.Text = LocalizationService.T("SettingsAdapterLabel");
        if (CmbAdapter.Items.Count > 0 && CmbAdapter.Items[0] is System.Windows.Controls.ComboBoxItem allItem)
            allItem.Content = LocalizationService.T("AllAdapters");
        ChkSettingsAutoStart.Content = LocalizationService.T("SettingsAutoStart");
        ChkSettingsLoopback.Content = LocalizationService.T("SettingsLoopback");
        ChkSpeedInBits.Content = LocalizationService.T("SettingsSpeedBits");
        ChkShowSpeedGraph.Content = LocalizationService.T("SettingsShowGraph");
        LblGraphStyle.Text = LocalizationService.T("SettingsGraphStyleLabel");
        CmbGraphSmooth.Content = LocalizationService.T("GraphStyleSmooth");
        CmbGraphBars.Content = LocalizationService.T("GraphStyleBars");
        CmbGraphLine.Content = LocalizationService.T("GraphStyleLine");
        ChkShowPing.Content = LocalizationService.T("SettingsShowPing");
        ChkEnableHotkey.Content = LocalizationService.T("SettingsHotkey");
        ChkAutoHideFullscreen.Content = LocalizationService.T("SettingsAutoHideFullscreen");
        ChkAlertDisconnect.Content = LocalizationService.T("SettingsAlertDisconnect");
        LblDailyLimit.Text = LocalizationService.T("SettingsDailyLimit");
        LblMonthlyLimit.Text = LocalizationService.T("SettingsMonthlyLimit");
        LblSpikeAlert.Text = LocalizationService.T("SettingsSpikeAlert");
        TxtSettingsInfoNote.Text = LocalizationService.T("SettingsInfoNote");
        TxtSettingsInfoNote.FlowDirection = LocalizationService.IsEnglish
            ? System.Windows.FlowDirection.LeftToRight
            : System.Windows.FlowDirection.RightToLeft;
        BtnCheckUpdate.Content = LocalizationService.T("BtnCheckUpdate");
        if (!string.IsNullOrEmpty(_availableUpdateVersion))
            BtnUpdateBanner.Content = string.Format(LocalizationService.T("UpdateBannerText"), "v" + _availableUpdateVersion);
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
        RefreshComboSelectionText(CmbGraphStyle);
        RefreshComboSelectionText(CmbEdgeDockSkin);
        RefreshComboSelectionText(CmbAdapter);
    }

    private void RefreshComboSelectionText(System.Windows.Controls.ComboBox cmb)
    {
        bool prev = _syncingToggles;
        _syncingToggles = true;
        int idx = cmb.SelectedIndex;
        cmb.SelectedIndex = -1;
        cmb.SelectedIndex = idx;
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
        _settings.EdgeDockOnLeft = false;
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
        double? prevWidgetLeft = _settings.WidgetLeft;
        double? prevWidgetTop = _settings.WidgetTop;
        double? prevEdgeTop = _settings.EdgeDockTop;
        bool prevEdgeLeft = _settings.EdgeDockOnLeft;
        var prevTimedBlocks = new Dictionary<string, DateTime>(_settings.TimedBlockExpiryUtc, StringComparer.OrdinalIgnoreCase);
        var prevGamingPaths = _settings.GamingBlockedPaths.ToList();

        _settings = new AppSettings
        {
            WidgetLeft = prevWidgetLeft,
            WidgetTop = prevWidgetTop,
            EdgeDockTop = prevEdgeTop,
            EdgeDockOnLeft = prevEdgeLeft,
            TimedBlockExpiryUtc = prevTimedBlocks,
            GamingBlockedPaths = prevGamingPaths
        };
        ThemeService.ApplyTheme(_settings.AppTheme);
        UpdateGlassBackdrop();
        UpdateGlobalHotkey();
        if (_isHiddenForFullscreen) RestoreFromFullscreen();
        LocalizationService.SetLanguage(_settings.Language);
        SettingsService.Save(_settings);
        _monitor.IncludeLoopback = _settings.IncludeLoopback;
        _floatingWidget.ApplySettings(_settings);
        _edgeDock.ApplySkin(_settings.EdgeDockTheme);
        SyncSettingsToUi(StartupService.IsAutoStartEnabled());
        GraphBorder.Visibility = _settings.ShowSpeedGraph ? Visibility.Visible : Visibility.Collapsed;
        if (_settings.ShowSpeedGraph && _dlGraphSamples.Count > 0)
            RedrawSpeedGraph();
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
            item.IsBlocked = FirewallService.IsBlocked(item.ExecutablePath);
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

        var (cpuPct, ramPct, usedGb, totalGb, diskBps, battPct, isCharging) = _systemMetrics.Sample();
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
        CheckBackgroundSpikes();
        CheckTimedBlocks();

        if ((_settings.ShowPing || _settings.AlertOnDisconnect) && _tickCount % 3 == 0)
            _ = UpdatePingAsync();

        if (_settings.AutoHideInFullscreen && _tickCount % 2 == 0)
            UpdateFullscreenAutoHide();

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
        _edgeDock.UpdateData(totalDlSpeed, totalUlSpeed, cpuPct, ramPct, diskBps, battPct, isCharging, _pingService.LastLatencyMs, _pingService.JitterMs, _pingService.PacketLossPercent, todayBytes, monthBytes, _settings.SpeedInBits, _monitor.IsPaused, _liveItems);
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

    private static readonly SolidColorBrush GraphBarDlBrush = CreateFrozenBrush(0xCC, 0x22, 0xC5, 0x5E);
    private static readonly SolidColorBrush GraphBarUlBrush = CreateFrozenBrush(0xCC, 0xFB, 0x92, 0x3C);
    private double _lastGraphMaxVal = 1024.0;

    private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
    {
        var br = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, r, g, b));
        br.Freeze();
        return br;
    }

    private void RedrawSpeedGraph()
    {
        const int maxSamples = 60;
        double maxVal = 1024.0;
        foreach (var v in _dlGraphSamples) if (v > maxVal) maxVal = v;
        foreach (var v in _ulGraphSamples) if (v > maxVal) maxVal = v;
        _lastGraphMaxVal = maxVal;

        TxtGraphPeak.Text = $"Peak: {FormatHelper.FormatSpeed(maxVal, _settings.SpeedInBits)}";
        TxtGraphScaleMax.Text = FormatHelper.FormatSpeed(maxVal, _settings.SpeedInBits);
        TxtGraphScaleMid.Text = FormatHelper.FormatSpeed(maxVal * 0.5, _settings.SpeedInBits);

        double w = Math.Max(200, GraphPlotGrid.ActualWidth > 20 ? GraphPlotGrid.ActualWidth : 600);
        double h = Math.Max(40, GraphPlotGrid.ActualHeight > 20 ? GraphPlotGrid.ActualHeight : 64);

        var dlPts = BuildGraphPoints(_dlGraphSamples, maxVal, w, h, maxSamples);
        var ulPts = BuildGraphPoints(_ulGraphSamples, maxVal, w, h, maxSamples);

        if (_settings.GraphStyle == SpeedGraphStyle.EqualizerBars)
        {
            GraphDlLine.Data = null;
            GraphUlLine.Data = null;
            GraphDlFill.Data = null;
            GraphUlFill.Data = null;
            GraphDlLiveDot.Visibility = Visibility.Collapsed;
            GraphUlLiveDot.Visibility = Visibility.Collapsed;
            RenderEqualizerBars(w, h, maxVal, maxSamples);
            return;
        }

        GraphBarsCanvas.Children.Clear();
        bool smooth = _settings.GraphStyle == SpeedGraphStyle.SmoothCurve;

        GraphDlLine.Data = smooth ? BuildSmoothGeometry(dlPts, h, closedArea: false) : BuildLineGeometry(dlPts, h, closedArea: false);
        GraphUlLine.Data = smooth ? BuildSmoothGeometry(ulPts, h, closedArea: false) : BuildLineGeometry(ulPts, h, closedArea: false);
        GraphDlFill.Data = smooth ? BuildSmoothGeometry(dlPts, h, closedArea: true) : BuildLineGeometry(dlPts, h, closedArea: true);
        GraphUlFill.Data = smooth ? BuildSmoothGeometry(ulPts, h, closedArea: true) : BuildLineGeometry(ulPts, h, closedArea: true);

        if (dlPts.Count > 0)
        {
            var lastDl = dlPts[^1];
            Canvas.SetLeft(GraphDlLiveDot, lastDl.X - 3.5);
            Canvas.SetTop(GraphDlLiveDot, lastDl.Y - 3.5);
            GraphDlLiveDot.Visibility = Visibility.Visible;
        }
        else GraphDlLiveDot.Visibility = Visibility.Collapsed;

        if (ulPts.Count > 0)
        {
            var lastUl = ulPts[^1];
            Canvas.SetLeft(GraphUlLiveDot, lastUl.X - 3.0);
            Canvas.SetTop(GraphUlLiveDot, lastUl.Y - 3.0);
            GraphUlLiveDot.Visibility = Visibility.Visible;
        }
        else GraphUlLiveDot.Visibility = Visibility.Collapsed;
    }

    private void RenderEqualizerBars(double width, double height, double maxVal, int maxSamples)
    {
        GraphBarsCanvas.Children.Clear();
        int count = _dlGraphSamples.Count;
        if (count == 0) return;

        var dlArr = _dlGraphSamples.ToArray();
        var ulArr = _ulGraphSamples.ToArray();
        double slotW = width / maxSamples;
        double barW = Math.Max(2.0, (slotW - 2.0) * 0.5);
        int startOffset = maxSamples - count;

        for (int i = 0; i < count; i++)
        {
            double baseX = (startOffset + i) * slotW + 1.0;

            double dlRatio = Math.Clamp(dlArr[i] / maxVal, 0, 1);
            double dlH = Math.Max(dlArr[i] > 10 ? 3.0 : 1.0, dlRatio * (height - 4));
            var dlRect = new System.Windows.Shapes.Rectangle
            {
                Width = barW,
                Height = dlH,
                RadiusX = 1.5,
                RadiusY = 1.5,
                Fill = GraphBarDlBrush
            };
            Canvas.SetLeft(dlRect, baseX);
            Canvas.SetTop(dlRect, height - dlH);
            GraphBarsCanvas.Children.Add(dlRect);

            if (i < ulArr.Length)
            {
                double ulRatio = Math.Clamp(ulArr[i] / maxVal, 0, 1);
                double ulH = Math.Max(ulArr[i] > 10 ? 3.0 : 1.0, ulRatio * (height - 4));
                var ulRect = new System.Windows.Shapes.Rectangle
                {
                    Width = barW,
                    Height = ulH,
                    RadiusX = 1.5,
                    RadiusY = 1.5,
                    Fill = GraphBarUlBrush
                };
                Canvas.SetLeft(ulRect, baseX + barW + 0.5);
                Canvas.SetTop(ulRect, height - ulH);
                GraphBarsCanvas.Children.Add(ulRect);
            }
        }
    }

    private static Geometry? BuildLineGeometry(List<System.Windows.Point> pts, double height, bool closedArea)
    {
        if (pts.Count == 0) return null;
        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            if (closedArea)
            {
                ctx.BeginFigure(new System.Windows.Point(pts[0].X, height), true, true);
                ctx.LineTo(pts[0], false, false);
                for (int i = 1; i < pts.Count; i++) ctx.LineTo(pts[i], false, false);
                ctx.LineTo(new System.Windows.Point(pts[^1].X, height), false, false);
            }
            else
            {
                ctx.BeginFigure(pts[0], false, false);
                for (int i = 1; i < pts.Count; i++) ctx.LineTo(pts[i], true, true);
            }
        }
        geom.Freeze();
        return geom;
    }

    private static Geometry? BuildSmoothGeometry(List<System.Windows.Point> pts, double height, bool closedArea)
    {
        if (pts.Count == 0) return null;
        if (pts.Count < 3) return BuildLineGeometry(pts, height, closedArea);

        double minY = 2.0;
        double maxY = height - 2.0;
        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            if (closedArea)
            {
                ctx.BeginFigure(new System.Windows.Point(pts[0].X, height), true, true);
                ctx.LineTo(pts[0], false, false);
            }
            else
            {
                ctx.BeginFigure(pts[0], false, false);
            }

            for (int i = 0; i < pts.Count - 1; i++)
            {
                var p0 = i > 0 ? pts[i - 1] : pts[i];
                var p1 = pts[i];
                var p2 = pts[i + 1];
                var p3 = i + 2 < pts.Count ? pts[i + 2] : p2;

                double cp1x = p1.X + (p2.X - p0.X) / 6.0;
                double cp1y = Math.Clamp(p1.Y + (p2.Y - p0.Y) / 6.0, minY, maxY);
                double cp2x = p2.X - (p3.X - p1.X) / 6.0;
                double cp2y = Math.Clamp(p2.Y - (p3.Y - p1.Y) / 6.0, minY, maxY);

                ctx.BezierTo(
                    new System.Windows.Point(cp1x, cp1y),
                    new System.Windows.Point(cp2x, cp2y),
                    p2,
                    !closedArea,
                    true);
            }

            if (closedArea)
            {
                ctx.LineTo(new System.Windows.Point(pts[^1].X, height), false, false);
            }
        }
        geom.Freeze();
        return geom;
    }

    private static List<System.Windows.Point> BuildGraphPoints(Queue<double> samples, double maxVal, double width, double height, int maxSamples)
    {
        var pts = new List<System.Windows.Point>(samples.Count);
        int count = samples.Count;
        if (count == 0) return pts;

        double stepX = width / Math.Max(1, maxSamples - 1);
        int startOffset = maxSamples - count;
        int i = 0;
        foreach (double val in samples)
        {
            double x = (startOffset + i) * stepX;
            double ratio = Math.Clamp(val / maxVal, 0, 1);
            double y = height - (ratio * (height - 6)) - 3;
            pts.Add(new System.Windows.Point(x, y));
            i++;
        }
        return pts;
    }

    private void GraphPlot_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        const int maxSamples = 60;
        int count = _dlGraphSamples.Count;
        if (count == 0) return;

        double w = GraphPlotGrid.ActualWidth;
        double h = GraphPlotGrid.ActualHeight;
        if (w <= 20 || h <= 20) return;

        var pos = e.GetPosition(GraphPlotGrid);
        double stepX = w / Math.Max(1, maxSamples - 1);
        int slotIdx = Math.Clamp((int)Math.Round(pos.X / stepX), 0, maxSamples - 1);
        int startOffset = maxSamples - count;
        int sampleIdx = slotIdx - startOffset;

        if (sampleIdx < 0 || sampleIdx >= count)
        {
            GraphPlot_MouseLeave(sender, e);
            return;
        }

        var dlArr = _dlGraphSamples.ToArray();
        var ulArr = _ulGraphSamples.ToArray();
        double dlVal = dlArr[sampleIdx];
        double ulVal = sampleIdx < ulArr.Length ? ulArr[sampleIdx] : 0;

        double x = slotIdx * stepX;
        double dlY = h - (Math.Clamp(dlVal / _lastGraphMaxVal, 0, 1) * (h - 6)) - 3;
        double ulY = h - (Math.Clamp(ulVal / _lastGraphMaxVal, 0, 1) * (h - 6)) - 3;

        GraphHoverLine.X1 = x;
        GraphHoverLine.X2 = x;
        GraphHoverLine.Y2 = h;
        GraphHoverLine.Visibility = Visibility.Visible;

        Canvas.SetLeft(GraphHoverDlDot, x - 3.5);
        Canvas.SetTop(GraphHoverDlDot, dlY - 3.5);
        GraphHoverDlDot.Visibility = Visibility.Visible;

        Canvas.SetLeft(GraphHoverUlDot, x - 3.5);
        Canvas.SetTop(GraphHoverUlDot, ulY - 3.5);
        GraphHoverUlDot.Visibility = Visibility.Visible;

        int secsAgo = count - 1 - sampleIdx;
        string timeTag = secsAgo == 0 ? "now" : $"-{secsAgo}s";
        TxtGraphHoverTip.Text = $"{timeTag}  |  ↓ {FormatHelper.FormatSpeed(dlVal, _settings.SpeedInBits)}  |  ↑ {FormatHelper.FormatSpeed(ulVal, _settings.SpeedInBits)}";
        GraphHoverTip.Visibility = Visibility.Visible;
        GraphHoverTip.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        double tipW = GraphHoverTip.DesiredSize.Width;
        double tipLeft = x + 10 + tipW > w ? Math.Max(4, x - tipW - 10) : x + 10;
        Canvas.SetLeft(GraphHoverTip, tipLeft);
        Canvas.SetTop(GraphHoverTip, 4);
    }

    private void GraphPlot_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        GraphHoverLine.Visibility = Visibility.Collapsed;
        GraphHoverDlDot.Visibility = Visibility.Collapsed;
        GraphHoverUlDot.Visibility = Visibility.Collapsed;
        GraphHoverTip.Visibility = Visibility.Collapsed;
    }

    private async Task UpdatePingAsync()
    {
        long? result = await _pingService.ProbeAsync();
        if (!result.HasValue) return;
        long ms = result.Value;
        await Dispatcher.BeginInvoke(() =>
        {
            TxtLivePing.ToolTip = $"Jitter: {_pingService.JitterMs:0.0} ms  |  Loss: {_pingService.PacketLossPercent:0}%";

            if (ms < 0)
            {
                TxtLivePing.Text = LocalizationService.T("PingOffline");
                TxtLivePing.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "AccentRed");

                _consecutivePingSuccesses = 0;
                _consecutivePingFails++;
                if (_consecutivePingFails >= OfflineFailThreshold && !_wasOffline)
                {
                    _wasOffline = true;
                    if (_settings.AlertOnDisconnect && DateTime.UtcNow - _lastNetAlertUtc >= NetAlertCooldown)
                    {
                        _lastNetAlertUtc = DateTime.UtcNow;
                        _trayManager.ShowNotification(
                            LocalizationService.T("NetOfflineTitle"),
                            LocalizationService.T("NetOfflineMsg"),
                            isWarning: true);
                    }
                }
            }
            else
            {
                TxtLivePing.Text = $"{ms} ms";
                string key = ms < 80 ? "AccentGreen" : (ms < 160 ? "AccentAmber" : "AccentRed");
                TxtLivePing.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, key);

                _consecutivePingFails = 0;
                _consecutivePingSuccesses++;
                if (_wasOffline && _consecutivePingSuccesses >= OnlineSuccessThreshold)
                {
                    _wasOffline = false;
                    if (_settings.AlertOnDisconnect && DateTime.UtcNow - _lastNetAlertUtc >= NetAlertCooldown)
                    {
                        _lastNetAlertUtc = DateTime.UtcNow;
                        _trayManager.ShowNotification(
                            LocalizationService.T("NetOnlineTitle"),
                            LocalizationService.T("NetOnlineMsg"),
                            isWarning: false);
                    }
                }
            }
        });
    }

    private void UpdateFullscreenAutoHide()
    {
        bool fs = FullscreenDetector.IsOtherAppFullscreen();
        if (fs && !_isHiddenForFullscreen)
        {
            _isHiddenForFullscreen = true;
            if (_floatingWidget.IsVisible) _floatingWidget.Hide();
            if (_edgeDock.IsVisible) _edgeDock.Hide();
        }
        else if (!fs && _isHiddenForFullscreen)
        {
            RestoreFromFullscreen();
        }
    }

    private void RestoreFromFullscreen()
    {
        _isHiddenForFullscreen = false;
        if (_settings.ShowFloatingWidget && !_floatingWidget.IsVisible)
        {
            _floatingWidget.Show();
            _floatingWidget.EnsureTopmost();
        }
        if (_settings.ShowEdgeDock && !_edgeDock.IsVisible)
        {
            _edgeDock.Show();
        }
    }

    private void CheckBackgroundSpikes()
    {
        if (_settings.SpikeAlertMBps <= 0 || IsVisible) return;
        double thresholdBps = _settings.SpikeAlertMBps * 1024.0 * 1024.0;
        var now = DateTime.UtcNow;

        foreach (var item in _liveItems)
        {
            double combined = item.DownloadBytesPerSec + item.UploadBytesPerSec;
            if (combined < thresholdBps) continue;

            if (_spikeAlertCooldown.TryGetValue(item.ProcessName, out var lastAlert) &&
                (now - lastAlert).TotalMinutes < 5)
            {
                continue;
            }

            if (_spikeAlertCooldown.Count > 32)
            {
                foreach (var stale in _spikeAlertCooldown.Where(kv => (now - kv.Value).TotalMinutes >= 10).Select(kv => kv.Key).ToList())
                    _spikeAlertCooldown.Remove(stale);
            }

            _spikeAlertCooldown[item.ProcessName] = now;
            _trayManager.ShowNotification(
                LocalizationService.T("SpikeAlertTitle"),
                string.Format(LocalizationService.T("SpikeAlertMsg"), item.ProcessName, FormatHelper.FormatSpeed(combined, _settings.SpeedInBits)),
                isWarning: true);
            break;
        }
    }

    private async Task CheckForUpdatesAsync(bool silent)
    {
        var result = await UpdateCheckService.CheckForUpdateAsync();
        await await Dispatcher.InvokeAsync(async () =>
        {
            if (result.HasUpdate)
            {
                _availableUpdateVersion = result.LatestVersion;
                _availableUpdateUrl = result.ReleaseUrl;
                _availableDownloadUrl = result.DownloadAssetUrl;
                BtnUpdateBanner.Content = string.Format(LocalizationService.T("UpdateBannerText"), "v" + result.LatestVersion);
                BtnUpdateBanner.Visibility = Visibility.Visible;

                if (silent)
                {
                    _trayManager.ShowNotification(
                        LocalizationService.T("UpdateAvailableTitle"),
                        string.Format(LocalizationService.T("UpdateAvailableMsg"), "v" + result.LatestVersion),
                        isWarning: false);
                }
                else
                {
                    await PromptAndInstallUpdateAsync();
                }
            }
            else if (!silent)
            {
                if (!string.IsNullOrEmpty(result.Error))
                {
                    MessageBox.Show(LocalizationService.T("UpdateErrorMsg"), LocalizationService.T("ErrorTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else
                {
                    MessageBox.Show(
                        string.Format(LocalizationService.T("UpdateUpToDateMsg"), "v" + UpdateCheckService.CurrentVersion),
                        LocalizationService.T("InfoTitle"),
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
        });
    }

    private async Task PromptAndInstallUpdateAsync()
    {
        if (_isUpdating || string.IsNullOrEmpty(_availableUpdateVersion)) return;

        bool canAutoInstall = !string.IsNullOrEmpty(_availableDownloadUrl);
        string msgKey = canAutoInstall ? "UpdateAutoPromptMsg" : "UpdateAvailableMsg";
        var answer = MessageBox.Show(
            string.Format(LocalizationService.T(msgKey), "v" + _availableUpdateVersion),
            LocalizationService.T("UpdateAvailableTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Information);

        if (answer != MessageBoxResult.Yes) return;

        if (!canAutoInstall)
        {
            if (!string.IsNullOrEmpty(_availableUpdateUrl))
                OpenUrl(_availableUpdateUrl);
            return;
        }

        _isUpdating = true;
        BtnCheckUpdate.IsEnabled = false;
        BtnUpdateBanner.IsEnabled = false;
        try
        {
            var progress = new Progress<int>(pct =>
            {
                string status = string.Format(LocalizationService.T("UpdateDownloadingMsg"), pct);
                TxtFooter.Text = status;
                BtnUpdateBanner.Content = $"{pct}%";
            });

            TxtFooter.Text = string.Format(LocalizationService.T("UpdateDownloadingMsg"), 0);
            var (success, error) = await UpdateCheckService.DownloadAndApplyUpdateAsync(_availableDownloadUrl!, progress);
            if (success)
            {
                TxtFooter.Text = LocalizationService.T("UpdateApplyingMsg");
                ExitApplication();
                return;
            }

            var fallback = MessageBox.Show(
                string.Format(LocalizationService.T("UpdateDownloadFailedMsg"), error ?? "Unknown error"),
                LocalizationService.T("ErrorTitle"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (fallback == MessageBoxResult.Yes && !string.IsNullOrEmpty(_availableUpdateUrl))
                OpenUrl(_availableUpdateUrl);
        }
        finally
        {
            _isUpdating = false;
            BtnCheckUpdate.IsEnabled = true;
            BtnUpdateBanner.IsEnabled = true;
            if (!string.IsNullOrEmpty(_availableUpdateVersion))
                BtnUpdateBanner.Content = string.Format(LocalizationService.T("UpdateBannerText"), "v" + _availableUpdateVersion);
        }
    }

    private async void BtnCheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_isUpdating) return;
        BtnCheckUpdate.IsEnabled = false;
        try
        {
            await CheckForUpdatesAsync(silent: false);
        }
        finally
        {
            if (!_isUpdating) BtnCheckUpdate.IsEnabled = true;
        }
    }

    private async void BtnUpdateBanner_Click(object sender, RoutedEventArgs e)
    {
        await PromptAndInstallUpdateAsync();
    }

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch { }
    }

    private void RefreshDailyHistoryTable()
    {
        _dailyRows.Clear();
        var recent = _dailyTraffic.GetRecentDays(30).ToList();
        foreach (var (date, bytesText, _) in recent)
        {
            _dailyRows.Add(new DailyUsageRow(date, bytesText));
        }

        _chart7Days.Clear();
        var last7 = recent.Take(7).Reverse().ToList();
        long maxBytes = Math.Max(1L, last7.Count > 0 ? last7.Max(x => x.Bytes) : 1L);
        const double maxBarH = 52.0;
        foreach (var (date, bytesText, bytes) in last7)
        {
            string shortLabel = date.Length >= 10 ? date[5..10].Replace('-', '/') : date;
            double h = bytes > 0 ? Math.Max(4.0, (double)bytes / maxBytes * maxBarH) : 2.0;
            _chart7Days.Add(new DayBarItem(shortLabel, h, $"{date}: {bytesText}"));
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

    private void GridLive_ContextMenuOpening(object sender, System.Windows.Controls.ContextMenuEventArgs e)
    {
        var item = GetSelectedLiveItem();
        if (item == null) return;

        bool blocked = FirewallService.IsBlocked(item.ExecutablePath);
        bool critical = FirewallService.IsCriticalOrSelf(item.ProcessId, item.ExecutablePath);
        MenuToggleBlock.Header = LocalizationService.T(blocked ? "MenuUnblockApp" : "MenuBlockApp");
        MenuToggleBlock.IsEnabled = !critical;
        MenuTimedBlockSub.IsEnabled = !critical && !blocked;
    }

    private void MenuToggleBlock_Click(object sender, RoutedEventArgs e)
    {
        var item = GetSelectedLiveItem();
        if (item == null) return;

        if (string.IsNullOrWhiteSpace(item.ExecutablePath))
        {
            ModernDialogWindow.ShowInfo(this, LocalizationService.T("ErrorTitle"), LocalizationService.T("NoPathBlockMsg"), ModernDialogKind.Info);
            return;
        }

        if (FirewallService.IsCriticalOrSelf(item.ProcessId, item.ExecutablePath))
        {
            ModernDialogWindow.ShowInfo(this, LocalizationService.T("ErrorTitle"), LocalizationService.T("CriticalBlockMsg"), ModernDialogKind.Warning);
            return;
        }

        if (FirewallService.IsBlocked(item.ExecutablePath))
        {
            var (ok, err) = FirewallService.UnblockApp(item.ExecutablePath);
            if (ok)
            {
                _settings.TimedBlockExpiryUtc.Remove(item.ExecutablePath);
                _settings.GamingBlockedPaths.RemoveAll(p => string.Equals(p, item.ExecutablePath, StringComparison.OrdinalIgnoreCase));
                SettingsService.Save(_settings);
                SyncBlockedFlagsOnLiveItems();
                RefreshBlockedAppsUi();
                RefreshGamingButtonUi();
                TxtFooter.Text = string.Format(LocalizationService.T("AppUnblockedMsg"), item.ProcessName);
            }
            else
            {
                ModernDialogWindow.ShowInfo(this, LocalizationService.T("ErrorTitle"), string.Format(LocalizationService.T("BlockErrorMsg"), err), ModernDialogKind.Error);
            }
            return;
        }

        if (FirewallService.IsSystemDirectoryPath(item.ExecutablePath))
        {
            if (!ModernDialogWindow.ShowConfirm(this, LocalizationService.T("ErrorTitle"), string.Format(LocalizationService.T("ConfirmBlockSystemMsg"), item.ProcessName), ModernDialogKind.Warning))
                return;
        }

        if (FirewallService.IsStoreAppPath(item.ExecutablePath))
        {
            ModernDialogWindow.ShowInfo(this, LocalizationService.T("ErrorTitle"), LocalizationService.T("StoreAppBlockNote"), ModernDialogKind.Info);
        }

        var (success, fwWasOff, error) = FirewallService.BlockApp(item.ExecutablePath, item.ProcessId);
        if (success)
        {
            SyncBlockedFlagsOnLiveItems();
            RefreshBlockedAppsUi();
            TxtFooter.Text = string.Format(LocalizationService.T("AppBlockedMsg"), item.ProcessName);
            if (fwWasOff)
            {
                ModernDialogWindow.ShowInfo(this, LocalizationService.T("ErrorTitle"), LocalizationService.T("FirewallOffWarning"), ModernDialogKind.Warning);
            }
        }
        else
        {
            ModernDialogWindow.ShowInfo(this, LocalizationService.T("ErrorTitle"), string.Format(LocalizationService.T("BlockErrorMsg"), error), ModernDialogKind.Error);
        }
    }

    private void MenuTimedBlock_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.MenuItem mi || mi.Tag is not string s || !int.TryParse(s, out int minutes))
            return;

        var item = GetSelectedLiveItem();
        if (item == null) return;
        if (string.IsNullOrWhiteSpace(item.ExecutablePath))
        {
            ModernDialogWindow.ShowInfo(this, LocalizationService.T("ErrorTitle"), LocalizationService.T("NoPathBlockMsg"), ModernDialogKind.Info);
            return;
        }
        if (FirewallService.IsCriticalOrSelf(item.ProcessId, item.ExecutablePath))
        {
            ModernDialogWindow.ShowInfo(this, LocalizationService.T("ErrorTitle"), LocalizationService.T("CriticalBlockMsg"), ModernDialogKind.Warning);
            return;
        }

        var (success, fwWasOff, error) = FirewallService.BlockApp(item.ExecutablePath, item.ProcessId);
        if (success)
        {
            _settings.TimedBlockExpiryUtc[item.ExecutablePath] = DateTime.UtcNow.AddMinutes(minutes);
            SettingsService.Save(_settings);
            SyncBlockedFlagsOnLiveItems();
            RefreshBlockedAppsUi();
            TxtFooter.Text = string.Format(LocalizationService.T("TimedBlockSetMsg"), item.ProcessName, minutes);
            if (fwWasOff)
            {
                ModernDialogWindow.ShowInfo(this, LocalizationService.T("ErrorTitle"), LocalizationService.T("FirewallOffWarning"), ModernDialogKind.Warning);
            }
        }
        else
        {
            ModernDialogWindow.ShowInfo(this, LocalizationService.T("ErrorTitle"), string.Format(LocalizationService.T("BlockErrorMsg"), error), ModernDialogKind.Error);
        }
    }

    private void CheckTimedBlocks()
    {
        if (_settings.TimedBlockExpiryUtc.Count == 0) return;

        var expired = _settings.TimedBlockExpiryUtc
            .Where(kv => DateTime.UtcNow >= kv.Value)
            .Select(kv => kv.Key)
            .ToList();

        if (expired.Count == 0)
        {
            if (PanelBlockedApps.Visibility == Visibility.Visible && _tickCount % 10 == 0)
                RefreshBlockedAppsUi();
            return;
        }

        foreach (string path in expired)
        {
            FirewallService.UnblockApp(path);
            _settings.TimedBlockExpiryUtc.Remove(path);
            _trayManager.ShowNotification(
                LocalizationService.T("TimedBlockExpiredTitle"),
                string.Format(LocalizationService.T("TimedBlockExpiredMsg"), System.IO.Path.GetFileName(path)),
                isWarning: false);
        }

        SettingsService.Save(_settings);
        SyncBlockedFlagsOnLiveItems();
        RefreshBlockedAppsUi();
    }

    private void BtnAddBlockedExe_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Executable Files (*.exe)|*.exe",
            Title = LocalizationService.T("BtnAddBlockedExe")
        };
        if (dlg.ShowDialog() != true) return;

        string path = dlg.FileName;
        if (FirewallService.IsCriticalOrSelf(-1, path))
        {
            ModernDialogWindow.ShowInfo(this, LocalizationService.T("ErrorTitle"), LocalizationService.T("CriticalBlockMsg"), ModernDialogKind.Warning);
            return;
        }

        if (FirewallService.IsSystemDirectoryPath(path))
        {
            if (!ModernDialogWindow.ShowConfirm(
                    this,
                    LocalizationService.T("ErrorTitle"),
                    string.Format(LocalizationService.T("ConfirmBlockSystemMsg"), System.IO.Path.GetFileName(path)),
                    ModernDialogKind.Warning))
                return;
        }

        var (success, fwWasOff, error) = FirewallService.BlockApp(path);
        if (success)
        {
            SyncBlockedFlagsOnLiveItems();
            RefreshBlockedAppsUi();
            TxtFooter.Text = string.Format(LocalizationService.T("AppBlockedMsg"), System.IO.Path.GetFileName(path));
            if (fwWasOff)
            {
                ModernDialogWindow.ShowInfo(this, LocalizationService.T("ErrorTitle"), LocalizationService.T("FirewallOffWarning"), ModernDialogKind.Warning);
            }
        }
        else
        {
            ModernDialogWindow.ShowInfo(this, LocalizationService.T("ErrorTitle"), string.Format(LocalizationService.T("BlockErrorMsg"), error), ModernDialogKind.Error);
        }
    }

    private void BtnOpenWfMsc_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("wf.msc") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ModernDialogWindow.ShowInfo(this, LocalizationService.T("ErrorTitle"), ex.Message, ModernDialogKind.Error);
        }
    }

    private void BtnGamingMode_Click(object sender, RoutedEventArgs e)
    {
        if (_settings.GamingBlockedPaths.Count > 0)
        {
            int count = _settings.GamingBlockedPaths.Count;
            foreach (string path in _settings.GamingBlockedPaths.ToList())
            {
                FirewallService.UnblockApp(path);
            }
            _settings.GamingBlockedPaths.Clear();
            SettingsService.Save(_settings);
            SyncBlockedFlagsOnLiveItems();
            RefreshBlockedAppsUi();
            RefreshGamingButtonUi();
            TxtFooter.Text = string.Format(LocalizationService.T("GamingDisabledMsg"), count);
            return;
        }

        var candidates = _liveItems
            .Where(i => i.TotalCombinedBytes > 0 &&
                        !string.IsNullOrWhiteSpace(i.ExecutablePath) &&
                        !FirewallService.IsCriticalOrSelf(i.ProcessId, i.ExecutablePath) &&
                        !FirewallService.IsSystemDirectoryPath(i.ExecutablePath) &&
                        !FirewallService.IsBlocked(i.ExecutablePath))
            .GroupBy(i => i.ExecutablePath, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        if (candidates.Count == 0)
        {
            ModernDialogWindow.ShowInfo(this, LocalizationService.T("BtnGamingModeOff"), LocalizationService.T("GamingNoAppsMsg"), ModernDialogKind.Info);
            return;
        }

        string names = string.Join("\n", candidates.Take(10).Select(c => $"• {c.ProcessName}"));
        if (candidates.Count > 10) names += $"\n• +{candidates.Count - 10}";

        if (!ModernDialogWindow.ShowConfirm(
                this,
                LocalizationService.T("GamingConfirmTitle"),
                string.Format(LocalizationService.T("GamingConfirmMsg"), candidates.Count, names),
                ModernDialogKind.Question))
            return;

        int blockedCount = 0;
        foreach (var app in candidates)
        {
            var (ok, _, _) = FirewallService.BlockApp(app.ExecutablePath, app.ProcessId);
            if (ok)
            {
                _settings.GamingBlockedPaths.Add(app.ExecutablePath);
                blockedCount++;
            }
        }

        SettingsService.Save(_settings);
        SyncBlockedFlagsOnLiveItems();
        RefreshBlockedAppsUi();
        RefreshGamingButtonUi();
        TxtFooter.Text = string.Format(LocalizationService.T("GamingEnabledMsg"), blockedCount);
    }

    private void RefreshGamingButtonUi()
    {
        if (_settings.GamingBlockedPaths.Count > 0)
        {
            BtnGamingMode.Content = string.Format(LocalizationService.T("BtnGamingModeOn"), _settings.GamingBlockedPaths.Count);
            BtnGamingMode.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "AccentAmber");
        }
        else
        {
            BtnGamingMode.Content = LocalizationService.T("BtnGamingModeOff");
            BtnGamingMode.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "TextPrimary");
        }
    }

    private void BtnBlockedApps_Click(object sender, RoutedEventArgs e)
    {
        bool showBlocked = PanelBlockedApps.Visibility != Visibility.Visible;
        if (showBlocked)
        {
            FirewallService.RefreshBlockedPaths();
            SyncBlockedFlagsOnLiveItems();
            RefreshBlockedAppsUi();
            BorderGridLive.Visibility = Visibility.Collapsed;
            PanelBlockedApps.Visibility = Visibility.Visible;
        }
        else
        {
            PanelBlockedApps.Visibility = Visibility.Collapsed;
            BorderGridLive.Visibility = Visibility.Visible;
        }
    }

    private void BtnBackToLive_Click(object sender, RoutedEventArgs e)
    {
        PanelBlockedApps.Visibility = Visibility.Collapsed;
        BorderGridLive.Visibility = Visibility.Visible;
    }

    private void BtnUnblockSingle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not string path) return;
        var (ok, err) = FirewallService.UnblockApp(path);
        if (ok)
        {
            _settings.TimedBlockExpiryUtc.Remove(path);
            _settings.GamingBlockedPaths.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            SettingsService.Save(_settings);
            SyncBlockedFlagsOnLiveItems();
            RefreshBlockedAppsUi();
            RefreshGamingButtonUi();
            TxtFooter.Text = string.Format(LocalizationService.T("AppUnblockedMsg"), System.IO.Path.GetFileName(path));
        }
        else
        {
            ModernDialogWindow.ShowInfo(this, LocalizationService.T("ErrorTitle"), string.Format(LocalizationService.T("BlockErrorMsg"), err), ModernDialogKind.Error);
        }
    }

    private void BtnUnblockAll_Click(object sender, RoutedEventArgs e)
    {
        if (FirewallService.BlockedCount == 0) return;

        if (!ModernDialogWindow.ShowConfirm(
                this,
                LocalizationService.T("ConfirmUnblockAllTitle"),
                LocalizationService.T("ConfirmUnblockAllMsg"),
                ModernDialogKind.Warning))
            return;

        var (ok, removed, err) = FirewallService.UnblockAll();
        if (ok)
        {
            _settings.TimedBlockExpiryUtc.Clear();
            _settings.GamingBlockedPaths.Clear();
            SettingsService.Save(_settings);
            SyncBlockedFlagsOnLiveItems();
            RefreshBlockedAppsUi();
            RefreshGamingButtonUi();
            TxtFooter.Text = string.Format(LocalizationService.T("AllUnblockedMsg"), removed);
        }
        else
        {
            ModernDialogWindow.ShowInfo(this, LocalizationService.T("ErrorTitle"), string.Format(LocalizationService.T("BlockErrorMsg"), err), ModernDialogKind.Error);
        }
    }

    private void SyncBlockedFlagsOnLiveItems()
    {
        foreach (var live in _liveItems)
        {
            live.IsBlocked = FirewallService.IsBlocked(live.ExecutablePath);
        }
    }

    private void RefreshBlockedAppsUi()
    {
        var paths = FirewallService.GetBlockedPaths();
        BtnBlockedApps.Content = LocalizationService.T("BtnBlockedApps");
        TxtBlockedBadgeCount.Text = paths.Count.ToString();
        BlockedBadgePill.Visibility = paths.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        BlockedBadgePill.HorizontalAlignment = LocalizationService.IsEnglish
            ? System.Windows.HorizontalAlignment.Right
            : System.Windows.HorizontalAlignment.Left;
        BlockedBadgePill.Margin = LocalizationService.IsEnglish
            ? new Thickness(0, -6, -6, 0)
            : new Thickness(-6, -6, 0, 0);
        BtnUnblockAll.IsEnabled = paths.Count > 0;
        TxtBlockedEmpty.Visibility = paths.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        bool fwOn = FirewallService.IsFirewallEnabled();
        TxtFwStatus.Text = LocalizationService.T(fwOn ? "FwStatusOn" : "FwStatusOff");
        TxtFwStatus.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, fwOn ? "AccentGreen" : "AccentRed");
        FwStatusBadge.Background = new System.Windows.Media.SolidColorBrush(
            fwOn ? System.Windows.Media.Color.FromArgb(38, 16, 185, 129) : System.Windows.Media.Color.FromArgb(38, 239, 68, 68));

        string unblockLabel = LocalizationService.T("BtnUnblock");
        _blockedRows.Clear();
        foreach (string p in paths)
        {
            bool hasTimer = _settings.TimedBlockExpiryUtc.TryGetValue(p, out DateTime expiry);
            string timeText = string.Empty;
            if (hasTimer)
            {
                var rem = expiry - DateTime.UtcNow;
                timeText = rem.TotalMinutes >= 1 ? $"{(int)Math.Ceiling(rem.TotalMinutes)}m" : "<1m";
            }
            _blockedRows.Add(new BlockedAppRow(System.IO.Path.GetFileName(p), p, unblockLabel, hasTimer, timeText));
        }
    }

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
