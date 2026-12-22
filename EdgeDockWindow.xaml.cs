using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using NetTrafficMonitor.Helpers;
using NetTrafficMonitor.Models;
using NetTrafficMonitor.Services;

namespace NetTrafficMonitor;

public partial class EdgeDockWindow : Window
{
    public sealed record TopAppDisplay(string ProcessName, ImageSource? Icon, string SpeedSummary);

    private readonly DispatcherTimer _collapseTimer;
    private readonly DispatcherTimer _edgeProbeTimer;
    private bool _isExpanded;
    private bool _isPinned;
    private bool _isDragging;
    private bool _isOnLeftEdge;
    private double _dragStartCursorX;
    private double _dragStartCursorY;
    private double _dragStartLeft;
    private double _dragStartTop;
    private double? _savedTop;

    public bool IsExpanded => _isExpanded;

    public event Action? OpenMainRequested;
    public event Action? TogglePauseRequested;
    public event Action? CycleSkinRequested;
    public event Action<double, bool>? DockPositionChanged;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    public EdgeDockWindow()
    {
        InitializeComponent();

        _collapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(420) };
        _collapseTimer.Tick += (_, _) =>
        {
            _collapseTimer.Stop();
            if (!_isPinned && !DockPanelCard.IsMouseOver && !EdgeHandle.IsMouseOver)
            {
                Collapse();
            }
        };

        _edgeProbeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        _edgeProbeTimer.Tick += EdgeProbeTimer_Tick;

        Loaded += (_, _) =>
        {
            PositionAtRightEdge();
            RefreshLanguage(isPaused: false);
            _edgeProbeTimer.Start();
        };

