using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using MusicTerm.Rendering;

namespace MusicTerm
{
    /// <summary>
    /// Paints a <see cref="ScreenBuffer"/> as a grid of monospaced cells in the active theme's colours.
    /// This replaces the old "read the Win32 console buffer into a TextBlock" trick, so it works on every platform and
    /// finally shows real colour. Each run of text is placed at an exact cell position, so a fallback font with slightly
    /// different glyph widths (for box-drawing, blocks, CJK) can never shift the layout.
    /// </summary>
    public sealed class TerminalView : Control
    {
        // First installed font wins; the last entries exist on every Fedora and Windows install.
        public const string FontStack =
            "JetBrains Mono, Cascadia Mono, Cascadia Code, Consolas, DejaVu Sans Mono, Liberation Mono, Noto Sans Mono, monospace";
        public const double FontPixels = 12;

        private static readonly Typeface Face = new(new FontFamily(FontStack));
        private static (double W, double H)? _cell;

        private readonly ScreenBuffer _buffer = new(44, 13);
        private readonly Dictionary<Tone, IBrush> _brushes = new();
        private readonly Dictionary<(string, Tone), FormattedText> _cache = new();
        private IBrush _selection = Brushes.DimGray;
        private IBrush _background = Brushes.Black;
        private Theme _theme = Themes.ClassicDark;

        public TerminalView() { RebuildBrushes(); }

        /// <summary>Width and height of one cell in device-independent pixels.</summary>
        public static (double W, double H) CellSize
        {
            get
            {
                if (_cell == null)
                {
                    var ft = Format(new string('M', 20), Brushes.White);
                    _cell = (Math.Max(1, ft.Width / 20.0), Math.Max(1, Math.Ceiling(ft.Height)));
                }
                return _cell.Value;
            }
        }

        private static FormattedText Format(string text, IBrush brush) =>
            new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, FontPixels, brush);

        public void Present(ScreenBuffer source, Theme theme)
        {
            _buffer.CopyFrom(source);
            if (!ReferenceEquals(theme, _theme)) { _theme = theme; RebuildBrushes(); }
            InvalidateMeasure();
            InvalidateVisual();
        }

        private void RebuildBrushes()
        {
            _brushes.Clear();
            _cache.Clear();
            foreach (Tone t in Enum.GetValues<Tone>())
            {
                var c = _theme.Color(t);
                _brushes[t] = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
            }
            var s = _theme.SelectionBackground; var b = _theme.Background;
            _selection = new SolidColorBrush(Color.FromRgb(s.R, s.G, s.B));
            _background = new SolidColorBrush(Color.FromRgb(b.R, b.G, b.B));
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            var (cw, ch) = CellSize;
            return new Size(_buffer.Width * cw, _buffer.Height * ch);
        }

        /// <summary>Which grid cell is under a point (in this control's coordinates)?</summary>
        public bool TryHit(Point p, out int col, out int row)
        {
            var (cw, ch) = CellSize;
            col = (int)Math.Floor(p.X / cw);
            row = (int)Math.Floor(p.Y / ch);
            return col >= 0 && row >= 0 && col < _buffer.Width && row < _buffer.Height;
        }

        public override void Render(DrawingContext context)
        {
            var (cw, ch) = CellSize;
            context.DrawRectangle(_background, null, new Rect(Bounds.Size));
            if (_cache.Count > 3000) _cache.Clear();

            for (int y = 0; y < _buffer.Height; y++)
            {
                double top = y * ch;

                // selection backgrounds
                int x = 0;
                while (x < _buffer.Width)
                {
                    if (_buffer.ToneAt(x, y) == Tone.Selected)
                    {
                        int start = x;
                        while (x < _buffer.Width && _buffer.ToneAt(x, y) == Tone.Selected) x++;
                        context.DrawRectangle(_selection, null, new Rect(start * cw, top, (x - start) * cw, ch));
                    }
                    else x++;
                }

                // text: ASCII stretches are drawn as one string, everything else cell by cell
                var seg = new StringBuilder();
                int segStart = 0; Tone segTone = Tone.Normal;

                void Flush()
                {
                    if (seg.Length == 0) return;
                    var text = seg.ToString().TrimEnd();
                    if (text.Length > 0) DrawText(context, text, segTone, segStart * cw, top);
                    seg.Clear();
                }

                for (x = 0; x < _buffer.Width; x++)
                {
                    int cp = _buffer.CodePointAt(x, y);
                    var tone = _buffer.ToneAt(x, y);
                    if (_buffer.IsContinuation(x, y)) { Flush(); continue; }

                    if (cp > 32 && cp < 127)
                    {
                        if (seg.Length > 0 && tone != segTone) Flush();
                        if (seg.Length == 0) { segStart = x; segTone = tone; }
                        seg.Append((char)cp);
                    }
                    else if (cp == ' ' || cp <= 0)
                    {
                        // a space inside a stretch of same-toned text stays; trailing spaces are trimmed on flush
                        if (seg.Length > 0) { if (tone == segTone) seg.Append(' '); else Flush(); }
                    }
                    else
                    {
                        Flush();
                        DrawText(context, char.ConvertFromUtf32(cp), tone, x * cw, top);
                    }
                }
                Flush();
            }
        }

        private void DrawText(DrawingContext context, string text, Tone tone, double x, double y)
        {
            if (!_cache.TryGetValue((text, tone), out var ft))
                _cache[(text, tone)] = ft = Format(text, _brushes[tone]);
            context.DrawText(ft, new Point(x, y));
        }
    }
}
