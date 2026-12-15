using System;
using System.Collections.Generic;
using System.Linq;
using MusicTerm.Ai;
using MusicTerm.Audio.Dsp;
using MusicTerm.Core;
using MusicTerm.Diagnostics;
using MusicTerm.Library;
using MusicTerm.Rendering;

namespace MusicTerm.UI
{
    public sealed class SettingsMode : IMode
    {
        public ModeType Type => ModeType.Settings;

        private sealed record Item(string Label, Func<MusicTermContext, string> Value, Action<MusicTermContext, int> Change);

        private static int Cycle(int value, int delta, int count) => ((value + delta) % count + count) % count;

        private static readonly List<Item> Items = new()
        {
            new("Music folder", c => c.Library.RootPath ?? "(not set)", (c, d) => Actions.PromptMusicFolder(c)),
            new("Lyrics folder", c => c.LyricsRootPath ?? "(not set)", (c, d) => Actions.PromptLyricsFolder(c)),
            new("Lyrics offset", c => $"{c.LyricsOffsetMs:+0;-0;0} ms", (c, d) =>
            {
                c.LyricsOffsetMs = Math.Clamp(c.LyricsOffsetMs + (d == 0 ? 0 : d * 100), -5000, 5000);
                c.Lyrics.LyricsOffsetMs = c.LyricsOffsetMs; c.MarkDirty();
            }),
            new("Resume on start", c => c.Audio.ResumeOnStartup ? "On" : "Off", (c, d) => { c.Audio.ResumeOnStartup = !c.Audio.ResumeOnStartup; c.MarkDirty(); }),
            new("Theme", c => c.Theme.Name, (c, d) => c.SetTheme(Themes.Next(c.Theme, d == 0 ? 1 : d))),
            new("Window size", c =>
            {
                var (cols, rows) = GridSizes.Dimensions(c.Grid);
                return $"{c.Grid} ({cols}x{rows})";
            }, (c, d) => c.SetGrid((GridSize)Cycle((int)c.Grid, d == 0 ? 1 : d, 3))),
            new("Always on top", c => c.Host.Topmost ? "On" : "Off", (c, d) => c.SetTopmost(!c.Host.Topmost)),
            new("Opacity", c => $"{(int)Math.Round(c.Host.Opacity * 100)}%", (c, d) =>
            {
                c.Host.Opacity = Math.Clamp(Math.Round(c.Host.Opacity + (d == 0 ? 0.1 : d * 0.05), 2), 0.3, 1.0); c.MarkDirty();
            }),
            new("Equalizer", c => c.Audio.Equalizer.Name, (c, d) =>
            { c.Audio.Equalizer = EqPresets.Next(c.Audio.Equalizer, d == 0 ? 1 : d); c.MarkDirty(); }),
            new("Visualizer", c => c.VisualizerEnabled ? "On" : "Off", (c, d) => { c.VisualizerEnabled = !c.VisualizerEnabled; c.MarkDirty(); }),
            new("Reactive accent", c => c.ReactiveAccent ? "On" : "Off", (c, d) => { c.ReactiveAccent = !c.ReactiveAccent; c.MarkDirty(); }),
            new("Battery saver", c => c.Guardian.Mode + (c.Guardian.SaverActive ? " (active)" : ""), (c, d) =>
            {
                c.Guardian.Mode = (BatterySaverMode)Cycle((int)c.Guardian.Mode, d == 0 ? 1 : d, 3);
                c.Guardian.Reevaluate(); c.MarkDirty();
            }),
            new("Sort library", c => c.Library.Sort.ToString(), (c, d) =>
            {
                c.Library.SetSort((SortMode)Cycle((int)c.Library.Sort, d == 0 ? 1 : d, Enum.GetValues<SortMode>().Length)); c.MarkDirty();
            }),
            new("AI mix (Ollama)", c => c.AiEnabled ? "On" : "Off", (c, d) => { c.AiEnabled = !c.AiEnabled; c.MarkDirty(); }),
            new("AI model", c => c.AiModel ?? "(first available)", (c, d) => AiMixMode.CycleModel(c, d == 0 ? 1 : d)),
        };

        public void OnEnter(MusicTermContext context) { }
        public void OnExit(MusicTermContext context) { }

        public void Render(MusicTermContext ctx)
        {
            var c = ctx.Canvas; int w = c.W;
            c.Header("SETTINGS");
            var ui = ctx.SettingsUi;
            ui.Cursor = Math.Clamp(ui.Cursor, 0, Items.Count - 1);

            int top = Canvas.SubtitleRow, height = c.ContentBottom - top;
            int start = Canvas.ScrollStart(ui.Cursor, Items.Count, height);
            int labelW = 17;
            for (int r = 0; r < height && start + r < Items.Count; r++)
            {
                var it = Items[start + r];
                bool sel = start + r == ui.Cursor;
                string line = (sel ? "\u25B6 " : "  ") + it.Label.PadCells(labelW) + it.Value(ctx);
                c.Row(top + r, line.Trunc(w), sel ? Tone.Selected : Tone.Normal);
                if (!sel) c.Buffer.Paint(2 + labelW, top + r, Math.Max(0, w - 2 - labelW), Tone.Accent);
            }
            c.Footer("\u2191\u2193 Select  \u2190\u2192 Change  Enter Edit  B Browse");
        }

        public bool HandleInput(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            var ui = ctx.SettingsUi;
            switch (key.Key)
            {
                case ConsoleKey.UpArrow: ui.Cursor = Math.Max(0, ui.Cursor - 1); return true;
                case ConsoleKey.DownArrow: ui.Cursor = Math.Min(Items.Count - 1, ui.Cursor + 1); return true;
                case ConsoleKey.LeftArrow: Items[ui.Cursor].Change(ctx, -1); return true;
                case ConsoleKey.RightArrow: Items[ui.Cursor].Change(ctx, +1); return true;
                case ConsoleKey.Enter: Items[ui.Cursor].Change(ctx, 0); return true;

                // the original hotkeys still work
                case ConsoleKey.M: Actions.PromptMusicFolder(ctx); return true;
                case ConsoleKey.L: Actions.PromptLyricsFolder(ctx); return true;
                case ConsoleKey.U: Items[3].Change(ctx, 0); return true;
                case ConsoleKey.OemComma: Items[2].Change(ctx, -1); return true;
                case ConsoleKey.OemPeriod: Items[2].Change(ctx, +1); return true;
                case ConsoleKey.B:
                    _ = ctx.Host.PickFolderAsync("Choose your music folder").ContinueWith(t => ctx.Post(() =>
                    { if (t.IsCompletedSuccessfully && !string.IsNullOrEmpty(t.Result)) ctx.SetMusicFolder(t.Result!); }));
                    return true;
            }
            return false;
        }
    }
}
