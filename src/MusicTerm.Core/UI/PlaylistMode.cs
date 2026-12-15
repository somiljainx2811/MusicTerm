using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MusicTerm.Core;
using MusicTerm.Library;
using MusicTerm.Rendering;

namespace MusicTerm.UI
{
    public sealed class PlaylistMode : IMode
    {
        public ModeType Type => ModeType.Playlist;

        public void OnEnter(MusicTermContext context) { }
        public void OnExit(MusicTermContext context) { }

        private static List<Track> Resolve(MusicTermContext ctx, Playlist p) =>
            p.TrackPaths.Select(ctx.Library.FindByPath).OfType<Track>().ToList();

        private static Playlist? Selected(MusicTermContext ctx)
        {
            var list = ctx.Playlists.Playlists;
            return list.Count == 0 ? null : list[Math.Clamp(ctx.PlaylistUi.PlaylistCursor, 0, list.Count - 1)];
        }

        private static List<Track> PickerTracks(MusicTermContext ctx)
        {
            var q = ctx.PlaylistUi.LibraryPickerQuery.Trim();
            var src = ctx.Library.Tracks.AsEnumerable();
            if (q.Length > 0)
                src = src.Where(t => t.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || t.Artist.Contains(q, StringComparison.OrdinalIgnoreCase));
            return src.Take(500).ToList();
        }

        // ── render ───────────────────────────────────────────────────────────

        public void Render(MusicTermContext ctx)
        {
            var c = ctx.Canvas; var ui = ctx.PlaylistUi;
            var pl = Selected(ctx);
            c.Header(ui.LibraryPickerActive ? "ADD SONGS" : ui.ViewingTracks && pl != null ? ("PLAYLIST: " + pl.Name).Trunc(c.W - 4) : "PLAYLISTS");

            if (ui.LibraryPickerActive) { RenderPicker(ctx); return; }
            if (ui.ViewingTracks && pl != null) { RenderTracks(ctx, pl); return; }

            var lists = ctx.Playlists.Playlists;
            int top = Canvas.ContentTop, height = c.ContentHeight;
            if (lists.Count == 0)
            {
                c.Row(top, "  No playlists yet. Press C to create one,", Tone.Dim);
                c.Row(top + 1, "  or I to import an .m3u8 file.", Tone.Dim);
            }
            else
            {
                ui.PlaylistCursor = Math.Clamp(ui.PlaylistCursor, 0, lists.Count - 1);
                int start = Canvas.ScrollStart(ui.PlaylistCursor, lists.Count, height);
                for (int r = 0; r < height && start + r < lists.Count; r++)
                    c.ListRow(top + r, $"{lists[start + r].Name}  ({lists[start + r].TrackPaths.Count})", start + r == ui.PlaylistCursor);
            }
            c.Footer("C New  Enter Open  P Play  E Export  I Import  R Rename  D Del", "C New  P Play  E Exp  I Imp  R Ren  D Del");
        }

        private static void RenderTracks(MusicTermContext ctx, Playlist pl)
        {
            var c = ctx.Canvas; var ui = ctx.PlaylistUi;
            int top = Canvas.ContentTop, height = c.ContentHeight;
            c.Row(Canvas.SubtitleRow, $"  {pl.TrackPaths.Count} tracks", Tone.Dim);
            if (pl.TrackPaths.Count == 0) c.Row(top, "  Empty. Press A to add songs.", Tone.Dim);
            else
            {
                ui.TrackCursor = Math.Clamp(ui.TrackCursor, 0, pl.TrackPaths.Count - 1);
                int start = Canvas.ScrollStart(ui.TrackCursor, pl.TrackPaths.Count, height);
                for (int r = 0; r < height && start + r < pl.TrackPaths.Count; r++)
                {
                    var t = ctx.Library.FindByPath(pl.TrackPaths[start + r]);
                    string text = t != null ? $"{t.Title}  \u2013 {t.Artist}" : "(missing) " + Path.GetFileName(pl.TrackPaths[start + r]);
                    c.ListRow(top + r, text, start + r == ui.TrackCursor, t == null ? Tone.Warn : Tone.Normal);
                }
            }
            c.Footer("Enter Play from here  P All  A Add  Del Remove  Esc Back", "Enter Play  P All  A Add  Del Remove  Esc");
        }

