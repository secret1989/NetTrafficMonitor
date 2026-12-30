using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ScrollBar = System.Windows.Controls.Primitives.ScrollBar;
using System.Windows.Threading;

namespace NetTrafficMonitor;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : System.Windows.Application
{
    private const string MutexName = "Global\\NetTrafficMonitor_SingleInstance_Mutex";
    private const string ShowEventName = "Global\\NetTrafficMonitor_ShowWindow_Event";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _showEvent;
    private ManualResetEventSlim? _exitSignal;
    private MainWindow? _mainWindow;
    private bool _startupComplete;

    protected override void OnStartup(StartupEventArgs e)
    {
        RegisterGlobalExceptionHandlers();

        bool startMinimized = e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
        _instanceMutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            if (!startMinimized)
            {
                try
                {
                    using var existingEvent = EventWaitHandle.OpenExisting(ShowEventName);
                    existingEvent.Set();
                }
                catch
                {
                    // Ignore if event is not ready yet.
                }
            }
            Shutdown();
            return;
        }

        base.OnStartup(e);

        EventManager.RegisterClassHandler(
            typeof(ScrollBar),
            UIElement.PreviewMouseWheelEvent,
            new MouseWheelEventHandler(OnScrollBarPreviewMouseWheel));

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _exitSignal = new ManualResetEventSlim(false);

        _mainWindow = new MainWindow(startMinimized);
        MainWindow = _mainWindow;

        var waitHandles = new WaitHandle[] { _showEvent, _exitSignal.WaitHandle };
        var listenerThread = new Thread(() =>
        {
            while (!_exitSignal.IsSet)
            {
                try
                {
                    int idx = WaitHandle.WaitAny(waitHandles);
                    if (idx == 0 && !_exitSignal.IsSet)
                    {
                        Dispatcher.BeginInvoke(() => _mainWindow?.RestoreFromTrayExternal());
                    }
                    else
                    {
                        break;
                    }
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
            }
        })
        {
            IsBackground = true,
            Name = "SingleInstance-WakeListener"
        };
        listenerThread.Start();

        if (!startMinimized)
        {
            _mainWindow.Show();
        }
        _startupComplete = true;
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        _mainWindow?.AllowSessionExit();
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _exitSignal?.Set();
        _showEvent?.Dispose();
        _showEvent = null;
        _exitSignal?.Dispose();
        _exitSignal = null;

        if (_instanceMutex != null)
        {
            try { _instanceMutex.ReleaseMutex(); } catch { }
            _instanceMutex.Dispose();
            _instanceMutex = null;
        }
        base.OnExit(e);
    }

    private void RegisterGlobalExceptionHandlers()
    {
        DispatcherUnhandledException += (_, args) =>
        {
            LogUnhandledException("DispatcherUnhandledException", args.Exception);
            if (!_startupComplete)
            {
                System.Windows.MessageBox.Show(
                    $"NetTrafficMonitor failed to start and will exit.\n\n{args.Exception.Message}\n\nLog: %LOCALAPPDATA%\\NetTrafficMonitor\\error.log",
                    "NetTrafficMonitor Startup Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                args.Handled = true;
                Shutdown(1);
                return;
            }
            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                LogUnhandledException("AppDomain.UnhandledException", ex);
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogUnhandledException("TaskScheduler.UnobservedTaskException", args.Exception);
            args.SetObserved();
        };
    }

    private static void OnScrollBarPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not ScrollBar sb) return;

        DependencyObject? parent = sb;
        while (parent != null && parent is not ScrollViewer)
        {
            parent = VisualTreeHelper.GetParent(parent);
        }

        if (parent is not ScrollViewer sv) return;

        if (sb.Orientation == System.Windows.Controls.Orientation.Horizontal)
        {
            sv.ScrollToHorizontalOffset(sv.HorizontalOffset - e.Delta * 0.6);
            e.Handled = true;
        }
        else
        {
            sv.ScrollToVerticalOffset(sv.VerticalOffset - e.Delta * 0.6);
            e.Handled = true;
        }
    }

    public static void LogUnhandledException(string source, Exception ex)
    {
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NetTrafficMonitor");
            Directory.CreateDirectory(dir);
            string logPath = Path.Combine(dir, "error.log");
            string entry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{source}]\n{ex}\n{new string('-', 60)}\n";
            File.AppendAllText(logPath, entry);
        }
        catch
        {
            // Never throw from exception logger.
        }
    }
}
