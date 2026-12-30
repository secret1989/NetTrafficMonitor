using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using NetTrafficMonitor.Services;
using WinForms = System.Windows.Forms;

namespace NetTrafficMonitor.Helpers;

/// <summary>
/// Manages the Windows System Tray icon, tooltip, and context menu.
/// </summary>
public sealed class TrayIconManager : IDisposable
{
    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly WinForms.ToolStripMenuItem _showItem;
    private readonly WinForms.ToolStripMenuItem _widgetItem;
    private readonly WinForms.ToolStripMenuItem _edgeDockItem;
    private readonly WinForms.ToolStripMenuItem _autoStartItem;
    private readonly WinForms.ToolStripMenuItem _exitItem;
    private readonly Icon _trayIcon;
    private bool _disposed;

    public event Action? ShowMainRequested;
    public event Action<bool>? ToggleWidgetRequested;
    public event Action<bool>? ToggleEdgeDockRequested;
    public event Action<bool>? ToggleAutoStartRequested;
    public event Action? ExitRequested;

    public TrayIconManager(bool widgetVisible, bool edgeDockVisible, bool autoStartEnabled)
    {
        _trayIcon = CreateNetworkIcon();

        var menu = new WinForms.ContextMenuStrip();
        _showItem = new WinForms.ToolStripMenuItem(LocalizationService.T("TrayOpenMain"));
        _showItem.Click += (_, _) => ShowMainRequested?.Invoke();

        _widgetItem = new WinForms.ToolStripMenuItem(LocalizationService.T("TrayShowWidget"))
        {
            Checked = widgetVisible,
            CheckOnClick = true
        };
        _widgetItem.Click += (_, _) => ToggleWidgetRequested?.Invoke(_widgetItem.Checked);

        _edgeDockItem = new WinForms.ToolStripMenuItem(LocalizationService.T("TrayShowEdgeDock"))
        {
            Checked = edgeDockVisible,
            CheckOnClick = true
        };
        _edgeDockItem.Click += (_, _) => ToggleEdgeDockRequested?.Invoke(_edgeDockItem.Checked);

        _autoStartItem = new WinForms.ToolStripMenuItem(LocalizationService.T("TrayAutoStart"))
        {
            Checked = autoStartEnabled,
            CheckOnClick = true
        };
        _autoStartItem.Click += (_, _) => ToggleAutoStartRequested?.Invoke(_autoStartItem.Checked);

        _exitItem = new WinForms.ToolStripMenuItem(LocalizationService.T("TrayExit"));
        _exitItem.Click += (_, _) => ExitRequested?.Invoke();

        menu.Items.Add(_showItem);
        menu.Items.Add(_widgetItem);
        menu.Items.Add(_edgeDockItem);
        menu.Items.Add(_autoStartItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(_exitItem);

        _notifyIcon = new WinForms.NotifyIcon
        {
            Icon = _trayIcon,
            Text = "NetTrafficMonitor",
            Visible = true,
            ContextMenuStrip = menu
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == WinForms.MouseButtons.Left)
                ShowMainRequested?.Invoke();
        };
        _notifyIcon.DoubleClick += (_, _) => ShowMainRequested?.Invoke();
    }

    public void RefreshLanguage()
    {
        if (_disposed) return;
        _showItem.Text = LocalizationService.T("TrayOpenMain");
        _widgetItem.Text = LocalizationService.T("TrayShowWidget");
        _edgeDockItem.Text = LocalizationService.T("TrayShowEdgeDock");
        _autoStartItem.Text = LocalizationService.T("TrayAutoStart");
        _exitItem.Text = LocalizationService.T("TrayExit");
    }

    public void ShowNotification(string title, string message, bool isWarning = false)
    {
        if (_disposed) return;
        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = message;
        _notifyIcon.BalloonTipIcon = isWarning ? WinForms.ToolTipIcon.Warning : WinForms.ToolTipIcon.Info;
        _notifyIcon.ShowBalloonTip(5000);
    }

    public void UpdateSpeed(double downloadBytesPerSec, double uploadBytesPerSec, bool inBits = false)
    {
        if (_disposed) return;
        string dl = FormatHelper.FormatSpeed(downloadBytesPerSec, inBits);
        string ul = FormatHelper.FormatSpeed(uploadBytesPerSec, inBits);
        string text = $"NetTrafficMonitor\n↓ {dl} | ↑ {ul}";
        // NotifyIcon.Text has a hard 63-character limit on Windows.
        _notifyIcon.Text = text.Length > 63 ? text[..63] : text;
    }

    public void SetWidgetChecked(bool isChecked)
    {
        if (!_disposed) _widgetItem.Checked = isChecked;
    }

    public void SetEdgeDockChecked(bool isChecked)
    {
        if (!_disposed) _edgeDockItem.Checked = isChecked;
    }

    public void SetAutoStartChecked(bool isChecked)
    {
        if (!_disposed) _autoStartItem.Checked = isChecked;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private static Icon CreateNetworkIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var bgBrush = new SolidBrush(Color.FromArgb(15, 23, 42));
            g.FillEllipse(bgBrush, 1, 1, 30, 30);

            using var borderPen = new Pen(Color.FromArgb(56, 189, 248), 2f);
            g.DrawEllipse(borderPen, 2, 2, 28, 28);

            // Down arrow (green)
            using var dlPen = new Pen(Color.FromArgb(52, 211, 153), 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(dlPen, 11, 8, 11, 22);
            g.DrawLine(dlPen, 7, 18, 11, 22);
            g.DrawLine(dlPen, 15, 18, 11, 22);

            // Up arrow (blue)
            using var ulPen = new Pen(Color.FromArgb(56, 189, 248), 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(ulPen, 21, 24, 21, 10);
            g.DrawLine(ulPen, 17, 14, 21, 10);
            g.DrawLine(ulPen, 25, 14, 21, 10);
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _trayIcon.Dispose();
    }
}
