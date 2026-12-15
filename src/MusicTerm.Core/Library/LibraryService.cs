using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MusicTerm.Platform;

namespace MusicTerm.Library
{
    public enum SortMode { Title, Artist, Album, Duration, Recent }

    /// <summary>
    /// The music collection. Scanning reads tags with an <see cref="ITagReader"/> and remembers results in a cache
    /// file, so start-up shows the library immediately and a background rescan only re-reads files that changed
    /// (the old code re-read every file's tags synchronously on every launch).
    /// </summary>
    public sealed class LibraryService
    {
        public static readonly StringComparer PathComparer =
            OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

        private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".wav", ".aif", ".aiff", ".wma", ".aac", ".m4a", ".mp4", ".flac", ".ogg", ".oga", ".opus" };

        private readonly ITagReader? _tags;
        private readonly string? _cacheFile;
        private volatile IReadOnlyList<Track> _tracks = Array.Empty<Track>();
        private Dictionary<string, Track> _byPath = new(PathComparer);
        private int _selectedIndex;
        private int _scanId;

        public IReadOnlyList<Track> Tracks => _tracks;
        public string? RootPath { get; private set; }
        public SortMode Sort { get; private set; } = SortMode.Title;
        public int SelectedIndex => _selectedIndex;
        public Track? SelectedTrack => _tracks.Count > 0 ? _tracks[Math.Clamp(_selectedIndex, 0, _tracks.Count - 1)] : null;

        public volatile bool IsScanning;
        private int _scanDone, _scanTotal;
        public int ScanDone => Volatile.Read(ref _scanDone);
        public int ScanTotal => Volatile.Read(ref _scanTotal);

        /// <summary>Raised (on a worker thread) after the track list was replaced.</summary>
        public event Action? Changed;

        public LibraryService(ITagReader? tags, string? cacheFile = null)
        {
            _tags = tags;
            _cacheFile = cacheFile;
        }

        public static bool IsSupported(string path) => Extensions.Contains(Path.GetExtension(path));

        public Track? FindByPath(string? path) =>
            path != null && _byPath.TryGetValue(path, out var t) ? t : null;

        public Track? FindByFileName(string fileName)
        {
            foreach (var t in _tracks)
                if (string.Equals(Path.GetFileName(t.Path), fileName, StringComparison.OrdinalIgnoreCase)) return t;
            return null;
        }

        // ── scanning ─────────────────────────────────────────────────────────

        /// <summary>Show the cached track list for <paramref name="root"/> without touching the disk tree.</summary>
        public bool LoadCache(string root)
        {
            RootPath = root;
            var cached = ReadCache(root);
            if (cached.Count == 0) return false;
            Publish(cached.Values.Where(t => File.Exists(t.Path)).ToList());
            return true;
        }

        /// <summary>Synchronous scan (used by tests and the first launch).</summary>
        public void Rescan(string root) => ScanInternal(root, Interlocked.Increment(ref _scanId));

        /// <summary>Scan on a background thread; the track list is swapped in atomically when done.</summary>
        public Task RescanAsync(string root)
        {
            int id = Interlocked.Increment(ref _scanId);
            return Task.Run(() => ScanInternal(root, id));
        }

