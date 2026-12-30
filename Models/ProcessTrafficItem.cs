using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using NetTrafficMonitor.Helpers;

namespace NetTrafficMonitor.Models;

/// <summary>
/// Represents live and cumulative network traffic statistics for a single OS process.
/// </summary>
public sealed class ProcessTrafficItem : INotifyPropertyChanged
{
    private string _processName = string.Empty;
    private string _executablePath = string.Empty;
    private ImageSource? _icon;
    private double _downloadBytesPerSec;
    private double _uploadBytesPerSec;
    private long _totalDownloadBytes;
    private long _totalUploadBytes;
    private bool _isActive;
    private bool _speedInBits;
    private bool _isBlocked;

    public int ProcessId { get; init; }

    public string ProcessName
    {
        get => _processName;
        set { if (_processName != value) { _processName = value; OnPropertyChanged(); } }
    }

    public string ExecutablePath
    {
        get => _executablePath;
        set { if (_executablePath != value) { _executablePath = value; OnPropertyChanged(); } }
    }

    public ImageSource? Icon
    {
        get => _icon;
        set { if (_icon != value) { _icon = value; OnPropertyChanged(); } }
    }

    public double DownloadBytesPerSec
    {
        get => _downloadBytesPerSec;
        set
        {
            if (Math.Abs(_downloadBytesPerSec - value) > 0.01)
            {
                _downloadBytesPerSec = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DownloadSpeedText));
            }
        }
    }

    public double UploadBytesPerSec
    {
        get => _uploadBytesPerSec;
        set
        {
            if (Math.Abs(_uploadBytesPerSec - value) > 0.01)
            {
                _uploadBytesPerSec = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(UploadSpeedText));
            }
        }
    }

    public long TotalDownloadBytes
    {
        get => _totalDownloadBytes;
        set
        {
            if (_totalDownloadBytes != value)
            {
                _totalDownloadBytes = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TotalDownloadText));
                OnPropertyChanged(nameof(TotalCombinedBytes));
                OnPropertyChanged(nameof(TotalCombinedText));
            }
        }
    }

    public long TotalUploadBytes
    {
        get => _totalUploadBytes;
        set
        {
            if (_totalUploadBytes != value)
            {
                _totalUploadBytes = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TotalUploadText));
                OnPropertyChanged(nameof(TotalCombinedBytes));
                OnPropertyChanged(nameof(TotalCombinedText));
            }
        }
    }

    public bool IsActive
    {
        get => _isActive;
        set { if (_isActive != value) { _isActive = value; OnPropertyChanged(); } }
    }

    public bool IsBlocked
    {
        get => _isBlocked;
        set { if (_isBlocked != value) { _isBlocked = value; OnPropertyChanged(); } }
    }

    public bool SpeedInBits
    {
        get => _speedInBits;
        set
        {
            if (_speedInBits != value)
            {
                _speedInBits = value;
                OnPropertyChanged(nameof(DownloadSpeedText));
                OnPropertyChanged(nameof(UploadSpeedText));
            }
        }
    }

    public long TotalCombinedBytes => _totalDownloadBytes + _totalUploadBytes;
    public string DownloadSpeedText => FormatHelper.FormatSpeed(_downloadBytesPerSec, _speedInBits);
    public string UploadSpeedText => FormatHelper.FormatSpeed(_uploadBytesPerSec, _speedInBits);
    public string TotalDownloadText => FormatHelper.FormatBytes(_totalDownloadBytes);
    public string TotalUploadText => FormatHelper.FormatBytes(_totalUploadBytes);
    public string TotalCombinedText => FormatHelper.FormatBytes(TotalCombinedBytes);

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
