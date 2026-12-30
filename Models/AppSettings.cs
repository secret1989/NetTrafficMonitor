namespace NetTrafficMonitor.Models;

public enum AppThemeMode
{
    AutoWindows = 0,
    Dark = 1,
    Light = 2,
    OceanBlue = 3,
    EmeraldNight = 4,
    CosmicPurple = 5,
    AmoledBlack = 6,
    NordicFrost = 7,
    LiquidGlass = 8
}

public enum WidgetBackgroundMode
{
    Transparent = 0,
    AutoTaskbar = 1,
    CustomColor = 2,
    ModernGlass = 3,
    CyberDark = 4,
    LiquidGlass = 5,
    DarkPill = 6
}

public enum WidgetLayoutMode
{
    TwoByTwo = 0,
    Horizontal = 1,
    Vertical = 2
}

public enum WidgetTextColorMode
{
    AutoTaskbar = 0,
    Light = 1,
    Dark = 2
}

public enum SpeedGraphStyle
{
    SmoothCurve = 0,
    EqualizerBars = 1,
    CrispLine = 2
}

public enum EdgeDockSkin
{
    MatchAppTheme = 0,
    FrostedGlass = 1,
    CyberNeon = 2,
    AuroraPurple = 3,
    CleanFrostLight = 4,
    LiquidGlass = 5
}

public sealed class AppSettings
{
    public string Language { get; set; } = "fa";
    public AppThemeMode AppTheme { get; set; } = AppThemeMode.AutoWindows;
    public bool ShowFloatingWidget { get; set; } = true;
    public bool ShowEdgeDock { get; set; } = true;
    public bool IncludeLoopback { get; set; } = false;
    public bool SpeedInBits { get; set; } = false;
    public string SelectedAdapterId { get; set; } = string.Empty;

    public bool ShowCpuInWidget { get; set; } = true;
    public bool ShowRamInWidget { get; set; } = true;
    public bool ShowTotalInWidget { get; set; } = true;
    public bool LockWidgetPosition { get; set; } = false;
    public bool ClickThroughWidget { get; set; } = false;
    public bool EnableGlobalHotkey { get; set; } = true;

    public bool ShowSpeedGraph { get; set; } = true;
    public SpeedGraphStyle GraphStyle { get; set; } = SpeedGraphStyle.SmoothCurve;
    public bool ShowPing { get; set; } = true;
    public double DailyLimitGb { get; set; } = 0;
    public double MonthlyLimitGb { get; set; } = 0;

    public bool AutoHideInFullscreen { get; set; } = true;
    public bool AlertOnDisconnect { get; set; } = true;
    public double SpikeAlertMBps { get; set; } = 0;

    public WidgetLayoutMode WidgetLayout { get; set; } = WidgetLayoutMode.TwoByTwo;
    public WidgetBackgroundMode WidgetBackground { get; set; } = WidgetBackgroundMode.AutoTaskbar;
    public WidgetTextColorMode WidgetTextColor { get; set; } = WidgetTextColorMode.AutoTaskbar;

    public double WidgetFontSize { get; set; } = 12.0;
    public double WidgetSpacing { get; set; } = 5.0;
    public double WidgetOpacity { get; set; } = 0.88;
    public string WidgetCustomBgHex { get; set; } = "#202020";

    public double? WidgetLeft { get; set; }
    public double? WidgetTop { get; set; }
    public double? EdgeDockTop { get; set; }
    public bool EdgeDockOnLeft { get; set; } = false;
    public EdgeDockSkin EdgeDockTheme { get; set; } = EdgeDockSkin.MatchAppTheme;

    public Dictionary<string, DateTime> TimedBlockExpiryUtc { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> GamingBlockedPaths { get; set; } = [];
}