        private void ScanInternal(string root, int id)
        {
            RootPath = root;
            _selectedIndex = 0;
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            {
                Publish(new List<Track>());
                return;
            }

            IsScanning = true;
            try
            {
                var cache = ReadCache(root);
                var files = new List<string>();
                var opts = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System };
                foreach (var f in Directory.EnumerateFiles(root, "*", opts))
                    if (IsSupported(f)) files.Add(f);

                Volatile.Write(ref _scanTotal, files.Count);
                Volatile.Write(ref _scanDone, 0);
                var result = new List<Track>(files.Count);

                foreach (var file in files)
                {
                    if (id != Volatile.Read(ref _scanId)) return; // a newer scan superseded this one
                    result.Add(BuildTrack(file, cache));
                    Interlocked.Increment(ref _scanDone);
                }

                Publish(result);
                WriteCache(root, result);
            }
            finally { if (id == Volatile.Read(ref _scanId)) IsScanning = false; }
        }

        private Track BuildTrack(string file, Dictionary<string, Track> cache)
        {
            long size = 0; DateTime mtime = DateTime.MinValue;
            try { var fi = new FileInfo(file); size = fi.Length; mtime = fi.LastWriteTimeUtc; } catch { /* keep zeros */ }

            if (cache.TryGetValue(file, out var c) && c.Size == size && c.ModifiedUtc == mtime) return c;

            TrackInfo? info = null;
            try { info = _tags?.Read(file); } catch { /* unreadable tags: fall back to the file name */ }

            string fallbackTitle = Path.GetFileNameWithoutExtension(file);
            return new Track
            {
                Path = file,
                Title = string.IsNullOrWhiteSpace(info?.Title) ? fallbackTitle : info!.Title!,
                Artist = string.IsNullOrWhiteSpace(info?.Artist) ? "Unknown Artist" : info!.Artist!,
                Album = string.IsNullOrWhiteSpace(info?.Album) ? "Unknown Album" : info!.Album!,
                Genre = info?.Genre ?? string.Empty,
                Year = info?.Year ?? 0,
                TrackNumber = info?.TrackNumber ?? 0,
                Duration = info?.Duration ?? TimeSpan.Zero,
                Size = size,
                ModifiedUtc = mtime,
            };
        }

        private void Publish(List<Track> tracks)
        {
            var sorted = Sorted(tracks, Sort);
            var map = new Dictionary<string, Track>(PathComparer);
            foreach (var t in sorted) map[t.Path] = t;
            _byPath = map;
            _tracks = sorted;
            Changed?.Invoke();
        }

        public void SetSort(SortMode mode)
        {
            var current = SelectedTrack;
            Sort = mode;
            Publish(_tracks.ToList());
            if (current != null)
            {
                int i = _tracks.ToList().FindIndex(t => t.Path == current.Path);
                if (i >= 0) _selectedIndex = i;
            }
        }

        private static List<Track> Sorted(IEnumerable<Track> src, SortMode mode)
        {
            var c = StringComparer.OrdinalIgnoreCase;
            IOrderedEnumerable<Track> q = mode switch
            {
                SortMode.Artist => src.OrderBy(t => t.Artist, c).ThenBy(t => t.Album, c).ThenBy(t => t.TrackNumber).ThenBy(t => t.Title, c),
                SortMode.Album => src.OrderBy(t => t.Album, c).ThenBy(t => t.TrackNumber).ThenBy(t => t.Title, c),
                SortMode.Duration => src.OrderBy(t => t.Duration).ThenBy(t => t.Title, c),
                SortMode.Recent => src.OrderByDescending(t => t.ModifiedUtc).ThenBy(t => t.Title, c),
                _ => src.OrderBy(t => t.Title, c).ThenBy(t => t.Artist, c),
            };
            return q.ToList();
        }

        // ── selection ────────────────────────────────────────────────────────

        public void MoveSelection(int delta) => SetSelectedIndex(_selectedIndex + delta);

        public void SetSelectedIndex(int index)
        {
            if (_tracks.Count == 0) return;
            _selectedIndex = Math.Clamp(index, 0, _tracks.Count - 1);
        }

        public void SelectTrack(Track track)
        {
            for (int i = 0; i < _tracks.Count; i++)
                if (ReferenceEquals(_tracks[i], track) || _tracks[i].Path == track.Path) { _selectedIndex = i; return; }
        }

        // ── cache ────────────────────────────────────────────────────────────

        private sealed class CacheFile
        {
            public int Version { get; set; } = 1;
            public string Root { get; set; } = string.Empty;
            public List<CacheEntry> Entries { get; set; } = new();
        }

        private sealed class CacheEntry
        {
            public string Path { get; set; } = string.Empty;
            public long Size { get; set; }
            public long Modified { get; set; }
            public string Title { get; set; } = string.Empty;
            public string Artist { get; set; } = string.Empty;
            public string Album { get; set; } = string.Empty;
            public string Genre { get; set; } = string.Empty;
            public uint Year { get; set; }
            public uint TrackNumber { get; set; }
            public long DurationMs { get; set; }
        }

        private Dictionary<string, Track> ReadCache(string root)
        {
            var map = new Dictionary<string, Track>(PathComparer);
            if (_cacheFile == null) return map;
            if (!AtomicFile.TryReadWithBackup(_cacheFile, s => s.TrimStart().StartsWith("{"), out var json)) return map;
            try
            {
                var cf = JsonSerializer.Deserialize<CacheFile>(json);
                if (cf == null || cf.Version != 1 || !PathComparer.Equals(cf.Root, root)) return map;
                foreach (var e in cf.Entries)
                    map[e.Path] = new Track
                    {
                        Path = e.Path, Title = e.Title, Artist = e.Artist, Album = e.Album, Genre = e.Genre, Year = e.Year,
                        TrackNumber = e.TrackNumber, Duration = TimeSpan.FromMilliseconds(e.DurationMs), Size = e.Size,
                        ModifiedUtc = new DateTime(e.Modified, DateTimeKind.Utc),
                    };
            }
            catch { map.Clear(); }
            return map;
        }

        private void WriteCache(string root, List<Track> tracks)
        {
            if (_cacheFile == null) return;
            try
            {
                var cf = new CacheFile { Root = root };
                foreach (var t in tracks)
                    cf.Entries.Add(new CacheEntry
                    {
                        Path = t.Path, Size = t.Size, Modified = t.ModifiedUtc.Ticks, Title = t.Title, Artist = t.Artist,
                        Album = t.Album, Genre = t.Genre, Year = t.Year, TrackNumber = t.TrackNumber, DurationMs = (long)t.Duration.TotalMilliseconds
                    });
                AtomicFile.WriteAllText(_cacheFile, JsonSerializer.Serialize(cf));
            }
            catch { /* a missing cache only costs speed */ }
        }
    }
}
