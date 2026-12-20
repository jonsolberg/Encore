using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;

namespace Encore;

/// <summary>
/// English/Swedish strings. In XAML: {Binding [Key], Source={x:Static local:Loc.I}}
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc I { get; } = new();
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? Changed;

    bool _sv;
    public bool IsSwedish => _sv;

    public string this[string key] => T(key);

    public static string T(string key)
    {
        var table = I._sv ? Sv : En;
        if (table.TryGetValue(key, out var s)) return s;
        return En.TryGetValue(key, out var e) ? e : key;
    }

    public static string F(string key, params object[] args) => string.Format(T(key), args);

    public void Set(AppLanguage lang)
    {
        _sv = lang switch
        {
            AppLanguage.Swedish => true,
            AppLanguage.English => false,
            _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "sv",
        };
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        Changed?.Invoke();
    }

    static readonly Dictionary<string, string> En = new()
    {
        ["NothingPlaying"] = "Nothing playing",
        ["NothingPlayingSub"] = "Start some music or a video",
        ["Settings"] = "Settings",
        ["SettingsTitle"] = "Encore – Settings",
        ["TabGeneral"] = "General",
        ["TabOverlay"] = "Overlay",
        ["TabAbout"] = "About",
        ["Language"] = "Language",
        ["Auto"] = "Automatic",
        ["English"] = "English",
        ["Swedish"] = "Svenska",
        ["Theme"] = "Theme",
        ["Dark"] = "Dark",
        ["Light"] = "Light",
        ["Startup"] = "Start with Windows",
        ["CheckUpdatesAuto"] = "Check for updates automatically",
        ["Hotkeys"] = "Global keyboard shortcuts",
        ["HotkeysHelp"] = "Ctrl+Alt+P  play/pause\nCtrl+Alt+← / →  previous/next\nCtrl+Alt+H  show/hide overlay\nCtrl+Alt+T  click-through on/off",
        ["Position"] = "Position",
        ["TopLeft"] = "Top left",
        ["TopRight"] = "Top right",
        ["BottomLeft"] = "Bottom left",
        ["BottomRight"] = "Bottom right",
        ["Custom"] = "Custom (drag the overlay)",
        ["Screen"] = "Screen",
        ["PrimaryScreen"] = "Primary screen",
        ["ScreenN"] = "Screen {0}",
        ["Margin"] = "Distance from edge",
        ["Size"] = "Size",
        ["Small"] = "Small",
        ["Medium"] = "Medium",
        ["Large"] = "Large",
        ["Background"] = "Background",
        ["Solid"] = "Solid",
        ["Translucent"] = "Translucent",
        ["TextOnly"] = "Text only",
        ["Opacity"] = "Opacity",
        ["Behaviour"] = "Behaviour",
        ["ClickThrough"] = "Click-through (hold Ctrl to use the buttons)",
        ["FadeIdle"] = "Fade out when idle (comes back on hover and track change)",
        ["FadeCompletely"] = "Fade out completely – comes back when the song changes or on play/pause",
        ["FadeDelay"] = "Fade after",
        ["HideNoMedia"] = "Hide when no media is open",
        ["HideFullscreen"] = "Hide during fullscreen apps and games",
        ["Show"] = "Show",
        ["ShowArt"] = "Album art",
        ["ShowProgress"] = "Progress bar",
        ["ShowControls"] = "Buttons",
        ["ShowSource"] = "Source app",
        ["Source"] = "Media source",
        ["SourceAuto"] = "Automatic (the one Windows picks)",
        ["SourceTip"] = "Click to switch source",
        ["Version"] = "Version {0}",
        ["AboutText"] = "Shows what's playing in Spotify, browsers and other players that use the Windows media controls.",
        ["GitHub"] = "Source code on GitHub",
        ["SupportMe"] = "Support me",
        ["License"] = "Free software, licensed under GPL v3.",
        ["CheckNow"] = "Check for updates",
        ["Checking"] = "Checking…",
        ["UpToDate"] = "You have the latest version.",
        ["UpdateAvailable"] = "Version {0} is available.",
        ["InstallUpdate"] = "Download and install",
        ["Downloading"] = "Downloading… {0:P0}",
        ["UpdateFailed"] = "Couldn't check for updates.",
        ["InstallFailed"] = "The update couldn't be installed.",
        ["UpdatedBalloon"] = "Encore was updated to version {0}.",
        ["UpdateFailedBalloon"] = "Click to download the new version from GitHub instead.",
        ["UpdateBalloonTitle"] = "Update available",
        ["UpdateBalloon"] = "Encore {0} is available. Click to open.",
        ["RunningBalloon"] = "Encore is running in the notification area. Right-click the icon for options.",
        ["ShowOverlay"] = "Show overlay",
        ["HideOverlay"] = "Hide overlay",
        ["ClickThroughShort"] = "Click-through",
        ["Exit"] = "Exit",
        ["PlayPause"] = "Play/pause",
        ["Next"] = "Next",
        ["Previous"] = "Previous",
        ["Stop"] = "Stop",
        ["About"] = "About Encore",
    };

    static readonly Dictionary<string, string> Sv = new()
    {
        ["NothingPlaying"] = "Inget spelas",
        ["NothingPlayingSub"] = "Starta musik eller en video",
        ["Settings"] = "Inställningar",
        ["SettingsTitle"] = "Encore – Inställningar",
        ["TabGeneral"] = "Allmänt",
        ["TabOverlay"] = "Overlay",
        ["TabAbout"] = "Om",
        ["Language"] = "Språk",
        ["Auto"] = "Automatiskt",
        ["Theme"] = "Tema",
        ["Dark"] = "Mörkt",
        ["Light"] = "Ljust",
        ["Startup"] = "Starta med Windows",
        ["CheckUpdatesAuto"] = "Sök efter uppdateringar automatiskt",
        ["Hotkeys"] = "Globala kortkommandon",
        ["HotkeysHelp"] = "Ctrl+Alt+P  spela/pausa\nCtrl+Alt+← / →  föregående/nästa\nCtrl+Alt+H  visa/dölj overlay\nCtrl+Alt+T  klicka igenom av/på",
        ["Position"] = "Placering",
        ["TopLeft"] = "Uppe till vänster",
        ["TopRight"] = "Uppe till höger",
        ["BottomLeft"] = "Nere till vänster",
        ["BottomRight"] = "Nere till höger",
        ["Custom"] = "Egen (dra overlayen)",
        ["Screen"] = "Skärm",
        ["PrimaryScreen"] = "Huvudskärm",
        ["ScreenN"] = "Skärm {0}",
        ["Margin"] = "Avstånd från kanten",
        ["Size"] = "Storlek",
        ["Small"] = "Liten",
        ["Medium"] = "Mellan",
        ["Large"] = "Stor",
        ["Background"] = "Bakgrund",
        ["Solid"] = "Täckande",
        ["Translucent"] = "Genomskinlig",
        ["TextOnly"] = "Bara text",
        ["Opacity"] = "Opacitet",
        ["Behaviour"] = "Beteende",
        ["ClickThrough"] = "Klicka igenom (håll Ctrl för att använda knapparna)",
        ["FadeIdle"] = "Tona ner vid inaktivitet (syns igen vid hovring och låtbyte)",
        ["FadeCompletely"] = "Tona ut helt – kommer tillbaka vid låtbyte eller spela/pausa",
        ["FadeDelay"] = "Tona efter",
        ["HideNoMedia"] = "Dölj när inget media är öppet",
        ["HideFullscreen"] = "Dölj vid helskärmsappar och spel",
        ["Show"] = "Visa",
        ["ShowArt"] = "Skivomslag",
        ["ShowProgress"] = "Förloppsindikator",
        ["ShowControls"] = "Knappar",
        ["ShowSource"] = "Källapp",
        ["Source"] = "Mediekälla",
        ["SourceAuto"] = "Automatiskt (den Windows väljer)",
        ["SourceTip"] = "Klicka för att byta källa",
        ["Version"] = "Version {0}",
        ["AboutText"] = "Visar vad som spelas i Spotify, webbläsare och andra spelare som använder Windows mediekontroller.",
        ["GitHub"] = "Källkod på GitHub",
        ["SupportMe"] = "Support me",
        ["License"] = "Fri programvara, licensierad under GPL v3.",
        ["CheckNow"] = "Sök efter uppdateringar",
        ["Checking"] = "Söker…",
        ["UpToDate"] = "Du har den senaste versionen.",
        ["UpdateAvailable"] = "Version {0} finns.",
        ["InstallUpdate"] = "Ladda ner och installera",
        ["Downloading"] = "Laddar ner… {0:P0}",
        ["UpdateFailed"] = "Kunde inte söka efter uppdateringar.",
        ["InstallFailed"] = "Uppdateringen kunde inte installeras.",
        ["UpdatedBalloon"] = "Encore har uppdaterats till version {0}.",
        ["UpdateFailedBalloon"] = "Klicka för att ladda ner den nya versionen från GitHub i stället.",
        ["UpdateBalloonTitle"] = "Uppdatering finns",
        ["UpdateBalloon"] = "Encore {0} finns. Klicka för att öppna.",
        ["RunningBalloon"] = "Encore körs i meddelandefältet. Högerklicka på ikonen för alternativ.",
        ["ShowOverlay"] = "Visa overlay",
        ["HideOverlay"] = "Dölj overlay",
        ["ClickThroughShort"] = "Klicka igenom",
        ["Exit"] = "Avsluta",
        ["PlayPause"] = "Spela/pausa",
        ["Next"] = "Nästa",
        ["Previous"] = "Föregående",
        ["Stop"] = "Stoppa",
        ["About"] = "Om Encore",
    };
}
