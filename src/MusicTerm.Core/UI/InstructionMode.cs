using System;
using System.Collections.Generic;
using System.Linq;
using MusicTerm.Core;
using MusicTerm.Rendering;

namespace MusicTerm.UI
{
    /// <summary>The in-app help (F5): searchable topics.</summary>
    public sealed class InstructionMode : IMode
    {
        public ModeType Type => ModeType.Instruction;

        private sealed record Topic(string Title, string[] Lines);

        private static readonly Topic[] Topics =
        {
            new("Quick start", new[]
            {
                "F2 Library: pick a track, Enter plays.",
                "Space Play/Pause   N Next   P Previous",
                "\u2190/\u2192 Seek 5s (Shift: 30s)",
                "\u2191/\u2193 Volume (or mouse wheel)",
                "Ctrl+P opens the command palette:",
                "every action in the app, searchable.",
                "Click the progress bar to seek.",
                "Drag the title box to move the window.",
            }),
            new("Playback keys", new[]
            {
                "Space Play/Pause    N / P Next / Prev",
                "R Repeat (off/track/all)   S Shuffle",
                "M Mute   + / - Speed   0 Speed 1.0x",
                "F Favorite \u2665    T Sleep timer",
                "E Equalizer preset   Y Copy track name",
                "Ctrl+\u2191\u2193 Volume anywhere",
                "Ctrl+\u2190\u2192 Seek 30s anywhere",
                "Q / Ctrl+Q Quit   Esc Back / Quit",
            }),
            new("Screens", new[]
            {
                "F1 Now Playing   F2 Library",
                "F3 Lyrics        F4 Settings",
                "F5 Help          F6 Playlists",
                "F7 About         F8 Visualizer",
                "F9 Stats & system",
                "Ctrl+F Search lyrics of every song",
                "Ctrl+P Command palette",
            }),
            new("Library", new[]
            {
                "Enter Play   Q Queue   I Play next",
                "P Add to playlist   L Bind lyrics file",
                "F Favorite   / Search   O Change sort",
                "1 All  2 Favorites  3 Recent  4 Top",
                "A Play everything in this list",
                "Tab / V Queue view: Del removes,",
                "Shift+\u2191\u2193 reorders, C clears.",
            }),
            new("Lyrics", new[]
            {
                "Put song.lrc or song.srt next to the song,",
                "or in your lyrics folder (F4). Lyrics",
                "stored inside the file's tags work too.",
                ", and . shift timing by 100 ms (per song).",
                "Plain text lyrics scroll with \u2191\u2193.",
                "Ctrl+F finds a song by any line you remember",
                "and jumps to that moment.",
            }),
            new("Time travel", new[]
            {
                "On Now Playing press A or D to pause and",
                "scrub 1 second at a time while the lyric",
                "for that moment is shown.",
                "Enter jumps there. Esc returns to where",
                "you were.",
            }),
            new("Playlists", new[]
            {
                "F6, C create, Enter open, P play all",
                "A add songs, D delete, R rename",
                "E export .m3u8, I import .m3u8",
                "Playlists are saved automatically.",
                "Imported lists match files by name, so",
                "they work across Windows and Linux.",
            }),
            new("Sleep timer & EQ", new[]
            {
                "T cycles: 15 / 30 / 45 / 60 min, after",
                "this track, off. Music fades out gently.",
                "E cycles 9 equalizer presets (Flat, Bass",
                "Boost, Vocal, Rock...). Same on every OS.",
            }),
            new("AI mix (optional)", new[]
            {
                "Needs Ollama running on your computer.",
                "F4: switch AI mix On and pick a model.",
                "Ctrl+P \u2192 AI mix: describe a vibe, e.g.",
                "\"calm songs for studying\".",
                "Only song tags are sent, only to your",
                "local Ollama. Nothing leaves your machine.",
            }),
            new("Command line", new[]
            {
                "musicterm --play-pause | --next | --prev",
                "--volume-up | --volume-down | --status",
                "--sleep 30 | --toggle-top | --quit",
                "Bind these to media keys: GNOME Settings",
                "\u2192 Keyboard \u2192 Custom Shortcuts (Fedora).",
            }),
            new("Files & privacy", new[]
            {
                "Settings: ~/.config/musicterm (Linux),",
                "%APPDATA%\\MusicTerm (Windows).",
                "Set MUSICTERM_HOME for a portable setup.",
                "No accounts, no telemetry, no network",
                "unless you enable the local AI mix.",
            }),
        };

