using System;
using MusicTerm.Audio.Dsp;

namespace MusicTerm.Audio
{
    /// <summary>
    /// Decodes and outputs audio. The engine (queue, shuffle, repeat, history, sleep timer...) is backend-agnostic:
    /// Windows uses NAudio (WaveOut + Media Foundation), Linux uses ffmpeg for decoding and PulseAudio/PipeWire for output.
    /// All equalizer / volume / analysis work happens in the shared <see cref="AudioChain"/>.
    /// </summary>
    public interface IPlaybackBackend : IDisposable
    {
        string Name { get; }

        /// <summary>Set once by the engine before the first <see cref="Open"/>.</summary>
        AudioChain Chain { get; set; }

        bool IsOpen { get; }
        bool IsPlaying { get; }
        TimeSpan Position { get; }

        /// <summary>Length reported by the decoder, or zero if unknown (the engine then uses the tag duration).</summary>
        TimeSpan Duration { get; }

        /// <summary>Last decode/output error, if any (file missing, ffmpeg not installed...).</summary>
        string? LastError { get; }

        /// <summary>Load a file. Throws if it cannot be opened. <paramref name="speed"/> is 0.5..4.0.</summary>
        void Open(string path, TimeSpan start, bool autoPlay, double speed, TimeSpan durationHint);

        void Play();
        void Pause();
        void Seek(TimeSpan position);
        void SetSpeed(double speed);
        void Close();

        /// <summary>True exactly once after the track played to its natural end.</summary>
        bool TakeEnded();

        /// <summary>True exactly once if decoding failed part-way (corrupt file, decoder missing).</summary>
        bool TakeFailed();
    }
}
