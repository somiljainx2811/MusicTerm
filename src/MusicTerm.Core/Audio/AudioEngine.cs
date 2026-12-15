using System;
using System.Collections.Generic;
using MusicTerm.Audio.Dsp;
using MusicTerm.Library;
using MusicTerm.Platform;

namespace MusicTerm.Audio
{
    /// <summary>
    /// Playback logic that is identical on every platform: queue, shuffle, repeat, history, speed, sleep timer.
    /// Decoding and output are delegated to an <see cref="IPlaybackBackend"/>. Everything is called from the UI thread;
    /// backends report end-of-track by flag and the engine picks that up in <see cref="Tick"/>.
    /// </summary>
    public sealed class AudioEngine : IDisposable
    {
        public const double MinSpeed = 0.5;
        public const double MaxSpeed = 4.0;
        private const int HistoryLimit = 100;
        private const int CycleLimit = 2000;

        public event Action<Track?>? TrackChanged;
        public event Action<string>? Error;
        public event Action<string>? Notice;

        public AudioChain Chain { get; } = new();
        public EnergyTracker Energy { get; } = new();
        public PlaybackQueue Queue { get; } = new();
        public PlaybackState State { get; } = new();
        public SleepTimer Sleep { get; }
        public IPlaybackBackend Backend { get; }
        public string? LastError { get; private set; }
        public bool ResumeOnStartup { get; set; } = true;

        private readonly IClock _clock;
        private readonly Random _rng;
        private Track? _current;
        private readonly List<Track> _history = new();
        private readonly List<Track> _cycle = new();
        private long _lastFrameCounter = -1;

        public AudioEngine(IPlaybackBackend backend, IClock? clock = null, Random? rng = null)
        {
            Backend = backend;
            _clock = clock ?? SystemClock.Instance;
            _rng = rng ?? new Random();
            Sleep = new SleepTimer(_clock);
            Backend.Chain = Chain;
        }

        public string BackendName => Backend.Name;
        public Track? CurrentTrack => _current;
        public IReadOnlyList<Track> History => _history;

        public bool IsPlaying => Backend.IsOpen && Backend.IsPlaying;
        public TimeSpan Position => Backend.IsOpen ? Backend.Position : TimeSpan.Zero;

        public TimeSpan Duration
        {
            get
            {
                var d = Backend.IsOpen ? Backend.Duration : TimeSpan.Zero;
                if (d <= TimeSpan.Zero && _current != null) d = _current.Duration;
                return d;
            }
        }

        public float Volume
        {
            get => State.Volume;
            set
            {
                var v = Math.Clamp(value, 0f, 1f);
                State.Volume = v;
                Chain.Volume = v;
            }
        }

        public double PlaybackSpeed
        {
            get => State.PlaybackSpeed;
            set => SetPlaybackSpeed(value);
        }

        public bool IsShuffled
        {
            get => State.IsShuffled;
            set => State.IsShuffled = value;
        }

        public RepeatMode RepeatMode
        {
            get => State.RepeatMode;
            set => State.RepeatMode = value;
        }

        public EqSettings Equalizer
        {
            get => Chain.Equalizer;
            set => Chain.Equalizer = value;
        }

        // ── seeking ──────────────────────────────────────────────────────────

        public void SeekRelative(TimeSpan offset)
        {
            if (!Backend.IsOpen) return;
            SeekToSeconds((Position + offset).TotalSeconds);
        }

        public void SeekToSeconds(double seconds)
        {
            if (!Backend.IsOpen) return;
            var target = TimeSpan.FromSeconds(Math.Max(0, double.IsFinite(seconds) ? seconds : 0));
            var dur = Duration;
            if (dur > TimeSpan.Zero && target > dur) target = dur;
            Backend.Seek(target);
        }

        // ── transport ────────────────────────────────────────────────────────

        public void Play(Track? track) => PlayAt(track, TimeSpan.Zero);

        /// <summary>Start a track at a given position (used by "jump to lyric").</summary>
        public void PlayAt(Track? track, TimeSpan start)
        {
            if (track == null) { Stop(); return; }
            OpenTrack(track, start, autoPlay: true, pushHistory: true);
        }

        /// <summary>Load a track paused (used to restore the last session).</summary>
        public void Load(Track? track, TimeSpan startAt)
        {
            if (track == null) { Stop(); return; }
            OpenTrack(track, startAt, autoPlay: false, pushHistory: false);
        }

        private void OpenTrack(Track track, TimeSpan start, bool autoPlay, bool pushHistory)
        {
            if (pushHistory && _current != null && !string.Equals(_current.Path, track.Path, StringComparison.Ordinal))
            {
                _history.Add(_current);
                if (_history.Count > HistoryLimit) _history.RemoveAt(0);
            }

            _current = track;
            Energy.Reset();
            Chain.Reset();
            State.SetTrack(track, autoPlay, force: true);
            TrackChanged?.Invoke(track);

            if (_cycle.Count < CycleLimit && !_cycle.Exists(t => t.Path == track.Path)) _cycle.Add(track);

            try
            {
                LastError = null;
                Backend.Open(track.Path, start, autoPlay, State.PlaybackSpeed, track.Duration);
                State.SetPlaying(autoPlay);
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                State.SetPlaying(false);
                Error?.Invoke(ex.Message);
            }
        }

