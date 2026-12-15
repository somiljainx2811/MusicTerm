using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MusicTerm.Core;
using MusicTerm.Library;
using MusicTerm.Rendering;

namespace MusicTerm.UI
{
    public sealed class LibraryMode : IMode
    {
        public ModeType Type => ModeType.Library;

        public void OnEnter(MusicTermContext context) { }
        public void OnExit(MusicTermContext context) { }

        // ── data ─────────────────────────────────────────────────────────────

        internal static List<Track> GetFiltered(MusicTermContext ctx)
        {
            var ui = ctx.LibraryUi;
            IEnumerable<Track> source = ui.Filter switch
            {
                LibraryFilter.Favorites => ctx.Library.Tracks.Where(t => ctx.Favorites.Contains(t.Path)),
                LibraryFilter.Recent => ctx.Stats.RecentPaths(100).Select(ctx.Library.FindByPath).OfType<Track>(),
                LibraryFilter.MostPlayed => ctx.Stats.MostPlayedPaths(100).Select(ctx.Library.FindByPath).OfType<Track>(),
                _ => ctx.Library.Tracks,
            };
            var q = ui.SearchQuery?.Trim();
            if (!string.IsNullOrEmpty(q))
                source = source.Where(t => Has(t.Title, q) || Has(t.Artist, q) || Has(t.Album, q));
            return source.ToList();
        }

        private static bool Has(string? s, string q) => s?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false;

        // ── render ───────────────────────────────────────────────────────────

        public void Render(MusicTermContext ctx)
        {
            var c = ctx.Canvas; int w = c.W;
            var ui = ctx.LibraryUi;
            var filtered = GetFiltered(ctx);
            ui.LibraryCursor = filtered.Count == 0 ? 0 : Math.Clamp(ui.LibraryCursor, 0, filtered.Count - 1);

            string title = ui.PlaylistPickerActive ? "ADD TO PLAYLIST" : ui.QueueView ? "QUEUE" : "LIBRARY";
            c.Header(title);

            if (!ui.QueueView && !ui.PlaylistPickerActive)
            {
                if (ui.SearchActive) c.Row(Canvas.SubtitleRow, $"  / {ui.SearchQuery}_", Tone.Accent);
                else if (!string.IsNullOrEmpty(ui.SearchQuery)) c.Row(Canvas.SubtitleRow, $"  / {ui.SearchQuery}", Tone.Accent);
                else DrawFilterTabs(c, ctx);
            }
            else c.Row(Canvas.SubtitleRow, "");

            if (ui.PlaylistPickerActive) DrawPlaylistPicker(ctx);
            else if (ui.QueueView) DrawQueue(ctx);
            else DrawTrackList(ctx, filtered);

            string[] hints = ui.PlaylistPickerActive ? new[] { "\u2191\u2193 Nav  Enter Add  Esc Cancel" }
                : ui.SearchActive ? new[] { "Type Filter  Enter Done  Esc Cancel  \u2191\u2193 Nav", "Type Filter  Enter Done  Esc Cancel" }
                : ui.QueueView ? new[] { "Enter Play  Del Remove  C Clear  Tab Library", "Enter Play  Del Remove  C Clear" }
                : new[] { "Enter Play  Q Queue  F \u2665  / Search  O Sort  A All", "Enter Play  Q Queue  F \u2665  / Find  A All" };
            if (ctx.Library.IsScanning && !ui.QueueView && string.IsNullOrEmpty(c.Toast))
                hints = new[] { $"Scanning {ctx.Library.ScanDone}/{ctx.Library.ScanTotal}..." };
            c.Footer(hints);
        }

        private static void DrawFilterTabs(Canvas c, MusicTermContext ctx)
        {
            var ui = ctx.LibraryUi;
            string[] names = { "All", "\u2665 Favorites", "Recent", "Top" };
            int x = 2;
            c.Row(Canvas.SubtitleRow, "");
            for (int i = 0; i < names.Length; i++)
            {
                bool on = i == (int)ui.Filter;
                string label = (on ? "[" : " ") + names[i] + (on ? "]" : " ");
                c.Text(x, Canvas.SubtitleRow, label, on ? Tone.Accent : Tone.Dim);
                x += TextUtil.Width(label) + 1;
            }
            string sort = ctx.Library.Sort.ToString();
            string right = $"{sort}";
            if (x + right.Length + 2 < c.W) c.Text(c.W - right.Length - 1, Canvas.SubtitleRow, right, Tone.Dim);
        }

