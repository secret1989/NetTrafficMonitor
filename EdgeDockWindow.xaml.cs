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
    private double _dragStartCursorY;
    private double _dragStartTop;
    private double? _savedTop;

    public bool IsExpanded => _isExpanded;

    public event Action? OpenMainRequested;
    public event Action? TogglePauseRequested;
    public event Action<double>? VerticalPositionChanged;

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

    public void SetSavedTop(double? top)
    {
        _savedTop = top;
    }

    public void PositionAtRightEdge(bool resetToCenter = false)
    {
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - Width;
        double maxTop = Math.Max(workArea.Top, workArea.Bottom - Height);
        if (!resetToCenter && _savedTop.HasValue)
        {
            Top = Math.Clamp(_savedTop.Value, workArea.Top, maxTop);
        }
        else
        {
            _savedTop = null;
            Top = workArea.Top + Math.Max(20, (workArea.Height - Height) / 2.0);
        }
    }

    private void EdgeProbeTimer_Tick(object? sender, EventArgs e)
    {
        if (!IsVisible || _isExpanded) return;
        if (!GetCursorPos(out var pt)) return;

        var source = PresentationSource.FromVisual(this);
        double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
        double dipX = pt.X / dpiX;
        double dipY = pt.Y / dpiY;

        var workArea = SystemParameters.WorkArea;
        if (dipX >= workArea.Right - 3 && dipY >= Top + 40 && dipY <= Top + Height - 40)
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

        var anim = new DoubleAnimation(276, TimeSpan.FromMilliseconds(200))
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
        BtnPin.ToolTip = LocalizationService.T("EdgePinTip");
        BtnEdgeOpenMain.ToolTip = LocalizationService.T("TrayOpenMain");
        BtnEdgeShowWin.Content = LocalizationService.T("TrayOpenMain");
        BtnEdgePause.Content = isPaused ? LocalizationService.T("BtnResume") : LocalizationService.T("BtnPause");
    }

    public void UpdateData(
        double dlSpeed,
        double ulSpeed,
        double cpuPct,
        double ramPct,
        long pingMs,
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

        TxtEdgePing.Text = pingMs < 0 ? LocalizationService.T("PingOffline") : $"{pingMs} ms";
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
            double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
            _isDragging = true;
            _dragStartCursorY = pt.Y / dpiY;
            _dragStartTop = Top;
            el.CaptureMouse();
            e.Handled = true;
        }
    }

    private void DragZone_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDragging || !GetCursorPos(out var pt)) return;

        var source = PresentationSource.FromVisual(this);
        double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
        double currentY = pt.Y / dpiY;
        var workArea = SystemParameters.WorkArea;
        double maxTop = Math.Max(workArea.Top, workArea.Bottom - Height);
        Top = Math.Clamp(_dragStartTop + (currentY - _dragStartCursorY), workArea.Top, maxTop);
    }

    private void DragZone_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        if (sender is UIElement el) el.ReleaseMouseCapture();
        _savedTop = Top;
        VerticalPositionChanged?.Invoke(Top);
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

    private void BtnEdgeOpenMain_Click(object sender, RoutedEventArgs e) => OpenMainRequested?.Invoke();
    private void BtnEdgePause_Click(object sender, RoutedEventArgs e) => TogglePauseRequested?.Invoke();
}
