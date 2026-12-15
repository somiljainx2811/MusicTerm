using System;
using MusicTerm.Audio.Dsp;

namespace MusicTerm.Audio
{
    /// <summary>
    /// Used when no audio backend can be created (for example ffmpeg is not installed on Linux). The app still starts, the
    /// library and everything else works, and trying to play shows the reason and how to fix it instead of crashing.
    /// </summary>
    public sealed class UnavailableBackend : IPlaybackBackend
    {
        private readonly string _reason;
        public UnavailableBackend(string reason) { _reason = reason; }

        public string Name => "no audio output";
        public AudioChain Chain { get; set; } = new();
        public bool IsOpen => false;
        public bool IsPlaying => false;
        public TimeSpan Position => TimeSpan.Zero;
        public TimeSpan Duration => TimeSpan.Zero;
        public string? LastError => _reason;

        public void Open(string path, TimeSpan start, bool autoPlay, double speed, TimeSpan durationHint) =>
            throw new InvalidOperationException(_reason);

        public void Play() { }
        public void Pause() { }
        public void Seek(TimeSpan position) { }
        public void SetSpeed(double speed) { }
        public void Close() { }
        public bool TakeEnded() => false;
        public bool TakeFailed() => false;
        public void Dispose() { }
    }
}