        /// <summary>Replace the queue with <paramref name="tracks"/> and start playing the first (or a random one when shuffled).</summary>
        public void PlayList(IReadOnlyList<Track> tracks, bool shuffle)
        {
            if (tracks.Count == 0) return;
            Queue.Clear();
            _cycle.Clear();
            _cycle.AddRange(tracks);

            var ordered = new List<Track>(tracks);
            if (shuffle)
                for (int i = ordered.Count - 1; i > 0; i--)
                {
                    int j = _rng.Next(i + 1);
                    (ordered[i], ordered[j]) = (ordered[j], ordered[i]);
                }

            for (int i = 1; i < ordered.Count; i++) Queue.Enqueue(ordered[i]);
            Play(ordered[0]);
        }

        public void Play()
        {
            if (!Backend.IsOpen)
            {
                if (_current != null) Play(_current);
                return;
            }
            Backend.Play();
            State.SetPlaying(true);
        }

        public void Pause()
        {
            if (!Backend.IsOpen) return;
            if (Backend.IsPlaying)
            {
                Backend.Pause();
                State.SetPlaying(false);
            }
        }

        public void TogglePlayPause()
        {
            if (!Backend.IsOpen)
            {
                if (_current != null) Play(_current);
                return;
            }
            if (Backend.IsPlaying) Pause(); else Play();
        }

        public void Stop()
        {
            Backend.Close();
            _current = null;
            State.Clear();
            TrackChanged?.Invoke(null);
            _cycle.Clear();
        }

        public void AdjustVolume(float delta) => Volume = Volume + delta;

        public void SetPlaybackSpeed(double speed)
        {
            speed = Math.Clamp(Math.Round(speed, 2), MinSpeed, MaxSpeed);
            State.PlaybackSpeed = speed;
            if (Backend.IsOpen) Backend.SetSpeed(speed);
        }

        public void AdjustPlaybackSpeed(double delta) => SetPlaybackSpeed(State.PlaybackSpeed + delta);

        // ── queue navigation ─────────────────────────────────────────────────

        public void PlayNextFromQueue()
        {
            var next = State.IsShuffled && Queue.Count > 1 ? Queue.DequeueRandom(_rng) : Queue.Dequeue();
            if (next != null) Play(next);
        }

        public void PlayNext()
        {
            if (Queue.Count == 0 && State.RepeatMode == RepeatMode.Playlist) RefillFromCycle();
            PlayNextFromQueue();
        }

        public void PlayPrevious()
        {
            // Like most players: a long way into a track, "previous" restarts it.
            if (Backend.IsOpen && Position > TimeSpan.FromSeconds(3))
            {
                SeekToSeconds(0);
                return;
            }

            if (_history.Count > 0)
            {
                var prev = _history[^1];
                _history.RemoveAt(_history.Count - 1);
                OpenTrack(prev, TimeSpan.Zero, autoPlay: true, pushHistory: false);
                return;
            }

            SeekToSeconds(0);
        }

        private void RefillFromCycle()
        {
            if (_cycle.Count == 0) return;
            var cycle = new List<Track>(_cycle);
            _cycle.Clear();
            foreach (var t in cycle) Queue.Enqueue(t);
            if (State.IsShuffled) Queue.Shuffle(_rng);
        }

        // ── periodic work ────────────────────────────────────────────────────

        /// <summary>Call regularly from the UI thread (the host timer does).</summary>
        public void Tick()
        {
            if (Backend.TakeFailed())
            {
                var msg = Backend.LastError ?? "Playback failed";
                LastError = msg;
                Error?.Invoke(msg);
                // Do not loop forever on a broken queue: skip on, but only if there is something to skip to.
                if (Queue.Count > 0) PlayNextFromQueue(); else { Backend.Pause(); State.SetPlaying(false); }
            }
            else if (Backend.TakeEnded())
            {
                OnTrackEnded();
            }

            if (Sleep.IsActive)
            {
                Chain.FadeGain = Sleep.FadeGain();
                if (Sleep.TakeExpired())
                {
                    Pause();
                    Chain.FadeGain = 1f;
                    Notice?.Invoke("Sleep timer: paused");
                }
            }
            else if (Chain.FadeGain < 1f)
            {
                Chain.FadeGain = 1f;
            }

            long fc = Chain.FrameCounter;
            if (fc != _lastFrameCounter)
            {
                _lastFrameCounter = fc;
                var f = Chain.LatestFrame;
                if (f != null) Energy.Update(f.Rms);
            }
        }

        private void OnTrackEnded()
        {
            if (Sleep.StopAfterTrack)
            {
                Sleep.Cancel();
                if (_current != null) OpenTrack(_current, TimeSpan.Zero, autoPlay: false, pushHistory: false);
                Notice?.Invoke("Sleep timer: paused");
                return;
            }

            if (State.RepeatMode == RepeatMode.Track && _current != null)
            {
                OpenTrack(_current, TimeSpan.Zero, autoPlay: true, pushHistory: false);
                return;
            }

            if (Queue.Count > 0) { PlayNextFromQueue(); return; }

            if (State.RepeatMode == RepeatMode.Playlist && _cycle.Count > 0)
            {
                RefillFromCycle();
                PlayNextFromQueue();
                return;
            }

            // End of everything: leave the last track loaded, paused at the start.
            if (_current != null) OpenTrack(_current, TimeSpan.Zero, autoPlay: false, pushHistory: false);
        }

        public void Shutdown()
        {
            try { Backend.Close(); } catch { /* shutting down */ }
        }

        public void Dispose()
        {
            Shutdown();
            Backend.Dispose();
        }
    }
}
