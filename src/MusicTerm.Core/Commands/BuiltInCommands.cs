using System;
using MusicTerm.Audio;
using MusicTerm.Audio.Dsp;
using MusicTerm.Core;
using MusicTerm.Library;
using MusicTerm.Rendering;
using MusicTerm.UI;

namespace MusicTerm.Commands
{
    /// <summary>Everything the Ctrl+P palette can do.</summary>
    public static class BuiltInCommands
    {
        public static void Register(MusicTermContext ctx)
        {
            var r = ctx.Commands;

            // navigation
            r.Add("go.now", "Go to Now Playing", "F1", c => c.Modes.Switch(ModeType.NowPlaying));
            r.Add("go.library", "Go to Library", "F2", c => c.Modes.Switch(ModeType.Library));
            r.Add("go.lyrics", "Go to Lyrics", "F3", c => c.Modes.Switch(ModeType.Lyrics));
            r.Add("go.settings", "Go to Settings", "F4", c => c.Modes.Switch(ModeType.Settings));
            r.Add("go.help", "Go to Help", "F5", c => c.Modes.Switch(ModeType.Instruction));
            r.Add("go.playlists", "Go to Playlists", "F6", c => c.Modes.Switch(ModeType.Playlist));
            r.Add("go.about", "Go to About", "F7", c => c.Modes.Switch(ModeType.Author));
            r.Add("go.visualizer", "Go to Visualizer", "F8", c => c.Modes.Switch(ModeType.Visualizer));
            r.Add("go.stats", "Go to Stats & System", "F9", c => c.Modes.Switch(ModeType.Stats));

            // playback
            r.Add("play.toggle", "Play / Pause", "Space", c => c.Audio.TogglePlayPause());
            r.Add("play.next", "Next track", "N", c => c.Audio.PlayNext());
            r.Add("play.prev", "Previous track", "P", c => c.Audio.PlayPrevious());
            r.Add("play.fwd", "Seek forward 30 seconds", "Ctrl+\u2192", c => c.Audio.SeekRelative(TimeSpan.FromSeconds(30)));
            r.Add("play.back", "Seek back 30 seconds", "Ctrl+\u2190", c => c.Audio.SeekRelative(TimeSpan.FromSeconds(-30)));
            r.Add("play.shuffle", "Toggle shuffle", "S", c => { c.Audio.IsShuffled = !c.Audio.IsShuffled; c.Toast("Shuffle " + (c.Audio.IsShuffled ? "on" : "off")); });
            r.Add("play.repeat", "Cycle repeat mode", "R", c => { c.Audio.RepeatMode = (RepeatMode)(((int)c.Audio.RepeatMode + 1) % 3); c.Toast("Repeat: " + c.Audio.RepeatMode); });
            r.Add("play.mute", "Mute / unmute", "M", c => c.Audio.Volume = c.Audio.Volume > 0 ? 0f : 1f);
            r.Add("play.speed1", "Reset speed to 1.0x", "0", c => c.Audio.SetPlaybackSpeed(1.0));
            r.Add("play.vol100", "Volume 100%", "", c => c.Audio.Volume = 1f);
            r.Add("play.vol50", "Volume 50%", "", c => c.Audio.Volume = 0.5f);
            r.Add("fav.toggle", "Toggle favorite \u2665", "F", c => c.ToggleFavoriteCurrent());
            r.Add("copy.now", "Copy now playing to clipboard", "Y", c => c.CopyNowPlaying());

            // sleep timer
            r.Add("sleep.15", "Sleep timer: 15 minutes", "T", c => { c.Audio.Sleep.StartMinutes(15); c.Toast(c.Audio.Sleep.Describe()); });
            r.Add("sleep.30", "Sleep timer: 30 minutes", "T", c => { c.Audio.Sleep.StartMinutes(30); c.Toast(c.Audio.Sleep.Describe()); });
            r.Add("sleep.60", "Sleep timer: 60 minutes", "T", c => { c.Audio.Sleep.StartMinutes(60); c.Toast(c.Audio.Sleep.Describe()); });
            r.Add("sleep.track", "Sleep timer: after this track", "T", c => { c.Audio.Sleep.StartAfterTrack(); c.Toast(c.Audio.Sleep.Describe()); });
            r.Add("sleep.off", "Sleep timer: cancel", "T", c => { c.Audio.Sleep.Cancel(); c.Toast("Sleep timer off"); });

            // equalizer
            foreach (var preset in EqPresets.All)
            {
                var p = preset;
                r.Add("eq." + p.Name, "Equalizer: " + p.Name, "E", c => { c.Audio.Equalizer = p; c.MarkDirty(); c.Toast("EQ: " + p.Name); });
            }

            // appearance
            foreach (var theme in Themes.All)
            {
                var t = theme;
                r.Add("theme." + t.Name, "Theme: " + t.Name, "", c => c.SetTheme(t));
            }
            foreach (var size in Enum.GetValues<GridSize>())
            {
                var s = size; var (cols, rows) = GridSizes.Dimensions(s);
                r.Add("grid." + s, $"Window size: {s} ({cols}x{rows})", "", c => c.SetGrid(s));
            }
            r.Add("window.top", "Toggle always on top", "", c => c.SetTopmost(!c.Host.Topmost));
            r.Add("visualizer.toggle", "Toggle visualizer", "", c => { c.VisualizerEnabled = !c.VisualizerEnabled; c.MarkDirty(); });

            // library and lyrics
            r.Add("lib.rescan", "Rescan library", "", c =>
            {
                if (c.Library.RootPath == null) return;
                if (c.BackgroundWork) _ = c.Library.RescanAsync(c.Library.RootPath); else c.Library.Rescan(c.Library.RootPath);
                c.Toast("Rescanning...");
            });
            foreach (var mode in Enum.GetValues<SortMode>())
            {
                var m = mode;
                r.Add("sort." + m, "Sort library by " + m, "O", c => { c.Library.SetSort(m); c.MarkDirty(); c.Toast("Sort: " + m); });
            }
            r.Add("lib.musicfolder", "Set music folder...", "", c => Actions.PromptMusicFolder(c));
            r.Add("lib.lyricsfolder", "Set lyrics folder...", "", c => Actions.PromptLyricsFolder(c));
            r.Add("lyrics.search", "Search lyrics in library...", "Ctrl+F", c => c.Modes.Switch(ModeType.LyricSearch));
            r.Add("ai.mix", "AI mix: describe a mood...", "", c => c.Modes.Switch(ModeType.AiMix));

            // system
            r.Add("sys.config", "Open settings folder", "", c => c.Host.OpenFolder(c.Paths.ConfigDir));
            r.Add("sys.quit", "Quit MusicTerm", "Ctrl+Q", c => c.RequestExit());
        }
    }
}
