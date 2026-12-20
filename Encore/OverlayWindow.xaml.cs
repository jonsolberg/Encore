using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using WF = System.Windows.Forms;

namespace Encore;

public partial class OverlayWindow : Window
{
    static Settings S => App.Settings;
    static MediaService Media => App.Media;

    readonly IntPtr _hwnd;
    readonly DispatcherTimer _timer;
    DateTime _lastWake = DateTime.Now;
    bool _ctrlInteract;
    bool _fullscreen;
    double _opacityTarget = -1;
    int _tick;
    bool _hotkeysOn;
    bool _fadedOut;      // fully faded: invisible and click-through until the next song
    bool _clickThroughOn;
    // Wake-up on media changes: a change must hold for a moment before it counts,
    // so apps that briefly re-send their info (Firefox on tab switch / fullscreen) don't wake it.
    string _shownTrack = "";
    bool _shownPlaying;
    string _candTrack = "";
    bool _candPlaying;
    bool _candPending;
    DateTime _candSince;

    const int HK_PLAY = 1, HK_PREV = 2, HK_NEXT = 3, HK_TOGGLE = 4, HK_CLICK = 5;

    public OverlayWindow()
    {
        InitializeComponent();

        _hwnd = new WindowInteropHelper(this).EnsureHandle();
        // Keep it out of Alt+Tab and don't steal focus when clicked.
        Native.SetExStyle(_hwnd, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE, true);
        HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);

        SizeChanged += (_, _) => Dispatcher.InvokeAsync(ApplyPosition, DispatcherPriority.Background);
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.InvokeAsync(ApplyPosition);

        Media.Changed += UpdateMedia;
        Loc.I.Changed += UpdateMedia;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += Tick;
        _timer.Start();

