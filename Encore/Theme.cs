using System;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace Encore;

/// <summary>Overlay colours as DynamicResources (Overlay*), following the chosen theme.</summary>
public static class Theme
{
    public static bool IsDark { get; private set; } = true;

    public static bool SystemIsDark()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v ? v == 0 : true;
        }
        catch { return true; }
    }

    static Color Accent()
    {
        try
        {
            var c = new Windows.UI.ViewManagement.UISettings()
                .GetColorValue(Windows.UI.ViewManagement.UIColorType.Accent);
            return Color.FromArgb(255, c.R, c.G, c.B);
        }
        catch { return Color.FromRgb(0x4C, 0xC2, 0xFF); }
    }

    public static ThemeMode WindowThemeMode(ThemeChoice t) => t switch
    {
        ThemeChoice.Dark => ThemeMode.Dark,
        ThemeChoice.Light => ThemeMode.Light,
        _ => ThemeMode.System,
    };

    public static void Apply(Settings s)
    {
        IsDark = s.Theme switch
        {
            ThemeChoice.Dark => true,
            ThemeChoice.Light => false,
            _ => SystemIsDark(),
        };

        byte alpha = s.Backdrop switch
        {
            Backdrop.Solid => 255,
            Backdrop.Translucent => 0xC8,
            _ => 0,
        };

        var bg = IsDark ? Color.FromArgb(alpha, 0x1C, 0x1C, 0x1E) : Color.FromArgb(alpha, 0xF7, 0xF7, 0xF8);
        var fg = IsDark ? Colors.White : Color.FromRgb(0x1A, 0x1A, 0x1A);
        var sub = IsDark ? Color.FromArgb(0xB4, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0xA0, 0, 0, 0);
        var border = s.Backdrop == Backdrop.TextOnly
            ? Colors.Transparent
            : (IsDark ? Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x24, 0, 0, 0));
        var track = IsDark ? Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x30, 0, 0, 0);
        var hover = IsDark ? Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x1A, 0, 0, 0);
        var shadow = IsDark ? Colors.Black : Colors.White;

        var r = Application.Current.Resources;
        // Card: a touch lighter at the top for depth.
        var bgTop = IsDark ? Mix(bg, Colors.White, 0.06) : Mix(bg, Colors.White, 0.6);
        bgTop.A = bg.A;
        r["OverlayBg"] = Gradient(bgTop, bg);

        // Raised round buttons
        r["OverlayBtnBg"] = IsDark
            ? Gradient(Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF), Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF))
            : Gradient(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xEC, 0xEC, 0xF0));
        r["OverlayBtnHoverBg"] = IsDark
            ? Gradient(Color.FromArgb(0x50, 0xFF, 0xFF, 0xFF), Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF))
            : Gradient(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xE0, 0xE0, 0xE6));
        r["OverlayBtnBorder"] = Gradient(
            IsDark ? Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x10, 0, 0, 0),
            IsDark ? Color.FromArgb(0x10, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x30, 0, 0, 0));
        r["OverlayBtnShadow"] = IsDark ? 0.45 : 0.18;

        // Accent play button and progress
        var accent = Accent();
        r["OverlayAccentFill"] = Gradient(Mix(accent, Colors.White, 0.22), Mix(accent, Colors.Black, 0.08));
        r["OverlayAccentBar"] = Horizontal(Mix(accent, Colors.White, 0.15), accent);
        r["OverlayAccentColor"] = accent;
        r["MenuBg"] = Frozen(IsDark ? Color.FromRgb(0x2B, 0x2B, 0x2B) : Color.FromRgb(0xF9, 0xF9, 0xF9));
        r["MenuFg"] = Frozen(IsDark ? Color.FromRgb(0xF2, 0xF2, 0xF2) : Color.FromRgb(0x1A, 0x1A, 0x1A));
        r["MenuHover"] = Frozen(IsDark ? Color.FromRgb(0x3D, 0x3D, 0x3D) : Color.FromRgb(0xE8, 0xE8, 0xEC));
        r["MenuLine"] = Frozen(IsDark ? Color.FromRgb(0x45, 0x45, 0x45) : Color.FromRgb(0xDD, 0xDD, 0xE0));
        r["OverlayOnAccent"] = Frozen(Luma(accent) > 0.62 ? Color.FromRgb(0x10, 0x10, 0x10) : Colors.White);
        r["OverlayBgSolid"] = Frozen(Color.FromRgb(bg.R, bg.G, bg.B));
        r["OverlayFg"] = Frozen(fg);
        r["OverlaySub"] = Frozen(sub);
        r["OverlayBorder"] = Frozen(border);
        r["OverlayTrack"] = Frozen(track);
        r["OverlayHover"] = Frozen(hover);
        r["OverlayAccent"] = Frozen(Accent());
        r["OverlayShadowColor"] = shadow;
    }

    static Color Mix(Color a, Color b, double t) => Color.FromArgb(a.A,
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    static double Luma(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;

    static LinearGradientBrush Gradient(Color top, Color bottom)
    {
        var b = new LinearGradientBrush(top, bottom, 90);
        b.Freeze();
        return b;
    }

    static LinearGradientBrush Horizontal(Color left, Color right)
    {
        var b = new LinearGradientBrush(left, right, 0);
        b.Freeze();
        return b;
    }

    static SolidColorBrush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
