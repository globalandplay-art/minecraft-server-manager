using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Microsoft.Win32;
using Msl.Desktop.Models;

namespace Msl.Desktop.Services;

/// <summary>
/// 8-step PCL2-derived monochrome palette per hue following the MSL Universal Theme Color Guideline.
/// Tiers: 1 Ink -> 2 Action -> 3 Brand -> 4 Bright -> 5 Outline -> 6 SelectedBg -> 7 HoverBg -> 8 CanvasBg + near-white Surface.
/// </summary>
public sealed record AccentPalette(
    AccentSchemeId Id,
    string Name,
    string Description,
    Color Ink,
    Color Action,
    Color Brand,
    Color Bright,
    Color Outline,
    Color SelectedBg,
    Color HoverBg,
    Color CanvasBg,
    Color SurfaceBg
)
{
    // Compatibility aliases for existing audit/test callers
    public Color BrandMain => Brand;
    public Color DarkAccent => Outline;
    public Color PrimaryButtonBg => Action;
    public Color PrimaryButtonHoverBg => ThemeManager.Mix(Action, Ink, 0.16);
}

public static class ThemeManager
{
    public static IReadOnlyList<AccentPalette> Palettes { get; } =
    [
        new(
            AccentSchemeId.SkyBlue,
            "龙猫蓝",
            "MSL 默认品牌色 · 清爽通透",
            Ink: Hex("#343D4A"),
            Action: Hex("#0B5BCB"),
            Brand: Hex("#1370F3"),
            Bright: Hex("#4890F5"),
            Outline: Hex("#96C0F9"),
            SelectedBg: Hex("#D5E6FD"),
            HoverBg: Hex("#E0EAFD"),
            CanvasBg: Hex("#EAF2FE"),
            SurfaceBg: Mix(Hex("#EAF2FE"), Colors.White, 0.75) // #FAFCFF
        ),
        new(
            AccentSchemeId.Emerald,
            "翡翠绿",
            "生机方块绿 · 自然沉稳",
            Ink: Hex("#2E3D35"),
            Action: Hex("#15713B"),
            Brand: Hex("#22A85B"),
            Bright: Hex("#42C478"),
            Outline: Hex("#8FD6AC"),
            SelectedBg: Hex("#D7EFDF"),
            HoverBg: Hex("#E2F4E8"),
            CanvasBg: Hex("#EDF8F1"),
            SurfaceBg: Hex("#F9FCFA")
        ),
        new(
            AccentSchemeId.TwilightPurple,
            "暮光紫",
            "末地极光紫 · 柔和典雅",
            Ink: Hex("#393446"),
            Action: Hex("#6D3BC4"),
            Brand: Hex("#8B5CF6"),
            Bright: Hex("#A47DF8"),
            Outline: Hex("#C3A9FA"),
            SelectedBg: Hex("#ECE2FA"),
            HoverBg: Hex("#F0E8FC"),
            CanvasBg: Hex("#F4EEFD"),
            SurfaceBg: Hex("#FCFAFE")
        ),
        new(
            AccentSchemeId.AmberOrange,
            "琥珀橙",
            "熔炉暖琥珀 · 醒目温暖",
            Ink: Hex("#42382E"),
            Action: Hex("#925008"),
            Brand: Hex("#E99A19"),
            Bright: Hex("#F4B23E"),
            Outline: Hex("#F2C982"),
            SelectedBg: Hex("#F8E6C9"),
            HoverBg: Hex("#FAECD5"),
            CanvasBg: Hex("#FDF5E8"),
            SurfaceBg: Hex("#FEFBF7")
        )
    ];

    public static AccentPalette GetPalette(AccentSchemeId id) =>
        Palettes.FirstOrDefault(p => p.Id == id) ?? Palettes[0];

    public static bool ResolveIsDark(ThemeModePreference mode) => mode switch
    {
        ThemeModePreference.Dark => true,
        ThemeModePreference.Light => false,
        _ => IsWindowsDarkTheme()
    };

