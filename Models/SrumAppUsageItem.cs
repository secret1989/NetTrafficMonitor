using NetTrafficMonitor.Helpers;

namespace NetTrafficMonitor.Models;

/// <summary>
/// Represents historical per-application network usage loaded from Windows SRUM.
/// </summary>
public sealed class SrumAppUsageItem
{
    public string AppName { get; init; } = string.Empty;
    public string RawAppId { get; init; } = string.Empty;
    public long BytesReceived { get; init; }
    public long BytesSent { get; init; }
    public long TotalBytes => BytesReceived + BytesSent;

    public string ReceivedText => FormatHelper.FormatBytes(BytesReceived);
    public string SentText => FormatHelper.FormatBytes(BytesSent);
    public string TotalText => FormatHelper.FormatBytes(TotalBytes);
}
