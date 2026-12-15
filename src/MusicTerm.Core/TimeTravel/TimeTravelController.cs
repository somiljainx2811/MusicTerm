using MusicTerm.Audio;
using MusicTerm.Lyrics;

namespace MusicTerm.TimeTravel
{
    public sealed class TimeTravelState
    {
        public bool Active { get; set; }
        public double CursorTime { get; set; }
        public double OriginTime { get; set; }
        public bool WasPlaying { get; set; }
    }

    /// <summary>
    /// "Time travel": pause, scrub through the song one second at a time with A / D while watching the lyric for that
    /// moment, then commit (Enter) or return to where you were (Esc).
    /// </summary>
    public sealed class TimeTravelController
    {
        private readonly AudioEngine _audio;
        private readonly LyricsService _lyrics;

        public TimeTravelState State { get; } = new();

        public TimeTravelController(AudioEngine audio, LyricsService lyrics)
        {
            _audio = audio;
            _lyrics = lyrics;
        }

        public void Enter()
        {
            if (State.Active || _audio.CurrentTrack == null) return;
            State.Active = true;
            State.WasPlaying = _audio.IsPlaying;
            State.OriginTime = _audio.Position.TotalSeconds;
            State.CursorTime = State.OriginTime;
            _audio.Pause();
        }

        public void Exit(bool commit)
        {
            if (!State.Active) return;
            State.Active = false;
            _audio.SeekToSeconds(commit ? State.CursorTime : State.OriginTime);
            if (State.WasPlaying) _audio.Play();
        }

        public void Move(double delta)
        {
            if (!State.Active) return;
            double max = _audio.Duration.TotalSeconds;
            State.CursorTime = System.Math.Clamp(State.CursorTime + delta, 0, max > 0 ? max : double.MaxValue);
            _audio.SeekToSeconds(State.CursorTime);
        }

        public int PreviewLyricIndex() => _lyrics.GetActiveIndex(State.CursorTime);
    }
}
