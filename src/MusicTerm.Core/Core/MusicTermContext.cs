using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MusicTerm.Ai;
using MusicTerm.Audio;
using MusicTerm.Audio.Dsp;
using MusicTerm.Commands;
using MusicTerm.Data;
using MusicTerm.Diagnostics;
using MusicTerm.Input;
using MusicTerm.Library;
using MusicTerm.Lyrics;
using MusicTerm.Platform;
using MusicTerm.Remote;
using MusicTerm.Rendering;
using MusicTerm.TimeTravel;
using MusicTerm.UI;
using MusicTerm.UI.Context;

namespace MusicTerm.Core
{
    /// <summary>
    /// The composition root: owns every service, applies saved state, and runs one <see cref="Tick"/> per UI frame
    /// (input, audio, timers, rendering into <see cref="Screen"/>). Everything here runs on the UI thread; background
    /// work reports back through <see cref="Post"/>.
    /// </summary>
    public sealed class MusicTermContext : IDisposable
    {
        // services
        public AppPaths Paths { get; }
        public IHostServices Host { get; }
        public IClock Clock { get; }
        public AudioEngine Audio { get; }
        public LibraryService Library { get; }
        public PlaylistManager Playlists { get; } = new();
        public Favorites Favorites { get; } = new();
        public ListeningStats Stats { get; }
        public LyricsService Lyrics { get; }
        public LyricsIndex LyricIndex { get; } = new();
        public TimeTravelController TimeTravel { get; }
        public Guardian Guardian { get; } = new();
        public ResourceMonitor Monitor { get; } = new();
        public SpectrumVisualizer Spectrum { get; } = new(20);
        public CommandRegistry Commands { get; } = new();
        public CommandPalette Palette { get; } = new();
        public PromptState Prompt { get; } = new();
        public UiContextAnalyzer UiContext { get; } = new();
        public ModeManager Modes { get; }
        public InputManager Input { get; }

        // rendering
        public ScreenBuffer Screen { get; }
        public Canvas Canvas { get; }
        public Theme Theme { get; private set; } = Themes.ClassicDark;
        public GridSize Grid { get; private set; } = GridSize.Compact;
        /// <summary>The theme to paint with right now (the base theme, nudged by loudness when "Reactive accent" is on).</summary>
        public Theme PresentationTheme { get; private set; } = Themes.ClassicDark;

        // settings kept on the context
        public string? LyricsRootPath { get; set; }
        public int LyricsOffsetMs { get; set; }
        public Dictionary<string, string> LyricsOverrides { get; }
        public Dictionary<string, int> LyricsOffsetsMs { get; }
        public bool VisualizerEnabled { get; set; } = true;
        public bool ReactiveAccent { get; set; }
        public bool AiEnabled { get; set; }
        public string AiEndpoint { get; set; } = OllamaClient.DefaultEndpoint;
        public string? AiModel { get; set; }
        public int? WindowX { get; set; }
        public int? WindowY { get; set; }

        // per-mode UI state
        public LibraryUiState LibraryUi { get; } = new();
        public PlaylistUiState PlaylistUi { get; } = new();
        public InstructionUiState InstructionUi { get; set; } = new();
        public SettingsUiState SettingsUi { get; } = new();
        public StatsUiState StatsUi { get; } = new();
        public LyricSearchUiState LyricSearchUi { get; } = new();
        public AiMixUiState AiUi { get; } = new();

        public bool ExitRequested { get; private set; }
        public bool BackgroundWork { get; }

        private readonly MusicTermOptions _options;
        private readonly AppStateStore _store;
        private readonly ConcurrentQueue<Action> _posted = new();
        private readonly ScreenBuffer _previous;
        private readonly RemoteControl? _remote;

        private AppState? _pendingSession;
        private bool _dirty;
        private DateTime _lastSave = DateTime.UtcNow, _lastTick = DateTime.UtcNow, _lastSample = DateTime.MinValue, _lastPositionNote = DateTime.UtcNow;
        private string? _toast;
        private DateTime _toastUntil;
        private long _spectrumCounter = -1;
        private readonly HashSet<string> _lyricIndexAttempted = new(LibraryService.PathComparer);
        private int _indexing;
        public int LyricIndexTotal { get; private set; }
        public int LyricIndexDone { get; private set; }
        public bool LyricIndexRunning => Volatile.Read(ref _indexing) == 1;

