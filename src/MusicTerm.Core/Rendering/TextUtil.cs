using System;
using System.Globalization;
using System.Text;

namespace MusicTerm.Rendering
{
    /// <summary>
    /// Terminal-cell arithmetic. CJK lyrics (Japanese, Chinese, Korean) are double-width, combining marks are
    /// zero-width; truncating or padding by <c>string.Length</c> would misalign every row that contains them.
    /// </summary>
    public static class TextUtil
    {
        public static int CellWidth(Rune r)
        {
            int v = r.Value;
            if (v == 0) return 0;
            if (v < 32 || (v >= 0x7F && v < 0xA0)) return 0;

            var cat = Rune.GetUnicodeCategory(r);
            if (cat is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format)
                return 0;

            if (IsWide(v)) return 2;
            return 1;
        }

        private static bool IsWide(int v) =>
            (v >= 0x1100 && v <= 0x115F) ||      // Hangul Jamo
            (v >= 0x2E80 && v <= 0x303E) ||      // CJK radicals, punctuation
            (v >= 0x3041 && v <= 0x33FF) ||      // Hiragana, Katakana, CJK symbols
            (v >= 0x3400 && v <= 0x4DBF) ||      // CJK extension A
            (v >= 0x4E00 && v <= 0x9FFF) ||      // CJK unified
            (v >= 0xA000 && v <= 0xA4CF) ||      // Yi
            (v >= 0xAC00 && v <= 0xD7A3) ||      // Hangul syllables
            (v >= 0xF900 && v <= 0xFAFF) ||      // CJK compatibility
            (v >= 0xFE30 && v <= 0xFE6F) ||      // CJK compatibility forms
            (v >= 0xFF00 && v <= 0xFF60) ||      // Fullwidth forms
            (v >= 0xFFE0 && v <= 0xFFE6) ||
            (v >= 0x1F300 && v <= 0x1F64F) ||    // Emoji (pictographs, emoticons)
            (v >= 0x1F900 && v <= 0x1F9FF) ||
            (v >= 0x20000 && v <= 0x3FFFD);      // CJK extensions B+

        /// <summary>Display width of <paramref name="s"/> in terminal cells.</summary>
        public static int Width(string? s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            int w = 0;
            foreach (var r in s.EnumerateRunes()) w += CellWidth(r);
            return w;
        }

        /// <summary>Truncate to at most <paramref name="maxCells"/> cells (never splits a wide character).</summary>
        public static string Trunc(this string? s, int maxCells)
        {
            if (s == null || maxCells <= 0) return string.Empty;
            if (s.Length <= maxCells && Width(s) <= maxCells) return s;

            var sb = new StringBuilder();
            int w = 0;
            foreach (var r in s.EnumerateRunes())
            {
                int cw = CellWidth(r);
                if (w + cw > maxCells) break;
                sb.Append(r.ToString());
                w += cw;
            }
            return sb.ToString();
        }

        /// <summary>Truncate and end with an ellipsis when the text does not fit.</summary>
        public static string Ellipsize(this string? s, int maxCells)
        {
            if (s == null || maxCells <= 0) return string.Empty;
            if (Width(s) <= maxCells) return s;
            if (maxCells == 1) return "\u2026";
            return Trunc(s, maxCells - 1) + "\u2026";
        }

        public static string PadCells(this string? s, int cells)
        {
            s ??= string.Empty;
            int w = Width(s);
            return w >= cells ? s : s + new string(' ', cells - w);
        }

        /// <summary>Word-wrap by cell width. Words longer than a line are hard-split.</summary>
        public static System.Collections.Generic.List<string> Wrap(string? text, int width)
        {
            var lines = new System.Collections.Generic.List<string>();
            if (string.IsNullOrEmpty(text) || width <= 0) { lines.Add(string.Empty); return lines; }

            var remaining = text.Trim();
            while (Width(remaining) > width)
            {
                var chunk = remaining.Trunc(width);
                int breakAt = chunk.LastIndexOf(' ');
                if (breakAt < width / 3) breakAt = chunk.Length; // no good space: hard split
                lines.Add(remaining[..breakAt].TrimEnd());
                remaining = remaining[breakAt..].TrimStart();
                if (remaining.Length == 0) break;
            }
            if (remaining.Length > 0 || lines.Count == 0) lines.Add(remaining);
            return lines;
        }

        public static string FormatTime(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return t.TotalHours >= 1
                ? $"{(int)t.TotalHours}:{t.Minutes:D2}:{t.Seconds:D2}"
                : $"{t.Minutes:D2}:{t.Seconds:D2}";
        }

        public static string FormatTime(double seconds) =>
            FormatTime(TimeSpan.FromSeconds(double.IsFinite(seconds) ? seconds : 0));
    }
}
