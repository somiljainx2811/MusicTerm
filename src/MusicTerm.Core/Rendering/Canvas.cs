using System;

namespace MusicTerm.Rendering
{
    /// <summary>
    /// Layout helpers shared by every mode (the successor of the old static <c>UiLayout</c>).
    /// Row 0-2 header box, row 3 sub-title, content from row 4, then a separator and a hint line at the bottom.
    /// </summary>
    public sealed class Canvas
    {
        public ScreenBuffer Buffer { get; }
        public int W => Buffer.Width;
        public int H => Buffer.Height;

        public const int Top = 0;
        public const int HeaderRows = 3;
        public const int SubtitleRow = 3;
        public const int ContentTop = 4;
        public const int FooterRows = 2;

        /// <summary>Row index of the exclusive bottom of the content area (the separator row).</summary>
        public int ContentBottom => H - FooterRows;
        public int ContentHeight => Math.Max(0, ContentBottom - ContentTop);

        /// <summary>A short message that replaces the footer hint for a moment ("Added to queue").</summary>
        public string? Toast { get; set; }

        public Canvas(ScreenBuffer buffer) { Buffer = buffer; }

        public void Row(int y, string? text, Tone tone = Tone.Normal) => Buffer.Row(y, text, tone);
        public void Dim(int y, string? text) => Buffer.Row(y, text, Tone.Dim);
        public void Text(int x, int y, string? text, Tone tone = Tone.Normal) => Buffer.Put(x, y, text, tone);

        public void Clear(int fromY, int toY)
        {
            for (int y = Math.Max(0, fromY); y < Math.Min(H, toY); y++) Buffer.Row(y, string.Empty);
        }

        public void Header(string title)
        {
            int w = W;
            if (w < 6) return;
            Buffer.Row(0, "\u250C" + new string('\u2500', w - 2) + "\u2510", Tone.Dim);
            Buffer.Row(1, CenterBox(title, w), Tone.Dim);
            // Title text itself in the title tone.
            int inner = w - 2;
            string t = title.Length >= inner ? title.Trunc(inner) : title;
            int tw = TextUtil.Width(t);
            int pad = (inner - tw) / 2;
            Buffer.Put(1 + pad, 1, t, Tone.Title);
            Buffer.Row(2, "\u2514" + new string('\u2500', w - 2) + "\u2518", Tone.Dim);
        }

        public static string CenterBox(string title, int w)
        {
            int inner = w - 2;
            int tw = TextUtil.Width(title);
            if (tw >= inner) return "\u2502" + title.Trunc(inner) + "\u2502";
            int left = (inner - tw) / 2;
            return "\u2502" + new string(' ', left) + title + new string(' ', inner - tw - left) + "\u2502";
        }

        /// <summary>True if the last hint passed to <see cref="Footer(string)"/> was wider than the grid and got cut off.</summary>
        public bool FooterTruncated { get; private set; }

        /// <summary>Pick the first hint (list them longest first) that fits the grid width, so nothing is cut mid-word.</summary>
        public void Footer(params string[] candidates)
        {
            foreach (var c in candidates)
                if (TextUtil.Width(c) <= W) { Footer(c); return; }
            Footer(candidates[^1]);
        }

        /// <summary>Separator on row H-2 and the hint (or a toast) on row H-1.</summary>
        public void Footer(string hint)
        {
            FooterTruncated = string.IsNullOrEmpty(Toast) && TextUtil.Width(hint) > W;
            Buffer.Row(H - 2, new string('\u2500', W), Tone.Dim);
            if (!string.IsNullOrEmpty(Toast))
                Buffer.Row(H - 1, " " + Toast.Trunc(W - 1), Tone.Accent);
            else
                Buffer.Row(H - 1, hint.Trunc(W), Tone.Dim);
        }

        /// <summary>One entry of a list: "▶ text" highlighted when selected.</summary>
        public void ListRow(int y, string text, bool selected, Tone tone = Tone.Normal)
        {
            string line = (selected ? "\u25B6 " : "  ") + text;
            Buffer.Row(y, line.Trunc(W), selected ? Tone.Selected : tone);
        }

        /// <summary>
        /// Horizontal bar of <paramref name="width"/> cells: filled part in <paramref name="filled"/>, rest dim.
        /// </summary>
        public void Bar(int x, int y, int width, double fraction, Tone filled = Tone.Progress, Tone empty = Tone.ProgressDim,
                        char fullChar = '\u2501', char emptyChar = '\u2500')
        {
            if (width <= 0) return;
            fraction = double.IsFinite(fraction) ? Math.Clamp(fraction, 0, 1) : 0;
            int n = (int)Math.Round(fraction * width);
            Buffer.Fill(x, y, n, fullChar, filled);
            Buffer.Fill(x + n, y, width - n, emptyChar, empty);
        }

        /// <summary>Scrolling window helper: first visible index so that <paramref name="cursor"/> stays near the middle.</summary>
        public static int ScrollStart(int cursor, int count, int height)
        {
            if (count <= height) return 0;
            int start = Math.Max(0, cursor - height / 2);
            return Math.Min(start, count - height);
        }
    }
}
