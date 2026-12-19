using System.IO;
using System.Text.Json;

namespace NetTrafficMonitor.Services;

/// <summary>
/// Persists daily and monthly total network traffic across sessions,
/// tracking deltas per network adapter to avoid spikes when adapters connect/disconnect.
/// </summary>
public sealed class DailyTrafficService
{
    private sealed class TrafficStore
    {
        public Dictionary<string, long> DailyBytes { get; set; } = new();
        public Dictionary<string, long> WifiDailyBytes { get; set; } = new();
        public Dictionary<string, long> WiredDailyBytes { get; set; } = new();
    }

    private static readonly string StoreDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NetTrafficMonitor");

    private static readonly string StorePath = Path.Combine(StoreDir, "daily_traffic.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly object SaveGate = new();

    private readonly TrafficStore _store;
    private readonly Dictionary<string, long> _lastByAdapter = new(StringComparer.OrdinalIgnoreCase);
    private DateTime _lastSaveUtc = DateTime.UtcNow;

    public DailyTrafficService()
    {
        _store = Load();
    }

    public void ResetBaseline()
    {
        _lastByAdapter.Clear();
    }

    public void ClearHistory()
    {
        _store.DailyBytes.Clear();
        _store.WifiDailyBytes.Clear();
        _store.WiredDailyBytes.Clear();
        _lastByAdapter.Clear();
        Save();
    }

    public (long TodayBytes, long MonthBytes, long WifiTodayBytes, long WiredTodayBytes) UpdateWithType(IReadOnlyDictionary<string, (long Bytes, bool IsWifi)> adapterTotals)
    {
        long deltaSum = 0;
        long wifiDelta = 0;
        long wiredDelta = 0;

        foreach (var kvp in adapterTotals)
        {
            long current = Math.Max(0, kvp.Value.Bytes);
            if (_lastByAdapter.TryGetValue(kvp.Key, out long prev) && current >= prev)
            {
                long d = current - prev;
                deltaSum += d;
                if (kvp.Value.IsWifi) wifiDelta += d;
                else wiredDelta += d;
            }
            _lastByAdapter[kvp.Key] = current;
        }

        if (_lastByAdapter.Count > adapterTotals.Count)
        {
            var keysToRemove = _lastByAdapter.Keys.Where(k => !adapterTotals.ContainsKey(k)).ToList();
            foreach (var k in keysToRemove)
                _lastByAdapter.Remove(k);
        }

        string todayKey = DateTime.Now.ToString("yyyy-MM-dd");
        if (deltaSum > 0)
        {
            _store.DailyBytes.TryGetValue(todayKey, out long existing);
            _store.DailyBytes[todayKey] = existing + deltaSum;
        }
        if (wifiDelta > 0)
        {
            _store.WifiDailyBytes.TryGetValue(todayKey, out long wEx);
            _store.WifiDailyBytes[todayKey] = wEx + wifiDelta;
        }
        if (wiredDelta > 0)
        {
            _store.WiredDailyBytes.TryGetValue(todayKey, out long lEx);
            _store.WiredDailyBytes[todayKey] = lEx + wiredDelta;
        }

        if ((DateTime.UtcNow - _lastSaveUtc).TotalSeconds >= 15)
        {
            Save();
            _lastSaveUtc = DateTime.UtcNow;
        }

        var (today, month) = GetSummary();
        _store.WifiDailyBytes.TryGetValue(todayKey, out long wToday);
        _store.WiredDailyBytes.TryGetValue(todayKey, out long lToday);
        return (today, month, wToday, lToday);
    }

    public (long TodayBytes, long MonthBytes) Update(IReadOnlyDictionary<string, long> adapterTotals)
    {
        long deltaSum = 0;

        foreach (var kvp in adapterTotals)
        {
            long current = Math.Max(0, kvp.Value);
            if (_lastByAdapter.TryGetValue(kvp.Key, out long prev))
            {
                if (current >= prev)
                {
                    deltaSum += current - prev;
                }
            }
            _lastByAdapter[kvp.Key] = current;
        }

        // Remove disconnected adapters so reconnecting later starts from their fresh baseline.
        if (_lastByAdapter.Count > adapterTotals.Count)
        {
            var keysToRemove = _lastByAdapter.Keys.Where(k => !adapterTotals.ContainsKey(k)).ToList();
            foreach (var k in keysToRemove)
                _lastByAdapter.Remove(k);
        }

        if (deltaSum > 0)
        {
            string todayKey = DateTime.Now.ToString("yyyy-MM-dd");
            _store.DailyBytes.TryGetValue(todayKey, out long existing);
            _store.DailyBytes[todayKey] = existing + deltaSum;
        }

        if ((DateTime.UtcNow - _lastSaveUtc).TotalSeconds >= 15)
        {
            Save();
            _lastSaveUtc = DateTime.UtcNow;
        }

        return GetSummary();
    }

    public (long TodayBytes, long MonthBytes) GetSummary()
    {
        string todayKey = DateTime.Now.ToString("yyyy-MM-dd");
        string monthPrefix = DateTime.Now.ToString("yyyy-MM-");

        _store.DailyBytes.TryGetValue(todayKey, out long todayBytes);
        long monthBytes = 0;
        foreach (var kvp in _store.DailyBytes)
        {
            if (kvp.Key.StartsWith(monthPrefix, StringComparison.Ordinal))
                monthBytes += kvp.Value;
        }
        return (todayBytes, monthBytes);
    }

    public List<(string Date, string BytesText, long Bytes)> GetRecentDays(int maxDays = 30)
    {
        return _store.DailyBytes
            .OrderByDescending(kvp => kvp.Key, StringComparer.Ordinal)
            .Take(maxDays)
            .Select(kvp => (kvp.Key, Helpers.FormatHelper.FormatBytes(kvp.Value), kvp.Value))
            .ToList();
    }

    public void Save()
    {
        lock (SaveGate)
        {
            try
            {
                Directory.CreateDirectory(StoreDir);
                string tmp = StorePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(_store, JsonOptions));
                File.Move(tmp, StorePath, overwrite: true);
            }
            catch
            {
                // Ignore write errors on shutdown.
            }
        }
    }

    private static TrafficStore Load()
    {
        try
        {
            if (!File.Exists(StorePath)) return new TrafficStore();
            var store = JsonSerializer.Deserialize<TrafficStore>(File.ReadAllText(StorePath), JsonOptions) ?? new TrafficStore();

            string cutoff = DateTime.Now.AddDays(-400).ToString("yyyy-MM-dd");
            foreach (var key in store.DailyBytes.Keys.Where(k => string.CompareOrdinal(k, cutoff) < 0).ToList())
                store.DailyBytes.Remove(key);

            return store;
        }
        catch
        {
            return new TrafficStore();
        }
    }
}