        private static void DrawTrackList(MusicTermContext ctx, List<Track> filtered)
        {
            var c = ctx.Canvas; var ui = ctx.LibraryUi;
            int top = Canvas.ContentTop, bottom = c.ContentBottom, height = bottom - top;
            if (filtered.Count == 0)
            {
                string msg = ctx.Library.Tracks.Count == 0 ? "  Library is empty. F4 to set a music folder."
                    : ui.Filter != LibraryFilter.All && string.IsNullOrEmpty(ui.SearchQuery) ? "  Nothing here yet." : "  No matches.";
                c.Row(top, msg, Tone.Dim);
                return;
            }
            int start = Canvas.ScrollStart(ui.LibraryCursor, filtered.Count, height);
            var playing = ctx.Audio.CurrentTrack?.Path;
            for (int r = 0; r < height && start + r < filtered.Count; r++)
            {
                var t = filtered[start + r];
                bool sel = start + r == ui.LibraryCursor;
                bool fav = ctx.Favorites.Contains(t.Path);
                string mark = t.Path == playing ? "\u266A" : (fav ? "\u2665" : " ");
                c.ListRow(top + r, $"{mark} {t.Title}  \u2013 {t.Artist}", sel);
                if (!sel && mark == "\u2665") c.Buffer.Put(2, top + r, "\u2665", Tone.Heart);
                else if (!sel && mark == "\u266A") c.Buffer.Put(2, top + r, "\u266A", Tone.Accent);
            }
        }

        private static void DrawQueue(MusicTermContext ctx)
        {
            var c = ctx.Canvas; var ui = ctx.LibraryUi;
            var items = ctx.Audio.Queue.Snapshot();
            int top = Canvas.ContentTop, bottom = c.ContentBottom, height = bottom - top;
            if (items.Count == 0) { c.Row(top, "  Queue is empty. Press Q on a track to add it.", Tone.Dim); return; }
            ui.QueueCursor = Math.Clamp(ui.QueueCursor, 0, items.Count - 1);
            int start = Canvas.ScrollStart(ui.QueueCursor, items.Count, height);
            for (int r = 0; r < height && start + r < items.Count; r++)
                c.ListRow(top + r, $"{start + r + 1}. {items[start + r].Title} \u2013 {items[start + r].Artist}", start + r == ui.QueueCursor);
        }

        private static void DrawPlaylistPicker(MusicTermContext ctx)
        {
            var c = ctx.Canvas; var ui = ctx.LibraryUi;
            var playlists = ctx.Playlists.Playlists;
            int top = Canvas.ContentTop, bottom = c.ContentBottom;
            var track = ctx.Library.SelectedTrack;
            c.Row(top, $"  Add \"{track?.Title.Trunc(c.W - 14)}\" to:", Tone.Normal);
            if (playlists.Count == 0) { c.Row(top + 1, "  No playlists. Create one in F6.", Tone.Dim); return; }
            int listTop = top + 1, listH = bottom - listTop;
            int start = Canvas.ScrollStart(ui.PlaylistPickerCursor, playlists.Count, listH);
            for (int r = 0; r < listH && start + r < playlists.Count; r++)
                c.ListRow(listTop + r, playlists[start + r].Name, start + r == ui.PlaylistPickerCursor);
        }

        // ── input ────────────────────────────────────────────────────────────

        public bool HandleInput(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            var ui = ctx.LibraryUi;
            if (ui.PlaylistPickerActive) return HandlePicker(key, ctx);
            if (ui.SearchActive) return HandleSearch(key, ctx);

            if (key.Key == ConsoleKey.Tab) { ui.QueueView = !ui.QueueView; return true; }
            if (key.Key == ConsoleKey.Oem2 && !ui.QueueView)
            { ui.SearchActive = true; ui.SearchQuery = string.Empty; ui.LibraryCursor = 0; return true; }

            return ui.QueueView ? HandleQueue(key, ctx) : HandleList(key, ctx);
        }

