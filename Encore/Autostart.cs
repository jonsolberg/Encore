using System;
using Microsoft.Win32;

namespace Encore;

/// <summary>Start with Windows via HKCU\...\Run.</summary>
public static class Autostart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "Encore";

    static string Command => $"\"{Environment.ProcessPath}\" --autostart";

    public static bool IsEnabled
    {
        get
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(RunKey);
                return k?.GetValue(Name) is string;
            }
            catch { return false; }
        }
    }

    public static void Set(bool enabled)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled) k.SetValue(Name, Command);
            else k.DeleteValue(Name, false);
        }
        catch { }
    }

    /// <summary>Keep the path current if the exe was moved or updated.</summary>
    public static void Refresh()
    {
        if (IsEnabled) Set(true);
    }
}
