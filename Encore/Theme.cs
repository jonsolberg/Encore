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
        r["OverlayBg"] = Frozen(bg);
        r["OverlayBgSolid"] = Frozen(Color.FromRgb(bg.R, bg.G, bg.B));
        r["OverlayFg"] = Frozen(fg);
        r["OverlaySub"] = Frozen(sub);
        r["OverlayBorder"] = Frozen(border);
        r["OverlayTrack"] = Frozen(track);
        r["OverlayHover"] = Frozen(hover);
        r["OverlayAccent"] = Frozen(Accent());
        r["OverlayShadowColor"] = shadow;
    }

    static SolidColorBrush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
