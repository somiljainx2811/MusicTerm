using System;
using System.Threading.Tasks;
using MusicTerm.Library;

namespace MusicTerm.Platform
{
    /// <summary>Source of "now", injectable so timers can be tested without waiting.</summary>
    public interface IClock
    {
        DateTime UtcNow { get; }
    }

    public sealed class SystemClock : IClock
    {
        public static readonly SystemClock Instance = new();
        public DateTime UtcNow => DateTime.UtcNow;
    }

    /// <summary>Reads tags from an audio file (implemented with TagLibSharp by the desktop shell).</summary>
    public interface ITagReader
    {
        /// <summary>Returns null when the file cannot be read.</summary>
        TrackInfo? Read(string path);

        /// <summary>Embedded lyrics (USLT / ©lyr / LYRICS), or null.</summary>
        string? ReadLyrics(string path);
    }

    /// <summary>Tag data for one file.</summary>
    public sealed class TrackInfo
    {
        public string? Title { get; init; }
        public string? Artist { get; init; }
        public string? Album { get; init; }
        public string? Genre { get; init; }
        public uint Year { get; init; }
        public uint TrackNumber { get; init; }
        public TimeSpan Duration { get; init; }
    }

    /// <summary>
    /// Everything the core needs from the window / operating system. The Avalonia shell implements it;
    /// tests use a fake. Every method is safe to call from the UI thread.
    /// </summary>
    public interface IHostServices
    {
        /// <summary>Native folder picker. Returns null if cancelled or unavailable.</summary>
        Task<string?> PickFolderAsync(string title);

        /// <summary>Native file picker with glob patterns such as "*.lrc". Returns null if cancelled.</summary>
        Task<string?> PickFileAsync(string title, string[] patterns);

        Task<string?> GetClipboardTextAsync();
        Task SetClipboardTextAsync(string text);

        bool Topmost { get; set; }
        double Opacity { get; set; }

        /// <summary>Resize the grid; the window follows.</summary>
        void SetGridSize(int cols, int rows);

        /// <summary>Open a folder in the file manager (Explorer / xdg-open).</summary>
        void OpenFolder(string path);

        void RequestExit();
        void BringToFront();
    }

    /// <summary>Host used when no window exists (tests, screenshot generation).</summary>
    public sealed class NullHost : IHostServices
    {
        public bool Topmost { get; set; } = true;
        public double Opacity { get; set; } = 1.0;
        public string? Clipboard { get; set; }
        public bool ExitRequested { get; private set; }
        public int Cols { get; private set; }
        public int Rows { get; private set; }
        public string? LastOpenedFolder { get; private set; }
        public string? NextFolder { get; set; }
        public string? NextFile { get; set; }

        public Task<string?> PickFolderAsync(string title) => Task.FromResult(NextFolder);
        public Task<string?> PickFileAsync(string title, string[] patterns) => Task.FromResult(NextFile);
        public Task<string?> GetClipboardTextAsync() => Task.FromResult(Clipboard);
        public Task SetClipboardTextAsync(string text) { Clipboard = text; return Task.CompletedTask; }
        public void SetGridSize(int cols, int rows) { Cols = cols; Rows = rows; }
        public void OpenFolder(string path) => LastOpenedFolder = path;
        public void RequestExit() => ExitRequested = true;
        public void BringToFront() { }
    }
}
