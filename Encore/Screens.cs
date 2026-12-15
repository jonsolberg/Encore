using System;
using System.Collections.Generic;
using System.Linq;
using WF = System.Windows.Forms;

namespace Encore;

/// <summary>Screens with the primary screen first, so index 0 always means "primary".</summary>
public static class Screens
{
    public static IReadOnlyList<WF.Screen> Ordered() =>
        WF.Screen.AllScreens.OrderByDescending(s => s.Primary).ThenBy(s => s.Bounds.Left).ThenBy(s => s.Bounds.Top).ToList();

    public static WF.Screen Get(int index)
    {
        var all = Ordered();
        return all[Math.Clamp(index, 0, all.Count - 1)];
    }

    public static int IndexOf(WF.Screen screen)
    {
        var all = Ordered();
        for (int i = 0; i < all.Count; i++)
            if (all[i].DeviceName == screen.DeviceName) return i;
        return 0;
    }

    public static IEnumerable<string> Names()
    {
        var all = Ordered();
        for (int i = 0; i < all.Count; i++)
        {
            var b = all[i].Bounds;
            string name = i == 0 ? Loc.T("PrimaryScreen") : Loc.F("ScreenN", i + 1);
            yield return $"{name} ({b.Width}×{b.Height})";
        }
    }
}