        public MusicTermContext(MusicTermOptions options)
        {
            _options = options;
            Paths = options.Paths;
            Host = options.Host;
            Clock = options.Clock;
            BackgroundWork = options.BackgroundWork;
            Paths.EnsureCreated();

            _store = new AppStateStore(Paths.StateFile) { LegacyFile = options.LegacyStateFile };
            var state = _store.Load() ?? new AppState();

            Audio = new AudioEngine(options.Backend, Clock);
            Library = new LibraryService(options.Tags, Paths.LibraryCacheFile);
            Stats = new ListeningStats(Clock);
            Stats.Load(Paths.StatsFile);

            LyricsOverrides = state.LyricsOverrides ?? new();
            LyricsOffsetsMs = state.LyricsOffsetsMs ?? new();
            Lyrics = new LyricsService { Tags = options.Tags, LyricsOverrides = LyricsOverrides, LyricsOffsetsMs = LyricsOffsetsMs };
            TimeTravel = new TimeTravelController(Audio, Lyrics);

            Grid = state.GridSize;
            var (cols, rows) = GridSizes.Dimensions(Grid);
            Screen = new ScreenBuffer(cols, rows);
            _previous = new ScreenBuffer(cols, rows);
            Canvas = new Canvas(Screen);

            ApplyState(state);

            Audio.TrackChanged += OnTrackChanged;
            Audio.Error += msg => Post(() => Toast("\u26A0 " + msg, 5));
            Audio.Notice += msg => Post(() => Toast(msg, 4));
            Playlists.Changed += MarkDirty;
            Favorites.Changed += MarkDirty;
            Library.Changed += () => Post(OnLibraryChanged);

            BuiltInCommands.Register(this);
            Modes = new ModeManager(this);
            Input = new InputManager(this);

            Host.SetGridSize(cols, rows);
            Host.Topmost = state.Topmost;
            Host.Opacity = Math.Clamp(state.Opacity, 0.3, 1.0);

            var musicRoot = !string.IsNullOrWhiteSpace(state.MusicRootPath) && Directory.Exists(state.MusicRootPath)
                ? state.MusicRootPath! : AppPaths.DefaultMusicDir();
            Library.SetSort(state.Sort);
            _pendingSession = state;
            if (Library.LoadCache(musicRoot)) TryRestoreSession();
            if (BackgroundWork) _ = Library.RescanAsync(musicRoot);

            if (BackgroundWork && options.EnableRemoteControl)
            {
                _remote = new RemoteControl(options.PipeName ?? RemoteControl.DefaultPipeName(), HandleRemoteAsync);
                _remote.Start();
            }
        }

        // ── state ────────────────────────────────────────────────────────────

        private void ApplyState(AppState s)
        {
            Audio.ResumeOnStartup = s.ResumeOnStartup;
            Audio.Volume = s.Volume;
            Audio.SetPlaybackSpeed(s.PlaybackSpeed);
            Audio.IsShuffled = s.IsShuffled;
            Audio.RepeatMode = s.RepeatMode;
            Audio.Equalizer = EqPresets.ByName(s.EqPreset);

            LyricsRootPath = s.LyricsRootPath;
            LyricsOffsetMs = s.LyricsOffsetMs;
            Lyrics.LyricsRootPath = LyricsRootPath;
            Lyrics.LyricsOffsetMs = LyricsOffsetMs;

            Theme = Themes.ByName(s.Theme); PresentationTheme = Theme;
            VisualizerEnabled = s.VisualizerEnabled;
            ReactiveAccent = s.ReactiveAccent;
            Guardian.Mode = s.BatterySaver;
            AiEnabled = s.AiEnabled;
            // An endpoint you set yourself wins; otherwise OLLAMA_HOST (the Ollama convention) is honoured.
            AiEndpoint = string.IsNullOrWhiteSpace(s.AiEndpoint) || s.AiEndpoint == OllamaClient.DefaultEndpoint
                ? OllamaClient.NormalizeEndpoint(null) : s.AiEndpoint;
            AiModel = s.AiModel;
            WindowX = s.WindowX; WindowY = s.WindowY;

            Favorites.Load(s.Favorites);
            Playlists.Load(s.Playlists);
        }

        public AppState CaptureState()
        {
            var s = new AppState
            {
                Volume = Audio.Volume,
                PlaybackSpeed = Audio.PlaybackSpeed,
                IsShuffled = Audio.IsShuffled,
                RepeatMode = Audio.RepeatMode,
                ResumeOnStartup = Audio.ResumeOnStartup,
                MusicRootPath = Library.RootPath,
                LyricsRootPath = LyricsRootPath,
                LyricsOffsetMs = LyricsOffsetMs,
                LyricsOverrides = new(LyricsOverrides),
                LyricsOffsetsMs = new(LyricsOffsetsMs),
                Theme = Theme.Name,
                GridSize = Grid,
                Topmost = Host.Topmost,
                Opacity = Host.Opacity,
                WindowX = WindowX, WindowY = WindowY,
                ReactiveAccent = ReactiveAccent,
                EqPreset = Audio.Equalizer.Name,
                VisualizerEnabled = VisualizerEnabled,
                BatterySaver = Guardian.Mode,
                Sort = Library.Sort,
                Favorites = Favorites.ToList().ToList(),
                Playlists = Playlists.ToDtos(),
                AiEnabled = AiEnabled, AiEndpoint = AiEndpoint, AiModel = AiModel,
            };

            if (Audio.CurrentTrack != null)
            {
                s.CurrentTrackPath = Audio.CurrentTrack.Path;
                s.PlaybackSeconds = Audio.Position.TotalSeconds;
            }
            foreach (var t in Audio.Queue.PeekAll()) s.QueuePaths.Add(t.Path);
            return s;
        }

