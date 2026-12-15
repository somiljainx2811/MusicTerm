using MusicTerm.Audio;
using MusicTerm.Platform;

namespace MusicTerm.Core
{
    /// <summary>What the host (window or test) hands to the core when creating a <see cref="MusicTermContext"/>.</summary>
    public sealed class MusicTermOptions
    {
        public AppPaths Paths { get; set; } = AppPaths.Detect();
        public IHostServices Host { get; set; } = new NullHost();
        public IPlaybackBackend Backend { get; set; } = null!;
        public ITagReader? Tags { get; set; }
        public IClock Clock { get; set; } = SystemClock.Instance;

        /// <summary>Start the library scan and the remote-control pipe. Tests turn this off.</summary>
        public bool BackgroundWork { get; set; } = true;

        public bool EnableRemoteControl { get; set; } = true;
        public string? PipeName { get; set; }

        /// <summary>The state.json of the old Windows-only build, imported once if no new state exists.</summary>
        public string? LegacyStateFile { get; set; }
    }
}
