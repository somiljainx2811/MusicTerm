using System;
using MusicTerm.Platform;

namespace MusicTerm.Audio
{
    /// <summary>
    /// Pauses playback after a delay (fading the music out over the last seconds) or at the end of the current track.
    /// </summary>
    public sealed class SleepTimer
    {
        public static readonly int[] PresetMinutes = { 15, 30, 45, 60 };

        private readonly IClock _clock;
        private DateTime? _deadline;

        public TimeSpan FadeDuration { get; set; } = TimeSpan.FromSeconds(20);
        public bool StopAfterTrack { get; private set; }
        public bool IsActive => _deadline.HasValue || StopAfterTrack;

        public SleepTimer(IClock clock) { _clock = clock; }

        public void StartMinutes(int minutes)
        {
            StopAfterTrack = false;
            _deadline = _clock.UtcNow.AddMinutes(Math.Max(1, minutes));
        }

        public void StartAfterTrack()
        {
            _deadline = null;
            StopAfterTrack = true;
        }

        public void Cancel()
        {
            _deadline = null;
            StopAfterTrack = false;
        }

        public TimeSpan? Remaining =>
            _deadline.HasValue ? Max0(_deadline.Value - _clock.UtcNow) : null;

        private static TimeSpan Max0(TimeSpan t) => t < TimeSpan.Zero ? TimeSpan.Zero : t;

        /// <summary>1.0 normally, ramping to 0 over the last <see cref="FadeDuration"/> before the deadline.</summary>
        public float FadeGain()
        {
            if (!_deadline.HasValue) return 1f;
            var left = (_deadline.Value - _clock.UtcNow).TotalSeconds;
            double fade = Math.Max(1, FadeDuration.TotalSeconds);
            if (left >= fade) return 1f;
            return (float)Math.Clamp(left / fade, 0, 1);
        }

        /// <summary>True once when the deadline has passed (the timer then disarms itself).</summary>
        public bool TakeExpired()
        {
            if (_deadline.HasValue && _clock.UtcNow >= _deadline.Value)
            {
                _deadline = null;
                return true;
            }
            return false;
        }

        /// <summary>Off -> 15 -> 30 -> 45 -> 60 min -> end of track -> Off. Returns a description of the new state.</summary>
        public string Cycle()
        {
            if (StopAfterTrack) { Cancel(); return Describe(); }
            if (!_deadline.HasValue) { StartMinutes(PresetMinutes[0]); return Describe(); }

            // find the next preset above the one currently running (by its originally chosen length)
            var left = Remaining ?? TimeSpan.Zero;
            int current = 0;
            foreach (var m in PresetMinutes) if (left.TotalMinutes <= m + 0.01) { current = m; break; }
            int idx = Array.IndexOf(PresetMinutes, current);
            if (idx < 0 || idx >= PresetMinutes.Length - 1) StartAfterTrack();
            else StartMinutes(PresetMinutes[idx + 1]);
            return Describe();
        }

        public string Describe()
        {
            if (StopAfterTrack) return "Sleep: after this track";
            if (_deadline.HasValue)
            {
                var r = Remaining ?? TimeSpan.Zero;
                return $"Sleep in {(int)r.TotalMinutes}:{r.Seconds:D2}";
            }
            return "Sleep timer off";
        }
    }
}
