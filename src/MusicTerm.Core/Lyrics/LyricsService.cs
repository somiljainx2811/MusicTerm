using System;
using System.Collections.Generic;
using System.IO;
using MusicTerm.Library;
using MusicTerm.Platform;

namespace MusicTerm.Lyrics
{
    public sealed class LyricsService
    {
        private readonly LrcParser _lrc = new();
        private readonly SrtParser _srt = new();
        private string? _currentTrackKey;

        public string? LyricsRootPath { get; set; }
        public string? MusicRootPath { get; set; }
        public int LyricsOffsetMs { get; set; }
        public Dictionary<string, string> LyricsOverrides { get; set; } = new();
        public Dictionary<string, int> LyricsOffsetsMs { get; set; } = new();

        /// <summary>Used to read lyrics embedded in the audio file's tags when no .lrc/.srt is found.</summary>
        public ITagReader? Tags { get; set; }

        public LyricsDocument? Current { get; private set; }

        public void LoadForTrack(Track? track)
        {
            Current = null;
            _currentTrackKey = null;
            if (track == null) return;
            _currentTrackKey = GetTrackKey(track.Path);
            Current = Resolve(track);
        }

        /// <summary>
        /// Find the best lyrics for a track without changing the current document (the lyric search index uses this too).
        /// Order: a file you bound by hand, then .lrc/.srt beside the audio, then in the lyrics folder, then tags.
        /// </summary>
        public LyricsDocument? Resolve(Track track)
        {
            var key = GetTrackKey(track.Path);

            if ((LyricsOverrides.TryGetValue(key, out var overridePath) || LyricsOverrides.TryGetValue(track.Path, out overridePath))
                && !string.IsNullOrWhiteSpace(overridePath) && File.Exists(overridePath))
                return TryParse(overridePath);

            foreach (var ext in new[] { ".lrc", ".srt" })
            {
                var d = TryParse(Path.ChangeExtension(track.Path, ext));
                if (d != null) return d;
            }

            if (!string.IsNullOrWhiteSpace(LyricsRootPath) && Directory.Exists(LyricsRootPath))
            {
                string? mirrored = null;
                if (!string.IsNullOrWhiteSpace(MusicRootPath))
                {
                    try { mirrored = Path.Combine(LyricsRootPath, Path.GetRelativePath(MusicRootPath, track.Path)); }
                    catch { mirrored = null; }
                }
                var fileName = Path.GetFileName(track.Path);
                foreach (var ext in new[] { ".lrc", ".srt" })
                {
                    if (mirrored != null) { var d = TryParse(Path.ChangeExtension(mirrored, ext)); if (d != null) return d; }
                    var d2 = TryParse(Path.Combine(LyricsRootPath, Path.ChangeExtension(fileName, ext)));
                    if (d2 != null) return d2;
                }
            }

            try
            {
                var embedded = Tags?.ReadLyrics(track.Path);
                if (!string.IsNullOrWhiteSpace(embedded))
                {
                    var doc = _lrc.ParseText(embedded);
                    if (doc.Lines.Count > 0) { doc.Source = "embedded tag"; return doc; }
                }
            }
            catch { /* unreadable tags */ }

            return null;
        }

        private LyricsDocument? TryParse(string? path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            try
            {
                var doc = Path.GetExtension(path).Equals(".srt", StringComparison.OrdinalIgnoreCase)
                    ? _srt.ParseFile(path) : _lrc.ParseFile(path);
                return doc.Lines.Count > 0 ? doc : null;
            }
            catch { return null; }
        }

        public int GetActiveIndex(double seconds) =>
            Current?.GetActiveIndex(seconds - GetEffectiveOffsetMs() / 1000.0) ?? -1;

        public int GetEffectiveOffsetMs()
        {
            if (!string.IsNullOrWhiteSpace(_currentTrackKey) && LyricsOffsetsMs.TryGetValue(_currentTrackKey, out var perTrack))
                return perTrack;
            return LyricsOffsetMs;
        }

        /// <summary>The offset in effect for a specific track (its own, else the global one).</summary>
        public int OffsetMsFor(Track track)
        {
            var key = GetTrackKey(track.Path);
            return LyricsOffsetsMs.TryGetValue(key, out var v) ? v : LyricsOffsetMs;
        }

        public bool AdjustOffsetForCurrentTrack(int deltaMs)
        {
            if (string.IsNullOrWhiteSpace(_currentTrackKey)) return false;
            LyricsOffsetsMs.TryGetValue(_currentTrackKey, out var current);
            LyricsOffsetsMs[_currentTrackKey] = Math.Clamp(current + deltaMs, -10000, 10000);
            return true;
        }

        private static string GetTrackKey(string trackPath)
        {
            try { return Path.GetFullPath(trackPath); } catch { return trackPath; }
        }
    }
}
