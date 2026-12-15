using System;
using MusicTerm.Core;
using MusicTerm.Rendering;

namespace MusicTerm.UI
{
    /// <summary>
    /// Ctrl+F: remember a line of a song, type it, and jump straight to that moment.
    /// Ranked with BM25 over every synced lyric in the library.
    /// </summary>
    public sealed class LyricSearchMode : IMode
    {
        public ModeType Type => ModeType.LyricSearch;

        public void OnEnter(MusicTermContext ctx)
        {
            ctx.EnsureLyricIndex();
            ctx.LyricSearchUi.LastIndexedLines = -1;
        }

        public void OnExit(MusicTermContext context) { }

        private static void Refresh(MusicTermContext ctx)
        {
            var ui = ctx.LyricSearchUi;
            ui.Results = ctx.LyricIndex.Search(ui.Query, 30);
            ui.Cursor = Math.Clamp(ui.Cursor, 0, Math.Max(0, ui.Results.Count - 1));
            ui.LastIndexedLines = ctx.LyricIndex.LineCount;
        }

        public void Render(MusicTermContext ctx)
        {
            var c = ctx.Canvas; int w = c.W; var ui = ctx.LyricSearchUi;
            c.Header("LYRIC SEARCH");
            if (ui.LastIndexedLines != ctx.LyricIndex.LineCount) Refresh(ctx);

            c.Row(Canvas.SubtitleRow, "  > " + ui.Query + "_", Tone.Accent);
            int top = Canvas.ContentTop, height = c.ContentHeight;

            if (ui.Query.Trim().Length == 0)
            {
                c.Row(top, "  Type a line you remember from a song.", Tone.Dim);
                c.Row(top + 1, $"  Indexed: {ctx.LyricIndex.TrackCount} songs, {ctx.LyricIndex.LineCount} lines", Tone.Dim);
            }
            else if (ui.Results.Count == 0)
            {
                c.Row(top, ctx.LyricIndexRunning ? "  Searching... (still indexing)" : "  No matching lyrics.", Tone.Dim);
            }
            else
            {
                int per = height >= 4 ? 2 : 1;
                int visible = Math.Max(1, height / per);
                int start = Canvas.ScrollStart(ui.Cursor, ui.Results.Count, visible);
                for (int i = 0; i < visible && start + i < ui.Results.Count; i++)
                {
                    var hit = ui.Results[start + i];
                    bool sel = start + i == ui.Cursor;
                    int y = top + i * per;
                    c.ListRow(y, hit.Text, sel);
                    if (per == 2)
                    {
                        var t = ctx.Library.FindByPath(hit.TrackPath);
                        string who = t != null ? $"{t.Title} \u2013 {t.Artist}" : System.IO.Path.GetFileNameWithoutExtension(hit.TrackPath);
                        c.Row(y + 1, ("    " + who).Ellipsize(w - 9) + "  " + TextUtil.FormatTime(hit.Time), Tone.Dim);
                    }
                }
            }

            string status = ctx.LyricIndexRunning ? $"Indexing {ctx.LyricIndexDone}/{ctx.LyricIndexTotal}  " : "";
            c.Footer(status + "Enter Play from there  \u2191\u2193  Esc Back", status + "Enter Play  \u2191\u2193  Esc Back", "Enter Play  Esc Back");
        }

        public bool HandleInput(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            var ui = ctx.LyricSearchUi;
            switch (key.Key)
            {
                case ConsoleKey.UpArrow: ui.Cursor = Math.Max(0, ui.Cursor - 1); return true;
                case ConsoleKey.DownArrow: ui.Cursor = Math.Min(Math.Max(0, ui.Results.Count - 1), ui.Cursor + 1); return true;
                case ConsoleKey.Backspace:
                    if (ui.Query.Length > 0) ui.Query = ui.Query[..^1];
                    ui.Cursor = 0; Refresh(ctx); return true;
                case ConsoleKey.Enter:
                    if (ui.Results.Count == 0) return true;
                    var hit = ui.Results[Math.Clamp(ui.Cursor, 0, ui.Results.Count - 1)];
                    var track = ctx.Library.FindByPath(hit.TrackPath);
                    if (track == null) { ctx.Toast("Track no longer in library"); return true; }
                    ctx.Audio.PlayAt(track, TimeSpan.FromSeconds(Math.Max(0, hit.Time - 0.3) + ctx.Lyrics.OffsetMsFor(track) / 1000.0));
                    ctx.Modes.Switch(ModeType.Lyrics);
                    return true;
                case ConsoleKey.Escape: return false; // global handler returns to Now Playing
            }
            if ((key.Modifiers & ConsoleModifiers.Control) == 0 && !char.IsControl(key.KeyChar))
            { ui.Query += key.KeyChar; ui.Cursor = 0; Refresh(ctx); return true; }
            return false;
        }
    }
}