        public void OnEnter(MusicTermContext context) { context.InstructionUi = new InstructionUiState(); }
        public void OnExit(MusicTermContext context) { }

        private static List<Topic> Filtered(InstructionUiState ui)
        {
            var q = ui.SearchQuery.Trim();
            return string.IsNullOrEmpty(q) ? Topics.ToList()
                : Topics.Where(t => t.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                    t.Lines.Any(l => l.Contains(q, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        public void Render(MusicTermContext ctx)
        {
            var c = ctx.Canvas; int w = c.W; var ui = ctx.InstructionUi;
            c.Header("HELP");
            var topics = Filtered(ui);
            ui.TopicCursor = topics.Count == 0 ? 0 : Math.Clamp(ui.TopicCursor, 0, topics.Count - 1);
            int top = Canvas.ContentTop, height = c.ContentBottom - top;

            if (ui.ViewingDetail && topics.Count > 0)
            {
                var t = topics[ui.TopicCursor];
                c.Row(Canvas.SubtitleRow, "  " + t.Title, Tone.Accent);
                ui.DetailScroll = Math.Clamp(ui.DetailScroll, 0, Math.Max(0, t.Lines.Length - height));
                for (int r = 0; r < height && ui.DetailScroll + r < t.Lines.Length; r++)
                    c.Row(top + r, ("  " + t.Lines[ui.DetailScroll + r]).Trunc(w));
                c.Footer("\u2191\u2193 Scroll  Esc Topics");
                return;
            }

            if (ui.SearchActive || ui.SearchQuery.Length > 0) c.Row(Canvas.SubtitleRow, "  / " + ui.SearchQuery + (ui.SearchActive ? "_" : ""), Tone.Accent);
            if (topics.Count == 0) { c.Row(top, "  No matching topics.", Tone.Dim); c.Footer("Esc Clear"); return; }
            int start = Canvas.ScrollStart(ui.TopicCursor, topics.Count, height);
            for (int r = 0; r < height && start + r < topics.Count; r++)
                c.ListRow(top + r, topics[start + r].Title, start + r == ui.TopicCursor);
            c.Footer("\u2191\u2193 Topic  Enter Open  / Search");
        }

        public bool HandleInput(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            var ui = ctx.InstructionUi;
            var topics = Filtered(ui);

            if (ui.SearchActive)
            {
                switch (key.Key)
                {
                    case ConsoleKey.Escape: ui.SearchActive = false; ui.SearchQuery = ""; return true;
                    case ConsoleKey.Enter: ui.SearchActive = false; return true;
                    case ConsoleKey.Backspace: if (ui.SearchQuery.Length > 0) ui.SearchQuery = ui.SearchQuery[..^1]; ui.TopicCursor = 0; return true;
                    case ConsoleKey.UpArrow: ui.TopicCursor = Math.Max(0, ui.TopicCursor - 1); return true;
                    case ConsoleKey.DownArrow: ui.TopicCursor++; return true;
                }
                if ((key.Modifiers & ConsoleModifiers.Control) == 0 && !char.IsControl(key.KeyChar)) { ui.SearchQuery += key.KeyChar; ui.TopicCursor = 0; return true; }
                return false;
            }

            if (ui.ViewingDetail)
            {
                switch (key.Key)
                {
                    case ConsoleKey.Escape: case ConsoleKey.Backspace: ui.ViewingDetail = false; ui.DetailScroll = 0; return true;
                    case ConsoleKey.UpArrow: ui.DetailScroll = Math.Max(0, ui.DetailScroll - 1); return true;
                    case ConsoleKey.DownArrow: ui.DetailScroll++; return true;
                }
                return false;
            }

            switch (key.Key)
            {
                case ConsoleKey.Oem2: ui.SearchActive = true; ui.SearchQuery = ""; return true;
                case ConsoleKey.UpArrow: ui.TopicCursor = Math.Max(0, ui.TopicCursor - 1); return true;
                case ConsoleKey.DownArrow: ui.TopicCursor = Math.Min(Math.Max(0, topics.Count - 1), ui.TopicCursor + 1); return true;
                case ConsoleKey.Enter: if (topics.Count > 0) { ui.ViewingDetail = true; ui.DetailScroll = 0; } return true;
                case ConsoleKey.Escape when ui.SearchQuery.Length > 0: ui.SearchQuery = ""; return true;
            }
            return false;
        }
    }
}
