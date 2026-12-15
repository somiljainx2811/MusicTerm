using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MusicTerm.Lyrics
{
    /// <summary>
    /// Parses .srt subtitles as lyrics. Handles '.' or ',' millisecond separators, strips HTML tags, and removes the
    /// repeated lines of YouTube "auto-generated" captions (where each block repeats the previous block's text).
    /// </summary>
    public sealed class SrtParser
    {
        private static readonly Regex Time = new(
            @"(\d+):(\d{2}):(\d{2})[,.](\d{1,3})\s*-->", RegexOptions.Compiled);
        private static readonly Regex Tags = new(@"<[^>]+>|\{\\[^}]*\}", RegexOptions.Compiled);

        public LyricsDocument ParseFile(string path)
        {
            var doc = ParseText(TextFiles.ReadAllTextSmart(path));
            doc.Source = path;
            return doc;
        }

        public LyricsDocument Parse(string path) => ParseFile(path);

        public LyricsDocument ParseText(string content)
        {
            var result = new List<LyricLine>();
            var lines = content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var previous = new HashSet<string>(StringComparer.Ordinal);

            int i = 0;
            while (i < lines.Length)
            {
                var m = Time.Match(lines[i]);
                if (!m.Success) { i++; continue; }

                int h = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                int mi = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                int s = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                double ms = double.Parse("0." + m.Groups[4].Value, CultureInfo.InvariantCulture);
                double start = h * 3600 + mi * 60 + s + ms;
                i++;

                var block = new List<string>();
                while (i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]))
                {
                    var t = Tags.Replace(lines[i], string.Empty).Trim();
                    if (t.Length > 0) block.Add(t);
                    i++;
                }

                var fresh = block.FindAll(l => !previous.Contains(l));
                previous = new HashSet<string>(block, StringComparer.Ordinal);
                if (fresh.Count == 0) continue;

                result.Add(new LyricLine(start, string.Join(" ", fresh)));
            }

            return new LyricsDocument(result, true);
        }
    }
}
