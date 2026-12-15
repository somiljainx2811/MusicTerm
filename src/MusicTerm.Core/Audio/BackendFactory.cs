using System;
using MusicTerm.Audio.Linux;

namespace MusicTerm.Audio
{
    public static class BackendFactory
    {
        public const string FfmpegHelp =
            "ffmpeg was not found. Fedora: sudo dnf install ffmpeg-free   (for every codec: RPM Fusion's ffmpeg)";

        /// <summary>
        /// Chooses the ffmpeg + PulseAudio/PipeWire backend. The Windows shell tries its NAudio backend first and calls this
        /// only as a fallback (or when MUSICTERM_BACKEND=ffmpeg).
        /// </summary>
        public static IPlaybackBackend CreateFfmpegBackend()
        {
            var ff = FfmpegLocator.Find();
            if (ff == null) return new UnavailableBackend(FfmpegHelp);
            return new FfmpegPlaybackBackend(ff, new AutoSinkFactory());
        }
    }
}
