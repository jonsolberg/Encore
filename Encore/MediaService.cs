using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using GSession = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using GManager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using GStatus = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace Encore;

public sealed class MediaInfo
{
    public bool HasSession;
    public string Title = "";
    public string Artist = "";
    public string Album = "";
    public string SourceId = "";
    public string SourceName = "";
    public BitmapSource? Art;
    public bool IsPlaying;
    public bool CanPlayPause, CanNext, CanPrevious, CanStop, CanSeek;
    public TimeSpan Position, Start, End;
    public DateTimeOffset PositionUpdated;

    public TimeSpan Duration => End - Start;

    /// <summary>Position now, extrapolated since the app last reported it.</summary>
    public TimeSpan LivePosition
    {
        get
        {
            var p = Position - Start;
            if (IsPlaying && PositionUpdated.Year > 2000)
                p += DateTimeOffset.Now - PositionUpdated;
            if (p < TimeSpan.Zero) p = TimeSpan.Zero;
            if (Duration > TimeSpan.Zero && p > Duration) p = Duration;
            return p;
        }
    }
}

/// <summary>Wraps the Windows media session API (what the volume flyout uses).</summary>
public sealed class MediaService
{
    readonly Dispatcher _ui;
    GManager? _mgr;
    GSession? _session;
    string _artKey = "";
    BitmapSource? _art;

    public MediaInfo Current { get; private set; } = new();
    public event Action? Changed;
    /// <summary>Raised when a new track starts (title/artist changed).</summary>
    public event Action? TrackChanged;

    /// <summary>AUMID of a pinned app, or null to follow Windows' current session.</summary>
    public string? Pinned { get; set; }

    public MediaService(Dispatcher ui) => _ui = ui;

    public async Task InitAsync()
    {
        try
        {
            _mgr = await GManager.RequestAsync();
            _mgr.CurrentSessionChanged += (_, _) => _ui.InvokeAsync(PickSession);
            _mgr.SessionsChanged += (_, _) => _ui.InvokeAsync(PickSession);
            PickSession();
        }
        catch
        {
            Current = new MediaInfo();
            Changed?.Invoke();
        }
    }

    public IReadOnlyList<(string Id, string Name)> Sessions()
    {
        if (_mgr == null) return Array.Empty<(string, string)>();
        try
        {
            return _mgr.GetSessions()
                .Select(s => (s.SourceAppUserModelId, FriendlyName(s.SourceAppUserModelId)))
                .ToList();
        }
        catch { return Array.Empty<(string, string)>(); }
    }

    public void PickSession()
    {
        if (_mgr == null) return;
        GSession? s = null;
        try
        {
            var all = _mgr.GetSessions();
            if (Pinned != null)
                s = all.FirstOrDefault(x => x.SourceAppUserModelId == Pinned);
            s ??= _mgr.GetCurrentSession() ?? all.FirstOrDefault();
        }
        catch { }

        if (!ReferenceEquals(s, _session))
        {
            if (_session != null)
            {
                _session.MediaPropertiesChanged -= OnProps;
                _session.PlaybackInfoChanged -= OnPlayback;
                _session.TimelinePropertiesChanged -= OnTimeline;
            }
            _session = s;
            if (_session != null)
            {
                _session.MediaPropertiesChanged += OnProps;
                _session.PlaybackInfoChanged += OnPlayback;
                _session.TimelinePropertiesChanged += OnTimeline;
            }
        }
        _ = RefreshAsync(true);
    }

    /// <summary>Switch to the next open media app (and remember it).</summary>
    public string? CycleSource()
    {
        var list = Sessions();
        if (list.Count < 2) return Pinned;
        int i = list.ToList().FindIndex(x => x.Id == Current.SourceId);
        Pinned = list[(i + 1) % list.Count].Id;
        PickSession();
        return Pinned;
    }

    void OnProps(GSession s, MediaPropertiesChangedEventArgs e) => _ui.InvokeAsync(() => RefreshAsync(true));
    void OnPlayback(GSession s, PlaybackInfoChangedEventArgs e) => _ui.InvokeAsync(() => RefreshAsync(false));
    void OnTimeline(GSession s, TimelinePropertiesChangedEventArgs e) => _ui.InvokeAsync(() => RefreshAsync(false));