        private static void RenderPicker(MusicTermContext ctx)
        {
            var c = ctx.Canvas; var ui = ctx.PlaylistUi;
            var tracks = PickerTracks(ctx);
            c.Row(Canvas.SubtitleRow, "  / " + ui.LibraryPickerQuery + "_", Tone.Accent);
            int top = Canvas.ContentTop, height = c.ContentHeight;
            if (tracks.Count == 0) { c.Row(top, "  No matches.", Tone.Dim); }
            else
            {
                ui.LibraryPickerCursor = Math.Clamp(ui.LibraryPickerCursor, 0, tracks.Count - 1);
                int start = Canvas.ScrollStart(ui.LibraryPickerCursor, tracks.Count, height);
                for (int r = 0; r < height && start + r < tracks.Count; r++)
                    c.ListRow(top + r, $"{tracks[start + r].Title}  \u2013 {tracks[start + r].Artist}", start + r == ui.LibraryPickerCursor);
            }
            c.Footer("Type Filter  Enter Add  \u2191\u2193 Nav  Esc Done");
        }

        // ── input ────────────────────────────────────────────────────────────

        public bool HandleInput(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            var ui = ctx.PlaylistUi;
            if (ui.LibraryPickerActive) return HandlePicker(key, ctx);
            if (ui.ViewingTracks && Selected(ctx) is { } pl) return HandleTracks(key, ctx, pl);
            return HandleLists(key, ctx);
        }

