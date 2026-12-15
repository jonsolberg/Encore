using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Encore;

public enum Corner { TopLeft, TopRight, BottomLeft, BottomRight, Custom }
public enum ThemeChoice { Auto, Dark, Light }
public enum AppLanguage { Auto, English, Swedish }
public enum Backdrop { Solid, Translucent, TextOnly }
public enum OverlaySize { Small, Medium, Large }

/// <summary>User settings, stored as JSON in %AppData%\Encore\settings.json.</summary>
public sealed class Settings : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    bool Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }

    // Position
    Corner _corner = Corner.BottomRight;
    public Corner Corner { get => _corner; set => Set(ref _corner, value); }
    int _monitor;
    /// <summary>Index in Screens.Ordered (0 = primary screen).</summary>
    public int Monitor { get => _monitor; set => Set(ref _monitor, value); }
    int _margin = 16;
    public int Margin { get => _margin; set => Set(ref _margin, value); }
    int _customX = 100, _customY = 100;
    public int CustomX { get => _customX; set => Set(ref _customX, value); }
    public int CustomY { get => _customY; set => Set(ref _customY, value); }

    // Look
    OverlaySize _size = OverlaySize.Medium;
    public OverlaySize Size { get => _size; set => Set(ref _size, value); }
    Backdrop _backdrop = Backdrop.Translucent;
    public Backdrop Backdrop { get => _backdrop; set => Set(ref _backdrop, value); }
    double _opacity = 1.0;
    public double Opacity { get => _opacity; set => Set(ref _opacity, Math.Clamp(value, 0.2, 1.0)); }
    ThemeChoice _theme = ThemeChoice.Auto;
    public ThemeChoice Theme { get => _theme; set => Set(ref _theme, value); }
    AppLanguage _language = AppLanguage.Auto;
    public AppLanguage Language { get => _language; set => Set(ref _language, value); }

    bool _showArt = true, _showProgress = true, _showControls = true, _showSource = true;
    public bool ShowArt { get => _showArt; set => Set(ref _showArt, value); }
    public bool ShowProgress { get => _showProgress; set => Set(ref _showProgress, value); }
    public bool ShowControls { get => _showControls; set => Set(ref _showControls, value); }
    public bool ShowSource { get => _showSource; set => Set(ref _showSource, value); }

    // Behaviour
    bool _clickThrough, _fadeWhenIdle, _hideWhenNoMedia = true, _hideInFullscreen = true;
    public bool ClickThrough { get => _clickThrough; set => Set(ref _clickThrough, value); }
    public bool FadeWhenIdle { get => _fadeWhenIdle; set => Set(ref _fadeWhenIdle, value); }
    public bool HideWhenNoMedia { get => _hideWhenNoMedia; set => Set(ref _hideWhenNoMedia, value); }
    public bool HideInFullscreen { get => _hideInFullscreen; set => Set(ref _hideInFullscreen, value); }
    bool _fadeCompletely;
    /// <summary>Fade all the way out; comes back on the next song or play/pause.</summary>
    public bool FadeCompletely { get => _fadeCompletely; set => Set(ref _fadeCompletely, value); }
    int _fadeDelay = 6;
    public int FadeDelay { get => _fadeDelay; set => Set(ref _fadeDelay, Math.Clamp(value, 2, 60)); }
    bool _overlayVisible = true;
    public bool OverlayVisible { get => _overlayVisible; set => Set(ref _overlayVisible, value); }
    bool _hotkeys = true;
    public bool Hotkeys { get => _hotkeys; set => Set(ref _hotkeys, value); }
    bool _checkForUpdates = true;
    public bool CheckForUpdates { get => _checkForUpdates; set => Set(ref _checkForUpdates, value); }
    string? _preferredSource;
    /// <summary>Pinned media app (AUMID). Null = whatever Windows considers current.</summary>
    public string? PreferredSource { get => _preferredSource; set => Set(ref _preferredSource, value); }
    public bool FirstRun { get; set; } = true;

    /// <summary>Lives in the registry (Run key), not in the JSON file.</summary>
    [JsonIgnore]
    public bool StartWithWindows
    {
        get => Autostart.IsEnabled;
        set
        {
            if (value == Autostart.IsEnabled) return;
            Autostart.Set(value);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StartWithWindows)));
        }
    }

    // ---- storage ----
    static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Encore");
    static readonly string FilePath = Path.Combine(Dir, "settings.json");
    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) ?? new Settings();
        }
        catch { /* broken file: start with defaults */ }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
        }
        catch { /* not fatal */ }
    }
}