        public void SaveNow()
        {
            try { _store.Save(CaptureState()); } catch { /* disk full / read-only: keep running */ }
            try { if (Stats.Dirty) Stats.Save(Paths.StatsFile); } catch { }
            _dirty = false;
            _lastSave = DateTime.UtcNow;
        }

        public void MarkDirty() => _dirty = true;

        private void TryRestoreSession()
        {
            var s = _pendingSession;
            if (s == null || Library.Tracks.Count == 0) return;
            _pendingSession = null;

            foreach (var path in s.QueuePaths)
            {
                var t = Library.FindByPath(path);
                if (t != null) Audio.Queue.Enqueue(t);
            }
            if (Audio.ResumeOnStartup && s.CurrentTrackPath != null)
            {
                var t = Library.FindByPath(s.CurrentTrackPath);
                if (t != null) Audio.Load(t, TimeSpan.FromSeconds(Math.Max(0, s.PlaybackSeconds)));
            }
        }

        private void OnLibraryChanged() => TryRestoreSession();

        // ── events from services ─────────────────────────────────────────────

        private void OnTrackChanged(Track? track)
        {
            Lyrics.LoadForTrack(track);
            Stats.OnTrackStarted(track?.Path);
            LyricsUi.Reset();
            if (track != null && Stats.Dirty) MarkDirty();
        }

        // lyric view state kept here so it resets on every track change
        public LyricsViewState LyricsUi { get; } = new();

        // ── commands used by several places ──────────────────────────────────

        public void ToggleFavoriteCurrent()
        {
            var t = Audio.CurrentTrack;
            if (t == null) { Toast("Nothing playing"); return; }
            Toast(Favorites.Toggle(t.Path) ? "\u2665 Added to favorites" : "Removed from favorites");
        }

        public void CopyNowPlaying()
        {
            var t = Audio.CurrentTrack;
            if (t == null) { Toast("Nothing playing"); return; }
            _ = Host.SetClipboardTextAsync(t.Display);
            Toast("Copied: " + t.Display);
        }