        private static bool HandleLists(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            var ui = ctx.PlaylistUi;
            var lists = ctx.Playlists.Playlists;

            switch (key.Key)
            {
                case ConsoleKey.C:
                    ctx.Prompt.Open("New playlist name", "", name =>
                    {
                        try { ctx.Playlists.CreatePlaylist(name); ui.PlaylistCursor = ctx.Playlists.Playlists.Count - 1; ctx.Toast("Created " + name); }
                        catch (ArgumentException ex) { ctx.Toast(ex.Message); }
                    });
                    return true;
                case ConsoleKey.I:
                    ctx.Prompt.Open("Import playlist (.m3u8 / .m3u)", "", path =>
                    {
                        if (!File.Exists(path)) { ctx.Toast("File not found"); return; }
                        try
                        {
                            var r = ctx.Playlists.ImportM3u8(path, ctx.Library);
                            ui.PlaylistCursor = ctx.Playlists.Playlists.Count - 1;
                            ctx.Toast($"Imported {r.Found} tracks" + (r.Missing > 0 ? $", {r.Missing} not in library" : ""), 4);
                        }
                        catch (Exception ex) { ctx.Toast("Import failed: " + ex.Message); }
                    }, () => ctx.Host.PickFileAsync("Choose a playlist", new[] { "*.m3u8", "*.m3u" }));
                    return true;
            }
            if (lists.Count == 0) return false;
            var pl = lists[Math.Clamp(ui.PlaylistCursor, 0, lists.Count - 1)];

            switch (key.Key)
            {
                case ConsoleKey.UpArrow: ui.PlaylistCursor = Math.Max(0, ui.PlaylistCursor - 1); return true;
                case ConsoleKey.DownArrow: ui.PlaylistCursor = Math.Min(lists.Count - 1, ui.PlaylistCursor + 1); return true;
                case ConsoleKey.Enter: ui.ViewingTracks = true; ui.TrackCursor = 0; return true;
                case ConsoleKey.P: PlayAll(ctx, pl, 0); return true;
                case ConsoleKey.D:
                case ConsoleKey.Delete:
                    ctx.Playlists.DeletePlaylist(pl.Name); ui.PlaylistCursor = Math.Max(0, ui.PlaylistCursor - 1); ctx.Toast("Deleted " + pl.Name); return true;
                case ConsoleKey.R:
                    ctx.Prompt.Open("Rename playlist", pl.Name, name =>
                    {
                        try { ctx.Playlists.Rename(pl.Name, name); }
                        catch (ArgumentException ex) { ctx.Toast(ex.Message); }
                    });
                    return true;
                case ConsoleKey.E:
                    try
                    {
                        var safe = string.Concat(pl.Name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
                        var file = Path.Combine(ctx.Paths.PlaylistExportDir, safe + ".m3u8");
                        PlaylistManager.ExportM3u8(file, pl.TrackPaths, ctx.Library);
                        ctx.Toast("Exported: " + file, 5);
                    }
                    catch (Exception ex) { ctx.Toast("Export failed: " + ex.Message); }
                    return true;
            }
            return false;
        }

        private static void PlayAll(MusicTermContext ctx, Playlist pl, int from)
        {
            var tracks = Resolve(ctx, pl);
            if (from > 0 && from < tracks.Count) tracks = tracks.Skip(from).ToList();
            if (tracks.Count == 0) { ctx.Toast("Nothing playable in this playlist"); return; }
            ctx.Audio.PlayList(tracks, ctx.Audio.IsShuffled && from == 0);
            ctx.Toast($"Playing {pl.Name}");
            ctx.Modes.Switch(ModeType.NowPlaying);
        }

        private static bool HandleTracks(ConsoleKeyInfo key, MusicTermContext ctx, Playlist pl)
        {
            var ui = ctx.PlaylistUi;
            bool shift = (key.Modifiers & ConsoleModifiers.Shift) != 0;
            switch (key.Key)
            {
                case ConsoleKey.Escape: ui.ViewingTracks = false; return true;
                case ConsoleKey.A: ui.LibraryPickerActive = true; ui.LibraryPickerCursor = 0; ui.LibraryPickerQuery = ""; return true;
                case ConsoleKey.P: PlayAll(ctx, pl, 0); return true;
            }
            if (pl.TrackPaths.Count == 0) return false;
            ui.TrackCursor = Math.Clamp(ui.TrackCursor, 0, pl.TrackPaths.Count - 1);
            switch (key.Key)
            {
                case ConsoleKey.UpArrow:
                    if (shift) ctx.Playlists.MoveTrack(pl.Name, ui.TrackCursor, -1);
                    ui.TrackCursor = Math.Max(0, ui.TrackCursor - 1); return true;
                case ConsoleKey.DownArrow:
                    if (shift) ctx.Playlists.MoveTrack(pl.Name, ui.TrackCursor, 1);
                    ui.TrackCursor = Math.Min(pl.TrackPaths.Count - 1, ui.TrackCursor + 1); return true;
                case ConsoleKey.Enter: PlayAll(ctx, pl, ui.TrackCursor); return true;
                case ConsoleKey.Delete:
                case ConsoleKey.Backspace:
                case ConsoleKey.D:
                    ctx.Playlists.RemoveTrackFromPlaylist(pl.Name, pl.TrackPaths[ui.TrackCursor]);
                    ui.TrackCursor = Math.Max(0, Math.Min(ui.TrackCursor, pl.TrackPaths.Count - 1)); return true;
            }
            return false;
        }

        private static bool HandlePicker(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            var ui = ctx.PlaylistUi;
            var pl = Selected(ctx);
            var tracks = PickerTracks(ctx);
            switch (key.Key)
            {
                case ConsoleKey.Escape: ui.LibraryPickerActive = false; return true;
                case ConsoleKey.UpArrow: ui.LibraryPickerCursor = Math.Max(0, ui.LibraryPickerCursor - 1); return true;
                case ConsoleKey.DownArrow: ui.LibraryPickerCursor = Math.Min(Math.Max(0, tracks.Count - 1), ui.LibraryPickerCursor + 1); return true;
                case ConsoleKey.Backspace:
                    if (ui.LibraryPickerQuery.Length > 0) ui.LibraryPickerQuery = ui.LibraryPickerQuery[..^1];
                    ui.LibraryPickerCursor = 0; return true;
                case ConsoleKey.Enter:
                    if (pl != null && tracks.Count > 0)
                    {
                        var t = tracks[Math.Clamp(ui.LibraryPickerCursor, 0, tracks.Count - 1)];
                        ctx.Playlists.AddTrackToPlaylist(pl.Name, t.Path);
                        ctx.Toast("Added: " + t.Title);
                    }
                    return true;
            }
            if ((key.Modifiers & ConsoleModifiers.Control) == 0 && !char.IsControl(key.KeyChar))
            { ui.LibraryPickerQuery += key.KeyChar; ui.LibraryPickerCursor = 0; }
            return true;
        }
    }
}
