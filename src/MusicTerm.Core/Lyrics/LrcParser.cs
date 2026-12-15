using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MusicTerm.Lyrics
{
    /// <summary>
    /// Parses .lrc lyrics: several timestamps per line, "[offset:+300]" headers, enhanced word tags "&lt;00:12.30&gt;" (stripped),
    /// and plain text with no timestamps (returned as an unsynced document).
    /// </summary>
    public sealed class LrcParser
    {
        private static readonly Regex Timestamp = new(@"\[(\d{1,3}):(\d{1,2})(?:[.:](\d{1,3}))?\]", RegexOptions.Compiled);
        private static readonly Regex WordTag = new(@"<\d{1,3}:\d{1,2}(?:[.:]\d{1,3})?>", RegexOptions.Compiled);
        private static readonly Regex MetaTag = new(@"^\s*\[(ar|ti|al|au|by|re|ve|length|offset|id|la):(.*)\]\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public LyricsDocument ParseFile(string path)
        {
            var doc = ParseText(TextFiles.ReadAllTextSmart(path));
            doc.Source = path;
            return doc;
        }

        /// <summary>Kept for callers of the previous API.</summary>
        public LyricsDocument Parse(string path) => ParseFile(path);

        public LyricsDocument ParseText(string content)
        {
            var timed = new List<LyricLine>();
            var plain = new List<LyricLine>();
            double offsetSeconds = 0;

            foreach (var rawLine in content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                var line = rawLine.Trim();
                if (line.Length == 0) continue;

                var meta = MetaTag.Match(line);
                if (meta.Success)
                {
                    if (meta.Groups[1].Value.Equals("offset", StringComparison.OrdinalIgnoreCase) &&
                        double.TryParse(meta.Groups[2].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var ms))
                        offsetSeconds = ms / 1000.0; // positive = lyrics appear earlier, per the LRC convention
                    continue;
                }

                var matches = Timestamp.Matches(line);
                if (matches.Count == 0) { plain.Add(new LyricLine(0, line)); continue; }

                var text = WordTag.Replace(Timestamp.Replace(line, string.Empty), string.Empty).Trim();
                foreach (Match m in matches)
                {
                    int min = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    int sec = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    double frac = m.Groups[3].Success
                        ? double.Parse("0." + m.Groups[3].Value, CultureInfo.InvariantCulture)
                        : 0;
                    timed.Add(new LyricLine(Math.Max(0, min * 60 + sec + frac - offsetSeconds), text));
                }
            }

            return timed.Count > 0 ? new LyricsDocument(timed, true) : new LyricsDocument(plain, false);
        }
    }
}
