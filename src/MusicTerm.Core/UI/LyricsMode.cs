using System;
using System.Collections.Generic;
using MusicTerm.Core;
using MusicTerm.Rendering;

namespace MusicTerm.UI
{
    public sealed class LyricsMode : IMode
    {
        public ModeType Type => ModeType.Lyrics;

        public void OnEnter(MusicTermContext context) { }
        public void OnExit(MusicTermContext context) { }

        private readonly record struct DisplayRow(int Line, string Text, bool First);

        private static List<DisplayRow> Wrap(MusicTermContext ctx, int from, int to, int width)
        {
            var doc = ctx.Lyrics.Current!;
            var rows = new List<DisplayRow>();
            for (int i = Math.Max(0, from); i <= Math.Min(doc.Lines.Count - 1, to); i++)
            {
                var text = doc.Lines[i].Text;
                if (string.IsNullOrWhiteSpace(text)) text = "\u266A";
                var parts = TextUtil.Wrap(text, width);
                for (int k = 0; k < parts.Count; k++) rows.Add(new DisplayRow(i, parts[k], k == 0));
            }
            return rows;
        }

        public void Render(MusicTermContext ctx)
        {
            var c = ctx.Canvas; int w = c.W;
            c.Header("LYRICS");
            var doc = ctx.Lyrics.Current;

            if (ctx.Audio.CurrentTrack == null)
            {
                c.Row(Canvas.ContentTop, "  No track playing.", Tone.Dim);
                c.Footer("F1 Now Playing  F2 Library  Ctrl+F Find", "F2 Library  Ctrl+F Find lyrics");
                return;
            }
            if (doc == null || doc.Lines.Count == 0)
            {
                c.Row(Canvas.ContentTop, "  No lyrics found for this track.", Tone.Dim);
                c.Row(Canvas.ContentTop + 1, "  Put a .lrc/.srt next to it, or in F4 lyrics", Tone.Dim);
                c.Row(Canvas.ContentTop + 2, "  folder, or press L on it in the Library.", Tone.Dim);
                c.Footer("F2 Library  Ctrl+F Find lyrics");
                return;
            }

            int off = ctx.Lyrics.GetEffectiveOffsetMs();
            c.Row(Canvas.SubtitleRow, $"  {(doc.IsSynced ? "synced" : "plain text")}  offset {off:+0;-0;0} ms", Tone.Dim);

            int top = Canvas.ContentTop, height = c.ContentHeight, textW = Math.Max(10, w - 4);
            var ui = ctx.LyricsUi;

            if (doc.IsSynced)
            {
                double pos = ctx.TimeTravel.State.Active ? ctx.TimeTravel.State.CursorTime : ctx.Audio.Position.TotalSeconds;
                int active = ctx.Lyrics.GetActiveIndex(pos);
                int centerLine = Math.Max(0, active);
                var rows = Wrap(ctx, centerLine - height - 2, centerLine + height + 2, textW);
                int target = Math.Max(0, rows.FindIndex(r => r.Line == centerLine && r.First));
                int start = Math.Clamp(target - height / 2, 0, Math.Max(0, rows.Count - height));
                for (int r = 0; r < height && start + r < rows.Count; r++)
                {
                    var row = rows[start + r];
                    int d = Math.Abs(row.Line - active);
                    bool isActive = active >= 0 && row.Line == active;
                    string prefix = isActive && row.First ? "\u25B6 " : "  ";
                    c.Row(top + r, (prefix + row.Text).Trunc(w), isActive ? Tone.Bright : (d == 1 ? Tone.Normal : Tone.Dim));
                }
            }
            else
            {
                var rows = Wrap(ctx, 0, doc.Lines.Count - 1, textW);
                ui.ManualScroll = Math.Clamp(ui.ManualScroll, 0, Math.Max(0, rows.Count - height));
                for (int r = 0; r < height && ui.ManualScroll + r < rows.Count; r++)
                    c.Row(top + r, ("  " + rows[ui.ManualScroll + r].Text).Trunc(w), Tone.Normal);
            }

            if (doc.IsSynced) c.Footer("\u2190\u2192 Seek  , . Offset  Y Copy line  Ctrl+F Search", "\u2190\u2192 Seek  , . Offset  Y Copy  Ctrl+F Find", "\u2190\u2192 Seek  , . Offset  Y Copy");
            else c.Footer("\u2191\u2193 Scroll  Y Copy  Ctrl+F Search", "\u2191\u2193 Scroll  Y Copy  Ctrl+F Find");
        }

        public bool HandleInput(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            var doc = ctx.Lyrics.Current;
            switch (key.Key)
            {
                case ConsoleKey.OemComma:
                    if (ctx.Lyrics.AdjustOffsetForCurrentTrack(-100)) { ctx.MarkDirty(); ctx.Toast($"Lyrics offset {ctx.Lyrics.GetEffectiveOffsetMs():+0;-0;0} ms"); }
                    return true;
                case ConsoleKey.OemPeriod:
                    if (ctx.Lyrics.AdjustOffsetForCurrentTrack(100)) { ctx.MarkDirty(); ctx.Toast($"Lyrics offset {ctx.Lyrics.GetEffectiveOffsetMs():+0;-0;0} ms"); }
                    return true;
                case ConsoleKey.UpArrow when doc is { IsSynced: false }:
                    ctx.LyricsUi.ManualScroll = Math.Max(0, ctx.LyricsUi.ManualScroll - 1); return true;
                case ConsoleKey.DownArrow when doc is { IsSynced: false }:
                    ctx.LyricsUi.ManualScroll++; return true;
                case ConsoleKey.Y:
                    if (doc == null || !doc.IsSynced) return false;
                    int i = ctx.Lyrics.GetActiveIndex(ctx.Audio.Position.TotalSeconds);
                    if (i >= 0) { var line = doc.Lines[i].Text; _ = ctx.Host.SetClipboardTextAsync(line); ctx.Toast("Copied line"); }
                    return true;
            }
            return false;
        }
    }
}
