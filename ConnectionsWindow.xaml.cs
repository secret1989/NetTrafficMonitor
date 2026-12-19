using System.Windows;
using System.Windows.Threading;
using NetTrafficMonitor.Services;

namespace NetTrafficMonitor;

public partial class ConnectionsWindow : Window
{
    private readonly int _pid;
    private readonly string _processName;
    private readonly DispatcherTimer _refreshTimer;

    public ConnectionsWindow(int pid, string processName)
    {
        _pid = pid;
        _processName = processName;
        InitializeComponent();

        Title = string.Format(LocalizationService.T("ConnWindowTitle"), processName, pid);
        TxtConnHeader.Text = Title;
        BtnRefreshConn.Content = LocalizationService.T("ConnRefresh");
        BtnCloseConn.Content = LocalizationService.T("ConnClose");
        ColProto.Header = LocalizationService.T("ColProto");
        ColLocal.Header = LocalizationService.T("ColLocal");
        ColRemote.Header = LocalizationService.T("ColRemote");
        ColState.Header = LocalizationService.T("ColState");

        LoadConnections();

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _refreshTimer.Tick += (_, _) => LoadConnections();
        _refreshTimer.Start();
        Closed += (_, _) => _refreshTimer.Stop();
    }

    private void LoadConnections()
    {
        var items = ConnectionScannerService.GetConnectionsForPid(_pid);
        GridConnections.ItemsSource = items;
        TxtConnCount.Text = string.Format(LocalizationService.T("ConnCount"), items.Count);
    }

    private void BtnRefreshConn_Click(object sender, RoutedEventArgs e) => LoadConnections();
    private void BtnCloseConn_Click(object sender, RoutedEventArgs e) => Close();
}