    public static bool IsWindowsDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int value)
            {
                return value == 0;
            }
        }
        catch { }
        return false;
    }

    public static string GetDesignStyleName(UiDesignStyle style) => style switch
    {
        UiDesignStyle.Pcl2Classic => "PCL2 经典仿制风",
        _ => "MSL 现代风"
    };

    public static void Apply(
        ResourceDictionary resources,
        ThemeModePreference mode,
        AccentSchemeId schemeId,
        UiDesignStyle designStyle = UiDesignStyle.MslModern)
    {
        bool dark = ResolveIsDark(mode);
        bool pcl = designStyle == UiDesignStyle.Pcl2Classic;
        var p = GetPalette(schemeId);

        // Dark base keeps theme hue gently tinted (#252C36 / #212C26 / #292532 / #2F2821),
        // with cards one notch lighter and hover another notch lighter per Section III.2.
        Color darkBase = Mix(p.Ink, Colors.Black, 0.28);
        Color darkSurface = Mix(darkBase, p.CanvasBg, pcl ? 0.09 : 0.08);
        Color darkHover = Mix(darkBase, p.CanvasBg, 0.14);

        // Surfaces
        Color windowBg = dark ? darkBase : p.CanvasBg;
        Color surfaceBg = dark ? darkSurface : (pcl ? Colors.White : p.SurfaceBg);
        Color titleBarStart = dark
            ? Mix(p.Action, darkBase, 0.34)
            : p.Action;
        Color titleBarEnd = dark
            ? Mix(p.Action, darkBase, 0.18)
            : p.Id switch
            {
                AccentSchemeId.SkyBlue => p.Brand,         // #1370F3 (white contrast 4.53:1)
                AccentSchemeId.Emerald => Hex("#198245"),  // white contrast 4.88:1
                AccentSchemeId.TwilightPurple => Hex("#7B46D9"), // white contrast 5.65:1
                AccentSchemeId.AmberOrange => Hex("#A35A0A"),    // darkened warm amber endpoint, white 5.38:1
                _ => p.Brand
            };
        Color titleBarFg = Colors.White;
        Color titleBarHoverBg = pcl ? Alpha(Colors.Black, 0.12) : Alpha(Colors.White, 0.09);
        Color titleBarSelectedBg = pcl ? (dark ? p.CanvasBg : Colors.White) : Alpha(Colors.Black, 0.14);
        Color titleBarSelectedFg = pcl ? p.Action : Colors.White;
        Color titleBarFocusBorder = Colors.White;
        Color sidebarBg = dark ? darkSurface : (pcl ? Mix(p.SurfaceBg, Colors.White, 0.5) : surfaceBg);
        Color cardBg = surfaceBg;
        Color cardHoverBg = dark ? darkHover : p.HoverBg;
        Color inputBg = surfaceBg;
        Color inputHoverBg = dark ? darkHover : p.HoverBg;

        // Secondary buttons: MSL Modern uses soft ice fill; PCL2 Classic uses crisp white card fill + themed border
        Color secondaryBtnBg = dark ? Mix(darkBase, p.CanvasBg, 0.12) : (pcl ? Colors.White : p.CanvasBg);
        Color secondaryBtnHoverBg = dark ? Mix(darkBase, p.CanvasBg, 0.18) : p.HoverBg;
        Color secondaryBtnFg = dark ? p.CanvasBg : p.Ink;

        Color borderSubtle = dark ? Mix(darkBase, p.CanvasBg, 0.18) : (pcl ? Mix(p.HoverBg, p.Outline, 0.35) : p.HoverBg);
        Color secondaryBtnBorder = pcl ? p.Outline : borderSubtle;
        Color inputBorder = dark ? Mix(darkBase, p.Outline, 0.36) : Mix(p.HoverBg, p.Outline, pcl ? 0.58 : 0.42);

        // Text hierarchy (Light muted/secondary blended softly while holding >= 4.5:1 on SelectedBg)
        Color textPrimary = dark ? p.CanvasBg : p.Ink;
        Color textSecondary = dark ? p.SelectedBg : Mix(p.Ink, p.CanvasBg, 0.18);
        Color textMuted = dark ? Mix(p.SelectedBg, p.Outline, 0.22) : Mix(p.Ink, p.CanvasBg, 0.22);
        Color heroStart = dark ? Mix(surfaceBg, p.Action, 0.16) : surfaceBg;
        Color heroEnd = dark ? surfaceBg : Mix(surfaceBg, p.CanvasBg, 0.45);

        // Brand, Action & Selected states
        Color brandMain = p.Brand;
        Color accentBright = p.Bright;
        Color primaryBtnBg = p.Action;
        Color primaryBtnHover = Mix(p.Action, p.Ink, 0.18);
        Color primaryBtnPressed = Mix(p.Action, p.Ink, 0.30);
        Color primaryBtnFg = p.CanvasBg;

        // Dark selected bg blends low-intensity theme tint so Tier 5 Outline stays >= 4.5:1
        Color selectedBg = dark ? Mix(darkBase, p.Action, 0.22) : p.SelectedBg;
        Color selectedHoverBg = selectedBg;
        Color selectedFg = dark ? p.Outline : p.Action;
        Color focusBrush = dark ? p.Outline : p.Brand;
        Color tintBorder = p.Outline;
        Color linkFg = dark ? p.Outline : p.Action;

        // Disabled state preserves readable contrast >= 4.5:1
        Color disabledBg = dark ? Mix(darkBase, p.CanvasBg, 0.05) : p.CanvasBg;
        Color disabledFg = dark ? p.SelectedBg : Mix(p.Ink, p.CanvasBg, 0.22);
        Color disabledBorder = dark ? Mix(darkBase, p.CanvasBg, 0.14) : p.HoverBg;

        // Monochrome Status Indicators mapped strictly to current theme's 8 tiers (prevents green="success" confusion)
        Color successFg = dark ? p.Outline : p.Action;
        Color successBg = dark ? selectedBg : p.HoverBg;
        Color warningFg = dark ? p.SelectedBg : p.Ink;
        Color warningBg = dark ? Mix(darkBase, p.CanvasBg, 0.12) : p.CanvasBg;
        Color errorFg = dark ? p.CanvasBg : p.Ink;
        Color errorBg = dark ? selectedBg : p.HoverBg;
        Color errorBorder = dark ? p.Outline : p.Brand;

        // High-impact danger buttons stay within current theme tiers with outline & explicit confirmation
        Color dangerBtnBg = dark ? Mix(darkBase, p.CanvasBg, 0.10) : p.CanvasBg;
        Color dangerBtnFg = dark ? p.CanvasBg : p.Action;
        Color dangerBtnHoverBg = p.Action;
        Color dangerBtnHoverFg = p.CanvasBg;

        Color neutralBadgeBg = dark ? Mix(darkBase, p.CanvasBg, 0.10) : p.CanvasBg;
        Color neutralBadgeFg = dark ? p.SelectedBg : p.Ink;

        // Console always follows current theme's dark mapping so switching from Home stays visually cohesive
        Color consoleBg = p.Ink;
        Color consoleText = p.CanvasBg;
        Color consoleTimestamp = p.SelectedBg;
        Color consoleAccent = p.Outline;
        Color consoleHoverBg = Mix(p.Ink, p.CanvasBg, 0.11);
        Color consoleSelectedBg = Mix(p.Ink, p.Action, 0.24);

        // Minimal Scrollbar line colors
        Color scrollThumb = dark ? Mix(darkBase, p.Outline, 0.38) : Mix(p.HoverBg, p.Outline, 0.55);
        Color scrollThumbHover = dark ? p.Outline : p.Bright;
        Color scrollThumbPressed = dark ? p.Bright : p.Action;

        Color modalBackdrop = dark ? Alpha(Hex("#14181F"), 0.65) : Alpha(p.Ink, 0.34);
        Color toastBg = surfaceBg;

        SetBrush(resources, "Msl.WindowBg", windowBg);
        SetBrush(resources, "Msl.SurfaceBg", surfaceBg);
        SetBrush(resources, "Msl.TitleBarFg", titleBarFg);
        SetBrush(resources, "Msl.TitleBarHoverBg", titleBarHoverBg);
        SetBrush(resources, "Msl.TitleBarSelectedBg", titleBarSelectedBg);
        SetBrush(resources, "Msl.TitleBarSelectedFg", titleBarSelectedFg);
        SetBrush(resources, "Msl.TitleBarFocusBorder", titleBarFocusBorder);
        SetBrush(resources, "Msl.SidebarBg", sidebarBg);
        SetBrush(resources, "Msl.CardBg", cardBg);
        SetBrush(resources, "Msl.CardHoverBg", cardHoverBg);
        SetBrush(resources, "Msl.InputBg", inputBg);
        SetBrush(resources, "Msl.InputHoverBg", inputHoverBg);
        SetBrush(resources, "Msl.InputSelectedBg", selectedBg);
        SetBrush(resources, "Msl.SecondaryBtnBg", secondaryBtnBg);
        SetBrush(resources, "Msl.SecondaryBtnHoverBg", secondaryBtnHoverBg);
        SetBrush(resources, "Msl.SecondaryBtnFg", secondaryBtnFg);
        SetBrush(resources, "Msl.SecondaryBtnBorder", secondaryBtnBorder);
        SetBrush(resources, "Msl.BorderSubtle", borderSubtle);
        SetBrush(resources, "Msl.InputBorder", inputBorder);
        SetBrush(resources, "Msl.TextPrimary", textPrimary);
        SetBrush(resources, "Msl.TextSecondary", textSecondary);
        SetBrush(resources, "Msl.TextMuted", textMuted);
        SetBrush(resources, "Msl.SectionTitleFg", pcl ? linkFg : textPrimary);
        SetBrush(resources, "Msl.SideNavSelectedBorder", pcl ? Colors.Transparent : tintBorder);

        SetBrush(resources, "Msl.BrandMain", brandMain);
        SetBrush(resources, "Msl.AccentBright", accentBright);
        SetBrush(resources, "Msl.DarkAccent", p.Outline);
        SetBrush(resources, "Msl.LinkFg", linkFg);
        SetBrush(resources, "Msl.PrimaryBtnBg", primaryBtnBg);
        SetBrush(resources, "Msl.PrimaryBtnHoverBg", primaryBtnHover);
        SetBrush(resources, "Msl.PrimaryBtnPressedBg", primaryBtnPressed);
        SetBrush(resources, "Msl.PrimaryBtnFg", primaryBtnFg);
        SetBrush(resources, "Msl.DisabledBg", disabledBg);
        SetBrush(resources, "Msl.DisabledFg", disabledFg);
        SetBrush(resources, "Msl.DisabledBorder", disabledBorder);
        SetBrush(resources, "Msl.SelectedBg", selectedBg);
        SetBrush(resources, "Msl.SelectedHoverBg", selectedHoverBg);
        SetBrush(resources, "Msl.SelectedFg", selectedFg);
        SetBrush(resources, "Msl.FocusBorder", focusBrush);
        SetBrush(resources, "Msl.TintBorder", tintBorder);
        SetBrush(resources, "Msl.HoverBorder", p.Outline);

        SetBrush(resources, "Msl.SuccessFg", successFg);
        SetBrush(resources, "Msl.SuccessBg", successBg);
        SetBrush(resources, "Msl.WarningFg", warningFg);
        SetBrush(resources, "Msl.WarningBg", warningBg);
        SetBrush(resources, "Msl.ErrorFg", errorFg);
        SetBrush(resources, "Msl.ErrorBg", errorBg);
        SetBrush(resources, "Msl.ErrorBorder", errorBorder);
        SetBrush(resources, "Msl.DangerBtnBg", dangerBtnBg);
        SetBrush(resources, "Msl.DangerBtnFg", dangerBtnFg);
        SetBrush(resources, "Msl.DangerBtnHoverBg", dangerBtnHoverBg);
        SetBrush(resources, "Msl.DangerBtnHoverFg", dangerBtnHoverFg);
        SetBrush(resources, "Msl.NeutralBadgeBg", neutralBadgeBg);
        SetBrush(resources, "Msl.NeutralBadgeFg", neutralBadgeFg);

        SetBrush(resources, "Msl.ConsoleBg", consoleBg);
        SetBrush(resources, "Msl.ConsoleText", consoleText);
        SetBrush(resources, "Msl.ConsoleTimestamp", consoleTimestamp);
        SetBrush(resources, "Msl.ConsoleAccent", consoleAccent);
        SetBrush(resources, "Msl.ConsoleHoverBg", consoleHoverBg);
        SetBrush(resources, "Msl.ConsoleSelectedBg", consoleSelectedBg);

        SetBrush(resources, "Msl.ScrollThumb", scrollThumb);
        SetBrush(resources, "Msl.ScrollThumbHover", scrollThumbHover);
        SetBrush(resources, "Msl.ScrollThumbPressed", scrollThumbPressed);

        SetBrush(resources, "Msl.ModalBackdrop", modalBackdrop);
        SetBrush(resources, "Msl.ToastBg", toastBg);

        // Geometry, Shadow & PCL2 Classic vs MSL Modern structural tokens
        resources["Msl.CardCornerRadius"] = new CornerRadius(pcl ? 6 : 10);
        resources["Msl.ControlCornerRadius"] = new CornerRadius(pcl ? 4.5 : 7);
        resources["Msl.NavItemCornerRadius"] = new CornerRadius(pcl ? 5 : 8);
        resources["Msl.TopNavCornerRadius"] = new CornerRadius(pcl ? 16 : 7);
        resources["Msl.TopNavUnderlineVisibility"] = pcl ? Visibility.Collapsed : Visibility.Visible;

        if (pcl)
        {
            var shadow = new DropShadowEffect
            {
                Color = dark ? Colors.Black : p.Ink,
                BlurRadius = 10,
                ShadowDepth = 2,
                Direction = 270,
                Opacity = dark ? 0.22 : 0.10
            };
            shadow.Freeze();
            resources["Msl.CardShadowEffect"] = shadow;
        }
        else
        {
            resources["Msl.CardShadowEffect"] = null;
        }

        // TitleBar gradient: MSL Modern uses 2-stop; PCL2 Classic uses 3-stop center-bright gradient (ModSecret.vb)
        LinearGradientBrush tbBrush;
        if (pcl)
        {
            tbBrush = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
            tbBrush.GradientStops.Add(new GradientStop(titleBarStart, 0.0));
            tbBrush.GradientStops.Add(new GradientStop(titleBarEnd, 0.5));
            tbBrush.GradientStops.Add(new GradientStop(titleBarStart, 1.0));
        }
        else
        {
            tbBrush = new LinearGradientBrush(titleBarStart, titleBarEnd, 0);
        }
        tbBrush.Freeze();
        resources["Msl.TitleBarBg"] = tbBrush;

        // Window background brush: solid for MSL Modern, subtle diagonal PCL2 tint wash for PCL2 Classic
        if (pcl)
        {
            var canvasGrad = new LinearGradientBrush(
                dark ? darkBase : Mix(p.CanvasBg, p.SelectedBg, 0.28),
                dark ? Mix(darkBase, p.Action, 0.07) : Mix(p.CanvasBg, Colors.White, 0.42),
                new Point(0, 0),
                new Point(1, 1));
            canvasGrad.Freeze();
            resources["Msl.WindowCanvasBg"] = canvasGrad;
        }
        else
        {
            SetBrush(resources, "Msl.WindowCanvasBg", windowBg);
        }

        var heroBrush = new LinearGradientBrush(heroStart, heroEnd, 0);
        heroBrush.Freeze();
        resources["Msl.HeroBg"] = heroBrush;
    }

    public static double ContrastRatio(Color fg, Color bg)
    {
        double l1 = RelativeLuminance(fg);
        double l2 = RelativeLuminance(bg);
        double lighter = Math.Max(l1, l2);
        double darker = Math.Min(l1, l2);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double RelativeLuminance(Color c)
    {
        static double Channel(byte v)
        {
            double s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
    }

    private static void SetBrush(ResourceDictionary res, string key, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        res[key] = brush;
    }

    public static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    public static Color Alpha(Color c, double a) =>
        Color.FromArgb((byte)Math.Clamp((int)Math.Round(a * 255), 0, 255), c.R, c.G, c.B);

    public static Color Mix(Color baseColor, Color tint, double amount) =>
        Color.FromRgb(
            (byte)Math.Round(baseColor.R + (tint.R - baseColor.R) * amount),
            (byte)Math.Round(baseColor.G + (tint.G - baseColor.G) * amount),
            (byte)Math.Round(baseColor.B + (tint.B - baseColor.B) * amount)
        );
}
