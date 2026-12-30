using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using NetTrafficMonitor.Helpers;
using NetTrafficMonitor.Models;
using NetTrafficMonitor.Services;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using Cursors = System.Windows.Input.Cursors;
using Orientation = System.Windows.Controls.Orientation;

namespace NetTrafficMonitor;

public partial class FloatingWidgetWindow : Window
{
    private AppSettings _settings = new();
    private bool _positioned;
    private string _lastDl = string.Empty;
    private string _lastUl = string.Empty;
    private string _lastCpu = string.Empty;
    private string _lastRam = string.Empty;
    private string _lastTot = string.Empty;

    public event Action? OpenMainRequested;
    public event Action? HideWidgetRequested;
    public event Action? ExitRequested;
    public event Action<double, double>? PositionChanged;
    public event Action<bool>? LockChanged;
    public event Action<WidgetBackgroundMode>? WidgetSkinSelected;
    public event Action<AppThemeMode>? AppThemeSelected;

    public FloatingWidgetWindow()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            ApplySettings(_settings);
            ApplyInitialPosition();
            EnsureTopmost();
        };
        Deactivated += (_, _) => EnsureTopmost();
        IsVisibleChanged += (_, _) => { if (IsVisible) Dispatcher.BeginInvoke(EnsureTopmost); };
        SizeChanged += (_, _) => { ClampToScreen(); UpdatePillCornerRadius(); };
        SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
        Closed += (_, _) => SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;
    }

    private static readonly IntPtr HwndTopmost = new(-1);
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;

    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    private void ApplyClickThrough(bool enabled)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        int exStyle = GetWindowLong(hwnd, GwlExStyle);
        if (enabled)
            exStyle |= WsExTransparent;
        else
            exStyle &= ~WsExTransparent;
        _ = SetWindowLong(hwnd, GwlExStyle, exStyle);
    }

    public void EnsureTopmost()
    {
        if (!IsVisible) return;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            SetWindowPos(hwnd, HwndTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
        }
    }

    private void SystemEvents_UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
        {
            Dispatcher.BeginInvoke(() => ApplySettings(_settings));
        }
    }

    public void ApplySettings(AppSettings settings)
    {
        _settings = settings;

        MenuLockPos.IsChecked = settings.LockWidgetPosition;
        WidgetBorder.Cursor = settings.LockWidgetPosition ? Cursors.Arrow : Cursors.SizeAll;
        ApplyClickThrough(settings.ClickThroughWidget);
        RefreshLanguage();

        double fontSize = Math.Clamp(settings.WidgetFontSize, 9, 22);
        TxtWidgetDownload.FontSize = fontSize;
        TxtWidgetUpload.FontSize = fontSize;
        TxtWidgetCpu.FontSize = fontSize;
        TxtWidgetRam.FontSize = fontSize;
        TxtWidgetTotal.FontSize = fontSize;
        TxtDlArrow.FontSize = fontSize + 0.5;
        TxtUlArrow.FontSize = fontSize + 0.5;
        TxtCpuLabel.FontSize = Math.Max(9, fontSize - 0.5);
        TxtRamLabel.FontSize = Math.Max(9, fontSize - 0.5);
        TxtTotalLabel.FontSize = fontSize;

        CpuPanel.Visibility = settings.ShowCpuInWidget ? Visibility.Visible : Visibility.Collapsed;
        RamPanel.Visibility = settings.ShowRamInWidget ? Visibility.Visible : Visibility.Collapsed;
        TotalPanel.Visibility = settings.ShowTotalInWidget ? Visibility.Visible : Visibility.Collapsed;
        bool hasSys = settings.ShowCpuInWidget || settings.ShowRamInWidget;
        SysStack.Visibility = hasSys ? Visibility.Visible : Visibility.Collapsed;

        double spacing = Math.Clamp(settings.WidgetSpacing, 0, 30);
        if (settings.WidgetLayout == WidgetLayoutMode.TwoByTwo)
        {
            WidgetStack.Orientation = Orientation.Horizontal;
            NetStack.Orientation = Orientation.Vertical;
            SysStack.Orientation = Orientation.Vertical;

            Divider1.Visibility = Visibility.Collapsed;
            Divider3.Visibility = Visibility.Collapsed;
            Divider2.Visibility = hasSys ? Visibility.Visible : Visibility.Collapsed;
            Divider2.Height = Math.Max(18, fontSize * 2);
            Divider2.Margin = new Thickness(spacing, 0, spacing, 0);
            Divider4.Visibility = settings.ShowTotalInWidget ? Visibility.Visible : Visibility.Collapsed;
            Divider4.Height = Math.Max(18, fontSize * 2);
            Divider4.Margin = new Thickness(spacing, 0, spacing, 0);

            UlPanel.Margin = new Thickness(0);
            DlPanel.Margin = new Thickness(0, 1, 0, 0);
            CpuPanel.Margin = new Thickness(0);
            RamPanel.Margin = settings.ShowCpuInWidget ? new Thickness(0, 1, 0, 0) : new Thickness(0);
            TotalPanel.Margin = new Thickness(0);
        }
        else if (settings.WidgetLayout == WidgetLayoutMode.Vertical)
        {
            WidgetStack.Orientation = Orientation.Vertical;
            NetStack.Orientation = Orientation.Vertical;
            SysStack.Orientation = Orientation.Vertical;

            Divider1.Visibility = Visibility.Collapsed;
            Divider2.Visibility = Visibility.Collapsed;
            Divider3.Visibility = Visibility.Collapsed;
            Divider4.Visibility = Visibility.Collapsed;

            UlPanel.Margin = new Thickness(0);
            DlPanel.Margin = new Thickness(0, spacing, 0, 0);
            CpuPanel.Margin = new Thickness(0, spacing, 0, 0);
            RamPanel.Margin = new Thickness(0, spacing, 0, 0);
            TotalPanel.Margin = new Thickness(0, spacing, 0, 0);
        }
        else
        {
            WidgetStack.Orientation = Orientation.Horizontal;
            NetStack.Orientation = Orientation.Horizontal;
            SysStack.Orientation = Orientation.Horizontal;

            double divH = Math.Max(10, fontSize);
            Divider1.Height = divH;
            Divider2.Height = divH;
            Divider3.Height = divH;
            Divider4.Height = divH;
            Divider1.Margin = new Thickness(spacing, 0, spacing, 0);
            Divider2.Margin = new Thickness(spacing, 0, spacing, 0);
            Divider3.Margin = new Thickness(spacing, 0, spacing, 0);
            Divider4.Margin = new Thickness(spacing, 0, spacing, 0);
            Divider1.Visibility = Visibility.Visible;
            Divider2.Visibility = hasSys ? Visibility.Visible : Visibility.Collapsed;
            Divider3.Visibility = settings.ShowCpuInWidget && settings.ShowRamInWidget ? Visibility.Visible : Visibility.Collapsed;
            Divider4.Visibility = settings.ShowTotalInWidget ? Visibility.Visible : Visibility.Collapsed;
            UlPanel.Margin = new Thickness(0);
            DlPanel.Margin = new Thickness(0);
            CpuPanel.Margin = new Thickness(0);
            RamPanel.Margin = new Thickness(0);
            TotalPanel.Margin = new Thickness(0);
        }

        ApplyColors(settings);
    }

    private void ApplyColors(AppSettings settings)
    {
        try
        {
            using var personalize = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            bool isLightTaskbar = Convert.ToInt32(personalize?.GetValue("SystemUsesLightTheme", 0) ?? 0) == 1;
            bool colorPrevalence = Convert.ToInt32(personalize?.GetValue("ColorPrevalence", 0) ?? 0) == 1;

            byte alpha = (byte)Math.Clamp((int)Math.Round(settings.WidgetOpacity * 255), 30, 255);
            bool bgIsLight = isLightTaskbar;
            WidgetBorder.CornerRadius = new CornerRadius(10);

            switch (settings.WidgetBackground)
            {
                case WidgetBackgroundMode.Transparent:
                    WidgetBorder.Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
                    WidgetBorder.BorderThickness = new Thickness(0);
                    WidgetBorder.Padding = new Thickness(8, 4, 8, 4);
                    TextShadow.Opacity = 0.45;
                    break;

                case WidgetBackgroundMode.ModernGlass:
                    WidgetBorder.Background = new SolidColorBrush(Color.FromArgb(alpha, 15, 23, 42));
                    WidgetBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(130, 56, 189, 248));
                    WidgetBorder.BorderThickness = new Thickness(1);
                    WidgetBorder.Padding = new Thickness(10, 5, 10, 5);
                    TextShadow.Opacity = 0.0;
                    bgIsLight = false;
                    break;

                case WidgetBackgroundMode.CyberDark:
                    WidgetBorder.Background = new SolidColorBrush(Color.FromArgb(alpha, 9, 13, 22));
                    WidgetBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(180, 52, 211, 153));
                    WidgetBorder.BorderThickness = new Thickness(1);
                    WidgetBorder.Padding = new Thickness(10, 5, 10, 5);
                    TextShadow.Opacity = 0.0;
                    bgIsLight = false;
                    break;

                case WidgetBackgroundMode.LiquidGlass:
                    byte lgAlpha = (byte)Math.Clamp((int)Math.Round(settings.WidgetOpacity * 210), 105, 225);
                    var lgBg = new LinearGradientBrush { StartPoint = new System.Windows.Point(0, 0), EndPoint = new System.Windows.Point(1, 1) };
                    lgBg.GradientStops.Add(new GradientStop(Color.FromArgb(lgAlpha, 255, 255, 255), 0.0));
                    lgBg.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(lgAlpha * 0.9), 226, 240, 255), 0.55));
                    lgBg.GradientStops.Add(new GradientStop(Color.FromArgb(lgAlpha, 248, 251, 255), 1.0));
                    var lgRim = new LinearGradientBrush { StartPoint = new System.Windows.Point(0, 0), EndPoint = new System.Windows.Point(1, 1) };
                    lgRim.GradientStops.Add(new GradientStop(Color.FromArgb(245, 255, 255, 255), 0.0));
                    lgRim.GradientStops.Add(new GradientStop(Color.FromArgb(160, 125, 211, 252), 0.5));
                    lgRim.GradientStops.Add(new GradientStop(Color.FromArgb(230, 255, 255, 255), 1.0));
                    WidgetBorder.Background = lgBg;
                    WidgetBorder.BorderBrush = lgRim;
                    WidgetBorder.BorderThickness = new Thickness(1);
                    WidgetBorder.Padding = new Thickness(11, 5, 11, 5);
                    TextShadow.Opacity = 0.0;
                    bgIsLight = true;
                    break;

                case WidgetBackgroundMode.DarkPill:
                    byte dpAlpha = (byte)Math.Clamp((int)Math.Round(settings.WidgetOpacity * 215), 115, 235);
                    var dpBg = new LinearGradientBrush { StartPoint = new System.Windows.Point(0, 0), EndPoint = new System.Windows.Point(1, 0) };
                    dpBg.GradientStops.Add(new GradientStop(Color.FromArgb(dpAlpha, 22, 18, 36), 0.0));
                    dpBg.GradientStops.Add(new GradientStop(Color.FromArgb(dpAlpha, 18, 16, 28), 1.0));
                    WidgetBorder.Background = dpBg;
                    WidgetBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(46, 255, 255, 255));
                    WidgetBorder.BorderThickness = new Thickness(1);
                    WidgetBorder.Padding = new Thickness(11, 3, 11, 3);
                    WidgetBorder.CornerRadius = new CornerRadius(ActualHeight > 0 ? Math.Max(14, ActualHeight / 2.0) : 18);
                    TextShadow.Opacity = 0.25;
                    bgIsLight = false;
                    break;

                case WidgetBackgroundMode.CustomColor:
                    Color custom = ParseHexOrDefault(settings.WidgetCustomBgHex, Color.FromRgb(32, 32, 32));
                    WidgetBorder.Background = new SolidColorBrush(Color.FromArgb(alpha, custom.R, custom.G, custom.B));
                    bgIsLight = GetLuminance(custom) > 0.6;
                    WidgetBorder.BorderBrush = new SolidColorBrush(bgIsLight ? Color.FromArgb(70, 0, 0, 0) : Color.FromArgb(70, 255, 255, 255));
                    WidgetBorder.BorderThickness = new Thickness(1);
                    WidgetBorder.Padding = new Thickness(10, 5, 10, 5);
                    TextShadow.Opacity = 0.0;
                    break;

                default: // AutoTaskbar
                    Color bgColor;
                    Color borderColor;
                    if (!isLightTaskbar && colorPrevalence && TryGetDwmAccentColor(out var accent))
                    {
                        bgColor = Color.FromArgb(alpha, accent.R, accent.G, accent.B);
                        bgIsLight = GetLuminance(accent) > 0.6;
                        borderColor = bgIsLight ? Color.FromArgb(80, 0, 0, 0) : Color.FromArgb(80, 255, 255, 255);
                    }
                    else if (isLightTaskbar)
                    {
                        bgColor = Color.FromArgb(alpha, 243, 243, 243);
                        borderColor = Color.FromRgb(210, 214, 220);
                        bgIsLight = true;
                    }
                    else
                    {
                        bgColor = Color.FromArgb(alpha, 32, 32, 32);
                        borderColor = Color.FromRgb(62, 62, 66);
                        bgIsLight = false;
                    }

                    WidgetBorder.Background = new SolidColorBrush(bgColor);
                    WidgetBorder.BorderBrush = new SolidColorBrush(borderColor);
                    WidgetBorder.BorderThickness = new Thickness(1);
                    WidgetBorder.Padding = new Thickness(10, 5, 10, 5);
                    TextShadow.Opacity = 0.0;
                    break;
            }

            bool useDarkText = settings.WidgetTextColor switch
            {
                WidgetTextColorMode.Dark => true,
                WidgetTextColorMode.Light => false,
                _ => settings.WidgetBackground == WidgetBackgroundMode.AutoTaskbar && !isLightTaskbar && colorPrevalence && TryGetDwmAccentColor(out var acc)
                    ? GetLuminance(acc) > 0.6
                    : bgIsLight
            };

            Color textColor = useDarkText ? Color.FromRgb(24, 24, 27) : Color.FromRgb(248, 250, 252);
            TextShadow.Color = useDarkText ? Color.FromRgb(255, 255, 255) : Color.FromRgb(0, 0, 0);
            Color dividerColor = useDarkText ? Color.FromArgb(90, 24, 24, 27) : Color.FromArgb(100, 255, 255, 255);
            Color dlArrowColor = useDarkText ? Color.FromRgb(5, 150, 105) : Color.FromRgb(52, 211, 153);
            Color ulArrowColor = useDarkText ? Color.FromRgb(2, 132, 199) : Color.FromRgb(56, 189, 248);
            Color cpuColor = useDarkText ? Color.FromRgb(180, 83, 9) : Color.FromRgb(251, 191, 36);
            Color ramColor = useDarkText ? Color.FromRgb(109, 40, 217) : Color.FromRgb(167, 139, 250);

            var textBrush = new SolidColorBrush(textColor);
            var divBrush = new SolidColorBrush(dividerColor);

            TxtWidgetDownload.Foreground = textBrush;
            TxtWidgetUpload.Foreground = textBrush;
            TxtWidgetCpu.Foreground = textBrush;
            TxtWidgetRam.Foreground = textBrush;
            TxtWidgetTotal.Foreground = textBrush;
            Divider1.Background = divBrush;
            Divider2.Background = divBrush;
            Divider3.Background = divBrush;
            Divider4.Background = divBrush;
            TxtDlArrow.Foreground = new SolidColorBrush(dlArrowColor);
            TxtUlArrow.Foreground = new SolidColorBrush(ulArrowColor);
            TxtCpuLabel.Foreground = new SolidColorBrush(cpuColor);
            TxtRamLabel.Foreground = new SolidColorBrush(ramColor);
            TxtTotalLabel.Foreground = new SolidColorBrush(dlArrowColor);
        }
        catch
        {
            // Keep default styling if registry read fails.
        }
    }

    private static double GetLuminance(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;

    private static Color ParseHexOrDefault(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        try
        {
            if (ColorConverter.ConvertFromString(hex.Trim()) is Color c) return c;
        }
        catch
        {
            // Invalid hex string.
        }
        return fallback;
    }

    private static bool TryGetDwmAccentColor(out Color color)
    {
        color = default;
        using var dwm = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
        object? raw = dwm?.GetValue("AccentColor");
        if (raw == null) return false;

        uint abgr = unchecked((uint)Convert.ToInt32(raw));
        byte r = (byte)(abgr & 0xFF);
        byte g = (byte)((abgr >> 8) & 0xFF);
        byte b = (byte)((abgr >> 16) & 0xFF);
        color = Color.FromRgb(r, g, b);
        return true;
    }

    public void RefreshLanguage()
    {
        WidgetContextMenu.FlowDirection = LocalizationService.IsEnglish
            ? System.Windows.FlowDirection.LeftToRight
            : System.Windows.FlowDirection.RightToLeft;

        WidgetBorder.ToolTip = LocalizationService.T("WidgetTooltip");
        MenuOpenMain.Header = LocalizationService.T("TrayOpenMain");
        MenuWidgetSkinSub.Header = LocalizationService.T("WidgetMenuSkin");
        MenuAppThemeSub.Header = LocalizationService.T("WidgetMenuAppTheme");

        MenuSkinTransparent.Header = LocalizationService.T("MenuSkinTransparent");
        MenuSkinAuto.Header = LocalizationService.T("MenuSkinAuto");
        MenuSkinGlass.Header = LocalizationService.T("MenuSkinGlass");
        MenuSkinCyber.Header = LocalizationService.T("MenuSkinCyber");
        MenuSkinLiquidGlass.Header = LocalizationService.T("MenuSkinLiquidGlass");
        MenuSkinDarkPill.Header = LocalizationService.T("MenuSkinDarkPill");
        MenuSkinCustom.Header = LocalizationService.T("MenuSkinCustom");

        MenuThemeAuto.Header = LocalizationService.T("MenuThemeAuto");
        MenuThemeDark.Header = LocalizationService.T("MenuThemeDark");
        MenuThemeLight.Header = LocalizationService.T("MenuThemeLight");
        MenuThemeOcean.Header = LocalizationService.T("MenuThemeOcean");
        MenuThemeEmerald.Header = LocalizationService.T("MenuThemeEmerald");
        MenuThemePurple.Header = LocalizationService.T("MenuThemePurple");
        MenuThemeAmoled.Header = LocalizationService.T("MenuThemeAmoled");
        MenuThemeNordic.Header = LocalizationService.T("MenuThemeNordic");
        MenuThemeLiquidGlass.Header = LocalizationService.T("MenuThemeLiquidGlass");

        UpdateThemeCheckmarks();

        MenuLockPos.Header = LocalizationService.T("WidgetLockPos");
        MenuHide.Header = LocalizationService.T("WidgetHide");
        MenuExit.Header = LocalizationService.T("TrayExit");
    }

    private void UpdateThemeCheckmarks()
    {
        MenuSkinTransparent.IsChecked = _settings.WidgetBackground == WidgetBackgroundMode.Transparent;
        MenuSkinAuto.IsChecked = _settings.WidgetBackground == WidgetBackgroundMode.AutoTaskbar;
        MenuSkinGlass.IsChecked = _settings.WidgetBackground == WidgetBackgroundMode.ModernGlass;
        MenuSkinCyber.IsChecked = _settings.WidgetBackground == WidgetBackgroundMode.CyberDark;
        MenuSkinLiquidGlass.IsChecked = _settings.WidgetBackground == WidgetBackgroundMode.LiquidGlass;
        MenuSkinDarkPill.IsChecked = _settings.WidgetBackground == WidgetBackgroundMode.DarkPill;
        MenuSkinCustom.IsChecked = _settings.WidgetBackground == WidgetBackgroundMode.CustomColor;

        MenuThemeAuto.IsChecked = _settings.AppTheme == AppThemeMode.AutoWindows;
        MenuThemeDark.IsChecked = _settings.AppTheme == AppThemeMode.Dark;
        MenuThemeLight.IsChecked = _settings.AppTheme == AppThemeMode.Light;
        MenuThemeOcean.IsChecked = _settings.AppTheme == AppThemeMode.OceanBlue;
        MenuThemeEmerald.IsChecked = _settings.AppTheme == AppThemeMode.EmeraldNight;
        MenuThemePurple.IsChecked = _settings.AppTheme == AppThemeMode.CosmicPurple;
        MenuThemeAmoled.IsChecked = _settings.AppTheme == AppThemeMode.AmoledBlack;
        MenuThemeNordic.IsChecked = _settings.AppTheme == AppThemeMode.NordicFrost;
        MenuThemeLiquidGlass.IsChecked = _settings.AppTheme == AppThemeMode.LiquidGlass;
    }

    public void UpdateMetrics(double downloadBytesPerSec, double uploadBytesPerSec, double cpuPercent, double ramPercent, long todayTotalBytes)
    {
        string dl = FormatHelper.FormatSpeed(downloadBytesPerSec, _settings.SpeedInBits);
        string ul = FormatHelper.FormatSpeed(uploadBytesPerSec, _settings.SpeedInBits);
        string cpu = $"{cpuPercent:0}%";
        string ram = $"{ramPercent:0}%";
        string tot = FormatHelper.FormatBytes(todayTotalBytes);

        if (_lastDl != dl) { _lastDl = dl; TxtWidgetDownload.Text = dl; }
        if (_lastUl != ul) { _lastUl = ul; TxtWidgetUpload.Text = ul; }
        if (_lastCpu != cpu) { _lastCpu = cpu; TxtWidgetCpu.Text = cpu; }
        if (_lastRam != ram) { _lastRam = ram; TxtWidgetRam.Text = ram; }
        if (_lastTot != tot) { _lastTot = tot; TxtWidgetTotal.Text = tot; }

        EnsureTopmost();
    }

    public void ResetPosition()
    {
        var workArea = SystemParameters.WorkArea;
        double screenHeight = SystemParameters.PrimaryScreenHeight;
        double taskbarHeight = screenHeight - workArea.Bottom;
        double widgetW = Math.Max(ActualWidth, 180);
        double widgetH = Math.Max(ActualHeight, 30);

        if (taskbarHeight >= 30)
        {
            Left = Math.Max(workArea.Left, workArea.Right - widgetW - 220);
            Top = workArea.Bottom + Math.Max(2, (taskbarHeight - widgetH) / 2.0);
        }
        else
        {
            Left = workArea.Right - widgetW - 12;
            Top = workArea.Bottom - widgetH - 10;
        }
        PositionChanged?.Invoke(Left, Top);
    }

    private void ApplyInitialPosition()
    {
        if (_positioned) return;
        _positioned = true;

        if (_settings.WidgetLeft.HasValue && _settings.WidgetTop.HasValue)
        {
            Left = _settings.WidgetLeft.Value;
            Top = _settings.WidgetTop.Value;
            ClampToScreen();
            return;
        }

        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - ActualWidth - 12;
        Top = workArea.Bottom - ActualHeight - 10;
    }

    private void UpdatePillCornerRadius()
    {
        if (_settings.WidgetBackground == WidgetBackgroundMode.DarkPill && ActualHeight > 0)
        {
            WidgetBorder.CornerRadius = new CornerRadius(ActualHeight / 2.0);
        }
    }

    private void ClampToScreen()
    {
        if (!_positioned || ActualWidth <= 0 || ActualHeight <= 0) return;

        double minLeft = SystemParameters.VirtualScreenLeft;
        double maxLeft = SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - ActualWidth;
        double minTop = SystemParameters.VirtualScreenTop;
        double maxTop = SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - ActualHeight;

        Left = Math.Clamp(Left, minLeft, Math.Max(minLeft, maxLeft));
        Top = Math.Clamp(Top, minTop, Math.Max(minTop, maxTop));
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            OpenMainRequested?.Invoke();
            return;
        }

        if (e.ButtonState == MouseButtonState.Pressed && !_settings.LockWidgetPosition)
        {
            DragMove();
            PositionChanged?.Invoke(Left, Top);
        }
    }

    private void MenuOpenMain_Click(object sender, RoutedEventArgs e) => OpenMainRequested?.Invoke();

    private void MenuSelectSkin_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.MenuItem mi && mi.Tag is string s && int.TryParse(s, out int val))
            WidgetSkinSelected?.Invoke((WidgetBackgroundMode)val);
    }

    private void MenuSelectAppTheme_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.MenuItem mi && mi.Tag is string s && int.TryParse(s, out int val))
            AppThemeSelected?.Invoke((AppThemeMode)val);
    }

    private void MenuLockPos_Click(object sender, RoutedEventArgs e) => LockChanged?.Invoke(MenuLockPos.IsChecked);
    private void MenuHide_Click(object sender, RoutedEventArgs e) => HideWidgetRequested?.Invoke();
    private void MenuExit_Click(object sender, RoutedEventArgs e) => ExitRequested?.Invoke();
}