        ApplySettings();
        UpdateMedia();
    }

    // ---------- settings ----------

    public void ApplySettings(bool wake = true)
    {
        double z = S.Size switch { OverlaySize.Small => 0.85, OverlaySize.Large => 1.25, _ => 1.0 };
        Zoom.ScaleX = Zoom.ScaleY = z;

        bool textOnly = S.Backdrop == Backdrop.TextOnly;
        Card.BorderThickness = new Thickness(textOnly ? 0 : 1);
        TextShadow.Color = (Color)Application.Current.Resources["OverlayShadowColor"];
        TextShadow.BlurRadius = 8;
        TextShadow.Opacity = 0.9;
        Body.Effect = textOnly ? TextShadow : null;

        ArtBox.Visibility = S.ShowArt ? Visibility.Visible : Visibility.Collapsed;
        ControlsRow.Visibility = S.ShowControls ? Visibility.Visible : Visibility.Collapsed;

        _ctrlInteract = false;
        UpdateClickThrough();

        RegisterHotkeys(S.Hotkeys);
        _opacityTarget = -1; // force re-evaluation in Tick
        if (wake) Wake();
        UpdateMedia();
        ApplyPosition();
    }

    void Wake()
    {
        _lastWake = DateTime.Now;
        if (_fadedOut)
        {
            _fadedOut = false;
            UpdateClickThrough();
        }
    }

    void UpdateClickThrough()
    {
        bool on = _fadedOut || (S.ClickThrough && !_ctrlInteract);
        if (on == _clickThroughOn) return;
        _clickThroughOn = on;
        Native.SetExStyle(_hwnd, Native.WS_EX_TRANSPARENT, on);
    }

    // ---------- media ----------

    void UpdateMedia()
    {
        var m = Media.Current;
        bool has = m.HasSession;

        // Note media changes; Tick decides when they're real (see CheckMediaChange).
        if (!has)
        {
            _shownTrack = "";
            _candPending = false;
        }
        else if (m.Title.Length > 0)
        {
            string track = m.Title + "|" + m.Artist;
            if (!_candPending ? (track != _shownTrack || m.IsPlaying != _shownPlaying)
                              : (track != _candTrack || m.IsPlaying != _candPlaying))
            {
                _candTrack = track;
                _candPlaying = m.IsPlaying;
                _candSince = DateTime.Now;
                _candPending = true;
            }
        }

        if (!has)
        {
            TitleText.Text = Loc.T("NothingPlaying");
            ArtistText.Text = Loc.T("NothingPlayingSub");
        }
        else
        {
            TitleText.Text = m.Title.Length > 0 ? m.Title : m.SourceName;
            ArtistText.Text = m.Artist;
        }
        ArtistText.Visibility = ArtistText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        SourceText.Text = m.SourceName;
        SourceText.Visibility = S.ShowSource && has && m.Title.Length > 0 && m.SourceName.Length > 0
            ? Visibility.Visible : Visibility.Collapsed;

        if (m.Art != null)
        {
            ArtBox.Background = new ImageBrush(m.Art) { Stretch = Stretch.UniformToFill };
            ArtPlaceholder.Visibility = Visibility.Collapsed;
        }
        else
        {
            ArtBox.SetResourceReference(Border.BackgroundProperty, "OverlayTrack");
            ArtPlaceholder.Visibility = Visibility.Visible;
        }

        PlayBtn.Content = m.IsPlaying ? "" : "";
        PlayBtn.IsEnabled = has && m.CanPlayPause;
        PrevBtn.IsEnabled = has && m.CanPrevious;
        NextBtn.IsEnabled = has && m.CanNext;
        StopBtn.IsEnabled = has && m.CanStop;

        ProgressRow.Visibility = S.ShowProgress && has && m.Duration > TimeSpan.Zero
            ? Visibility.Visible : Visibility.Collapsed;
        Bar.Cursor = m.CanSeek ? Cursors.Hand : Cursors.Arrow;

        UpdateProgress();
        UpdateVisibility();
        App.Tray?.SetTooltip(has && m.Title.Length > 0 ? $"{m.Title} – {m.Artist}" : "Encore");
    }

    void UpdateProgress()
    {
        if (ProgressRow.Visibility != Visibility.Visible) return;
        var m = Media.Current;
        var pos = m.LivePosition;
        var len = m.Duration;
        double f = len.TotalSeconds > 0 ? pos.TotalSeconds / len.TotalSeconds : 0;
        BarFill.Width = Math.Max(0, BarTrack.ActualWidth * Math.Clamp(f, 0, 1));
        BarKnob.Margin = new Thickness(Math.Max(0, BarFill.Width - BarKnob.Width / 2), 0, 0, 0);
        PosText.Text = Fmt(pos);
        LenText.Text = Fmt(len);
    }

    static string Fmt(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{(int)t.TotalMinutes}:{t.Seconds:00}";

    // ---------- visibility & position ----------

    public void UpdateVisibility()
    {
        bool want = S.OverlayVisible
                    && !(S.HideWhenNoMedia && !Media.Current.HasSession)
                    && !(S.HideInFullscreen && _fullscreen);
        if (want && !IsVisible)
        {
            // No Wake() here: coming back after a fullscreen app shouldn't pop it up.
            Show();
            Dispatcher.InvokeAsync(ApplyPosition, DispatcherPriority.Loaded);
        }
        else if (!want && IsVisible)
        {
            Hide();
        }
    }

    public void ApplyPosition()
    {
        if (!Native.GetWindowRect(_hwnd, out var r)) return;
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        if (w <= 0 || h <= 0) return;

        double dpi = Native.GetDpiForWindow(_hwnd) / 96.0;
        if (dpi <= 0) dpi = 1;
        int x, y;

        if (S.Corner == Corner.Custom)
        {
            var wa = WF.Screen.FromPoint(new System.Drawing.Point(S.CustomX + w / 2, S.CustomY + h / 2)).WorkingArea;
            x = Math.Clamp(S.CustomX, wa.Left, Math.Max(wa.Left, wa.Right - w));
            y = Math.Clamp(S.CustomY, wa.Top, Math.Max(wa.Top, wa.Bottom - h));
        }
        else
        {
            var wa = Screens.Get(S.Monitor).WorkingArea;
            int m = (int)Math.Round(S.Margin * dpi);
            bool left = S.Corner is Corner.TopLeft or Corner.BottomLeft;
            bool top = S.Corner is Corner.TopLeft or Corner.TopRight;
            x = left ? wa.Left + m : wa.Right - w - m;
            y = top ? wa.Top + m : wa.Bottom - h - m;
        }

        Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    /// <summary>After a drag: snap to a corner if close to one, otherwise keep the exact spot.</summary>
    void AfterDrag()
    {
        if (!Native.GetWindowRect(_hwnd, out var r)) return;
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        double dpi = Math.Max(1, Native.GetDpiForWindow(_hwnd) / 96.0);
        var screen = WF.Screen.FromPoint(new System.Drawing.Point(r.Left + w / 2, r.Top + h / 2));
        var wa = screen.WorkingArea;
        int m = (int)Math.Round(S.Margin * dpi);

        var corners = new (Corner c, int x, int y)[]
        {
            (Corner.TopLeft, wa.Left + m, wa.Top + m),
            (Corner.TopRight, wa.Right - w - m, wa.Top + m),
            (Corner.BottomLeft, wa.Left + m, wa.Bottom - h - m),
            (Corner.BottomRight, wa.Right - w - m, wa.Bottom - h - m),
        };
        var best = corners.OrderBy(c => Math.Pow(c.x - r.Left, 2) + Math.Pow(c.y - r.Top, 2)).First();
        double dist = Math.Sqrt(Math.Pow(best.x - r.Left, 2) + Math.Pow(best.y - r.Top, 2));

        if (dist < 60 * dpi)
        {
            S.Monitor = Screens.IndexOf(screen);
            S.Corner = best.c;
        }
        else
        {
            S.CustomX = r.Left;
            S.CustomY = r.Top;
            S.Corner = Corner.Custom;
        }
        ApplyPosition();
    }

    // ---------- timer: progress, hover, fade, fullscreen ----------

    void CheckMediaChange()
    {
        if (!_candPending || (DateTime.Now - _candSince).TotalMilliseconds < 900) return;
        _candPending = false;
        bool firstMedia = _shownTrack.Length == 0;
        bool changed = _candTrack != _shownTrack || _candPlaying != _shownPlaying;
        _shownTrack = _candTrack;
        _shownPlaying = _candPlaying;
        if (changed && (!firstMedia || _candPlaying)) Wake();
    }

    void Tick(object? sender, EventArgs e)
    {
        _tick++;
        UpdateProgress();
        CheckMediaChange();
        if (_tick % 4 == 0) Media.Poll();

        bool hover = false;
        if (IsVisible && Native.GetCursorPos(out var p) && Native.GetWindowRect(_hwnd, out var r))
            hover = p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom;
        // Hovering keeps it awake, but doesn't bring it back once fully faded out.
        if (hover && !_fadedOut) _lastWake = DateTime.Now;

        // Click-through: holding Ctrl over the overlay makes it clickable.
        bool ctrl = S.ClickThrough && hover && (Native.GetAsyncKeyState(Native.VK_CONTROL) & 0x8000) != 0;
        if (ctrl != _ctrlInteract) _ctrlInteract = ctrl;

        bool idle = S.FadeWhenIdle && (DateTime.Now - _lastWake).TotalSeconds > S.FadeDelay;
        if (idle && S.FadeCompletely && !_fadedOut) _fadedOut = true;
        if (!idle) _fadedOut = false;
        UpdateClickThrough();

        double target = S.Opacity;
        if (idle) target = S.FadeCompletely ? 0 : Math.Max(0.12, S.Opacity * 0.25);
        if (Math.Abs(target - _opacityTarget) > 0.005)
        {
            bool first = _opacityTarget < 0;
            _opacityTarget = target;
            BeginAnimation(OpacityProperty, new DoubleAnimation(target,
                TimeSpan.FromMilliseconds(first ? 0 : target < Opacity ? 1200 : 250)));
        }

        if (_tick % 4 == 0)
        {
            bool fs = S.HideInFullscreen && Native.FullscreenAppRunning();
            if (fs != _fullscreen)
            {
                _fullscreen = fs;
                UpdateVisibility();
            }
            // Something else may have taken topmost; take it back quietly.
            if (IsVisible && _tick % 20 == 0)
                Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }
    }

    // ---------- hotkeys ----------

    void RegisterHotkeys(bool on)
    {
        if (_hotkeysOn)
        {
            for (int id = HK_PLAY; id <= HK_CLICK; id++) Native.UnregisterHotKey(_hwnd, id);
            _hotkeysOn = false;
        }
        if (!on) return;
        uint mods = Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT;
        Native.RegisterHotKey(_hwnd, HK_PLAY, mods, 0x50);   // P
        Native.RegisterHotKey(_hwnd, HK_PREV, mods, 0x25);   // Left
        Native.RegisterHotKey(_hwnd, HK_NEXT, mods, 0x27);   // Right
        Native.RegisterHotKey(_hwnd, HK_TOGGLE, mods, 0x48); // H
        Native.RegisterHotKey(_hwnd, HK_CLICK, mods, 0x54);  // T
        _hotkeysOn = true;
    }

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Native.WM_HOTKEY)
        {
            switch (wParam.ToInt32())
            {
                case HK_PLAY: Media.PlayPause(); break;
                case HK_PREV: Media.Previous(); break;
                case HK_NEXT: Media.Next(); break;
                case HK_TOGGLE: S.OverlayVisible = !S.OverlayVisible; break;
                case HK_CLICK: S.ClickThrough = !S.ClickThrough; break;
            }
            Wake();
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Shutdown()
    {
        _timer.Stop();
        RegisterHotkeys(false);
    }

    // ---------- input ----------

    void Card_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            App.Instance.OpenSettings();
            return;
        }
        try { DragMove(); } catch { return; }
        AfterDrag();
    }

    void Bar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (Bar.ActualWidth > 0) Media.Seek(e.GetPosition(Bar).X / Bar.ActualWidth);
    }

    void Bar_MouseEnter(object sender, MouseEventArgs e) => BarKnob.Visibility = Visibility.Visible;
    void Bar_MouseLeave(object sender, MouseEventArgs e) => BarKnob.Visibility = Visibility.Hidden;

    void SourceText_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        S.PreferredSource = Media.CycleSource();
    }

    void Play_Click(object sender, RoutedEventArgs e) => Media.PlayPause();
    void Stop_Click(object sender, RoutedEventArgs e) => Media.Stop();
    void Prev_Click(object sender, RoutedEventArgs e) => Media.Previous();
    void Next_Click(object sender, RoutedEventArgs e) => Media.Next();
    void Settings_Click(object sender, RoutedEventArgs e) => App.Instance.OpenSettings();

    void Card_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        Menu.Items.Clear();
        Menu.Items.Add(Item(Loc.T("Settings"), () => App.Instance.OpenSettings()));
        Menu.Items.Add(new Separator { Style = (Style)FindResource("MenuSeparator") });
        foreach (var c in new[] { Corner.TopLeft, Corner.TopRight, Corner.BottomLeft, Corner.BottomRight })
        {
            var corner = c;
            var mi = Item(Loc.T(c.ToString()), () => S.Corner = corner);
            mi.IsChecked = S.Corner == c;
            Menu.Items.Add(mi);
        }
        Menu.Items.Add(new Separator { Style = (Style)FindResource("MenuSeparator") });
        var ct = Item(Loc.T("ClickThroughShort"), () => S.ClickThrough = !S.ClickThrough);
        ct.IsChecked = S.ClickThrough;
        Menu.Items.Add(ct);
        Menu.Items.Add(Item(Loc.T("HideOverlay"), () => S.OverlayVisible = false));
        Menu.Items.Add(new Separator { Style = (Style)FindResource("MenuSeparator") });
        Menu.Items.Add(Item(Loc.T("Exit"), () => App.Instance.Quit()));
    }

    static MenuItem Item(string header, Action a)
    {
        var mi = new MenuItem { Header = header };
        mi.Click += (_, _) => a();
        return mi;
    }
}
