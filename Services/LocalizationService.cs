namespace NetTrafficMonitor.Services;

/// <summary>
/// Provides Persian (fa), English (en), and Kurdish Sorani (ckb) UI strings for live language switching.
/// </summary>
public static class LocalizationService
{
    public static string CurrentLanguage { get; private set; } = "fa";

    public static bool IsEnglish => string.Equals(CurrentLanguage, "en", StringComparison.OrdinalIgnoreCase);
    public static bool IsSorani => string.Equals(CurrentLanguage, "ckb", StringComparison.OrdinalIgnoreCase);

    public static void SetLanguage(string? language)
    {
        if (string.Equals(language, "en", StringComparison.OrdinalIgnoreCase))
            CurrentLanguage = "en";
        else if (string.Equals(language, "ckb", StringComparison.OrdinalIgnoreCase))
            CurrentLanguage = "ckb";
        else
            CurrentLanguage = "fa";
    }

    public static string T(string key)
    {
        if (Strings.TryGetValue(key, out var entry))
        {
            return CurrentLanguage switch
            {
                "en" => entry.En,
                "ckb" => entry.Ckb,
                _ => entry.Fa
            };
        }
        return key;
    }

    private static readonly Dictionary<string, (string Fa, string En, string Ckb)> Strings = new()
    {
        ["WindowTitle"] = ("NetTrafficMonitor — مانیتور مصرف اینترنت برنامه‌ها", "NetTrafficMonitor — Per-App Network & System Monitor", "NetTrafficMonitor — چاودێری بەکارهێنانی ئینتەرنێتی بەرنامەکان"),
        ["Subtitle"] = ("نمایش لحظه‌ای و تاریخی مصرف اینترنت به تفکیک هر برنامه", "Real-time & historical per-app network usage and system monitor", "پیشاندانی ڕاستەوخۆ و مێژووی بەکارهێنانی ئینتەرنێت بۆ هەر بەرنامەیەک"),
        ["ChkFloatingWidget"] = ("ویجت شناور تسک‌بار", "Taskbar Floating Widget", "ویجێتی سەر تاسکبار"),
        ["ChkAutoStart"] = ("اجرا با روشن شدن ویندوز", "Run at Windows Startup", "کارپێکردن لەگەڵ هەڵکردنی ویندۆز"),
        ["StatusRunning"] = ("در حال پایش لحظه‌ای (ETW)", "Live Monitoring (ETW)", "لە چاودێری ڕاستەوخۆدایە (ETW)"),
        ["StatusPaused"] = ("متوقف شده (Paused)", "Paused", "وەستێنراوە (Paused)"),
        ["StatusError"] = ("خطا در شروع پایش", "Monitoring Error", "هەڵە لە دەستپێکردنی چاودێری"),

        ["CardLiveDl"] = ("سرعت دانلود لحظه‌ای", "Live Download Speed", "خێرایی داگرتنی ڕاستەوخۆ"),
        ["CardLiveUl"] = ("سرعت آپلود لحظه‌ای", "Live Upload Speed", "خێرایی بارکردنی ڕاستەوخۆ"),
        ["CardSessionTotal"] = ("کل مصرف این نشست", "Session Total", "کۆی بەکارهێنانی ئەم دانیشتنە"),
        ["CardSystemBoot"] = ("کل ترافیک سیستم (از روشن شدن)", "System Total (Since Boot)", "کۆی ترافیکی سیستەم (لە هەڵکردنەوە)"),

        ["CardCpu"] = ("پردازنده (CPU)", "CPU Usage", "پرۆسێسەر (CPU)"),
        ["CardRam"] = ("حافظه (RAM)", "Memory (RAM)", "بیرگە (RAM)"),
        ["CardPing"] = ("پینگ (Ping)", "Ping (Latency)", "پینگ (Ping)"),
        ["CardToday"] = ("مصرف امروز", "Today's Traffic", "بەکارهێنانی ئەمڕۆ"),
        ["CardMonth"] = ("مصرف این ماه", "This Month", "بەکارهێنانی ئەم مانگە"),

        ["TabLive"] = ("مانیتور لحظه‌ای (Live)", "Live Monitor", "چاودێری ڕاستەوخۆ (Live)"),
        ["TabHistory"] = ("تاریخچه مصرف ویندوز", "Windows Usage History", "مێژووی بەکارهێنانی ویندۆز"),
        ["TabSettings"] = ("تنظیمات شخصی‌سازی", "Customization Settings", "ڕێکخستنە کەسییەکان"),

        ["SearchHint"] = ("جستجو...", "Search...", "گەڕان..."),
        ["SearchTooltip"] = ("جستجو بر اساس نام برنامه یا PID", "Search by app name or PID", "گەڕان بەپێی ناوی بەرنامە یان PID"),
        ["ChkLoopback"] = ("نمایش ترافیک داخلی (Loopback)", "Include Loopback Traffic", "پیشاندانی ترافیکی ناوخۆیی (Loopback)"),
        ["BtnPause"] = ("توقف موقت", "Pause", "وەستانی کاتی"),
        ["BtnResume"] = ("ادامه پایش", "Resume", "بەردەوامبوون"),
        ["BtnReset"] = ("ریست آمار", "Reset Stats", "سفرکردنەوەی ئامار"),
        ["BtnExportCsv"] = ("خروجی CSV", "Export CSV", "دەرکردنی CSV"),

        ["ColApp"] = ("برنامه", "Application", "بەرنامە"),
        ["ColPid"] = ("PID", "PID", "PID"),
        ["ColDlSpeed"] = ("سرعت دانلود", "Download Speed", "خێرایی داگرتن"),
        ["ColUlSpeed"] = ("سرعت آپلود", "Upload Speed", "خێرایی بارکردن"),
        ["ColTotalDl"] = ("کل دانلود", "Total Download", "کۆی داگرتن"),
        ["ColTotalUl"] = ("کل آپلود", "Total Upload", "کۆی بارکردن"),
        ["ColPath"] = ("مسیر فایل اجرایی", "Executable Path", "ڕێڕەوی فایل"),

        ["MenuViewConnections"] = ("مشاهده اتصالات فعال (IP / Port)", "View Active Connections (IP / Port)", "بینینی پەیوەندییە چالاکەکان (IP / Port)"),
        ["MenuKill"] = ("بستن برنامه (Kill Process)", "End Process (Kill)", "داخستنی بەرنامە (Kill)"),
        ["MenuOpenLoc"] = ("باز کردن محل فایل", "Open File Location", "کردنەوەی شوێنی فایل"),
        ["MenuCopyPath"] = ("کپی مسیر فایل", "Copy File Path", "کۆپیکردنی ڕێڕەوی فایل"),

        ["HistoryPrompt"] = ("برای مشاهده تاریخچه ثبت‌شده توسط ویندوز، دکمه بروزرسانی را بزنید.", "Click Refresh to load Windows SRUM network usage history.", "بۆ بینینی مێژووی تۆمارکراوی ویندۆز، دوگمەی نوێکردنەوە دابگرە."),
        ["BtnLoadHistory"] = ("بارگذاری / بروزرسانی تاریخچه", "Load / Refresh History", "بارکردن / نوێکردنەوەی مێژوو"),
        ["BtnExportHistoryCsv"] = ("خروجی CSV تاریخچه", "Export History CSV", "دەرکردنی CSV مێژوو"),
        ["HistoryLoading"] = ("در حال خواندن تاریخچه SRUM ویندوز...", "Reading Windows SRUM history...", "لە خوێندنەوەی مێژووی SRUM ویندۆزدایە..."),
        ["ColHistApp"] = ("برنامه", "Application", "بەرنامە"),
        ["ColHistRx"] = ("دریافت (دانلود)", "Received (Download)", "وەرگیراو (داگرتن)"),
        ["ColHistTx"] = ("ارسال (آپلود)", "Sent (Upload)", "نێردراو (بارکردن)"),
        ["ColHistTotal"] = ("کل مصرف", "Total Usage", "کۆی بەکارهێنان"),
        ["ColHistAppId"] = ("شناسه ویندوز (AppId)", "Windows AppId", "ناسنامەی ویندۆز (AppId)"),

        ["DailyHistoryTitle"] = ("مصرف ۳۰ روز اخیر", "Last 30 Days Usage", "بەکارهێنانی ٣٠ ڕۆژی ڕابردوو"),
        ["ColDailyDate"] = ("تاریخ", "Date", "بەروار"),
        ["ColDailyUsage"] = ("حجم مصرفی", "Data Used", "قەبارەی بەکارهاتوو"),

        ["SettingsWidgetTitle"] = ("تنظیمات ویجت شناور تسک‌بار", "Taskbar Floating Widget Settings", "ڕێکخستنی ویجێتی سەر تاسکبار"),
        ["SettingsShowWidget"] = ("نمایش ویجت شناور روی تسک‌بار", "Show floating widget on taskbar", "پیشاندانی ویجێت لەسەر تاسکبار"),
        ["SettingsShowCpu"] = ("نمایش درصد CPU در ویجت", "Show CPU % in widget", "پیشاندانی ڕێژەی CPU لە ویجێت"),
        ["SettingsShowRam"] = ("نمایش درصد RAM در ویجت", "Show RAM % in widget", "پیشاندانی ڕێژەی RAM لە ویجێت"),
        ["SettingsShowTotal"] = ("نمایش کل ترافیک مصرفی (امروز) در ویجت", "Show total traffic (Today) in widget", "پیشاندانی کۆی بەکارهێنانی ئەمڕۆ لە ویجێت"),
        ["SettingsLockPos"] = ("قفل کردن موقعیت ویجت (جلوگیری از جابجایی تصادفی)", "Lock widget position (prevent accidental drag)", "قفڵکردنی شوێنی ویجێت"),
        ["SettingsClickThrough"] = ("عبور کلیک موس از روی ویجت (Click-Through)", "Click-through widget (mouse passes through)", "تێپەڕبوونی کلیکی ماوس لە ویجێت (Click-Through)"),
        ["SettingsLayoutLabel"] = ("چیدمان نمایش", "Widget Layout", "شێوازی پیشاندان"),
        ["LayoutTwoByTwo"] = ("دو ردیفه فشرده (دوتا دوتا روی هم)", "Compact 2×2 (Stacked Pairs)", "دوو ڕیزی پەستێنراو (جووت جووت لەسەر یەک)"),
        ["LayoutHorizontal"] = ("افقی (همه کنار هم)", "Horizontal (All in One Row)", "ئاسۆیی (هەموویان لە تەنیشت یەک)"),
        ["LayoutVertical"] = ("عمودی (همه زیر هم)", "Vertical (All Stacked)", "ستوونی (هەموویان لە ژێر یەک)"),

        ["SettingsBgLabel"] = ("حالت پس‌زمینه و پوسته ویجت", "Widget Background & Skin", "پاشبنەما و پێستی ویجێت"),
        ["BgTransparent"] = ("بدون پس‌زمینه (کاملاً شفاف)", "Transparent (No Background)", "بێ پاشبنەما (تەواو ڕوون)"),
        ["BgAutoTaskbar"] = ("هماهنگ خودکار با رنگ تسک‌بار", "Auto-Match Taskbar Theme", "گونجاندنی خۆکار لەگەڵ تاسکبار"),
        ["BgCustom"] = ("رنگ دلخواه", "Custom Color", "ڕەنگی دڵخواز"),
        ["BgModernGlass"] = ("شیشه‌ای مدرن (Modern Glass)", "Modern Glass", "شووشەیی مۆدێرن (Modern Glass)"),
        ["BgCyberDark"] = ("سایبری تیره (Cyber Dark)", "Cyber Dark", "سایبەری تاریک (Cyber Dark)"),
        ["BgLiquidGlass"] = ("شیشه مایع اپل (Liquid Glass)", "Apple Liquid Glass", "شووشەی شل (Liquid Glass)"),
        ["CustomHexLabel"] = ("کد رنگ پس‌زمینه (Hex)", "Background Color (Hex)", "کۆدی ڕەنگی پاشبنەما (Hex)"),
        ["ColorDark"] = ("تیره", "Dark", "تاریک"),
        ["ColorNavy"] = ("سرمه‌ای", "Navy", "شینی تۆخ"),
        ["ColorBlue"] = ("آبی", "Blue", "شین"),
        ["ColorLight"] = ("روشن", "Light", "ڕووناک"),

        ["SettingsTextColorLabel"] = ("رنگ متن و اعداد ویجت", "Widget Text Color", "ڕەنگی دەق و ژمارەکانی ویجێت"),
        ["TextAuto"] = ("خودکار (هماهنگ با تم تسک‌بار)", "Auto (Match Taskbar)", "خۆکار (گونجاو لەگەڵ تاسکبار)"),
        ["TextLight"] = ("روشن (سفید)", "Light (White)", "ڕووناک (سپی)"),
        ["TextDark"] = ("تیره (مشکی)", "Dark (Black)", "تاریک (ڕەش)"),

        ["SettingsFontSize"] = ("اندازه فونت ویجت", "Widget Font Size", "قەبارەی فۆنتی ویجێت"),
        ["SettingsSpacing"] = ("فاصله بین بخش‌ها", "Item Spacing", "ماوەی نێوان بەشەکان"),
        ["SettingsOpacity"] = ("شفافیت پس‌زمینه (در حالت رنگی/خودکار)", "Background Opacity", "ڕوونی پاشبنەما"),
        ["BtnResetWidgetPos"] = ("بازگردانی موقعیت ویجت به گوشه تسک‌بار", "Reset Widget Position", "گەڕاندنەوەی شوێنی ویجێت بۆ گۆشەی تاسکبار"),

        ["SettingsGeneralTitle"] = ("تنظیمات عمومی و اجرا", "General & Startup Settings", "ڕێکخستنە گشتییەکان و کارپێکردن"),
        ["SettingsLanguageLabel"] = ("زبان برنامه / Language", "Language / زبان برنامه", "زمان / Language"),
        ["SettingsThemeLabel"] = ("تم برنامه", "App Theme", "ڕووکاری بەرنامە"),
        ["ThemeAuto"] = ("خودکار (هماهنگ با تم ویندوز)", "Auto (Match Windows Theme)", "خۆکار (گونجاو لەگەڵ ویندۆز)"),
        ["ThemeDark"] = ("سرمه‌ای مدرن (Midnight Slate)", "Midnight Slate (Dark)", "شینی مۆدێرن (Midnight Slate)"),
        ["ThemeLight"] = ("روشن مینیمال (Clean Light)", "Clean Light", "ڕووناک (Clean Light)"),
        ["ThemeOcean"] = ("اقیانوسی (Ocean Blue)", "Ocean Blue", "زەریایی (Ocean Blue)"),
        ["ThemeEmerald"] = ("زمردی تیره (Emerald Night)", "Emerald Night", "زومرودی تاریک (Emerald Night)"),
        ["ThemePurple"] = ("بنفش کهکشانی (Cosmic Purple)", "Cosmic Purple", "مۆری گەردوونی (Cosmic Purple)"),
        ["ThemeAmoled"] = ("مشکی خالص (AMOLED Black)", "AMOLED Pure Black", "ڕەشی تەواو (AMOLED Black)"),
        ["ThemeNordic"] = ("نوردیک (Nordic Frost)", "Nordic Frost", "نۆردیک (Nordic Frost)"),
        ["ThemeLiquidGlass"] = ("شیشه مایع اپل (Liquid Glass)", "Apple Liquid Glass", "شووشەی شل (Liquid Glass)"),
        ["SettingsAdapterLabel"] = ("کارت شبکه برای آمار سیستم", "Network Adapter for System Stats", "کارتی تۆڕ بۆ ئاماری سیستەم"),
        ["AllAdapters"] = ("همه کارت‌های شبکه فعال (پیش‌فرض)", "All Active Adapters (Default)", "هەموو کارتە چالاکەکان (بنەڕەت)"),
        ["SettingsAutoStart"] = ("اجرا هنگام روشن شدن ویندوز (در پس‌زمینه و تسک‌بار)", "Run at Windows startup (minimized to tray & widget)", "کارپێکردن لەگەڵ هەڵکردنی ویندۆز"),
        ["SettingsLoopback"] = ("محاسبه ترافیک داخلی سیستم (Loopback / 127.0.0.1)", "Include internal loopback traffic (127.0.0.1)", "هەژمارکردنی ترافیکی ناوخۆیی (Loopback)"),
        ["SettingsSpeedBits"] = ("نمایش واحد سرعت بر حسب بیت (Mbps / Kbps)", "Show speed in bits (Mbps / Kbps)", "پیشاندانی خێرایی بە بیت (Mbps / Kbps)"),
        ["SettingsShowGraph"] = ("نمایش نمودار زنده سرعت در پنجره اصلی", "Show live speed graph in main window", "پیشاندانی هێڵکاری ڕاستەوخۆی خێرایی"),
        ["SettingsGraphStyleLabel"] = ("مدل نمایش نمودار سرعت", "Speed Graph Style", "شێوازی هێڵکاری خێرایی"),
        ["GraphStyleSmooth"] = ("منحنی نرم مدرن (Smooth Curve)", "Smooth Neon Curve", "چەماوەی نەرم (Smooth Curve)"),
        ["GraphStyleBars"] = ("میله‌ای مدرن (Equalizer Bars)", "Modern Equalizer Bars", "ستوونی مۆدێرن (Equalizer Bars)"),
        ["GraphStyleLine"] = ("خطی کلاسیک (Crisp Line)", "Crisp Classic Line", "هێڵی کلاسیک (Crisp Line)"),
        ["SettingsShowPing"] = ("نمایش پینگ لحظه‌ای اینترنت", "Show live internet ping", "پیشاندانی پینگی ڕاستەوخۆی ئینتەرنێت"),
        ["SettingsHotkey"] = ("کلید میانبر سراسری (Ctrl+Alt+N برای نمایش/مخفی)", "Global Hotkey (Ctrl+Alt+N to toggle window)", "قەدبڕی گشتی (Ctrl+Alt+N بۆ کردنەوە/شاردنەوە)"),
        ["SettingsDailyLimit"] = ("هشدار سقف مصرف روزانه (GB - صفر = غیرفعال)", "Daily data limit alert (GB, 0 = off)", "ئاگادارکەرەوەی سنووری ڕۆژانە (GB)"),
        ["SettingsMonthlyLimit"] = ("هشدار سقف مصرف ماهانه (GB - صفر = غیرفعال)", "Monthly data limit alert (GB, 0 = off)", "ئاگادارکەرەوەی سنووری مانگانە (GB)"),
        ["SettingsInfoNote"] = ("تغییرات و موقعیت ویجت به‌صورت خودکار ذخیره می‌شوند", "Changes and widget position are saved automatically.", "گۆڕانکارییەکان و شوێنی ویجێت بە شێوەی خۆکار پاشەکەوت دەبن"),
        ["BtnInstallWindows"] = ("نصب در ویندوز (Start Menu و Installed Apps)", "Install to Windows (Start Menu & Installed Apps)", "دامەزراندن لە ویندۆز (Start Menu و Installed Apps)"),
        ["BtnInstallDone"] = ("نصب شده در ویندوز ✓ (بروزرسانی نصب)", "Installed in Windows ✓ (Update Install)", "لە ویندۆز دامەزراوە ✓ (نوێکردنەوە)"),
        ["BtnResetDaily"] = ("صفر کردن آمار مصرف امروز و این ماه", "Reset Today & Monthly Traffic Stats", "سفرکردنەوەی ئاماری ئەمڕۆ و ئەم مانگە"),
        ["BtnResetAll"] = ("بازگردانی تمام تنظیمات به حالت پیش‌فرض", "Reset All Settings to Default", "گەڕاندنەوەی هەموو ڕێکخستنەکان بۆ بنەڕەت"),

        ["FooterDefault"] = ("کلیک راست روی هر برنامه برای بستن پروسه یا باز کردن مسیر فایل.", "Right-click any process to end it or open its file location.", "کلیکی ڕاست لەسەر هەر بەرنامەیەک بکە بۆ داخستن یان کردنەوەی شوێنی فایل."),

        ["TrayOpenMain"] = ("باز کردن پنجره اصلی", "Open Main Window", "کردنەوەی پەنجەرەی سەرەکی"),
        ["TrayShowWidget"] = ("نمایش ویجت شناور سرعت", "Show Floating Widget", "پیشاندانی ویجێتی خێرایی"),
        ["TrayAutoStart"] = ("اجرا هنگام روشن شدن ویندوز", "Run at Windows Startup", "کارپێکردن لەگەڵ ویندۆز"),
        ["TrayExit"] = ("خروج کامل", "Exit", "دەرچوونی تەواو"),

        ["WidgetTooltip"] = ("دوبار کلیک: باز کردن پنجره اصلی | کلیک راست: منو", "Double-click: Open Main Window | Right-click: Menu", "دوو کلیک: کردنەوەی پەنجەرەی سەرەکی | کلیکی ڕاست: لیست"),
        ["WidgetLockPos"] = ("قفل کردن موقعیت ویجت", "Lock Widget Position", "قفڵکردنی شوێنی ویجێت"),
        ["WidgetMenuSkin"] = ("پوسته ویجت", "Widget Skin", "پێستی ویجێت"),
        ["WidgetMenuAppTheme"] = ("تم برنامه", "App Theme", "ڕووکاری بەرنامە"),
        ["MenuSkinTransparent"] = ("شفاف (بدون پس‌زمینه)", "Transparent", "ڕوون (بێ پاشبنەما)"),
        ["MenuSkinAuto"] = ("هماهنگ با تسک‌بار", "Auto Taskbar", "گونجاو لەگەڵ تاسکبار"),
        ["MenuSkinGlass"] = ("شیشه‌ای مدرن", "Modern Glass", "شووشەیی مۆدێرن"),
        ["MenuSkinCyber"] = ("سایبری تیره", "Cyber Dark", "سایبەری تاریک"),
        ["MenuSkinLiquidGlass"] = ("شیشه مایع (Liquid Glass)", "Liquid Glass", "شووشەی شل (Liquid Glass)"),
        ["MenuSkinCustom"] = ("رنگ دلخواه", "Custom Color", "ڕەنگی دڵخواز"),
        ["MenuThemeAuto"] = ("خودکار (تم ویندوز)", "Auto (Windows)", "خۆکار (ویندۆز)"),
        ["MenuThemeDark"] = ("سرمه‌ای مدرن", "Midnight Slate", "شینی مۆدێرن"),
        ["MenuThemeLight"] = ("روشن مینیمال", "Clean Light", "ڕووناک"),
        ["MenuThemeOcean"] = ("اقیانوسی", "Ocean Blue", "زەریایی"),
        ["MenuThemeEmerald"] = ("زمردی تیره", "Emerald Night", "زومرودی تاریک"),
        ["MenuThemePurple"] = ("بنفش کهکشانی", "Cosmic Purple", "مۆری گەردوونی"),
        ["MenuThemeAmoled"] = ("مشکی خالص", "AMOLED Black", "ڕەشی تەواو"),
        ["MenuThemeNordic"] = ("نوردیک", "Nordic Frost", "نۆردیک"),
        ["MenuThemeLiquidGlass"] = ("شیشه مایع (Liquid Glass)", "Liquid Glass", "شووشەی شل (Liquid Glass)"),
        ["WidgetHide"] = ("مخفی کردن ویجت", "Hide Widget", "شاردنەوەی ویجێت"),

        ["ErrorTitle"] = ("خطا", "Error", "هەڵە"),
        ["InfoTitle"] = ("اطلاع", "Information", "زانیاری"),
        ["ConfirmKillTitle"] = ("تایید بستن برنامه", "Confirm End Process", "دڵنیابوون لە داخستنی بەرنامە"),
        ["ConfirmKillMsg"] = ("آیا مطمئن هستید که می‌خواهید برنامه '{0}' (PID: {1}) را ببندید؟", "Are you sure you want to end '{0}' (PID: {1})?", "دڵنیایت دەتەوێت بەرنامەی '{0}' (PID: {1}) دابخەیت؟"),
        ["KillErrorMsg"] = ("امکان بستن برنامه وجود نداشت:\n{0}", "Could not end process:\n{0}", "نەتوانرا بەرنامەکە دابخرێت:\n{0}"),
        ["ProcessKilledMsg"] = ("پروسه {0} (PID: {1}) بسته شد.", "Process {0} (PID: {1}) was terminated.", "بەرنامەی {0} (PID: {1}) داخرا."),
        ["NoPathMsg"] = ("مسیر فایل اجرایی برای این پروسه در دسترس نیست.", "Executable path is not available for this process.", "ڕێڕەوی فایل بۆ ئەم بەرنامەیە بەردەست نییە."),
        ["PathCopiedMsg"] = ("مسیر کپی شد: {0}", "Path copied: {0}", "ڕێڕەو کۆپی کرا: {0}"),
        ["CsvSavedMsg"] = ("فایل CSV با موفقیت ذخیره شد: {0}", "CSV saved successfully: {0}", "فایلی CSV بە سەرکەوتوویی پاشەکەوت کرا: {0}"),
        ["AutoStartOnMsg"] = ("شروع خودکار با ویندوز فعال شد (اجرا در پس‌زمینه و تسک‌بار بدون نیاز به تایید UAC).", "Auto-start enabled (runs minimized to tray & widget without UAC prompt).", "کارپێکردنی خۆکار لەگەڵ ویندۆز چالاک کرا."),
        ["AutoStartOffMsg"] = ("شروع خودکار با ویندوز غیرفعال شد.", "Auto-start disabled.", "کارپێکردنی خۆکار لەگەڵ ویندۆز ناچالاک کرا."),
        ["AutoStartErrMsg"] = ("خطا در تغییر تنظیمات شروع خودکار ویندوز:\n{0}", "Failed to update Windows startup settings:\n{0}", "هەڵە لە گۆڕینی ڕێکخستنی کارپێکردنی خۆکار:\n{0}"),
        ["WidgetPosResetMsg"] = ("موقعیت ویجت به گوشه تسک‌بار بازگردانده شد.", "Widget position reset to taskbar corner.", "شوێنی ویجێت گەڕێندرایەوە گۆشەی تاسکبار."),
        ["SettingsResetMsg"] = ("تمام تنظیمات شخصی‌سازی به حالت پیش‌فرض بازگردانده شد.", "All customization settings were reset to default.", "هەموو ڕێکخستنەکان گەڕێندرانەوە بۆ باری بنەڕەت."),
        ["ConfirmResetDailyTitle"] = ("تایید صفر کردن آمار", "Confirm Reset Traffic Stats", "دڵنیابوون لە سفرکردنەوەی ئامار"),
        ["ConfirmResetDailyMsg"] = ("آیا مطمئن هستید که می‌خواهید آمار ثبت‌شدهٔ مصرف امروز و این ماه را صفر کنید؟", "Are you sure you want to clear recorded today and monthly traffic stats?", "دڵنیایت دەتەوێت ئاماری ئەمڕۆ و ئەم مانگە سفر بکەیتەوە؟"),
        ["DailyResetDoneMsg"] = ("آمار مصرف امروز و این ماه صفر شد.", "Today and monthly traffic stats were reset.", "ئاماری ئەمڕۆ و ئەم مانگە سفر کرایەوە."),
        ["HistoryLoadedMsg"] = ("تعداد {0} برنامه از تاریخچه ویندوز بارگذاری شد.", "Loaded {0} applications from Windows SRUM history.", "{0} بەرنامە لە مێژووی ویندۆز بارکرا."),
        ["HistoryErrorMsg"] = ("خطا: {0}", "Error: {0}", "هەڵە: {0}"),
        ["WinMinTip"] = ("کوچک کردن پنجره", "Minimize", "بچووککردنەوەی پەنجەرە"),
        ["WinMaxTip"] = ("تمام‌صفحه / بازگردانی", "Maximize / Restore", "پڕکردنی شاشە / گەڕاندنەوە"),
        ["WinCloseTip"] = ("انتقال به کنار ساعت (System Tray)", "Minimize to Tray", "ناردن بۆ تەنیشت کاتژمێر (Tray)"),
        ["CriticalProcessMsg"] = ("بستن پروسه حیاتی سیستم یا خود برنامه مجاز نیست.", "Ending critical system processes or this app is blocked.", "داخستنی بەرنامە سەرەکییەکانی سیستەم یان ئەم بەرنامەیە ڕێگەپێدراو نییە."),
        ["FileSaveErrMsg"] = ("خطا در ذخیره فایل:\n{0}", "Failed to save file:\n{0}", "هەڵە لە پاشەکەوتکردنی فایل:\n{0}"),
        ["ClipboardErrMsg"] = ("امکان دسترسی به کلیپ‌بورد وجود نداشت:\n{0}", "Could not access clipboard:\n{0}", "نەتوانرا دەست بە کلیپبۆرد بگات:\n{0}"),
        ["DisconnectedAdapter"] = ("(قطع شده)", "(Disconnected)", "(پچڕاوە)"),

        ["GraphTitle"] = ("نمودار زنده سرعت (۶۰ ثانیه اخیر)", "Live Speed Graph (Last 60s)", "هێڵکاری ڕاستەوخۆی خێرایی (٦٠ چرکەی ڕابردوو)"),
        ["GraphDlBadge"] = ("↓ دانلود", "↓ DL", "↓ داگرتن"),
        ["GraphUlBadge"] = ("↑ آپلود", "↑ UL", "↑ بارکردن"),
        ["PingOffline"] = ("قطع", "Offline", "پچڕاوە"),
        ["InstallSuccessMsg"] = ("برنامه با موفقیت در Program Files نصب و در Start Menu و لیست برنامه‌های نصب‌شده ویندوز ثبت شد.", "Installed to Program Files and registered in Start Menu & Windows Installed Apps.", "بەرنامە بە سەرکەوتوویی لە Program Files دامەزرا و لە Start Menu و لیستی بەرنامەکان تۆمارکرا."),
        ["InstallErrMsg"] = ("خطا در نصب برنامه:\n{0}", "Installation failed:\n{0}", "هەڵە لە دامەزراندن:\n{0}"),
        ["LimitAlertTitle"] = ("هشدار سقف مصرف اینترنت", "Data Limit Alert", "ئاگادارکەرەوەی سنووری ئینتەرنێت"),
        ["DailyLimitReachedMsg"] = ("مصرف اینترنت امروز شما از سقف {0:0.#} GB عبور کرد!", "Today's usage has exceeded your {0:0.#} GB daily limit!", "بەکارهێنانی ئەمڕۆت لە سنووری {0:0.#} GB تێپەڕی!"),
        ["MonthlyLimitReachedMsg"] = ("مصرف اینترنت این ماه شما از سقف {0:0.#} GB عبور کرد!", "This month's usage has exceeded your {0:0.#} GB monthly limit!", "بەکارهێنانی ئەم مانگەت لە سنووری {0:0.#} GB تێپەڕی!"),

        ["ConnWindowTitle"] = ("اتصالات شبکه فعال — {0} (PID: {1})", "Active Network Connections — {0} (PID: {1})", "پەیوەندییە چالاکەکانی تۆڕ — {0} (PID: {1})"),
        ["ConnRefresh"] = ("بروزرسانی", "Refresh", "نوێکردنەوە"),
        ["ConnClose"] = ("بستن", "Close", "داخستن"),
        ["ColProto"] = ("پروتکل", "Protocol", "پرۆتۆکۆڵ"),
        ["ColLocal"] = ("آدرس محلی", "Local Address", "ناونیشانی ناوخۆیی"),
        ["ColRemote"] = ("آدرس مقصد (Remote IP)", "Remote Address", "ناونیشانی مەبەست (Remote IP)"),
        ["ColState"] = ("وضعیت", "State", "دۆخ"),
        ["ConnCount"] = ("تعداد اتصالات فعال: {0}", "Active connections: {0}", "ژمارەی پەیوەندییە چالاکەکان: {0}"),

        ["SettingsShowEdgeDock"] = ("ویجت کشویی لبه راست دسکتاپ (شبیه PC Manager)", "Desktop right-edge slide-out dock (PC Manager style)", "ویجێتی خلیسکاوی لێواری ڕاستی شاشە (وەک PC Manager)"),
        ["SettingsEdgeDockSkinLabel"] = ("تم و پوسته پنل کشویی کناری", "Side Edge Dock Skin", "ڕووکاری پانێڵی لێواری شاشە"),
        ["EdgeSkinAuto"] = ("هماهنگ با تم برنامه (پیش‌فرض)", "Match App Theme (Default)", "گونجاو لەگەڵ ڕووکاری بەرنامە"),
        ["EdgeSkinGlass"] = ("شیشه‌ای مدرن (Frosted Glass)", "Frosted Glass", "شووشەیی مۆدێرن (Frosted Glass)"),
        ["EdgeSkinCyber"] = ("سایبری نئون (Cyber Neon)", "Cyber Neon", "سایبەری نیۆن (Cyber Neon)"),
        ["EdgeSkinAurora"] = ("شفق بنفش (Aurora Purple)", "Aurora Purple", "شەفەقی مۆر (Aurora Purple)"),
        ["EdgeSkinLight"] = ("روشن برفی (Clean Frost Light)", "Clean Frost Light", "ڕووناکی بەفری (Clean Frost Light)"),
        ["EdgeSkinLiquidGlass"] = ("شیشه مایع اپل (Liquid Glass)", "Apple Liquid Glass", "شووشەی شل (Liquid Glass)"),
        ["TrayShowEdgeDock"] = ("ویجت کشویی لبه راست صفحه", "Show Right-Edge Dock", "پیشاندانی ویجێتی لێواری ڕاست"),
        ["EdgeTopApps"] = ("پرمصرف‌ترین برنامه‌های لحظه‌ای", "Top Active Apps", "بەکارهێنەرترین بەرنامەکان"),
        ["EdgeNoActive"] = ("ترافیک فعالی در لحظه نیست", "No active traffic right now", "ترافیکی چالاک نییە"),
        ["EdgePinTip"] = ("پین کردن پنل (باز بماند)", "Pin panel open", "پینکردنی پانێڵ"),
        ["EdgeDiskLabel"] = ("دیسک", "Disk", "دیسک"),
        ["EdgeBatteryLabel"] = ("باتری", "Battery", "پاتری"),

        ["SettingsAutoHideFullscreen"] = ("مخفی کردن خودکار ویجت‌ها در حالت تمام‌صفحه (بازی / ویدیو)", "Auto-hide widgets in Fullscreen / Gaming mode", "شاردنەوەی خۆکاری ویجێتەکان لە دۆخی شاشەی تەواو (یاری/ڤیدیۆ)"),
        ["SettingsAlertDisconnect"] = ("اعلان قطع و وصل شدن اینترنت", "Notify on internet disconnect / reconnect", "ئاگادارکردنەوە لە پچڕان و پەیوەستبوونەوەی ئینتەرنێت"),
        ["SettingsSpikeAlert"] = ("هشدار مصرف ناگهانی پس‌زمینه (MB/s - صفر = غیرفعال)", "Background bandwidth spike alert (MB/s, 0 = off)", "ئاگادارکەرەوەی خێرایی ناپەسەندی پاشبنەما (MB/s - سفر = ناچالاک)"),
        ["BtnCheckUpdate"] = ("بررسی بروزرسانی", "Check for Updates", "پشکنینی نوێکردنەوە"),
        ["UpdateAvailableTitle"] = ("نسخه جدید در دسترس است", "Update Available", "وەشانی نوێ بەردەستە"),
        ["UpdateAvailableMsg"] = ("نسخه جدید {0} منتشر شده است! برای دانلود صفحه گیت‌هاب باز شود؟", "New version {0} is available! Open GitHub Releases to download?", "وەشانی نوێی {0} بڵاوبووەتەوە! پەڕەی گیتهاب بکرێتەوە بۆ داگرتن؟"),
        ["UpdateAutoPromptMsg"] = ("نسخه جدید {0} منتشر شده است!\nآیا می‌خواهید همین الان به‌صورت خودکار دانلود، نصب و برنامه مجدداً اجرا شود؟", "New version {0} is available!\nDownload, install, and restart automatically now?", "وەشانی نوێی {0} بڵاوبووەتەوە!\nدەتەوێت ئێستا بە شێوەی خۆکار دابگیرێت، دابمەزرێت و بەرنامەکە کارپێبکرێتەوە؟"),
        ["UpdateDownloadingMsg"] = ("در حال دانلود نسخه جدید... ({0}%)", "Downloading update... ({0}%)", "لە داگرتنی وەشانی نوێدایە... ({0}%)"),
        ["UpdateApplyingMsg"] = ("دانلود کامل شد! در حال جایگزینی و اجرای مجدد برنامه...", "Download complete! Applying update and restarting...", "داگرتن تەواو بوو! لە دامەزراندن و کارپێکردنەوەدایە..."),
        ["UpdateDownloadFailedMsg"] = ("خطا در دانلود خودکار ({0}).\nصفحه گیت‌هاب برای دانلود دستی باز شود؟", "Automatic download failed ({0}).\nOpen GitHub Releases to download manually?", "هەڵە لە داگرتنی خۆکار ({0}).\nپەڕەی گیتهاب بکرێتەوە بۆ داگرتنی دەستی؟"),
        ["UpdateBannerText"] = ("نسخه جدید {0} ↗", "Update {0} ↗", "نوێکردنەوە {0} ↗"),
        ["UpdateUpToDateMsg"] = ("شما از آخرین نسخه ({0}) استفاده می‌کنید.", "You are using the latest version ({0}).", "تۆ دوایین وەشان ({0}) بەکاردەهێنیت."),
        ["UpdateErrorMsg"] = ("امکان بررسی بروزرسانی وجود نداشت. اتصال اینترنت را بررسی کنید.", "Could not check for updates. Please check your internet connection.", "نەتوانرا پشکنینی نوێکردنەوە بکرێت. پەیوەندی ئینتەرنێت بپشکنە."),
        ["NetOfflineTitle"] = ("قطع شدن اینترنت", "Internet Disconnected", "ئینتەرنێت پچڕا"),
        ["NetOfflineMsg"] = ("اتصال اینترنت قطع شده است.", "Your internet connection appears to be offline.", "پەیوەندی ئینتەرنێتەکەت پچڕاوە."),
        ["NetOnlineTitle"] = ("وصل شدن اینترنت", "Internet Reconnected", "ئینتەرنێت پەیوەست بووەوە"),
        ["NetOnlineMsg"] = ("اتصال اینترنت مجدداً برقرار شد.", "Your internet connection is back online.", "پەیوەندی ئینتەرنێتەکەت گەڕایەوە."),
        ["SpikeAlertTitle"] = ("هشدار مصرف بالای اینترنت", "High Bandwidth Spike Alert", "ئاگادارکەرەوەی بەکارهێنانی بەرزی ئینتەرنێت"),
        ["SpikeAlertMsg"] = ("برنامه '{0}' در پس‌زمینه با سرعت {1} در حال مصرف اینترنت است!", "'{0}' is using {1} in the background!", "بەرنامەی '{0}' لە پاشبنەمادا بە خێرایی {1} ئینتەرنێت بەکاردەهێنێت!")
    };
}
