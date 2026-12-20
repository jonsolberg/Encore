using System;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace Encore;

public partial class App : Application
{
    public static App Instance => (App)Current;
    public static Settings Settings { get; private set; } = null!;
    public static MediaService Media { get; private set; } = null!;
    public static TrayIcon? Tray { get; private set; }

    /// <summary>A newer release found by the update check, if any.</summary>
    public static Updater.Release? AvailableUpdate { get; private set; }
    public static event Action? UpdateStateChanged;

    OverlayWindow? _overlay;
    SettingsWindow? _settingsWindow;
    Mutex? _mutex;
    EventWaitHandle? _showSignal;
    readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(600) };
    readonly DispatcherTimer _updateTimer = new() { Interval = TimeSpan.FromHours(12) };

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Single instance: a second start just opens the settings of the running one.
        _mutex = new Mutex(true, "jonsolberg.Encore.Instance", out bool first);
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "jonsolberg.Encore.Show");
        if (!first)
        {
            _showSignal.Set();
            Shutdown();
            return;
        }
        var signal = _showSignal;
        new Thread(() =>
        {
            while (signal.WaitOne()) Dispatcher.InvokeAsync(() => OpenSettings());
        }) { IsBackground = true }.Start();

        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += (_, ex) => ex.Handled = true; // never crash an overlay over a stray error

        Settings = Settings.Load();
        Loc.I.Set(Settings.Language);
        Theme.Apply(Settings);
        Autostart.Refresh();

        Media = new MediaService(Dispatcher) { Pinned = Settings.PreferredSource };
        Tray = new TrayIcon();
        _overlay = new OverlayWindow();

        Settings.PropertyChanged += OnSettingChanged;
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); Settings.Save(); };
        // Windows sends these for many unrelated reasons (also when windows are maximised or
        // go fullscreen), so only react when dark mode or the accent colour really changed.
        string themeSig = Theme.Signature(Settings);
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, ev) =>
        {
            if (ev.Category is not (Microsoft.Win32.UserPreferenceCategory.General or Microsoft.Win32.UserPreferenceCategory.Color))
                return;
            Dispatcher.InvokeAsync(() =>
            {
                var sig = Theme.Signature(Settings);
                if (sig == themeSig) return;
                themeSig = sig;
                Theme.Apply(Settings);
                _overlay?.ApplySettings(wake: false);
            });
        };

        await Media.InitAsync();

        if (Settings.FirstRun)
        {
            Settings.FirstRun = false;
            Settings.Save();
            Tray.Balloon("Encore", Loc.T("RunningBalloon"), () => OpenSettings());
        }

        if (e.Args.Contains("--updated"))
            Tray.Balloon("Encore", Loc.F("UpdatedBalloon", Updater.CurrentText));
        else if (e.Args.Contains("--update-failed"))
            Tray.Balloon(Loc.T("InstallFailed"), Loc.T("UpdateFailedBalloon"),
                () => Updater.OpenUrl(Updater.RepoUrl + "/releases/latest"));

        if (Settings.CheckForUpdates)
        {
            _ = CheckForUpdatesAsync(silent: true);
            _updateTimer.Tick += (_, _) => { if (Settings.CheckForUpdates) _ = CheckForUpdatesAsync(silent: true); };
            _updateTimer.Start();
        }
    }

    void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(Settings.Language):
                Loc.I.Set(Settings.Language);
                break;
            case nameof(Settings.Theme):
            case nameof(Settings.Backdrop):
                Theme.Apply(Settings);
                break;
            case nameof(Settings.PreferredSource):
                Media.Pinned = Settings.PreferredSource;
                Media.PickSession();
                break;
            case nameof(Settings.OverlayVisible):
                _overlay?.UpdateVisibility();
                break;
            case nameof(Settings.StartWithWindows):
                return; // stored in the registry
        }
        if (e.PropertyName != nameof(Settings.OverlayVisible))
            _overlay?.ApplySettings();
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    SettingsWindow NewSettingsWindow()
    {
        var w = new SettingsWindow();
        w.Closed += (_, _) => { if (_settingsWindow == w) _settingsWindow = null; };
        _settingsWindow = w;
        return w;
    }

    /// <summary>Opens a fresh settings window in the same place, so a new theme applies everywhere.</summary>
    public void ReopenSettings()
    {
        var old = _settingsWindow;
        if (old == null) return;
        var w = NewSettingsWindow();
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.Left = old.Left;
        w.Top = old.Top;
        w.Width = old.Width;
        w.Height = old.Height;
        w.Show();
        w.Tabs.SelectedIndex = old.Tabs.SelectedIndex;
        w.Activate();
        old.Close();
    }

    public void OpenSettings(bool about = false, bool checkNow = false)
    {
        if (_settingsWindow == null)
            NewSettingsWindow().Show();
        if (_settingsWindow!.WindowState == WindowState.Minimized)
            _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
        if (about) _settingsWindow.ShowAbout();
        if (checkNow) _ = CheckForUpdatesAsync(silent: false);
    }

    /// <summary>Checks GitHub for a newer release. Returns false if the check itself failed.</summary>
    public async Task<bool> CheckForUpdatesAsync(bool silent)
    {
        UpdateStatus = Loc.T("Checking");
        UpdateStateChanged?.Invoke();
        try
        {
            var r = await Updater.CheckAsync();
            bool isNew = r != null && (AvailableUpdate == null || AvailableUpdate.Version != r.Version);
            AvailableUpdate = r;
            UpdateStatus = r != null ? Loc.F("UpdateAvailable", r.Version.ToString(3)) : Loc.T("UpToDate");
            UpdateStateChanged?.Invoke();
            if (r != null && isNew && silent)
                Tray?.Balloon(Loc.T("UpdateBalloonTitle"), Loc.F("UpdateBalloon", r.Version.ToString(3)),
                    () => OpenSettings(about: true));
            return true;
        }
        catch
        {
            UpdateStatus = silent ? "" : Loc.T("UpdateFailed");
            UpdateStateChanged?.Invoke();
            return false;
        }
    }

    public static string UpdateStatus { get; set; } = "";

    public async Task InstallUpdateAsync()
    {
        var r = AvailableUpdate;
        if (r == null) return;
        try
        {
            await Updater.InstallAsync(r, new Progress<double>(p =>
            {
                UpdateStatus = Loc.F("Downloading", p);
                UpdateStateChanged?.Invoke();
            }));
            if (r.ExeUrl != null) Quit();
        }
        catch
        {
            UpdateStatus = Loc.T("InstallFailed");
            UpdateStateChanged?.Invoke();
        }
    }

    public void Quit()
    {
        _saveTimer.Stop();
        Settings.Save();
        _overlay?.Shutdown();
        Tray?.Dispose();
        Tray = null;
        _mutex?.ReleaseMutex();
        Shutdown();
    }
}
