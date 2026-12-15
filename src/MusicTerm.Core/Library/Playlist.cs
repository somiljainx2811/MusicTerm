using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;

namespace MusicTerm.Library
{
    public class Playlist
    {
        public string Name { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<string> TrackPaths { get; set; } = new();

        public Playlist(string name)
        {
            Name = name;
            CreatedAt = DateTime.Now;
        }
    }

    public sealed class PlaylistManager
    {
        private readonly List<Playlist> _playlists = new();

        /// <summary>Raised after any change, so the app can save playlists (the old version lost them on exit).</summary>
        public event Action? Changed;

        public ReadOnlyCollection<Playlist> Playlists => _playlists.AsReadOnly();

        public Playlist CreatePlaylist(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Playlist name cannot be empty", nameof(name));
            if (_playlists.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("A playlist with this name already exists", nameof(name));

            var playlist = new Playlist(name.Trim());
            _playlists.Add(playlist);
            Changed?.Invoke();
            return playlist;
        }

        public bool DeletePlaylist(string name)
        {
            var playlist = GetPlaylist(name);
            if (playlist == null) return false;
            bool ok = _playlists.Remove(playlist);
            if (ok) Changed?.Invoke();
            return ok;
        }

        public void Rename(string oldName, string newName)
        {
            var p = GetPlaylist(oldName) ?? throw new ArgumentException($"Playlist '{oldName}' not found");
            if (string.IsNullOrWhiteSpace(newName)) throw new ArgumentException("Playlist name cannot be empty");
            if (_playlists.Any(x => !ReferenceEquals(x, p) && x.Name.Equals(newName, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("A playlist with this name already exists");
            p.Name = newName.Trim();
            Changed?.Invoke();
        }

        public Playlist? GetPlaylist(string name) =>
            _playlists.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        public void AddTrackToPlaylist(string playlistName, string trackPath)
        {
            var playlist = GetPlaylist(playlistName) ?? throw new ArgumentException($"Playlist '{playlistName}' not found");
            if (!playlist.TrackPaths.Contains(trackPath, LibraryService.PathComparer))
            {
                playlist.TrackPaths.Add(trackPath);
                Changed?.Invoke();
            }
        }

        public bool RemoveTrackFromPlaylist(string playlistName, string trackPath)
        {
            var playlist = GetPlaylist(playlistName);
            if (playlist == null) return false;
            bool ok = playlist.TrackPaths.Remove(trackPath);
            if (ok) Changed?.Invoke();
            return ok;
        }

        public void MoveTrack(string playlistName, int index, int delta)
        {
            var p = GetPlaylist(playlistName);
            if (p == null || index < 0 || index >= p.TrackPaths.Count) return;
            int to = Math.Clamp(index + delta, 0, p.TrackPaths.Count - 1);
            if (to == index) return;
            var item = p.TrackPaths[index];
            p.TrackPaths.RemoveAt(index);
            p.TrackPaths.Insert(to, item);
            Changed?.Invoke();
        }

        // ── persistence ──────────────────────────────────────────────────────

        public sealed class PlaylistDto
        {
            public string Name { get; set; } = string.Empty;
            public DateTime CreatedAt { get; set; }
            public List<string> TrackPaths { get; set; } = new();
        }

        public List<PlaylistDto> ToDtos() =>
            _playlists.Select(p => new PlaylistDto { Name = p.Name, CreatedAt = p.CreatedAt, TrackPaths = new List<string>(p.TrackPaths) }).ToList();

        public void Load(IEnumerable<PlaylistDto>? dtos)
        {
            _playlists.Clear();
            if (dtos == null) return;
            foreach (var d in dtos)
            {
                if (string.IsNullOrWhiteSpace(d.Name) || GetPlaylist(d.Name) != null) continue;
                _playlists.Add(new Playlist(d.Name) { CreatedAt = d.CreatedAt, TrackPaths = d.TrackPaths ?? new() });
            }
        }

        // ── M3U8 ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Write an extended M3U8 playlist. Paths are written relative to the playlist file when the track lives below it,
        /// which keeps a playlist usable after moving the whole music folder (or between Windows and Linux).
        /// </summary>
        public static void ExportM3u8(string file, IEnumerable<string> trackPaths, LibraryService? library = null)
        {
            var sb = new StringBuilder();
            sb.Append("#EXTM3U\n");
            var dir = Path.GetDirectoryName(Path.GetFullPath(file)) ?? ".";
            foreach (var p in trackPaths)
            {
                var t = library?.FindByPath(p);
                if (t != null)
                    sb.Append("#EXTINF:").Append((int)Math.Round(t.Duration.TotalSeconds)).Append(',').Append(t.Artist).Append(" - ").Append(t.Title).Append('\n');
                string written = p;
                try
                {
                    var rel = Path.GetRelativePath(dir, p);
                    // Relative paths always use '/', which every player and both operating systems understand.
                    if (!rel.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(rel)) written = rel.Replace('\\', '/');
                }
                catch { /* keep absolute */ }
                sb.Append(written).Append('\n');
            }
            Directory.CreateDirectory(dir);
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
        }

        public sealed record ImportResult(Playlist Playlist, int Found, int Missing);

        /// <summary>
        /// Import an .m3u/.m3u8 file. Each entry is resolved as: an existing absolute path; relative to the playlist file;
        /// or the library track with the same file name (so a playlist from another machine or OS still works).
        /// </summary>
        public ImportResult ImportM3u8(string file, LibraryService library, string? name = null)
        {
            var text = ReadSmart(file);
            var baseDir = Path.GetDirectoryName(Path.GetFullPath(file)) ?? ".";
            name ??= Path.GetFileNameWithoutExtension(file);
            var unique = name; int n = 2;
            while (GetPlaylist(unique) != null) unique = $"{name} ({n++})";

            var pl = new Playlist(unique);
            int found = 0, missing = 0;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim().TrimStart('\uFEFF');
                if (line.Length == 0 || line.StartsWith('#')) continue;
                line = line.Replace('\\', Path.DirectorySeparatorChar == '\\' ? '\\' : '/');

                string? resolved = null;
                if (Path.IsPathRooted(line) && library.FindByPath(line) != null) resolved = line;
                if (resolved == null)
                {
                    var combined = Path.GetFullPath(Path.Combine(baseDir, line));
                    if (library.FindByPath(combined) != null) resolved = combined;
                }
                if (resolved == null)
                {
                    // Windows-style paths contain backslashes that Linux treats as part of a name: take the last segment.
                    var fileName = line.Split('/', '\\').Last();
                    resolved = library.FindByFileName(fileName)?.Path;
                }

                if (resolved != null) { if (!pl.TrackPaths.Contains(resolved, LibraryService.PathComparer)) pl.TrackPaths.Add(resolved); found++; }
                else missing++;
            }

            _playlists.Add(pl);
            Changed?.Invoke();
            return new ImportResult(pl, found, missing);
        }

        private static string ReadSmart(string file)
        {
            var bytes = File.ReadAllBytes(file);
            try { return new UTF8Encoding(false, true).GetString(bytes); }
            catch (DecoderFallbackException) { return Encoding.Latin1.GetString(bytes); }
        }
    }
}
