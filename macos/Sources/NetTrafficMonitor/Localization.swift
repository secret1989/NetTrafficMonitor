import Foundation

enum L10n {
    private static let table: [String: (fa: String, en: String, ckb: String)] = [
        "AppSubtitle": ("نمایش لحظه‌ای و تاریخی مصرف اینترنت به تفکیک هر برنامه", "Real-time & historical per-app network & system monitor", "پیشاندانی ڕاستەوخۆ و مێژووی بەکارهێنانی ئینتەرنێت بۆ هەر بەرنامەیەک"),
        "StatusRunning": ("در حال پایش لحظه‌ای", "Live Monitoring", "لە چاودێری ڕاستەوخۆدایە"),
        "StatusPaused": ("متوقف شده (Paused)", "Paused", "وەستێنراوە"),

        "CardLiveDl": ("سرعت دانلود لحظه‌ای", "Live Download", "خێرایی داگرتن"),
        "CardLiveUl": ("سرعت آپلود لحظه‌ای", "Live Upload", "خێرایی بارکردن"),
        "CardSession": ("کل مصرف این نشست", "Session Total", "کۆی ئەم دانیشتنە"),
        "CardSystem": ("کل ترافیک سیستم", "System Total", "کۆی ترافیکی سیستەم"),

        "CardCpu": ("پردازنده (CPU)", "CPU", "پرۆسێسەر (CPU)"),
        "CardRam": ("حافظه (RAM)", "RAM", "بیرگە (RAM)"),
        "CardPing": ("پینگ (Ping)", "Ping", "پینگ (Ping)"),
        "CardToday": ("مصرف امروز", "Today", "بەکارهێنانی ئەمڕۆ"),
        "CardMonth": ("مصرف این ماه", "This Month", "ئەم مانگە"),
        "PingOffline": ("قطع", "Offline", "پچڕاوە"),

        "GraphTitle": ("نمودار زنده سرعت (۶۰ ثانیه اخیر)", "Live Speed Graph (Last 60s)", "هێڵکاری ڕاستەوخۆی خێرایی (٦٠ چرکە)"),
        "GraphDl": ("↓ دانلود", "↓ DL", "↓ داگرتن"),
        "GraphUl": ("↑ آپلود", "↑ UL", "↑ بارکردن"),

        "TabLive": ("مانیتور لحظه‌ای", "Live Monitor", "چاودێری ڕاستەوخۆ"),
        "TabHistory": ("تاریخچه مصرف", "Usage History", "مێژووی بەکارهێنان"),
        "TabSettings": ("تنظیمات شخصی‌سازی", "Settings", "ڕێکخستنەکان"),

        "BtnPause": ("توقف موقت", "Pause", "وەستانی کاتی"),
        "BtnResume": ("ادامه پایش", "Resume", "بەردەوامبوون"),
        "BtnReset": ("ریست آمار", "Reset", "سفرکردنەوە"),
        "BtnExportCsv": ("خروجی CSV", "Export CSV", "دەرکردنی CSV"),
        "SearchHint": ("جستجو...", "Search...", "گەڕان..."),

        "ColApp": ("برنامه", "Application", "بەرنامە"),
        "ColDlSpeed": ("سرعت دانلود", "DL Speed", "خێرایی داگرتن"),
        "ColUlSpeed": ("سرعت آپلود", "UL Speed", "خێرایی بارکردن"),
        "ColTotalDl": ("مجموع دانلود", "Total DL", "کۆی داگرتن"),
        "ColTotalUl": ("مجموع آپلود", "Total UL", "کۆی بارکردن"),
        "ColTotal": ("کل مصرف", "Total", "کۆی گشتی"),
        "ColPath": ("مسیر فایل", "Path", "ڕێڕەوی فایل"),

        "MenuConnections": ("مشاهده اتصالات فعال (IP / Port)", "View Active Connections", "بینینی پەیوەندییە چالاکەکان"),
        "MenuKill": ("بستن برنامه (Kill)", "End Process (Kill)", "داخستنی بەرنامە"),
        "MenuReveal": ("نمایش در Finder", "Reveal in Finder", "پیشاندان لە Finder"),
        "MenuCopyPath": ("کپی مسیر فایل", "Copy Path", "کۆپیکردنی ڕێڕەو"),

        "DailyTitle": ("مصرف ۳۰ روز اخیر", "Last 30 Days", "٣٠ ڕۆژی ڕابردوو"),
        "AppHistoryTitle": ("تاریخچه مصرف برنامه‌ها", "Per-App History", "مێژووی بەرنامەکان"),
        "ColDate": ("تاریخ", "Date", "بەروار"),
        "ColUsage": ("حجم مصرفی", "Data Used", "بەکارهاتوو"),

        "SettingsMenuBar": ("تنظیمات نوار بالا (Menu Bar)", "Menu Bar Settings", "ڕێکخستنی Menu Bar"),
        "ShowCpuBar": ("نمایش درصد CPU در نوار بالا", "Show CPU % in Menu Bar", "پیشاندانی CPU لە Menu Bar"),
        "ShowRamBar": ("نمایش درصد RAM در نوار بالا", "Show RAM % in Menu Bar", "پیشاندانی RAM لە Menu Bar"),
        "ShowTotalBar": ("نمایش کل مصرف امروز در نوار بالا", "Show Today's Total in Menu Bar", "پیشاندانی کۆی ئەمڕۆ لە Menu Bar"),
        "ShowGraph": ("نمایش نمودار زنده سرعت", "Show Live Speed Graph", "پیشاندانی هێڵکاری خێرایی"),
        "ShowPing": ("نمایش پینگ لحظه‌ای", "Show Live Ping", "پیشاندانی پینگ"),

        "SettingsGeneral": ("تنظیمات عمومی", "General Settings", "ڕێکخستنە گشتییەکان"),
        "LanguageLabel": ("زبان برنامه / Language", "Language", "زمان / Language"),
        "ThemeLabel": ("تم برنامه", "App Theme", "ڕووکاری بەرنامە"),
        "AdapterLabel": ("کارت شبکه", "Network Interface", "کارتی تۆڕ"),
        "AllAdapters": ("همه کارت‌های فیزیکی فعال", "All Active Physical Interfaces", "هەموو کارتە چالاکەکان"),
        "AutoStart": ("اجرا هنگام روشن شدن مک (LaunchAgent)", "Start at macOS Login", "کارپێکردن لەگەڵ هەڵکردنی ماک"),
        "SpeedInBits": ("نمایش سرعت بر حسب بیت (Mbps / Kbps)", "Show speed in bits (Mbps / Kbps)", "پیشاندانی خێرایی بە بیت (Mbps)"),
        "DailyLimit": ("هشدار سقف روزانه (GB)", "Daily Limit Alert (GB)", "ئاگادارکەرەوەی ڕۆژانە (GB)"),
        "MonthlyLimit": ("هشدار سقف ماهانه (GB)", "Monthly Limit Alert (GB)", "ئاگادارکەرەوەی مانگانە (GB)"),
        "BtnResetDaily": ("صفر کردن آمار امروز و ماه", "Reset Daily & Monthly Stats", "سفرکردنەوەی ئاماری ڕۆژانە"),
        "BtnResetAll": ("بازگردانی تنظیمات به پیش‌فرض", "Reset All Settings", "گەڕاندنەوە بۆ بنەڕەت"),

        "Theme0": ("خودکار (هماهنگ با macOS)", "Auto (Match macOS)", "خۆکار (گونجاو لەگەڵ ماک)"),
        "Theme1": ("سرمه‌ای مدرن (Midnight Slate)", "Midnight Slate", "شینی مۆدێرن (Midnight Slate)"),
        "Theme2": ("روشن مینیمال (Clean Light)", "Clean Light", "ڕووناک (Clean Light)"),
        "Theme3": ("اقیانوسی (Ocean Blue)", "Ocean Blue", "زەریایی (Ocean Blue)"),
        "Theme4": ("زمردی تیره (Emerald Night)", "Emerald Night", "زومرودی تاریک (Emerald Night)"),
        "Theme5": ("بنفش کهکشانی (Cosmic Purple)", "Cosmic Purple", "مۆری گەردوونی (Cosmic Purple)"),
        "Theme6": ("مشکی خالص (AMOLED Black)", "AMOLED Black", "ڕەشی تەواو (AMOLED Black)"),
        "Theme7": ("نوردیک (Nordic Frost)", "Nordic Frost", "نۆردیک (Nordic Frost)"),

        "OpenMain": ("باز کردن پنجره اصلی", "Open Main Window", "کردنەوەی پەنجەرەی سەرەکی"),
        "QuitApp": ("خروج کامل", "Quit NetTrafficMonitor", "دەرچوونی تەواو"),
        "ConnTitle": ("اتصالات فعال", "Active Connections", "پەیوەندییە چالاکەکان"),
        "Refresh": ("بروزرسانی", "Refresh", "نوێکردنەوە"),
        "Close": ("بستن", "Close", "داخستن")
    ]

    static func t(_ key: String, _ lang: AppLanguage) -> String {
        guard let row = table[key] else { return key }
        switch lang {
        case .fa: return row.fa
        case .en: return row.en
        case .ckb: return row.ckb
        }
    }
}