    async Task RefreshAsync(bool props)
    {
        var s = _session;
        var info = new MediaInfo();
        if (s == null)
        {
            Publish(info);
            return;
        }

        try
        {
            info.HasSession = true;
            info.SourceId = s.SourceAppUserModelId ?? "";
            info.SourceName = FriendlyName(info.SourceId);

            if (props || Current.SourceId != info.SourceId)
            {
                var mp = await s.TryGetMediaPropertiesAsync();
                if (!ReferenceEquals(s, _session)) return; // switched while waiting
                info.Title = mp?.Title ?? "";
                info.Artist = string.IsNullOrEmpty(mp?.Artist) ? mp?.AlbumArtist ?? "" : mp!.Artist;
                info.Album = mp?.AlbumTitle ?? "";

                string key = info.SourceId + "|" + info.Title + "|" + info.Artist + "|" + info.Album;
                if (key != _artKey)
                {
                    _artKey = key;
                    _art = mp?.Thumbnail != null ? await LoadArtAsync(mp.Thumbnail) : null;
                }
            }
            else
            {
                info.Title = Current.Title;
                info.Artist = Current.Artist;
                info.Album = Current.Album;
            }
            info.Art = _art;

            var pb = s.GetPlaybackInfo();
            info.IsPlaying = pb.PlaybackStatus == GStatus.Playing;
            var c = pb.Controls;
            info.CanPlayPause = c.IsPlayPauseToggleEnabled || c.IsPlayEnabled || c.IsPauseEnabled;
            info.CanNext = c.IsNextEnabled;
            info.CanPrevious = c.IsPreviousEnabled;
            info.CanStop = c.IsStopEnabled;
            info.CanSeek = c.IsPlaybackPositionEnabled;

            var tl = s.GetTimelineProperties();
            info.Start = tl.StartTime;
            info.End = tl.EndTime;
            info.Position = tl.Position;
            info.PositionUpdated = tl.LastUpdatedTime;
        }
        catch
        {
            // Session went away mid-read; show what we have.
        }
        Publish(info);
    }

    void Publish(MediaInfo info)
    {
        bool newTrack = info.HasSession && (info.Title != Current.Title || info.Artist != Current.Artist)
                        && info.Title.Length > 0;
        Current = info;
        Changed?.Invoke();
        if (newTrack) TrackChanged?.Invoke();
    }

    static async Task<BitmapSource?> LoadArtAsync(Windows.Storage.Streams.IRandomAccessStreamReference r)
    {
        try
        {
            using var ras = await r.OpenReadAsync();
            using var src = ras.AsStreamForRead();
            var ms = new MemoryStream();
            await src.CopyToAsync(ms);
            ms.Position = 0;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 192;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    /// <summary>
    /// Some apps don't raise PlaybackInfoChanged when the keyboard's media keys are used,
    /// so the overlay polls the cheap playback/timeline state about once a second.
    /// </summary>
    public void Poll()
    {
        if (_mgr == null) return;
        try
        {
            if (Pinned == null)
            {
                var cur = _mgr.GetCurrentSession();
                if ((cur?.SourceAppUserModelId ?? "") != Current.SourceId)
                {
                    PickSession();
                    return;
                }
            }
            var s = _session;
            if (s == null) return;
            var pb = s.GetPlaybackInfo();
            var c = pb.Controls;
            var tl = s.GetTimelineProperties();
            bool playing = pb.PlaybackStatus == GStatus.Playing;
            if (playing != Current.IsPlaying
                || c.IsNextEnabled != Current.CanNext
                || c.IsPreviousEnabled != Current.CanPrevious
                || tl.EndTime != Current.End
                || tl.LastUpdatedTime != Current.PositionUpdated)
                _ = RefreshAsync(false);
        }
        catch { }
    }

    // ---- commands ----
    public async void PlayPause() { try { if (_session != null) await _session.TryTogglePlayPauseAsync(); } catch { } }
    public async void Stop() { try { if (_session != null) await _session.TryStopAsync(); } catch { } }
    public async void Next() { try { if (_session != null) await _session.TrySkipNextAsync(); } catch { } }
    public async void Previous() { try { if (_session != null) await _session.TrySkipPreviousAsync(); } catch { } }

    public async void Seek(double fraction)
    {
        try
        {
            var c = Current;
            if (_session == null || !c.CanSeek || c.Duration <= TimeSpan.Zero) return;
            var target = c.Start + TimeSpan.FromTicks((long)(c.Duration.Ticks * Math.Clamp(fraction, 0, 1)));
            await _session.TryChangePlaybackPositionAsync(target.Ticks);
        }
        catch { }
    }

    /// <summary>Turns an AUMID like "Spotify.exe" or "Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic" into a name.</summary>
    public static string FriendlyName(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        var l = id.ToLowerInvariant();
        if (l.Contains("spotify")) return "Spotify";
        if (l.Contains("msedge")) return "Microsoft Edge";
        if (l.Contains("chrome")) return "Google Chrome";
        if (l.Contains("firefox") || l.Contains("308046b0af4a39cb")) return "Firefox";
        if (l.Contains("brave")) return "Brave";
        if (l.Contains("opera")) return "Opera";
        if (l.Contains("vivaldi")) return "Vivaldi";
        if (l.Contains("zunemusic")) return "Media Player";
        if (l.Contains("zunevideo")) return "Movies & TV";
        if (l.Contains("vlc")) return "VLC";
        if (l.Contains("foobar")) return "foobar2000";
        if (l.Contains("musicbee")) return "MusicBee";
        if (l.Contains("tidal")) return "TIDAL";
        if (l.Contains("deezer")) return "Deezer";
        if (l.Contains("applemusic") || l.Contains("itunes")) return "Apple Music";
        if (l.Contains("discord")) return "Discord";

        var name = id;
        int bang = name.IndexOf('!');
        if (bang >= 0) name = name[(bang + 1)..];
        int us = name.IndexOf('_');
        if (us > 0) name = name[..us];
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        int dot = name.LastIndexOf('.');
        if (dot >= 0 && dot < name.Length - 1) name = name[(dot + 1)..];
        return name.Length > 0 ? char.ToUpper(name[0]) + name[1..] : id;
    }
}
