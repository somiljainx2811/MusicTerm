using System;

namespace MusicTerm.Library
{
    public sealed class Track
    {
        public string Path { get; init; } = string.Empty;
        public string Title { get; init; } = string.Empty;
        public string Artist { get; init; } = "Unknown Artist";
        public string Album { get; init; } = "Unknown Album";
        public string Genre { get; init; } = string.Empty;
        public uint Year { get; init; }
        public uint TrackNumber { get; init; }
        public TimeSpan Duration { get; init; }

        /// <summary>File size and write time: used by the library cache to skip re-reading unchanged files.</summary>
        public long Size { get; init; }
        public DateTime ModifiedUtc { get; init; }

        public string Display => $"{Artist} \u2013 {Title}";
    }
}
