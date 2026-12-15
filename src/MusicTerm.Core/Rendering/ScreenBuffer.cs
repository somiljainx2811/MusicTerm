using System;
using System.Collections.Generic;
using System.Text;

namespace MusicTerm.Rendering
{
    /// <summary>
    /// What a cell's colour means. Modes never pick RGB values; the active <see cref="Theme"/> maps each tone to
    /// a colour, so every mode re-themes for free (and the same screen renders to text, SVG or an Avalonia control).
    /// </summary>
    public enum Tone : byte
    {
        Normal, Dim, Bright, Accent, Good, Warn, Error,
        Selected,       // highlighted row (drawn on the theme's selection background)
        Title,          // header text
        Progress, ProgressDim,
        Heart,
        Spec1, Spec2, Spec3   // spectrum gradient: low, mid, high
    }

    /// <summary>
    /// A fixed-size grid of character cells with a tone per cell. This replaces the old approach of writing to a hidden
    /// Win32 console and reading its buffer back with <c>ReadConsoleOutputCharacterW</c>, which could only ever work on Windows.
    /// Wide (double-cell) characters occupy two cells; the second holds a continuation marker.
    /// </summary>
    public sealed class ScreenBuffer
    {
        private const int Continuation = -1;

        private int[] _cp;
        private Tone[] _tone;

        public int Width { get; private set; }
        public int Height { get; private set; }

        public ScreenBuffer(int width, int height)
        {
            if (width < 1) throw new ArgumentOutOfRangeException(nameof(width));
            if (height < 1) throw new ArgumentOutOfRangeException(nameof(height));
            Width = width; Height = height;
            _cp = new int[width * height];
            _tone = new Tone[width * height];
            Clear();
        }

        public void Resize(int width, int height)
        {
            if (width == Width && height == Height) return;
            Width = Math.Max(1, width); Height = Math.Max(1, height);
            _cp = new int[Width * Height];
            _tone = new Tone[Width * Height];
            Clear();
        }

        public void Clear()
        {
            Array.Fill(_cp, (int)' ');
            Array.Fill(_tone, Tone.Normal);
        }

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

        /// <summary>Write <paramref name="text"/> at (x, y), clipped to the buffer. Returns the number of cells written.</summary>
        public int Put(int x, int y, string? text, Tone tone = Tone.Normal)
        {
            if (string.IsNullOrEmpty(text) || y < 0 || y >= Height) return 0;
            int start = x;
            foreach (var rune in text.EnumerateRunes())
            {
                int cw = TextUtil.CellWidth(rune);
                if (cw == 0) continue;                    // combining marks are dropped (the grid has no room for them)
                if (x >= Width) break;
                if (cw == 2 && x + 1 >= Width)            // a wide char would straddle the right edge
                {
                    if (x >= 0) Set(x, y, ' ', tone);
                    x++;
                    break;
                }
                if (x >= 0)
                {
                    int i = y * Width + x;
                    // Overwriting half of an existing wide character: blank the other half.
                    if (_cp[i] == Continuation && x > 0) _cp[i - 1] = ' ';
                    if (cw == 1 && x + 1 < Width && _cp[i + 1] == Continuation) _cp[i + 1] = ' ';
                    _cp[i] = rune.Value; _tone[i] = tone;
                    if (cw == 2) { _cp[i + 1] = Continuation; _tone[i + 1] = tone; }
                }
                x += cw;
            }
            return Math.Max(0, x - start);
        }

        private void Set(int x, int y, int cp, Tone tone)
        {
            if (!InBounds(x, y)) return;
            _cp[y * Width + x] = cp; _tone[y * Width + x] = tone;
        }

        /// <summary>Write a whole row: text is truncated to the width and the rest filled with spaces.</summary>
        public void Row(int y, string? text, Tone tone = Tone.Normal)
        {
            if (y < 0 || y >= Height) return;
            FillRow(y, ' ', Tone.Normal);
            Put(0, y, text.Trunc(Width), tone);
        }

        public void FillRow(int y, char c, Tone tone)
        {
            if (y < 0 || y >= Height) return;
            for (int x = 0; x < Width; x++) { _cp[y * Width + x] = c; _tone[y * Width + x] = tone; }
        }

        public void Fill(int x, int y, int w, char c, Tone tone)
        {
            for (int i = 0; i < w; i++) Set(x + i, y, c, tone);
        }

        /// <summary>Re-tone a stretch of an already written row (used for selection highlights).</summary>
        public void Paint(int x, int y, int w, Tone tone)
        {
            if (y < 0 || y >= Height) return;
            for (int i = 0; i < w; i++)
            {
                int xx = x + i;
                if (xx < 0 || xx >= Width) continue;
                _tone[y * Width + xx] = tone;
            }
        }

        public int CodePointAt(int x, int y) => InBounds(x, y) ? _cp[y * Width + x] : ' ';
        public Tone ToneAt(int x, int y) => InBounds(x, y) ? _tone[y * Width + x] : Tone.Normal;
        public bool IsContinuation(int x, int y) => InBounds(x, y) && _cp[y * Width + x] == Continuation;

        public string GetLine(int y, bool trimEnd = true)
        {
            if (y < 0 || y >= Height) return string.Empty;
            var sb = new StringBuilder(Width);
            for (int x = 0; x < Width; x++)
            {
                int cp = _cp[y * Width + x];
                if (cp == Continuation) continue;
                sb.Append(char.ConvertFromUtf32(cp <= 0 || cp > 0x10FFFF || (cp >= 0xD800 && cp <= 0xDFFF) ? ' ' : cp));
            }
            var s = sb.ToString();
            return trimEnd ? s.TrimEnd() : s;
        }

        public string GetText(bool trimEnd = true)
        {
            var sb = new StringBuilder();
            for (int y = 0; y < Height; y++)
            {
                sb.Append(GetLine(y, trimEnd));
                if (y < Height - 1) sb.Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>Consecutive cells sharing a tone, for efficient drawing. Continuation cells are skipped.</summary>
        public IEnumerable<(int X, int Cells, string Text, Tone Tone)> Runs(int y)
        {
            if (y < 0 || y >= Height) yield break;
            int x = 0;
            while (x < Width)
            {
                var tone = _tone[y * Width + x];
                int startX = x;
                var sb = new StringBuilder();
                while (x < Width && _tone[y * Width + x] == tone)
                {
                    int cp = _cp[y * Width + x];
                    if (cp != Continuation)
                        sb.Append(char.ConvertFromUtf32(cp <= 0 || cp > 0x10FFFF || (cp >= 0xD800 && cp <= 0xDFFF) ? ' ' : cp));
                    x++;
                }
                yield return (startX, x - startX, sb.ToString(), tone);
            }
        }

        public bool ContentEquals(ScreenBuffer other)
        {
            if (other.Width != Width || other.Height != Height) return false;
            return _cp.AsSpan().SequenceEqual(other._cp) && _tone.AsSpan().SequenceEqual(other._tone);
        }

        public void CopyFrom(ScreenBuffer other)
        {
            if (other.Width != Width || other.Height != Height) Resize(other.Width, other.Height);
            Array.Copy(other._cp, _cp, _cp.Length);
            Array.Copy(other._tone, _tone, _tone.Length);
        }

        public ScreenBuffer Clone()
        {
            var c = new ScreenBuffer(Width, Height);
            c.CopyFrom(this);
            return c;
        }
    }
}