        public void SetMusicFolder(string path)
        {
            Library.LoadCache(path);
            if (BackgroundWork) _ = Library.RescanAsync(path); else Library.Rescan(path);
            Lyrics.MusicRootPath = path;
            LyricIndex.Clear(); _lyricIndexAttempted.Clear();
            MarkDirty();
            Toast("Scanning " + Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, '/')) + "...");
        }

        public void SetLyricsFolder(string path)
        {
            LyricsRootPath = path;
            Lyrics.LyricsRootPath = path;
            Lyrics.LoadForTrack(Audio.CurrentTrack);
            LyricIndex.Clear(); _lyricIndexAttempted.Clear();
            MarkDirty();
            Toast("Lyrics folder set");
        }

        public void SetTheme(Theme t) { Theme = t; PresentationTheme = t; MarkDirty(); Toast("Theme: " + t.Name); }

        public void SetGrid(GridSize size)
        {
            Grid = size;
            var (c, r) = GridSizes.Dimensions(size);
            Screen.Resize(c, r);
            _previous.Resize(c, r);
            Host.SetGridSize(c, r);
            MarkDirty();
            Toast($"Window size: {size} ({c}x{r})");
        }

        public void SetTopmost(bool on) { Host.Topmost = on; MarkDirty(); Toast("Always on top " + (on ? "on" : "off")); }

        // ── lyric search index (built in the background on first use) ───────

        public void EnsureLyricIndex()
        {
            if (!BackgroundWork) { BuildLyricIndex(); return; }
            if (Interlocked.Exchange(ref _indexing, 1) == 1) return;
            Task.Run(() => { try { BuildLyricIndex(); } finally { Volatile.Write(ref _indexing, 0); } });
        }

        public void BuildLyricIndex()
        {
            var tracks = Library.Tracks.Where(t => !_lyricIndexAttempted.Contains(t.Path)).ToList();
            LyricIndexTotal = Library.Tracks.Count; LyricIndexDone = LyricIndexTotal - tracks.Count;
            foreach (var t in tracks)
            {
                try
                {
                    var doc = Lyrics.Resolve(t);
                    if (doc != null) LyricIndex.AddDocument(t.Path, doc);
                }
                catch { /* a bad file must not stop indexing */ }
                _lyricIndexAttempted.Add(t.Path);
                LyricIndexDone++;
            }
        }

        // ── threading helpers ────────────────────────────────────────────────

        /// <summary>Queue work to run on the UI thread at the next tick. Safe from any thread.</summary>
        public void Post(Action action) => _posted.Enqueue(action);

        public void Toast(string message, double seconds = 2.5)
        {
            _toast = message;
            _toastUntil = DateTime.UtcNow.AddSeconds(seconds);
        }

        public void ClearToast() => _toast = null;

        public void RequestExit()
        {
            ExitRequested = true;
            Host.RequestExit();
        }

        private Task<string> HandleRemoteAsync(string line)
        {
            var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Post(() =>
            {
                try { tcs.SetResult(RemoteCommands.Execute(this, line)); }
                catch (Exception ex) { tcs.SetResult("error: " + ex.Message); }
            });
            return tcs.Task;
        }

        // ── the frame ────────────────────────────────────────────────────────

        /// <summary>Milliseconds the host should wait before the next <see cref="Tick"/>.</summary>
        public int SuggestedIntervalMs
        {
            get
            {
                if (Guardian.SaverActive) return 250;
                var mode = Modes.Active.Type;
                bool animated = VisualizerEnabled && Audio.IsPlaying && (mode is ModeType.NowPlaying or ModeType.Visualizer);
                if (animated) return 40;
                return Audio.IsPlaying ? 90 : 150;
            }
        }

        /// <summary>Run one frame. Returns true when <see cref="Screen"/> changed and should be repainted.</summary>
        public bool Tick()
        {
            var now = DateTime.UtcNow;
            double dt = Math.Clamp((now - _lastTick).TotalSeconds, 0, 1);
            _lastTick = now;

            while (_posted.TryDequeue(out var work))
            {
                try { work(); } catch { /* a failed callback must not kill the frame loop */ }
            }

            Input.Poll();
            Audio.Tick();

            if (Audio.IsPlaying && Audio.CurrentTrack != null)
                Stats.AddListening(dt, Audio.Duration.TotalSeconds);

            if ((now - _lastSample).TotalSeconds >= 2)
            {
                _lastSample = now;
                Guardian.Apply(Monitor.Sample());
            }

            UpdateSpectrum();
            PresentationTheme = ReactiveAccent && !Guardian.SaverActive
                ? Theme.WithReactiveAccent(Math.Clamp(Audio.Energy.Current / 0.2, 0, 1)) : Theme;

            if (_toast != null && now > _toastUntil) _toast = null;

            if (Audio.IsPlaying && (now - _lastPositionNote).TotalSeconds >= 20) { _lastPositionNote = now; _dirty = true; }
            if ((_dirty || Stats.Dirty) && (now - _lastSave).TotalSeconds >= 2) SaveNow();

            return Render();
        }

        private void UpdateSpectrum()
        {
            var mode = Modes.Active.Type;
            bool wanted = VisualizerEnabled && !Guardian.SaverActive && (mode is ModeType.NowPlaying or ModeType.Visualizer);
            if (!wanted || !Audio.IsPlaying) { Spectrum.Decay(); return; }

            long counter = Audio.Chain.FrameCounter;
            if (counter == _spectrumCounter) return;
            _spectrumCounter = counter;
            var frame = Audio.Chain.LatestFrame;
            if (frame != null) Spectrum.Update(frame);
        }

        public bool Render()
        {
            Screen.Clear();
            Canvas.Toast = _toast;
            Modes.Active.Render(this);
            Palette.Draw(Canvas, this);
            Prompt.Draw(Canvas);

            if (Screen.ContentEquals(_previous)) return false;
            _previous.CopyFrom(Screen);
            return true;
        }

        /// <summary>Forward a click from the window (below the header).</summary>
        public void Click(int col, int row)
        {
            if (Prompt.Active || Palette.Active) return;
            Modes.Active.HandleClick(col, row, this);
        }

        public void Dispose()
        {
            try { SaveNow(); } catch { }
            _remote?.Dispose();
            Audio.Dispose();
        }
    }

    /// <summary>Scroll state of the lyrics screen; reset whenever the track changes.</summary>
    public sealed class LyricsViewState
    {
        public double Center { get; set; }
        public bool HasCenter { get; set; }
        public int ManualScroll { get; set; }
        public void Reset() { Center = 0; HasCenter = false; ManualScroll = 0; }
    }
}
