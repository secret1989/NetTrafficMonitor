using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using NetTrafficMonitor.Models;
using Color = System.Windows.Media.Color;

namespace NetTrafficMonitor.Services;

/// <summary>
/// Applies Windows-synchronized or curated modern color themes across the application.
/// </summary>
public static class ThemeService
{
    private readonly record struct ThemePalette(
        Color BgPrimary,
        Color BgSecondary,
        Color BgCard,
        Color Border,
        Color CardAccentBorder,
        Color TextPrimary,
        Color TextSecondary,
        Color TitleBarBg,
        Color StatsBarBg,
        Color GridHeaderBg,
        Color GridHeaderFg,
        Color GridAltRowBg,
        Color AccentGreen,
        Color AccentBlue,
        Color AccentAmber,
        Color AccentRed);

    public static bool IsWindowsAppsLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return Convert.ToInt32(key?.GetValue("AppsUseLightTheme", 0) ?? 0) == 1;
        }
        catch
        {
            return false;
        }
    }

    public static void ApplyTheme(AppThemeMode mode)
    {
        var res = System.Windows.Application.Current?.Resources;
        if (res == null) return;

        AppThemeMode resolved = mode == AppThemeMode.AutoWindows
            ? (IsWindowsAppsLightTheme() ? AppThemeMode.Light : AppThemeMode.Dark)
            : mode;

        ThemePalette p = resolved switch
        {
            AppThemeMode.Light => new ThemePalette(
                BgPrimary: Color.FromRgb(241, 245, 249),
                BgSecondary: Color.FromRgb(226, 232, 240),
                BgCard: Color.FromRgb(255, 255, 255),
                Border: Color.FromRgb(203, 213, 225),
                CardAccentBorder: Color.FromRgb(191, 219, 254),
                TextPrimary: Color.FromRgb(15, 23, 42),
                TextSecondary: Color.FromRgb(71, 85, 105),
                TitleBarBg: Color.FromRgb(226, 232, 240),
                StatsBarBg: Color.FromRgb(248, 250, 252),
                GridHeaderBg: Color.FromRgb(241, 245, 249),
                GridHeaderFg: Color.FromRgb(51, 65, 85),
                GridAltRowBg: Color.FromRgb(248, 250, 252),
                AccentGreen: Color.FromRgb(5, 150, 105),
                AccentBlue: Color.FromRgb(2, 132, 199),
                AccentAmber: Color.FromRgb(217, 119, 6),
                AccentRed: Color.FromRgb(220, 38, 38)),

            AppThemeMode.OceanBlue => new ThemePalette(
                BgPrimary: Color.FromRgb(6, 24, 38),
                BgSecondary: Color.FromRgb(11, 37, 58),
                BgCard: Color.FromRgb(14, 49, 77),
                Border: Color.FromRgb(28, 78, 114),
                CardAccentBorder: Color.FromRgb(34, 112, 158),
                TextPrimary: Color.FromRgb(240, 249, 255),
                TextSecondary: Color.FromRgb(125, 211, 252),
                TitleBarBg: Color.FromRgb(4, 17, 28),
                StatsBarBg: Color.FromRgb(9, 31, 49),
                GridHeaderBg: Color.FromRgb(11, 37, 58),
                GridHeaderFg: Color.FromRgb(186, 230, 253),
                GridAltRowBg: Color.FromRgb(11, 41, 66),
                AccentGreen: Color.FromRgb(45, 212, 191),
                AccentBlue: Color.FromRgb(34, 211, 238),
                AccentAmber: Color.FromRgb(251, 191, 36),
                AccentRed: Color.FromRgb(248, 113, 113)),

            AppThemeMode.EmeraldNight => new ThemePalette(
                BgPrimary: Color.FromRgb(7, 26, 21),
                BgSecondary: Color.FromRgb(12, 41, 33),
                BgCard: Color.FromRgb(17, 53, 43),
                Border: Color.FromRgb(30, 82, 67),
                CardAccentBorder: Color.FromRgb(16, 125, 96),
                TextPrimary: Color.FromRgb(236, 253, 245),
                TextSecondary: Color.FromRgb(110, 231, 183),
                TitleBarBg: Color.FromRgb(4, 18, 14),
                StatsBarBg: Color.FromRgb(10, 33, 27),
                GridHeaderBg: Color.FromRgb(12, 41, 33),
                GridHeaderFg: Color.FromRgb(167, 243, 208),
                GridAltRowBg: Color.FromRgb(14, 46, 37),
                AccentGreen: Color.FromRgb(52, 211, 153),
                AccentBlue: Color.FromRgb(56, 189, 248),
                AccentAmber: Color.FromRgb(250, 204, 21),
                AccentRed: Color.FromRgb(248, 113, 113)),

            AppThemeMode.CosmicPurple => new ThemePalette(
                BgPrimary: Color.FromRgb(19, 13, 36),
                BgSecondary: Color.FromRgb(30, 21, 56),
                BgCard: Color.FromRgb(38, 27, 71),
                Border: Color.FromRgb(68, 51, 117),
                CardAccentBorder: Color.FromRgb(109, 74, 179),
                TextPrimary: Color.FromRgb(245, 243, 255),
                TextSecondary: Color.FromRgb(196, 181, 253),
                TitleBarBg: Color.FromRgb(13, 9, 26),
                StatsBarBg: Color.FromRgb(25, 17, 47),
                GridHeaderBg: Color.FromRgb(30, 21, 56),
                GridHeaderFg: Color.FromRgb(221, 214, 254),
                GridAltRowBg: Color.FromRgb(33, 23, 62),
                AccentGreen: Color.FromRgb(52, 211, 153),
                AccentBlue: Color.FromRgb(192, 132, 252),
                AccentAmber: Color.FromRgb(251, 191, 36),
                AccentRed: Color.FromRgb(248, 113, 113)),

            AppThemeMode.AmoledBlack => new ThemePalette(
                BgPrimary: Color.FromRgb(0, 0, 0),
                BgSecondary: Color.FromRgb(18, 18, 22),
                BgCard: Color.FromRgb(14, 14, 18),
                Border: Color.FromRgb(42, 42, 50),
                CardAccentBorder: Color.FromRgb(56, 70, 92),
                TextPrimary: Color.FromRgb(250, 250, 250),
                TextSecondary: Color.FromRgb(161, 161, 170),
                TitleBarBg: Color.FromRgb(0, 0, 0),
                StatsBarBg: Color.FromRgb(10, 10, 13),
                GridHeaderBg: Color.FromRgb(18, 18, 22),
                GridHeaderFg: Color.FromRgb(228, 228, 231),
                GridAltRowBg: Color.FromRgb(11, 11, 14),
                AccentGreen: Color.FromRgb(52, 211, 153),
                AccentBlue: Color.FromRgb(56, 189, 248),
                AccentAmber: Color.FromRgb(251, 191, 36),
                AccentRed: Color.FromRgb(248, 113, 113)),

            AppThemeMode.NordicFrost => new ThemePalette(
                BgPrimary: Color.FromRgb(46, 52, 64),
                BgSecondary: Color.FromRgb(59, 66, 82),
                BgCard: Color.FromRgb(67, 76, 94),
                Border: Color.FromRgb(76, 86, 106),
                CardAccentBorder: Color.FromRgb(94, 129, 172),
                TextPrimary: Color.FromRgb(236, 239, 244),
                TextSecondary: Color.FromRgb(216, 222, 233),
                TitleBarBg: Color.FromRgb(36, 41, 51),
                StatsBarBg: Color.FromRgb(54, 61, 75),
                GridHeaderBg: Color.FromRgb(59, 66, 82),
                GridHeaderFg: Color.FromRgb(229, 233, 240),
                GridAltRowBg: Color.FromRgb(62, 70, 87),
                AccentGreen: Color.FromRgb(163, 190, 140),
                AccentBlue: Color.FromRgb(136, 192, 208),
                AccentAmber: Color.FromRgb(235, 203, 139),
                AccentRed: Color.FromRgb(191, 97, 106)),

            AppThemeMode.LiquidGlass => new ThemePalette(
                BgPrimary: Color.FromRgb(232, 241, 252),
                BgSecondary: Color.FromRgb(242, 247, 254),
                BgCard: Color.FromArgb(218, 255, 255, 255),
                Border: Color.FromArgb(200, 255, 255, 255),
                CardAccentBorder: Color.FromRgb(186, 230, 253),
                TextPrimary: Color.FromRgb(15, 23, 42),
                TextSecondary: Color.FromRgb(51, 65, 85),
                TitleBarBg: Color.FromRgb(222, 235, 250),
                StatsBarBg: Color.FromArgb(200, 248, 252, 255),
                GridHeaderBg: Color.FromRgb(235, 243, 253),
                GridHeaderFg: Color.FromRgb(30, 41, 59),
                GridAltRowBg: Color.FromRgb(243, 248, 255),
                AccentGreen: Color.FromRgb(5, 150, 105),
                AccentBlue: Color.FromRgb(2, 132, 199),
                AccentAmber: Color.FromRgb(217, 119, 6),
                AccentRed: Color.FromRgb(220, 38, 38)),

            _ => new ThemePalette( // Dark (Midnight Slate)
                BgPrimary: Color.FromRgb(15, 23, 42),
                BgSecondary: Color.FromRgb(30, 41, 59),
                BgCard: Color.FromRgb(22, 32, 50),
                Border: Color.FromRgb(51, 65, 85),
                CardAccentBorder: Color.FromRgb(30, 58, 95),
                TextPrimary: Color.FromRgb(248, 250, 252),
                TextSecondary: Color.FromRgb(148, 163, 184),
                TitleBarBg: Color.FromRgb(8, 13, 26),
                StatsBarBg: Color.FromRgb(17, 26, 43),
                GridHeaderBg: Color.FromRgb(30, 41, 59),
                GridHeaderFg: Color.FromRgb(203, 213, 225),
                GridAltRowBg: Color.FromRgb(26, 37, 56),
                AccentGreen: Color.FromRgb(52, 211, 153),
                AccentBlue: Color.FromRgb(56, 189, 248),
                AccentAmber: Color.FromRgb(251, 191, 36),
                AccentRed: Color.FromRgb(248, 113, 113))
        };

        SetBrush(res, "BgPrimary", p.BgPrimary);
        SetBrush(res, "BgSecondary", p.BgSecondary);
        SetBrush(res, "BgCard", p.BgCard);
        SetBrush(res, "BorderBrushDark", p.Border);
        SetBrush(res, "CardBorderAccent", p.CardAccentBorder);
        SetBrush(res, "TextPrimary", p.TextPrimary);
        SetBrush(res, "TextSecondary", p.TextSecondary);
        SetBrush(res, "TitleBarBg", p.TitleBarBg);
        SetBrush(res, "StatsBarBg", p.StatsBarBg);
        SetBrush(res, "GridHeaderBg", p.GridHeaderBg);
        SetBrush(res, "GridHeaderFg", p.GridHeaderFg);
        SetBrush(res, "GridAltRowBg", p.GridAltRowBg);
        SetBrush(res, "AccentGreen", p.AccentGreen);
        SetBrush(res, "AccentBlue", p.AccentBlue);
        SetBrush(res, "AccentAmber", p.AccentAmber);
        SetBrush(res, "AccentRed", p.AccentRed);

        bool isLight = resolved == AppThemeMode.Light;
        if (resolved == AppThemeMode.LiquidGlass)
        {
            var bgGrad = new LinearGradientBrush
            {
                StartPoint = new System.Windows.Point(0, 0),
                EndPoint = new System.Windows.Point(1, 1)
            };
            bgGrad.GradientStops.Add(new GradientStop(Color.FromRgb(224, 237, 252), 0.0));
            bgGrad.GradientStops.Add(new GradientStop(Color.FromRgb(241, 245, 255), 0.5));
            bgGrad.GradientStops.Add(new GradientStop(Color.FromRgb(226, 232, 250), 1.0));
            bgGrad.Freeze();
            res["BgPrimary"] = bgGrad;

            var rimBrush = new LinearGradientBrush
            {
                StartPoint = new System.Windows.Point(0, 0),
                EndPoint = new System.Windows.Point(1, 1)
            };
            rimBrush.GradientStops.Add(new GradientStop(Color.FromArgb(255, 255, 255, 255), 0.0));
            rimBrush.GradientStops.Add(new GradientStop(Color.FromArgb(180, 147, 197, 253), 0.5));
            rimBrush.GradientStops.Add(new GradientStop(Color.FromArgb(240, 255, 255, 255), 1.0));
            rimBrush.Freeze();
            res["CardBorderAccent"] = rimBrush;

            SetBrush(res, "ButtonHoverBg", Color.FromRgb(219, 234, 254));
            SetBrush(res, "ButtonPressedBg", Color.FromRgb(191, 219, 254));
        }
        else
        {
            SetBrush(res, "ButtonHoverBg", isLight ? Color.FromRgb(203, 213, 225) : Color.FromRgb(51, 65, 85));
            SetBrush(res, "ButtonPressedBg", isLight ? Color.FromRgb(148, 163, 184) : Color.FromRgb(71, 85, 105));
        }
    }

    private static void SetBrush(ResourceDictionary res, string key, Color color)
    {
        if (res[key] is SolidColorBrush brush && !brush.IsFrozen)
        {
            brush.Color = color;
        }
        else
        {
            res[key] = new SolidColorBrush(color);
        }
    }
}
