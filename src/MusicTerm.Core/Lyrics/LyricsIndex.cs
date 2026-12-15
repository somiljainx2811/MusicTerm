using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace MusicTerm.Lyrics
{
    /// <summary>
    /// Full-text search over the synced lyrics of the whole library, ranked with Okapi BM25 (the same retrieval
    /// model Loopback uses for code search). Each lyric line is one document, so a hit carries the exact timestamp
    /// and playback can jump straight to it: "which song goes 'we found love in a hopeless place'?".
    /// </summary>
    public sealed class LyricsIndex
    {
        public sealed record Hit(string TrackPath, double Time, string Text, double Score);

        private sealed class Doc { public string TrackPath = ""; public double Time; public string Text = ""; public string Norm = ""; public int Length; }

        private const double K1 = 1.2, B = 0.75;
        private readonly object _lock = new();
        private readonly List<Doc> _docs = new();
        private readonly Dictionary<string, List<(int Doc, int Tf)>> _postings = new();
        private readonly HashSet<string> _tracks = new();
        private long _totalLength;

        public int LineCount { get { lock (_lock) return _docs.Count; } }
        public int TrackCount { get { lock (_lock) return _tracks.Count; } }

        public void Clear()
        {
            lock (_lock) { _docs.Clear(); _postings.Clear(); _tracks.Clear(); _totalLength = 0; }
        }

        public bool HasTrack(string path) { lock (_lock) return _tracks.Contains(path); }

        public void AddDocument(string trackPath, LyricsDocument lyrics)
        {
            if (!lyrics.IsSynced) return;
            lock (_lock)
            {
                if (!_tracks.Add(trackPath)) return;
                string? last = null;
                foreach (var line in lyrics.Lines)
                {
                    var text = line.Text?.Trim() ?? "";
                    if (text.Length < 2 || text == last) continue;
                    last = text;

                    var tokens = Tokenize(text);
                    if (tokens.Count == 0) continue;

                    int id = _docs.Count;
                    _docs.Add(new Doc { TrackPath = trackPath, Time = line.Time, Text = text, Norm = string.Join(" ", tokens), Length = tokens.Count });
                    _totalLength += tokens.Count;

                    foreach (var g in tokens.GroupBy(t => t))
                    {
                        if (!_postings.TryGetValue(g.Key, out var list)) _postings[g.Key] = list = new();
                        list.Add((id, g.Count()));
                    }
                }
            }
        }

        public List<Hit> Search(string query, int max = 25)
        {
            var terms = Tokenize(query).Distinct().ToList();
            var hits = new List<Hit>();
            if (terms.Count == 0) return hits;

            lock (_lock)
            {
                if (_docs.Count == 0) return hits;
                double avg = (double)_totalLength / _docs.Count;
                var scores = new Dictionary<int, double>();

                foreach (var term in terms)
                {
                    if (!_postings.TryGetValue(term, out var list)) continue;
                    double idf = Math.Log(1 + (_docs.Count - list.Count + 0.5) / (list.Count + 0.5));
                    foreach (var (doc, tf) in list)
                    {
                        double len = _docs[doc].Length;
                        double s = idf * (tf * (K1 + 1)) / (tf + K1 * (1 - B + B * len / avg));
                        scores[doc] = scores.TryGetValue(doc, out var cur) ? cur + s : s;
                    }
                }

                var normQuery = string.Join(" ", Tokenize(query));
                foreach (var kv in scores.OrderByDescending(k => k.Value).Take(max * 4))
                {
                    var d = _docs[kv.Key];
                    double score = kv.Value;
                    if (terms.Count > 1 && d.Norm.Contains(normQuery, StringComparison.Ordinal)) score *= 1.6; // exact phrase bonus
                    hits.Add(new Hit(d.TrackPath, d.Time, d.Text, score));
                }
            }

            // best line per track first, then fill with other lines
            var ordered = hits.OrderByDescending(h => h.Score).ToList();
            var seen = new HashSet<string>();
            var result = new List<Hit>();
            foreach (var h in ordered) if (seen.Add(h.TrackPath)) result.Add(h);
            foreach (var h in ordered) if (result.Count < max && !result.Contains(h)) result.Add(h);
            return result.Take(max).ToList();
        }

        /// <summary>Lower-cased words; each CJK character is its own token (those scripts have no spaces).</summary>
        public static List<string> Tokenize(string text)
        {
            var tokens = new List<string>();
            var sb = new StringBuilder();
            void Flush() { if (sb.Length > 0) { tokens.Add(sb.ToString()); sb.Clear(); } }

            foreach (var rune in text.Normalize(NormalizationForm.FormKC).EnumerateRunes())
            {
                if (IsCjk(rune.Value)) { Flush(); tokens.Add(rune.ToString()); continue; }
                if (Rune.IsLetterOrDigit(rune)) sb.Append(Rune.ToLowerInvariant(rune).ToString());
                else if (rune.Value == '\'' || rune.Value == '\u2019') { /* don't -> dont */ }
                else Flush();
            }
            Flush();
            return tokens;
        }

        private static bool IsCjk(int v) =>
            (v >= 0x3040 && v <= 0x30FF) || (v >= 0x3400 && v <= 0x4DBF) || (v >= 0x4E00 && v <= 0x9FFF) || (v >= 0xAC00 && v <= 0xD7A3);
    }
}
