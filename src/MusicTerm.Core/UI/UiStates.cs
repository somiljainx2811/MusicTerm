using System.Collections.Generic;
using System.Threading;
using MusicTerm.Ai;
using MusicTerm.Lyrics;

namespace MusicTerm.UI
{
    public enum LibraryFilter { All, Favorites, Recent, MostPlayed }

    public sealed class LibraryUiState
    {
        public int LibraryCursor { get; set; }
        public string SearchQuery { get; set; } = string.Empty;
        public bool SearchActive { get; set; }
        public LibraryFilter Filter { get; set; }

        public bool QueueView { get; set; }
        public int QueueCursor { get; set; }

        public bool PlaylistPickerActive { get; set; }
        public int PlaylistPickerCursor { get; set; }
    }

    public sealed class PlaylistUiState
    {
        public int PlaylistCursor { get; set; }
        public bool ViewingTracks { get; set; }
        public int TrackCursor { get; set; }

        public bool CreatingPlaylist { get; set; }
        public string NewPlaylistName { get; set; } = string.Empty;
        public string CreateError { get; set; } = string.Empty;

        public bool LibraryPickerActive { get; set; }
        public int LibraryPickerCursor { get; set; }
        public string LibraryPickerQuery { get; set; } = string.Empty;
        public bool LibraryPickerSearchActive { get; set; }
    }

    public sealed class InstructionUiState
    {
        public int TopicCursor { get; set; }
        public string SearchQuery { get; set; } = string.Empty;
        public bool SearchActive { get; set; }
        public bool ViewingDetail { get; set; }
        public int DetailScroll { get; set; }
    }

    public sealed class SettingsUiState { public int Cursor { get; set; } }

    public sealed class StatsUiState { public int Page { get; set; } }

    public sealed class LyricSearchUiState
    {
        public string Query { get; set; } = string.Empty;
        public List<LyricsIndex.Hit> Results { get; set; } = new();
        public int Cursor { get; set; }
        public int LastIndexedLines { get; set; } = -1;
    }

    public enum AiPhase { Input, Working, Result, Error }

    public sealed class AiMixUiState
    {
        public AiPhase Phase { get; set; } = AiPhase.Input;
        public string Query { get; set; } = string.Empty;
        public MixResult? Result { get; set; }
        public string Error { get; set; } = string.Empty;
        public int Cursor { get; set; }
        public CancellationTokenSource? Cts { get; set; }
    }
}
