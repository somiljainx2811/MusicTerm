using System;
using System.Collections.Generic;
using MusicTerm.Audio;
using MusicTerm.Core;
using MusicTerm.Rendering;

namespace MusicTerm.UI
{
    public sealed class NowPlayingMode : IMode
    {
        public ModeType Type => ModeType.NowPlaying;

        private const int ProgressRow = 5;

        public void OnEnter(MusicTermContext context) { }
        public void OnExit(MusicTermContext context) { }

        public void Render(MusicTermContext ctx)
        {
            var c = ctx.Canvas;
            int w = c.W;
            var a = ctx.Audio;
            c.Header("NOW PLAYING");

            var track = a.CurrentTrack;
            if (track == null)
            {
                c.Row(3, "  No track selected.", Tone.Dim);
                c.Row(5, "  F2 Library   Ctrl+P Commands", Tone.Dim);
                if (ctx.Library.IsScanning) c.Row(6, $"  Scanning library... {ctx.Library.ScanDone}/{ctx.Library.ScanTotal}", Tone.Accent);
                else if (ctx.Library.Tracks.Count == 0) c.Row(6, "  Library is empty. F4 to set a music folder.", Tone.Warn);
                c.Footer("F5 Help  F2 Library  Esc Quit");
                return;
            }

            // title + artist
            bool fav = ctx.Favorites.Contains(track.Path);
            c.Row(3, "  " + track.Title.Trunc(w - 4), Tone.Bright);
            if (fav) c.Buffer.Put(0, 3, "\u2665", Tone.Heart);
            c.Row(4, ("  " + track.Artist + " \u2013 " + track.Album).Trunc(w), Tone.Dim);

            // progress bar
            var pos = a.Position; var dur = a.Duration;
            double pct = dur.TotalSeconds > 0 ? pos.TotalSeconds / dur.TotalSeconds : 0;
            c.Row(ProgressRow, "");
            c.Bar(1, ProgressRow, Math.Max(1, w - 2), pct);

            // status
            var status = $"  {TextUtil.FormatTime(pos)} / {TextUtil.FormatTime(dur)}  {(a.IsPlaying ? "\u25B6" : "\u23F8")}  Vol {(int)Math.Round(a.Volume * 100)}%";
            if (Math.Abs(a.PlaybackSpeed - 1.0) > 0.001) status += $"  {a.PlaybackSpeed:0.0#}x";
            c.Row(6, status.Trunc(w), a.IsPlaying ? Tone.Normal : Tone.Warn);

            var tt = ctx.TimeTravel.State;
            if (tt.Active)
            {
                c.Row(7, $"  \u23F3 {TextUtil.FormatTime(tt.CursorTime)}  (from {TextUtil.FormatTime(tt.OriginTime)})  A/D \u00B11s", Tone.Accent);
            }
            else
            {
                var flags = new List<string>();
                if (a.RepeatMode != RepeatMode.None) flags.Add(a.RepeatMode == RepeatMode.Track ? "Repeat 1" : "Repeat all");
                if (a.IsShuffled) flags.Add("Shuffle");
                if (!a.Equalizer.IsFlat) flags.Add("EQ " + a.Equalizer.Name);
                if (a.Sleep.IsActive) flags.Add(a.Sleep.Describe());
                if (a.Queue.Count > 0) flags.Add($"Queue {a.Queue.Count}");
                if (ctx.Guardian.SaverActive) flags.Add("Saver");
                c.Row(7, flags.Count == 0 ? "" : ("  " + string.Join("  ", flags)).Trunc(w), Tone.Dim);
            }

            // lower area: spectrum rows then lyric rows
            int top = 8, avail = c.ContentBottom - top;
            int lyricRows = avail >= 12 ? 5 : avail >= 6 ? 3 : Math.Min(2, Math.Max(0, avail));
            int specRows = Math.Clamp(avail - lyricRows, 0, 8);

            if (specRows > 0)
            {
                if (ctx.Guardian.SaverActive) c.Row(top, "  battery saver: visualizer paused", Tone.Dim);
                else if (!ctx.VisualizerEnabled) c.Row(top, "", Tone.Dim);
                else ctx.Spectrum.Draw(c, 2, top, w - 4, specRows);
            }

            DrawLyricPreview(ctx, top + specRows, lyricRows, tt.Active ? tt.CursorTime : pos.TotalSeconds);

            c.Footer(tt.Active ? "A/D \u00B11s  \u2190\u2192 \u00B15s  Enter Jump  Esc Cancel"
                               : "F5 Help  Ctrl+P Commands  Esc Quit");
        }

        private static void DrawLyricPreview(MusicTermContext ctx, int y, int rows, double seconds)
        {
            if (rows <= 0) return;
            var c = ctx.Canvas; int w = c.W;
            var doc = ctx.Lyrics.Current;
            if (doc == null || doc.Lines.Count == 0) { c.Row(y, "  No lyrics. F3 for lyrics mode.", Tone.Dim); return; }
            if (!doc.IsSynced) { c.Row(y, "  Lyrics available (not timed). F3 to read.", Tone.Dim); return; }

            int active = ctx.Lyrics.GetActiveIndex(seconds);
            for (int r = 0; r < rows; r++)
            {
                int idx = Math.Max(0, active) + r;
                if (active < 0 && r == 0) { c.Row(y, "  \u266A", Tone.Dim); continue; }
                if (idx >= doc.Lines.Count) break;
                var text = doc.Lines[idx].Text;
                if (string.IsNullOrWhiteSpace(text)) text = "\u266A";
                c.Row(y + r, ("  " + text).Trunc(w), r == 0 ? Tone.Bright : Tone.Dim);
            }
        }

        public bool HandleInput(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            var tt = ctx.TimeTravel;
            switch (key.Key)
            {
                case ConsoleKey.Escape:
                    if (tt.State.Active) { tt.Exit(commit: false); return true; }
                    return false;
                case ConsoleKey.Enter:
                    if (tt.State.Active) { tt.Exit(commit: true); return true; }
                    return false;
                case ConsoleKey.A:
                    if (!tt.State.Active) tt.Enter(); else tt.Move(-1.0);
                    return true;
                case ConsoleKey.D:
                    if (!tt.State.Active) tt.Enter(); else tt.Move(1.0);
                    return true;
                case ConsoleKey.LeftArrow when tt.State.Active: tt.Move(-5); return true;
                case ConsoleKey.RightArrow when tt.State.Active: tt.Move(5); return true;
            }
            return false;
        }

        public bool HandleClick(int col, int row, MusicTermContext ctx)
        {
            if (row != ProgressRow || ctx.Audio.CurrentTrack == null) return false;
            int w = ctx.Canvas.W;
            double frac = Math.Clamp((col - 1) / (double)Math.Max(1, w - 2), 0, 1);
            var dur = ctx.Audio.Duration.TotalSeconds;
            if (dur <= 0) return false;
            ctx.Audio.SeekToSeconds(frac * dur);
            return true;
        }
    }
}