        Closed += (_, _) =>
        {
            _collapseTimer.Stop();
            _edgeProbeTimer.Stop();
        };
    }

    public void SetSavedPosition(double? top, bool onLeftEdge)
    {
        _savedTop = top;
        _isOnLeftEdge = onLeftEdge;
    }

    public void ApplySkin(EdgeDockSkin skin)
    {
        Resources.Clear();
        if (skin == EdgeDockSkin.MatchAppTheme) return;

        static SolidColorBrush Solid(byte a, byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, r, g, b));
            br.Freeze();
            return br;
        }

        static LinearGradientBrush Grad(System.Windows.Media.Color c1, System.Windows.Media.Color c2)
        {
            var g = new LinearGradientBrush(c1, c2, new System.Windows.Point(0, 0), new System.Windows.Point(1, 1));
            g.Freeze();
            return g;
        }

        switch (skin)
        {
            case EdgeDockSkin.FrostedGlass:
                Resources["BgCard"] = Grad(System.Windows.Media.Color.FromArgb(0xDC, 0x0F, 0x17, 0x2A), System.Windows.Media.Color.FromArgb(0xD4, 0x1E, 0x29, 0x3B));
                Resources["StatsBarBg"] = Solid(0x88, 0x0B, 0x13, 0x24);
                Resources["BgSecondary"] = Solid(0xB8, 0x1E, 0x29, 0x3B);
                Resources["ButtonHoverBg"] = Solid(0xCC, 0x33, 0x41, 0x55);
                Resources["BorderBrushDark"] = Solid(0x66, 0x94, 0xA3, 0xB8);
                Resources["CardBorderAccent"] = Solid(0x99, 0x38, 0xBD, 0xF8);
                Resources["TextPrimary"] = Solid(0xFF, 0xF8, 0xFA, 0xFC);
                Resources["TextSecondary"] = Solid(0xFF, 0xCB, 0xD5, 0xE1);
                Resources["AccentBlue"] = Solid(0xFF, 0x38, 0xBD, 0xF8);
                Resources["AccentGreen"] = Solid(0xFF, 0x34, 0xD3, 0x99);
                Resources["AccentAmber"] = Solid(0xFF, 0xFB, 0xBF, 0x24);
                break;

            case EdgeDockSkin.CyberNeon:
                Resources["BgCard"] = Grad(System.Windows.Media.Color.FromArgb(0xEC, 0x05, 0x08, 0x12), System.Windows.Media.Color.FromArgb(0xEB, 0x0B, 0x12, 0x22));
                Resources["StatsBarBg"] = Solid(0xCC, 0x09, 0x10, 0x1E);
                Resources["BgSecondary"] = Solid(0xDD, 0x11, 0x1B, 0x2E);
                Resources["ButtonHoverBg"] = Solid(0xEE, 0x16, 0x2A, 0x42);
                Resources["BorderBrushDark"] = Solid(0x77, 0x06, 0xB6, 0xD4);
                Resources["CardBorderAccent"] = Solid(0xEE, 0x22, 0xD3, 0xEE);
                Resources["TextPrimary"] = Solid(0xFF, 0xEC, 0xFE, 0xFF);
                Resources["TextSecondary"] = Solid(0xFF, 0x67, 0xE8, 0xF9);
                Resources["AccentBlue"] = Solid(0xFF, 0x22, 0xD3, 0xEE);
                Resources["AccentGreen"] = Solid(0xFF, 0x10, 0xB9, 0x81);
                Resources["AccentAmber"] = Solid(0xFF, 0xF5, 0x9E, 0x0B);
                break;

            case EdgeDockSkin.AuroraPurple:
                Resources["BgCard"] = Grad(System.Windows.Media.Color.FromArgb(0xEB, 0x1E, 0x11, 0x38), System.Windows.Media.Color.FromArgb(0xE8, 0x0F, 0x17, 0x2A));
                Resources["StatsBarBg"] = Solid(0xAA, 0x17, 0x0E, 0x2E);
                Resources["BgSecondary"] = Solid(0xCC, 0x2B, 0x1B, 0x52);
                Resources["ButtonHoverBg"] = Solid(0xDD, 0x3F, 0x28, 0x73);
                Resources["BorderBrushDark"] = Solid(0x77, 0x8B, 0x5C, 0xF6);
                Resources["CardBorderAccent"] = Solid(0xCC, 0xA7, 0x8B, 0xFA);
                Resources["TextPrimary"] = Solid(0xFF, 0xF5, 0xF3, 0xFF);
                Resources["TextSecondary"] = Solid(0xFF, 0xC4, 0xB5, 0xFD);
                Resources["AccentBlue"] = Solid(0xFF, 0xC0, 0x84, 0xFC);
                Resources["AccentGreen"] = Solid(0xFF, 0x34, 0xD3, 0x99);
                Resources["AccentAmber"] = Solid(0xFF, 0xFB, 0xBF, 0x24);
                break;

            case EdgeDockSkin.CleanFrostLight:
                Resources["BgCard"] = Grad(System.Windows.Media.Color.FromArgb(0xEE, 0xFF, 0xFF, 0xFF), System.Windows.Media.Color.FromArgb(0xEB, 0xF1, 0xF5, 0xF9));
                Resources["StatsBarBg"] = Solid(0xCC, 0xE2, 0xE8, 0xF0);
                Resources["BgSecondary"] = Solid(0xDD, 0xE2, 0xE8, 0xF0);
                Resources["ButtonHoverBg"] = Solid(0xEE, 0xCB, 0xD5, 0xE1);
                Resources["BorderBrushDark"] = Solid(0xAA, 0xCB, 0xD5, 0xE1);
                Resources["CardBorderAccent"] = Solid(0xCC, 0x02, 0x84, 0xC7);
                Resources["TextPrimary"] = Solid(0xFF, 0x0F, 0x17, 0x2A);
                Resources["TextSecondary"] = Solid(0xFF, 0x47, 0x55, 0x69);
                Resources["AccentBlue"] = Solid(0xFF, 0x02, 0x84, 0xC7);
                Resources["AccentGreen"] = Solid(0xFF, 0x05, 0x96, 0x69);
                Resources["AccentAmber"] = Solid(0xFF, 0xD9, 0x77, 0x06);
                break;

            case EdgeDockSkin.LiquidGlass:
                var lgBg = new LinearGradientBrush { StartPoint = new System.Windows.Point(0, 0), EndPoint = new System.Windows.Point(1, 1) };
                lgBg.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF), 0.0));
                lgBg.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0xB8, 0xE6, 0xF2, 0xFF), 0.52));
                lgBg.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0xC8, 0xF8, 0xFA, 0xFF), 1.0));
                lgBg.Freeze();

                var lgRim = new LinearGradientBrush { StartPoint = new System.Windows.Point(0, 0), EndPoint = new System.Windows.Point(1, 1) };
                lgRim.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0xF5, 0xFF, 0xFF, 0xFF), 0.0));
                lgRim.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0xAA, 0x7D, 0xD3, 0xFC), 0.5));
                lgRim.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0xEB, 0xFF, 0xFF, 0xFF), 1.0));
                lgRim.Freeze();

                Resources["BgCard"] = lgBg;
                Resources["StatsBarBg"] = Solid(0x9A, 0xFF, 0xFF, 0xFF);
                Resources["BgSecondary"] = Solid(0xC4, 0xE8, 0xF1, 0xFC);
                Resources["ButtonHoverBg"] = Solid(0xDC, 0xDB, 0xEA, 0xFE);
                Resources["BorderBrushDark"] = Solid(0xBB, 0xFF, 0xFF, 0xFF);
                Resources["CardBorderAccent"] = lgRim;
                Resources["TextPrimary"] = Solid(0xFF, 0x0F, 0x17, 0x2A);
                Resources["TextSecondary"] = Solid(0xFF, 0x33, 0x41, 0x55);
                Resources["AccentBlue"] = Solid(0xFF, 0x02, 0x84, 0xC7);
                Resources["AccentGreen"] = Solid(0xFF, 0x05, 0x96, 0x69);
                Resources["AccentAmber"] = Solid(0xFF, 0xD9, 0x77, 0x06);
                break;
        }
    }

    private void ApplyDockSideVisuals()
    {
        if (_isOnLeftEdge)
        {
            EdgeHandle.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
            EdgeHandle.CornerRadius = new CornerRadius(0, 4, 4, 0);
            DockPanelCard.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
            DockPanelCard.CornerRadius = new CornerRadius(0, 14, 14, 0);
            DockPanelCard.BorderThickness = new Thickness(0, 1, 1, 1);
        }
        else
        {
            EdgeHandle.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
            EdgeHandle.CornerRadius = new CornerRadius(4, 0, 0, 4);
            DockPanelCard.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
            DockPanelCard.CornerRadius = new CornerRadius(14, 0, 0, 14);
            DockPanelCard.BorderThickness = new Thickness(1, 1, 0, 1);
        }

        if (!_isExpanded)
        {
            SlideTransform.BeginAnimation(TranslateTransform.XProperty, null);
            SlideTransform.X = _isOnLeftEdge ? -276 : 276;
        }
    }

    public void PositionAtRightEdge(bool resetToCenter = false)
    {
        var workArea = SystemParameters.WorkArea;
        if (resetToCenter)
        {
            _savedTop = null;
            _isOnLeftEdge = false;
        }

        ApplyDockSideVisuals();
        Left = _isOnLeftEdge ? workArea.Left : workArea.Right - Width;
        double maxTop = Math.Max(workArea.Top, workArea.Bottom - Height);
        if (!resetToCenter && _savedTop.HasValue)
        {
            Top = Math.Clamp(_savedTop.Value, workArea.Top, maxTop);
        }
        else
        {
            Top = workArea.Top + Math.Max(20, (workArea.Height - Height) / 2.0);
        }
    }

    private void EdgeProbeTimer_Tick(object? sender, EventArgs e)
    {
        if (!IsVisible || _isExpanded || _isDragging) return;
        if (!GetCursorPos(out var pt)) return;

        var source = PresentationSource.FromVisual(this);
        double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
        double dipX = pt.X / dpiX;
        double dipY = pt.Y / dpiY;

        var workArea = SystemParameters.WorkArea;
        bool inVerticalBand = dipY >= Top + 40 && dipY <= Top + Height - 40;
        bool atEdge = _isOnLeftEdge
            ? dipX <= workArea.Left + 3
            : dipX >= workArea.Right - 3;

        if (atEdge && inVerticalBand)
        {
            Expand();
        }
    }

    private void Expand()
    {
        _collapseTimer.Stop();
        if (_isExpanded) return;
        _isExpanded = true;
        EdgeHandle.Visibility = Visibility.Collapsed;

        var anim = new DoubleAnimation(0, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        SlideTransform.BeginAnimation(TranslateTransform.XProperty, anim);
    }

    private void Collapse()
    {
        if (!_isExpanded) return;
        _isExpanded = false;

        double targetX = _isOnLeftEdge ? -276 : 276;
        var anim = new DoubleAnimation(targetX, TimeSpan.FromMilliseconds(200))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        anim.Completed += (_, _) =>
        {
            if (!_isExpanded) EdgeHandle.Visibility = Visibility.Visible;
        };
        SlideTransform.BeginAnimation(TranslateTransform.XProperty, anim);
    }

    public void RefreshLanguage(bool isPaused)
    {
        LblEdgeDl.Text = LocalizationService.T("GraphDlBadge");
        LblEdgeUl.Text = LocalizationService.T("GraphUlBadge");
        LblEdgePing.Text = LocalizationService.T("CardPing");
        LblEdgeToday.Text = LocalizationService.T("CardToday");
        LblEdgeMonth.Text = LocalizationService.T("CardMonth");
        LblEdgeTopApps.Text = LocalizationService.T("EdgeTopApps");
        TxtEdgeNoApps.Text = LocalizationService.T("EdgeNoActive");
        LblEdgeDisk.Text = LocalizationService.T("EdgeDiskLabel");
        LblEdgeBattery.Text = LocalizationService.T("EdgeBatteryLabel");
        BtnPin.ToolTip = LocalizationService.T("EdgePinTip");
        BtnEdgeSkin.ToolTip = LocalizationService.T("SettingsEdgeDockSkinLabel");
        BtnEdgeOpenMain.ToolTip = LocalizationService.T("TrayOpenMain");
        BtnEdgeShowWin.Content = LocalizationService.T("TrayOpenMain");
        BtnEdgePause.Content = isPaused ? LocalizationService.T("BtnResume") : LocalizationService.T("BtnPause");
    }

    public void UpdateData(
        double dlSpeed,
        double ulSpeed,
        double cpuPct,
        double ramPct,
        double diskBytesPerSec,
        int batteryPct,
        bool isCharging,
        long pingMs,
        double jitterMs,
        double lossPct,
        long todayBytes,
        long monthBytes,
        bool speedInBits,
        bool isPaused,
        IEnumerable<ProcessTrafficItem> liveItems)
    {
        if (!IsVisible || !_isExpanded) return;

        TxtEdgeDl.Text = FormatHelper.FormatSpeed(dlSpeed, speedInBits);
        TxtEdgeUl.Text = FormatHelper.FormatSpeed(ulSpeed, speedInBits);

        TxtEdgeCpu.Text = $"{cpuPct:0}%";
        TxtEdgeRam.Text = $"{ramPct:0}%";
        const double maxBarWidth = 216.0;
        BarCpuFill.Width = Math.Clamp(cpuPct / 100.0, 0, 1) * maxBarWidth;
        BarRamFill.Width = Math.Clamp(ramPct / 100.0, 0, 1) * maxBarWidth;

        TxtEdgeDisk.Text = FormatHelper.FormatSpeed(diskBytesPerSec, false);
        if (batteryPct >= 0)
        {
            BattPanel.Visibility = Visibility.Visible;
            TxtEdgeBattery.Text = isCharging ? $"⚡ {batteryPct}%" : $"{batteryPct}%";
        }
        else
        {
            BattPanel.Visibility = Visibility.Collapsed;
        }

        TxtEdgePing.Text = pingMs < 0 ? LocalizationService.T("PingOffline") : $"{pingMs} ms";
        TxtEdgePing.ToolTip = $"Jitter: {jitterMs:0.0} ms  |  Loss: {lossPct:0}%";
        TxtEdgeToday.Text = FormatHelper.FormatBytes(todayBytes);
        TxtEdgeMonth.Text = FormatHelper.FormatBytes(monthBytes);
        BtnEdgePause.Content = isPaused ? LocalizationService.T("BtnResume") : LocalizationService.T("BtnPause");

        var top3 = liveItems
            .Where(x => x.DownloadBytesPerSec + x.UploadBytesPerSec > 10)
            .OrderByDescending(x => x.DownloadBytesPerSec + x.UploadBytesPerSec)
            .Take(3)
            .Select(x => new TopAppDisplay(
                x.ProcessName,
                x.Icon,
                FormatHelper.FormatSpeed(x.DownloadBytesPerSec + x.UploadBytesPerSec, speedInBits)))
            .ToList();

        ListEdgeTopApps.ItemsSource = top3;
        TxtEdgeNoApps.Visibility = top3.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Trigger_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        Expand();
    }

    private void DockPanel_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isPinned && !_isDragging)
        {
            _collapseTimer.Stop();
            _collapseTimer.Start();
        }
    }

    private void DragZone_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is UIElement el && GetCursorPos(out var pt))
        {
            var source = PresentationSource.FromVisual(this);
            double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
            double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
            _isDragging = true;
            _collapseTimer.Stop();
            _dragStartCursorX = pt.X / dpiX;
            _dragStartCursorY = pt.Y / dpiY;
            _dragStartLeft = Left;
            _dragStartTop = Top;
            el.CaptureMouse();
            e.Handled = true;
        }
    }

    private void DragZone_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDragging || !GetCursorPos(out var pt)) return;

        var source = PresentationSource.FromVisual(this);
        double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
        double currentX = pt.X / dpiX;
        double currentY = pt.Y / dpiY;
        var workArea = SystemParameters.WorkArea;
        double maxTop = Math.Max(workArea.Top, workArea.Bottom - Height);
        Top = Math.Clamp(_dragStartTop + (currentY - _dragStartCursorY), workArea.Top, maxTop);

        double dx = currentX - _dragStartCursorX;
        if (Math.Abs(dx) > 10)
        {
            Left = Math.Clamp(_dragStartLeft + dx, workArea.Left, workArea.Right - Width);
        }
    }

    private void DragZone_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        if (sender is UIElement el) el.ReleaseMouseCapture();

        var workArea = SystemParameters.WorkArea;
        double centerX = Left + Width / 2.0;
        _isOnLeftEdge = centerX < (workArea.Left + workArea.Width / 2.0);
        ApplyDockSideVisuals();
        Left = _isOnLeftEdge ? workArea.Left : workArea.Right - Width;

        _savedTop = Top;
        DockPositionChanged?.Invoke(Top, _isOnLeftEdge);
        e.Handled = true;
    }

    private void BtnPin_Click(object sender, RoutedEventArgs e)
    {
        _isPinned = !_isPinned;
        BtnPin.Opacity = _isPinned ? 1.0 : 0.6;
        if (!_isPinned && !DockPanelCard.IsMouseOver)
        {
            _collapseTimer.Start();
        }
    }

    private void BtnEdgeSkin_Click(object sender, RoutedEventArgs e) => CycleSkinRequested?.Invoke();
    private void BtnEdgeOpenMain_Click(object sender, RoutedEventArgs e) => OpenMainRequested?.Invoke();
    private void BtnEdgePause_Click(object sender, RoutedEventArgs e) => TogglePauseRequested?.Invoke();
}
