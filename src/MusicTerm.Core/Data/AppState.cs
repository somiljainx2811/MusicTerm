using System.Collections.Generic;
using MusicTerm.Audio;
using MusicTerm.Diagnostics;
using MusicTerm.Library;
using MusicTerm.Rendering;

namespace MusicTerm.Data
{
    /// <summary>Everything that is saved to state.json. Unknown or missing fields are tolerated in both directions.</summary>
    public sealed class AppState
    {
        public int Version { get; set; } = 2;

        // playback (these keep the names the original state.json used)
        public float Volume { get; set; } = 1.0f;
        public double PlaybackSpeed { get; set; } = 1.0;
        public bool IsShuffled { get; set; }
        public RepeatMode RepeatMode { get; set; }
        public bool ResumeOnStartup { get; set; } = true;

        public string? MusicRootPath { get; set; }
        public string? LyricsRootPath { get; set; }
        public int LyricsOffsetMs { get; set; }
        public Dictionary<string, string> LyricsOverrides { get; set; } = new();
        public Dictionary<string, int> LyricsOffsetsMs { get; set; } = new();
        public string? CurrentTrackPath { get; set; }
        public double PlaybackSeconds { get; set; }
        public List<string> QueuePaths { get; set; } = new();

        // appearance and window
        public string Theme { get; set; } = "Classic Dark";
        public GridSize GridSize { get; set; } = GridSize.Compact;
        public bool Topmost { get; set; } = true;
        public double Opacity { get; set; } = 1.0;
        public int? WindowX { get; set; }
        public int? WindowY { get; set; }
        public bool ReactiveAccent { get; set; }

        // audio features
        public string EqPreset { get; set; } = "Flat";
        public bool VisualizerEnabled { get; set; } = true;
        public BatterySaverMode BatterySaver { get; set; } = BatterySaverMode.Auto;
        public SortMode Sort { get; set; } = SortMode.Title;

        // library extras
        public List<string> Favorites { get; set; } = new();
        public List<PlaylistManager.PlaylistDto> Playlists { get; set; } = new();

        // local AI mix (off unless enabled)
        public bool AiEnabled { get; set; }
        public string AiEndpoint { get; set; } = "http://127.0.0.1:11434";
        public string? AiModel { get; set; }
    }
}