        private static bool HandleList(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            var ui = ctx.LibraryUi;
            var filtered = GetFiltered(ctx);

            // filter tabs work even when the current list is empty
            if (key.KeyChar >= '1' && key.KeyChar <= '4' && (key.Modifiers & ConsoleModifiers.Control) == 0)
            { ui.Filter = (LibraryFilter)(key.KeyChar - '1'); ui.LibraryCursor = 0; return true; }
            if (key.Key == ConsoleKey.O)
            {
                var next = (SortMode)(((int)ctx.Library.Sort + 1) % Enum.GetValues<SortMode>().Length);
                ctx.Library.SetSort(next); ctx.MarkDirty(); ctx.Toast("Sort: " + next); return true;
            }
            if (key.Key == ConsoleKey.Escape && !string.IsNullOrEmpty(ui.SearchQuery)) { ui.SearchQuery = string.Empty; return true; }
            if (filtered.Count == 0) return false;

            var track = filtered[Math.Clamp(ui.LibraryCursor, 0, filtered.Count - 1)];
            ctx.Library.SelectTrack(track);

            switch (key.Key)
            {
                case ConsoleKey.UpArrow: ui.LibraryCursor = Math.Max(0, ui.LibraryCursor - 1); return true;
                case ConsoleKey.DownArrow: ui.LibraryCursor = Math.Min(filtered.Count - 1, ui.LibraryCursor + 1); return true;
                case ConsoleKey.PageUp: ui.LibraryCursor = Math.Max(0, ui.LibraryCursor - 5); return true;
                case ConsoleKey.PageDown: ui.LibraryCursor = Math.Min(filtered.Count - 1, ui.LibraryCursor + 5); return true;
                case ConsoleKey.Home: ui.LibraryCursor = 0; return true;
                case ConsoleKey.End: ui.LibraryCursor = filtered.Count - 1; return true;
                case ConsoleKey.Enter:
                    ctx.Audio.Play(track); ctx.Modes.Switch(ModeType.NowPlaying); return true;
                case ConsoleKey.Q:
                    ctx.Audio.Queue.Enqueue(track); ctx.Toast("Queued: " + track.Title); return true;
                case ConsoleKey.I:
                    ctx.Audio.Queue.InsertAt(0, track); ctx.Toast("Plays next: " + track.Title); return true;
                case ConsoleKey.P:
                    if (ctx.Playlists.Playlists.Count > 0) { ui.PlaylistPickerActive = true; ui.PlaylistPickerCursor = 0; }
                    else ctx.Toast("Create a playlist first (F6)");
                    return true;
                case ConsoleKey.L: return BindLyrics(ctx, track);
                case ConsoleKey.V: ui.QueueView = true; ui.QueueCursor = 0; return true;
                case ConsoleKey.F:
                    ctx.Toast(ctx.Favorites.Toggle(track.Path) ? "\u2665 Favorited: " + track.Title : "Unfavorited"); return true;
                case ConsoleKey.A:
                    ctx.Audio.PlayList(filtered, ctx.Audio.IsShuffled);
                    ctx.Toast($"Playing {filtered.Count} tracks"); ctx.Modes.Switch(ModeType.NowPlaying); return true;
            }
            return false;
        }

        private static bool HandleQueue(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            var ui = ctx.LibraryUi;
            if (key.Key == ConsoleKey.Escape) { ui.QueueView = false; return true; }
            var items = ctx.Audio.Queue.Snapshot();
            if (items.Count == 0) return false;
            ui.QueueCursor = Math.Clamp(ui.QueueCursor, 0, items.Count - 1);
            bool shift = (key.Modifiers & ConsoleModifiers.Shift) != 0;

            switch (key.Key)
            {
                case ConsoleKey.UpArrow:
                    if (shift) { ctx.Audio.Queue.Move(ui.QueueCursor, -1); }
                    ui.QueueCursor = Math.Max(0, ui.QueueCursor - 1); return true;
                case ConsoleKey.DownArrow:
                    if (shift) { ctx.Audio.Queue.Move(ui.QueueCursor, 1); }
                    ui.QueueCursor = Math.Min(items.Count - 1, ui.QueueCursor + 1); return true;
                case ConsoleKey.Enter:
                    var t = items[ui.QueueCursor];
                    ctx.Audio.Queue.RemoveAt(ui.QueueCursor);
                    ctx.Audio.Play(t); ctx.Modes.Switch(ModeType.NowPlaying); return true;
                case ConsoleKey.Delete:
                case ConsoleKey.Backspace:
                    ctx.Audio.Queue.RemoveAt(ui.QueueCursor); return true;
                case ConsoleKey.C: ctx.Audio.Queue.Clear(); ctx.Toast("Queue cleared"); return true;
            }
            return false;
        }

