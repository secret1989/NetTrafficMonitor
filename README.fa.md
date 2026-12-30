<p align="center">
  <a href="README.md">English</a> | <b>فارسی (Persian)</b>
</p>

<div dir="rtl">

# NetTrafficMonitor

[![Latest Release](https://img.shields.io/github/v/release/secret1989/NetTrafficMonitor?style=for-the-badge&color=0EA5E9)](https://github.com/secret1989/NetTrafficMonitor/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/secret1989/NetTrafficMonitor/total?style=for-the-badge&color=10B981)](https://github.com/secret1989/NetTrafficMonitor/releases/latest)
[![Platform](https://img.shields.io/badge/Platform-Windows%20%7C%20macOS%20(Universal)-0284C7?style=for-the-badge)](https://github.com/secret1989/NetTrafficMonitor/releases/latest)
[![License: MIT](https://img.shields.io/badge/License-MIT-22C55E?style=for-the-badge)](LICENSE)

<p dir="rtl">
<b>NetTrafficMonitor</b> ابزاری مدرن، رایگان و سبک برای پایش لحظه‌ای و تاریخی مصرف اینترنت به تفکیک هر برنامه و نمایش وضعیت سیستم در <b>ویندوز ۱۰ و ۱۱</b> (ساخته‌شده با WPF و .NET 8) و <b>مک</b> (نسخهٔ بومی SwiftUI) است.
</p>

![تصویر پنجره اصلی NetTrafficMonitor](docs/screenshot-main.png)

## ویدیوی معرفی برنامه

https://github.com/user-attachments/assets/8d96c318-1720-4232-811f-8ea54ca5f1aa

## دانلود

- **ویندوز ۱۰ و ۱۱ (۶۴ بیتی):** فایل آمادهٔ `NetTrafficMonitor.exe` را از **[صفحهٔ Releases](https://github.com/secret1989/NetTrafficMonitor/releases/latest)** دانلود و اجرا کنید.
- **مک (macOS 13+ — سازگار با مک‌های سری M و اینتل):** فایل `NetTrafficMonitor-macOS-Universal.zip` را از **[صفحهٔ Releases](https://github.com/secret1989/NetTrafficMonitor/releases/latest)** دانلود کنید، از حالت فشرده خارج کرده و به پوشهٔ `Applications` منتقل کنید (در اولین اجرا روی آیکون برنامه راست‌کلیک کرده و **Open** را بزنید).

## امکانات

- **قطع و وصل اینترنت برنامه‌ها (Windows Firewall):** با کلیک راست روی هر برنامه می‌توانید دسترسی اینترنت آن (ورودی و خروجی) را مسدود یا وصل کنید؛ همراه با پنل مدیریت «مسدودشده‌ها» دارای نشان قرمز (Badge)، افزودن دستی فایل `.exe` برای برنامه‌های بسته، نشانگر روشن/خاموش بودن فایروال و دکمهٔ آزادسازی همه.
- **حالت بازی (تمرکز پینگ) و قطع موقت اینترنت:** قطع موقت اینترنت برنامه‌های غیرسیستمی فعال با یک کلیک در حالت بازی، یا مسدودسازی زمان‌دار (۱۵ دقیقه، ۳۰ دقیقه یا ۱ ساعت) با شمارش معکوس و آزادسازی خودکار همراه نوتیفیکیشن.
- **پایش لحظه‌ای ترافیک هر برنامه (ETW):** نمایش زندهٔ سرعت دانلود/آپلود و کل مصرف نشست به تفکیک هر برنامه همراه با آیکون، جستجوی ذره‌بینی بازشونده، توقف موقت، ریست آمار و خروجی CSV.
- **ویجت شناور روی تسک‌بار:** چیدمان فشرده ۲×۲، افقی یا عمودی برای نمایش سرعت آپلود/دانلود، درصد CPU و RAM و کل مصرف امروز — همراه با پوسته‌های شفاف، هماهنگ با تسک‌بار، شیشه‌ای، سایبری، `Liquid Glass` و کپسول شیشه‌ای تیره **`DarkPill`** (مخصوص داک‌های گرد مثل RustyFiles)، منوی کلیک‌راست آبشاری، قفل موقعیت و حالت عبور کلیک (Click-Through).
- **ویجت کشویی لبهٔ صفحه (شبیه Microsoft PC Manager):** قابل چسبیدن به لبهٔ چپ یا راست دسکتاپ با ۶ پوستهٔ مدرن، نمایش سرعت لحظه‌ای، نوارهای CPU/RAM، دیسک، باتری لپ‌تاپ، پینگ، مصرف امروز/ماه و ۳ برنامهٔ پرمصرف لحظه‌ای (قابل جابجایی و دارای دکمهٔ Pin).
- **نمودار زندهٔ سرعت (۳ مدل تعاملی):** انتخاب بین منحنی نرم، میله‌ای (Equalizer Bars) و خطی کلاسیک با نمایش اوج سرعت (Peak)، محور مقیاس و راهنمای ماوس (Tooltip).
- **پینگ لحظه‌ای و وضعیت سخت‌افزار:** نمایش زندهٔ درصد CPU، میزان مصرف RAM و پینگ اینترنت همراه با **Jitter** و **Packet Loss**.
- **آمار روزانه، ماهانه، نمودار ۷ روزه و تاریخچهٔ ویندوز (SRUM):** ثبت مصرف امروز و این ماه (با تفکیک Wi-Fi و LAN)، نمودار میله‌ای مصرف ۷ روز اخیر، جدول ۳۰ روز اخیر و تاریخچهٔ برنامه‌های ویندوز همراه با خروجی CSV.
- **نمایش اتصالات فعال (IP و Port):** با دابل‌کلیک روی هر برنامه، تمام اتصالات فعال TCP/UDP آن نمایش داده می‌شود.
- **هشدار سقف مصرف اینترنت و آپدیت خودکار:** تنظیم سقف روزانه و ماهانه (GB)، هشدار قطع/وصل اینترنت، مخفی‌شدن خودکار در حالت تمام‌صفحه/بازی و **آپدیت خودکار درون‌برنامه‌ای تک‌کلیکی** از گیت‌هاب.
- **۹ تم مدرن:** خودکار (هماهنگ با تم ویندوز/مک)، سرمه‌ای مدرن، روشن مینیمال، اقیانوسی، زمردی تیره، بنفش کهکشانی، مشکی خالص AMOLED، نوردیک و **شیشه مایع اپل (`Liquid Glass`)**.
- **پشتیبانی از ۳ زبان:** تغییر زنده بین **فارسی**، **انگلیسی** و **کوردی سۆرانی**.
- **یکپارچگی کامل با ویندوز:** آیکون کنار ساعت (تک‌کلیک چپ برای باز کردن پنجره اصلی)، کلید میانبر سراسری (`Ctrl+Alt+N`)، اجرای خودکار هنگام روشن شدن ویندوز بدون پنجرهٔ UAC و نصب یک‌کلیک در `Program Files`، منوی Start و لیست Installed Apps (همراه پاک‌سازی خودکار قوانین فایروال هنگام حذف).

## پیش‌نیازها (ویندوز)

- ویندوز ۱۰ یا ۱۱ (۶۴ بیتی)
- [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)
- دسترسی Administrator (برای خواندن رویدادهای شبکه هستهٔ ویندوز از طریق ETW)

## ساخت از سورس‌کد (ویندوز)

<div dir="ltr">

```powershell
dotnet publish NetTrafficMonitor.csproj -c Release -r win-x64 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true --self-contained false -o publish
```

</div>

## مجوز انتشار

منتشرشده تحت مجوز [MIT](LICENSE).

</div>