        private static bool HandleSearch(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            var ui = ctx.LibraryUi;
            switch (key.Key)
            {
                case ConsoleKey.Escape: ui.SearchActive = false; ui.SearchQuery = string.Empty; ui.LibraryCursor = 0; return true;
                case ConsoleKey.Enter: ui.SearchActive = false; return true;
                case ConsoleKey.UpArrow: ui.LibraryCursor = Math.Max(0, ui.LibraryCursor - 1); return true;
                case ConsoleKey.DownArrow: ui.LibraryCursor++; return true;
                case ConsoleKey.Backspace:
                    if (ui.SearchQuery.Length > 0) ui.SearchQuery = ui.SearchQuery[..^1];
                    ui.LibraryCursor = 0; return true;
            }
            if ((key.Modifiers & ConsoleModifiers.Control) == 0 && !char.IsControl(key.KeyChar))
            { ui.SearchQuery += key.KeyChar; ui.LibraryCursor = 0; return true; }
            return false;
        }

        private static bool HandlePicker(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            var ui = ctx.LibraryUi;
            var playlists = ctx.Playlists.Playlists;
            if (playlists.Count == 0) { ui.PlaylistPickerActive = false; return true; }
            switch (key.Key)
            {
                case ConsoleKey.Escape: ui.PlaylistPickerActive = false; return true;
                case ConsoleKey.UpArrow: ui.PlaylistPickerCursor = Math.Max(0, ui.PlaylistPickerCursor - 1); return true;
                case ConsoleKey.DownArrow: ui.PlaylistPickerCursor = Math.Min(playlists.Count - 1, ui.PlaylistPickerCursor + 1); return true;
                case ConsoleKey.Enter:
                    var track = ctx.Library.SelectedTrack;
                    if (track != null && ui.PlaylistPickerCursor < playlists.Count)
                    {
                        var name = playlists[ui.PlaylistPickerCursor].Name;
                        ctx.Playlists.AddTrackToPlaylist(name, track.Path);
                        ctx.Toast($"Added to {name}");
                    }
                    ui.PlaylistPickerActive = false; return true;
            }
            return true;
        }

        // ── lyric binding ────────────────────────────────────────────────────

        private static bool BindLyrics(MusicTermContext ctx, Track track)
        {
            var best = LyricsCandidates(ctx, track).FirstOrDefault() ?? "";
            ctx.Prompt.Open($"Lyrics for: {track.Title}", best, path =>
            {
                if (!File.Exists(path)) { ctx.Toast("File not found"); return; }
                string key; try { key = Path.GetFullPath(track.Path); } catch { key = track.Path; }
                ctx.LyricsOverrides[key] = path;
                ctx.MarkDirty();
                if (ctx.Audio.CurrentTrack?.Path == track.Path) ctx.Lyrics.LoadForTrack(track);
                ctx.Toast("Lyrics bound");
            }, () => ctx.Host.PickFileAsync("Choose a lyrics file", new[] { "*.lrc", "*.srt" }));
            return true;
        }

        internal static IEnumerable<string> LyricsCandidates(MusicTermContext ctx, Track track)
        {
            if (string.IsNullOrWhiteSpace(ctx.LyricsRootPath) || !Directory.Exists(ctx.LyricsRootPath)) return Enumerable.Empty<string>();
            var title = (track.Title ?? "").Trim();
            var artist = (track.Artist ?? "").Trim();
            var fb = Path.GetFileNameWithoutExtension(track.Path) ?? "";
            try
            {
                var opts = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
                return Directory.EnumerateFiles(ctx.LyricsRootPath, "*.*", opts)
                    .Where(p => { var e = Path.GetExtension(p).ToLowerInvariant(); return e == ".lrc" || e == ".srt"; })
                    .Select(p => new { Path = p, Score = Score(p, fb, title, artist) })
                    .Where(x => x.Score > 0)
                    .OrderByDescending(x => x.Score).ThenBy(x => Path.GetFileName(x.Path)).Take(20)
                    .Select(x => x.Path).ToList();
            }
            catch { return Enumerable.Empty<string>(); }
        }

        private static int Score(string p, string fb, string title, string artist)
        {
            var n = Path.GetFileNameWithoutExtension(p) ?? "";
            int s = 0;
            if (fb.Length > 0 && n.Contains(fb, StringComparison.OrdinalIgnoreCase)) s += 10;
            if (title.Length > 0 && n.Contains(title, StringComparison.OrdinalIgnoreCase)) s += 5;
            if (artist.Length > 0 && n.Contains(artist, StringComparison.OrdinalIgnoreCase)) s += 3;
            return s;
        }
    }
}
