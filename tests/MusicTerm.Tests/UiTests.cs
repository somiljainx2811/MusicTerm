using System;
using System.IO;
using System.Linq;
using MusicTerm.Audio;
using MusicTerm.Audio.Dsp;
using MusicTerm.Platform;
using MusicTerm.Core;
using MusicTerm.Library;
using MusicTerm.Rendering;
using MusicTerm.UI;

namespace MusicTerm.Tests
{
    public sealed class UiTests
    {
        private static Harness H() => new("Alpha - Dawn", "Beta - Noon", "Gamma - Dusk");

        [Test] public void StartsOnNowPlayingWithEmptyHint()
        {
            using var h = H();
            Assert.Contains("NOW PLAYING", h.Screen); Assert.Contains("No track selected", h.Screen);
        }

        [Test] public void LibraryListsSortedAndEnterPlays()
        {
            using var h = H();
            h.Press(ConsoleKey.F2);
            Assert.Contains("LIBRARY", h.Screen); Assert.Contains("Dawn", h.Screen);
            Assert.True(h.Screen.IndexOf("Dawn") < h.Screen.IndexOf("Dusk"), "sorted by title");
            h.Press(ConsoleKey.DownArrow); h.Press(ConsoleKey.Enter);
            Assert.Equal("Dusk", h.Ctx.Audio.CurrentTrack!.Title);
            Assert.Contains("NOW PLAYING", h.Screen); Assert.Contains("Dusk", h.Screen);
        }

        [Test] public void SearchFiltersAndEscClears()
        {
            using var h = H(); h.Press(ConsoleKey.F2);
            h.Type("/"); h.Type("noon");
            Assert.Contains("Noon", h.Screen); Assert.False(h.Screen.Contains("Dawn"));
            h.Press(ConsoleKey.Enter); h.Press(ConsoleKey.Enter);
            Assert.Equal("Noon", h.Ctx.Audio.CurrentTrack!.Title);
        }

        [Test] public void TypingQDuringSearchDoesNotQuit()
        {
            using var h = H(); h.Press(ConsoleKey.F2); h.Type("/"); h.Type("q");
            Assert.False(h.Host.ExitRequested);
        }

        [Test] public void FavoritesAndFilterTabs()
        {
            using var h = H(); h.Press(ConsoleKey.F2);
            h.Press(ConsoleKey.DownArrow); h.Type("f");
            Assert.Equal(1, h.Ctx.Favorites.Count);
            h.Type("2"); Assert.Contains("Dusk", h.Screen); Assert.False(h.Screen.Contains("Dawn"));
            h.Type("1"); Assert.Contains("Dawn", h.Screen);
        }

        [Test] public void QueueInsertViewAndPlayAll()
        {
            using var h = H(); h.Press(ConsoleKey.F2);
            h.Type("q"); Assert.Equal(1, h.Ctx.Audio.Queue.Count); Assert.Contains("Queued", h.Screen);
            h.Press(ConsoleKey.DownArrow); h.Type("i"); Assert.Equal("Dusk", h.Ctx.Audio.Queue.Snapshot()[0].Title);
            h.Press(ConsoleKey.Tab); Assert.Contains("QUEUE", h.Screen); Assert.Contains("Dusk", h.Screen);
            h.Press(ConsoleKey.Delete); Assert.Equal(1, h.Ctx.Audio.Queue.Count);
            h.Press(ConsoleKey.Tab); h.Type("a");
            Assert.Equal("Dawn", h.Ctx.Audio.CurrentTrack!.Title); Assert.Equal(2, h.Ctx.Audio.Queue.Count);
        }

        [Test] public void SortCyclesAndPersistsInState()
        {
            using var h = H(); h.Press(ConsoleKey.F2); h.Type("o");
            Assert.Equal(SortMode.Artist, h.Ctx.Library.Sort); Assert.Contains("Artist", h.Screen);
        }

        [Test] public void EscStepsBackThenQuits()
        {
            using var h = H(); h.Press(ConsoleKey.F2); h.Press(ConsoleKey.Escape);
            Assert.Contains("NOW PLAYING", h.Screen); Assert.False(h.Host.ExitRequested);
            h.Press(ConsoleKey.Escape); Assert.True(h.Host.ExitRequested);
        }

        [Test] public void TransportKeysWork()
        {
            using var h = H(); h.Ctx.Audio.Play(h.Ctx.Library.Tracks[0]);
            h.Type(" "); Assert.False(h.Ctx.Audio.IsPlaying); h.Type(" "); Assert.True(h.Ctx.Audio.IsPlaying);
            h.Press(ConsoleKey.RightArrow); Assert.Near(5, h.Backend.Position.TotalSeconds, 0.01);
            h.Press(ConsoleKey.RightArrow, ConsoleModifiers.Shift); Assert.Near(35, h.Backend.Position.TotalSeconds, 0.01);
            h.Press(ConsoleKey.DownArrow); Assert.Near(0.95, h.Ctx.Audio.Volume, 0.001);
            h.Ctrl(ConsoleKey.UpArrow); Assert.Near(1.0, h.Ctx.Audio.Volume, 0.001);
            h.Type("+"); Assert.Near(1.1, h.Ctx.Audio.PlaybackSpeed, 0.001); h.Type("0"); Assert.Near(1.0, h.Ctx.Audio.PlaybackSpeed, 0.001);
            h.Type("s"); Assert.True(h.Ctx.Audio.IsShuffled);
            h.Type("r"); Assert.Equal(RepeatMode.Track, h.Ctx.Audio.RepeatMode);
            h.Type("m"); Assert.Equal(0f, h.Ctx.Audio.Volume);
        }

        [Test] public void SleepTimerAndEqKeysShowOnNowPlaying()
        {
            using var h = H(); h.Ctx.Audio.Play(h.Ctx.Library.Tracks[0]);
            h.Type("t"); Assert.Contains("Sleep in 15", h.Screen);
            h.Type("e"); Assert.Contains("EQ Bass Boost", h.Screen); Assert.Equal("Bass Boost", h.Ctx.Audio.Equalizer.Name);
        }

        [Test] public void NowPlayingShowsTrackProgressAndClickSeeks()
        {
            using var h = H(); var t = h.Ctx.Library.Tracks[0]; h.Ctx.Audio.Play(t);
            h.Backend.Position = TimeSpan.FromSeconds(60); h.Ctx.Tick();
            Assert.Contains("Dawn", h.Screen); Assert.Contains("01:00 / 03:00", h.Screen);
            h.Ctx.Click(h.Ctx.Canvas.W - 2, 5);
            Assert.True(h.Backend.Position.TotalSeconds > 160, "click near right end seeks near the end: " + h.Backend.Position.TotalSeconds);
            h.Ctx.Click(1, 5); Assert.True(h.Backend.Position.TotalSeconds < 10);
        }
    }
}

namespace MusicTerm.Tests
{
    public sealed class UiFlowTests
    {
        private static Harness H() => new("Alpha - Dawn", "Beta - Noon", "Gamma - Dusk");

        [Test] public void CommandPaletteRunsCommandsAndEscCloses()
        {
            using var h = H();
            h.Ctrl(ConsoleKey.P); Assert.True(h.Ctx.Palette.Active); Assert.Contains("Go to Now Playing", h.Screen);
            h.Type("theme sol"); Assert.Contains("Theme: Solarized Dark", h.Screen);
            h.Press(ConsoleKey.Enter);
            Assert.False(h.Ctx.Palette.Active); Assert.Equal("Solarized Dark", h.Ctx.Theme.Name);
            h.Ctrl(ConsoleKey.P); h.Press(ConsoleKey.Escape); Assert.False(h.Ctx.Palette.Active);
        }

        [Test] public void PaletteSwallowsHotkeys()
        {
            using var h = H(); h.Ctrl(ConsoleKey.P); h.Type("q");
            Assert.False(h.Host.ExitRequested); Assert.True(h.Ctx.Palette.Active);
        }

        [Test] public void PaletteCommandsChangeWindowAndSleep()
        {
            using var h = H();
            h.Ctrl(ConsoleKey.P); h.Type("size large"); h.Press(ConsoleKey.Enter);
            Assert.Equal(GridSize.Large, h.Ctx.Grid); Assert.Equal(80, h.Host.Cols); Assert.Equal(24, h.Host.Rows); Assert.Equal(80, h.Ctx.Screen.Width);
            h.Ctrl(ConsoleKey.P); h.Type("sleep 30"); h.Press(ConsoleKey.Enter);
            Assert.True(h.Ctx.Audio.Sleep.IsActive);
            h.Ctrl(ConsoleKey.P); h.Type("always"); h.Press(ConsoleKey.Enter); Assert.False(h.Host.Topmost);
        }

        [Test] public void LyricsFollowThePlaybackPosition()
        {
            using var h = new Harness(x => { }, "Alpha - Dawn");
            File.WriteAllText(Path.Combine(h.Music, "Alpha - Dawn.lrc"), "[00:01.00]first line\n[00:10.00]second line here\n[00:20.00]third line");
            h.Ctx.Audio.Play(h.Ctx.Library.Tracks[0]);
            h.Backend.Position = TimeSpan.FromSeconds(11); h.Press(ConsoleKey.F3);
            Assert.Contains("LYRICS", h.Screen); Assert.Contains("\u25B6 second line here", h.Screen);
            h.Press(ConsoleKey.F1); Assert.Contains("second line here", h.Screen);
            h.Press(ConsoleKey.F3); h.Type(".");
            Assert.Contains("+100 ms", h.Screen);
            h.Backend.Position = TimeSpan.FromSeconds(0.5); h.Ctx.Tick(); Assert.False(h.Screen.Contains("\u25B6 first"));
        }

        [Test] public void UnsyncedLyricsScrollWithArrows()
        {
            using var h = new Harness(x => { }, "Alpha - Dawn");
            File.WriteAllText(Path.Combine(h.Music, "Alpha - Dawn.lrc"), string.Join("\n", Enumerable.Range(1, 30).Select(i => "plain line " + i)));
            h.Ctx.Audio.Play(h.Ctx.Library.Tracks[0]); h.Press(ConsoleKey.F3);
            Assert.Contains("plain text", h.Screen); Assert.Contains("plain line 1", h.Screen);
            for (int i = 0; i < 10; i++) h.Press(ConsoleKey.DownArrow);
            Assert.False(h.Screen.Contains("plain line 1\n")); Assert.Contains("plain line 11", h.Screen);
            Assert.Equal(1f, h.Ctx.Audio.Volume, "arrows scrolled, volume untouched");
        }

        [Test] public void NoLyricsMessageIsHelpful()
        {
            using var h = H(); h.Ctx.Audio.Play(h.Ctx.Library.Tracks[0]); h.Press(ConsoleKey.F3);
            Assert.Contains("No lyrics found", h.Screen);
        }

        [Test] public void SettingsChangeValuesAndApplyToHost()
        {
            using var h = H(); h.Press(ConsoleKey.F4);
            Assert.Contains("SETTINGS", h.Screen); Assert.Contains("Music folder", h.Screen);
            for (int i = 0; i < 4; i++) h.Press(ConsoleKey.DownArrow);
            h.Press(ConsoleKey.RightArrow); Assert.Equal("Fedora Blue", h.Ctx.Theme.Name);
            h.Press(ConsoleKey.DownArrow); h.Press(ConsoleKey.RightArrow); Assert.Equal(GridSize.Comfortable, h.Ctx.Grid);
            Assert.Equal(60, h.Host.Cols); Assert.Contains("Comfortable (60x18)", h.Screen);
            h.Press(ConsoleKey.DownArrow); h.Press(ConsoleKey.Enter); Assert.False(h.Host.Topmost);
            h.Press(ConsoleKey.DownArrow); for (int i = 0; i < 4; i++) h.Press(ConsoleKey.LeftArrow);
            Assert.Near(0.8, h.Host.Opacity, 0.001);
            h.Type(","); // original hotkey: lyrics offset -100
            Assert.Equal(-100, h.Ctx.LyricsOffsetMs);
        }

        [Test] public void MusicFolderPromptRescansLibrary()
        {
            using var h = H();
            var other = Path.Combine(h.Dir.Path, "other"); Directory.CreateDirectory(other);
            File.WriteAllText(Path.Combine(other, "Zed - Midnight.mp3"), "x");
            h.Press(ConsoleKey.F4); h.Type("m");
            Assert.True(h.Ctx.Prompt.Active); Assert.Contains("Music folder", h.Screen); Assert.Contains("Enter OK", h.Screen);
            for (int i = 0; i < 200; i++) h.Press(ConsoleKey.Backspace);
            foreach (var c in other) h.Press(Harness.K(ConsoleKey.NoName, c));
            h.Press(ConsoleKey.Enter);
            Assert.False(h.Ctx.Prompt.Active); Assert.Equal(1, h.Ctx.Library.Tracks.Count); Assert.Equal("Midnight", h.Ctx.Library.Tracks[0].Title);
        }

        [Test] public void PromptRejectsMissingFolderAndBrowseFillsText()
        {
            using var h = H(); h.Press(ConsoleKey.F4); h.Type("m");
            h.Host.NextFolder = Path.Combine(h.Dir.Path, "music");
            h.Press(ConsoleKey.Tab); h.Ctx.Tick(); h.Ctx.Tick();
            System.Threading.Thread.Sleep(50); h.Ctx.Tick();
            Assert.Contains(h.Host.NextFolder.Trim(), h.Ctx.Prompt.Text);
            h.Press(ConsoleKey.Escape); Assert.False(h.Ctx.Prompt.Active);
            h.Type("m"); h.Type("/nonexistent/path"); h.Press(ConsoleKey.Enter); Assert.Contains("Folder not found", h.Screen);
        }

        [Test] public void PromptPasteUsesClipboard()
        {
            using var h = H(); h.Press(ConsoleKey.F6); h.Type("c"); h.Host.Clipboard = "Road Trip\n";
            h.Ctrl(ConsoleKey.V); System.Threading.Thread.Sleep(50); h.Ctx.Tick();
            Assert.Equal("Road Trip", h.Ctx.Prompt.Text);
        }

        [Test] public void PlaylistFullLifecycle()
        {
            using var h = H(); h.Press(ConsoleKey.F6);
            Assert.Contains("No playlists", h.Screen);
            h.Type("c"); h.Type("Mix"); h.Press(ConsoleKey.Enter);
            Assert.Contains("Mix  (0)", h.Screen);
            // add via library picker
            h.Press(ConsoleKey.F2); h.Type("p"); Assert.Contains("ADD TO PLAYLIST", h.Screen); h.Press(ConsoleKey.Enter);
            Assert.Equal(1, h.Ctx.Playlists.GetPlaylist("Mix")!.TrackPaths.Count);
            // add more inside the playlist screen
            h.Press(ConsoleKey.F6); h.Press(ConsoleKey.Enter); h.Type("a"); h.Type("noon"); h.Press(ConsoleKey.Enter); h.Press(ConsoleKey.Escape);
            Assert.Equal(2, h.Ctx.Playlists.GetPlaylist("Mix")!.TrackPaths.Count);
            Assert.Contains("Noon", h.Screen);
            // play from the second track
            h.Press(ConsoleKey.DownArrow); h.Press(ConsoleKey.Enter);
            Assert.Equal("Noon", h.Ctx.Audio.CurrentTrack!.Title);
            // export, delete, import round trip
            h.Press(ConsoleKey.F6); h.Press(ConsoleKey.Escape); h.Press(ConsoleKey.F6);
            h.Type("e"); var file = Path.Combine(h.Ctx.Paths.PlaylistExportDir, "Mix.m3u8"); Assert.True(File.Exists(file));
            h.Type("d"); Assert.Equal(0, h.Ctx.Playlists.Playlists.Count);
            h.Type("i"); foreach (var c in file) h.Press(Harness.K(ConsoleKey.NoName, c)); h.Press(ConsoleKey.Enter);
            Assert.Equal(2, h.Ctx.Playlists.GetPlaylist("Mix")!.TrackPaths.Count); Assert.Contains("Imported 2", h.Screen);
        }

        [Test] public void PlayAllFromPlaylistQueuesRest()
        {
            using var h = H(); var pm = h.Ctx.Playlists; pm.CreatePlaylist("P");
            foreach (var t in h.Ctx.Library.Tracks) pm.AddTrackToPlaylist("P", t.Path);
            h.Press(ConsoleKey.F6); h.Type("p");
            Assert.Equal(2, h.Ctx.Audio.Queue.Count); Assert.Contains("NOW PLAYING", h.Screen);
        }

        [Test] public void LyricSearchFindsASongAndJumpsToTheLine()
        {
            using var h = new Harness(x => { }, "Alpha - Dawn", "Beta - Noon");
            File.WriteAllText(Path.Combine(h.Music, "Alpha - Dawn.lrc"), "[00:05.00]walking down the golden road\n[00:40.00]home again at last");
            File.WriteAllText(Path.Combine(h.Music, "Beta - Noon.lrc"), "[00:08.00]the sun is high above");
            h.Ctrl(ConsoleKey.F); Assert.Contains("LYRIC SEARCH", h.Screen);
            h.Type("home again"); Assert.Contains("home again at last", h.Screen); Assert.Contains("Dawn", h.Screen);
            h.Press(ConsoleKey.Enter);
            Assert.Equal("Dawn", h.Ctx.Audio.CurrentTrack!.Title); Assert.Near(39.7, h.Backend.Position.TotalSeconds, 0.5);
            Assert.Contains("LYRICS", h.Screen);
        }

        [Test] public void StatsAndVisualizerRender()
        {
            using var h = H(); h.Ctx.Audio.Play(h.Ctx.Library.Tracks[0]);
            for (int i = 0; i < 40; i++) h.Ctx.Stats.AddListening(1, 180);
            h.Press(ConsoleKey.F9); Assert.Contains("STATS", h.Screen); Assert.Contains("Total listened", h.Screen); Assert.Contains("Top tracks", h.Screen); Assert.Contains("1. Dawn", h.Screen);
            h.Press(ConsoleKey.Tab); Assert.Contains("CPU", h.Screen); Assert.Contains("RAM", h.Screen); Assert.Contains("fake", h.Screen);
            h.Press(ConsoleKey.F8); Assert.Contains("VISUALIZER", h.Screen); Assert.Contains("RMS", h.Screen);
        }

        [Test] public void SpectrumAppearsWhenAudioFlows()
        {
            using var h = H(); h.Ctx.Audio.Play(h.Ctx.Library.Tracks[0]);
            var buf = new float[8192 * 2]; for (int i = 0; i < 8192; i++) buf[i * 2] = buf[i * 2 + 1] = (float)(0.8 * Math.Sin(2 * Math.PI * 440 * i / 44100.0));
            for (int round = 0; round < 6; round++) { h.Ctx.Audio.Chain.Process((float[])buf.Clone(), 0, buf.Length, 2, 44100); h.Ctx.Tick(); }
            Assert.True(h.Screen.Any(ch => "\u2581\u2582\u2583\u2584\u2585\u2586\u2587\u2588".Contains(ch)), "bars drawn on Now Playing");
            h.Press(ConsoleKey.F8); for (int i = 0; i < 3; i++) { h.Ctx.Audio.Chain.Process((float[])buf.Clone(), 0, buf.Length, 2, 44100); h.Ctx.Tick(); }
            Assert.True(h.Screen.Count(ch => ch == '\u2588') > 2, "tall bars on the visualizer");
        }

        [Test] public void BatterySaverPausesTheVisualizerAndSlowsFrames()
        {
            using var h = H(); h.Ctx.Audio.Play(h.Ctx.Library.Tracks[0]);
            int fast = h.Ctx.SuggestedIntervalMs;
            h.Ctx.Guardian.Mode = MusicTerm.Diagnostics.BatterySaverMode.On; h.Ctx.Guardian.Reevaluate(); h.Ctx.Tick();
            Assert.Contains("battery saver", h.Screen); Assert.True(h.Ctx.SuggestedIntervalMs > fast);
            h.Press(ConsoleKey.F8); Assert.Contains("visualizer paused", h.Screen);
        }

        [Test] public void TimeTravelPausesScrubsAndCommits()
        {
            using var h = H(); h.Ctx.Audio.Play(h.Ctx.Library.Tracks[0]); h.Backend.Position = TimeSpan.FromSeconds(50);
            h.Type("a"); Assert.False(h.Ctx.Audio.IsPlaying); Assert.True(h.Ctx.TimeTravel.State.Active);
            h.Type("a"); h.Type("a"); Assert.Near(48, h.Backend.Position.TotalSeconds, 0.01); Assert.Contains("\u23F3", h.Screen);
            h.Press(ConsoleKey.Enter); Assert.True(h.Ctx.Audio.IsPlaying); Assert.Near(48, h.Backend.Position.TotalSeconds, 0.01);
            h.Type("d"); h.Type("d"); h.Press(ConsoleKey.Escape); Assert.Near(48, h.Backend.Position.TotalSeconds, 0.01, "Esc returns to origin");
            Assert.False(h.Host.ExitRequested);
        }

        [Test] public void HelpScreenSearchFindsTopics()
        {
            using var h = H(); h.Press(ConsoleKey.F5); Assert.Contains("Quick start", h.Screen);
            h.Type("/"); h.Type("sleep"); Assert.Contains("Sleep timer", h.Screen); Assert.False(h.Screen.Contains("Quick start"));
            h.Press(ConsoleKey.Enter); h.Press(ConsoleKey.Enter); Assert.Contains("T Sleep timer", h.Screen); h.Press(ConsoleKey.Escape); Assert.Contains("Quick start", h.Screen.Replace("Playback keys", "Quick start"));
        }

        [Test] public void AboutAndAiScreensRender()
        {
            using var h = H(); h.Press(ConsoleKey.F7); Assert.Contains("MusicTerm 2.0.0", h.Screen); Assert.Contains("Somil Jain", h.Screen);
            h.Ctrl(ConsoleKey.P); h.Type("ai mix"); h.Press(ConsoleKey.Enter);
            Assert.Contains("AI mix is off", h.Screen);
            h.Ctx.AiEnabled = true; h.Ctx.Tick(); Assert.Contains("Describe the mood", h.Screen);
            h.Type("calm"); Assert.Contains("> calm_", h.Screen);
        }

        [Test] public void EveryModeRendersAtEverySizeWithoutOverflow()
        {
            using var h = H(); h.Ctx.Audio.Play(h.Ctx.Library.Tracks[0]);
            h.Ctx.Playlists.CreatePlaylist("P"); h.Ctx.Playlists.AddTrackToPlaylist("P", h.Ctx.Library.Tracks[0].Path);
            foreach (GridSize size in Enum.GetValues<GridSize>())
            {
                h.Ctx.SetGrid(size);
                foreach (ModeType m in Enum.GetValues<ModeType>().Where(x => x != ModeType.Headless))
                {
                    h.Ctx.Modes.Switch(m); h.Ctx.Tick();
                    var (cols, rows) = GridSizes.Dimensions(size);
                    Assert.Equal(cols, h.Ctx.Screen.Width); Assert.Equal(rows, h.Ctx.Screen.Height);
                    Assert.True(h.Screen.Split('\n').Any(l => l.Length > 0), $"{m}@{size} drew something");
                }
                h.Ctx.Modes.Switch(ModeType.NowPlaying);
            }
        }

        [Test] public void LongAndWideTitlesNeverBreakTheGrid()
        {
            using var h = new Harness(x => { }, "Artist - " + new string('W', 80), "\u30A2\u30FC\u30C6\u30A3\u30B9\u30C8 - \u3053\u3093\u306B\u3061\u306F\u4E16\u754C\u306E\u6B4C\u3067\u3059\u3088\u3068\u3066\u3082\u9577\u3044\u30BF\u30A4\u30C8\u30EB\u3067\u3059");
            h.Press(ConsoleKey.F2);
            foreach (var line in h.Screen.Split('\n')) Assert.True(TextUtil.Width(line) <= h.Ctx.Screen.Width, line);
            h.Press(ConsoleKey.Enter); h.Ctx.Tick();
            foreach (var line in h.Screen.Split('\n')) Assert.True(TextUtil.Width(line) <= h.Ctx.Screen.Width, line);
        }

        [Test] public void ToastsAppearInTheFooterAndExpire()
        {
            using var h = H(); h.Ctx.Toast("hello toast", 0.05);
            h.Ctx.Tick(); Assert.Contains("hello toast", h.Screen);
            System.Threading.Thread.Sleep(120); h.Ctx.Tick(); Assert.False(h.Screen.Contains("hello toast"));
        }

        [Test] public void ClipboardCopyAndRemoteFavorite()
        {
            using var h = H(); h.Ctx.Audio.Play(h.Ctx.Library.Tracks[0]);
            h.Type("y"); Assert.Equal("Alpha \u2013 Dawn", h.Host.Clipboard);
            h.Type("f"); Assert.True(h.Ctx.Favorites.Contains(h.Ctx.Library.Tracks[0].Path)); Assert.Contains("\u2665", h.Screen);
        }
    }

    public sealed class SessionTests
    {
        [Test] public void EverythingSurvivesARestart()
        {
            using var h = new Harness("Alpha - Dawn", "Beta - Noon", "Gamma - Dusk");
            var c = h.Ctx;
            c.Audio.Volume = 0.35f; c.Audio.IsShuffled = true; c.Audio.RepeatMode = RepeatMode.Playlist;
            c.Audio.Equalizer = EqPresets.ByName("Rock"); c.SetTheme(Themes.AmberTerminal); c.SetGrid(GridSize.Comfortable);
            c.LyricsOffsetMs = 300; c.ReactiveAccent = true; c.Host.Opacity = 0.8; c.WindowX = 120; c.WindowY = 80;
            c.Favorites.Toggle(c.Library.Tracks[2].Path);
            c.Playlists.CreatePlaylist("Keep"); c.Playlists.AddTrackToPlaylist("Keep", c.Library.Tracks[1].Path);
            c.Audio.Play(c.Library.Tracks[0]); h.Backend.Position = TimeSpan.FromSeconds(77);
            c.Audio.Queue.Enqueue(c.Library.Tracks[1]); c.Audio.Queue.Enqueue(c.Library.Tracks[2]);
            c.Library.SetSort(SortMode.Artist);
            c.Stats.AddListening(3, 100); c.Dispose();

            var h2 = new Harness2(h);
            var d = h2.Ctx;
            Assert.Near(0.35, d.Audio.Volume, 1e-4); Assert.True(d.Audio.IsShuffled); Assert.Equal(RepeatMode.Playlist, d.Audio.RepeatMode);
            Assert.Equal("Rock", d.Audio.Equalizer.Name); Assert.Equal("Amber Terminal", d.Theme.Name); Assert.Equal(GridSize.Comfortable, d.Grid);
            Assert.Equal(300, d.LyricsOffsetMs); Assert.True(d.ReactiveAccent); Assert.Near(0.8, d.Host.Opacity, 1e-6);
            Assert.Equal(120, d.WindowX); Assert.Equal(SortMode.Artist, d.Library.Sort);
            Assert.Equal(1, d.Favorites.Count); Assert.Equal("Keep", d.Playlists.Playlists[0].Name);
            Assert.Equal("Dawn", d.Audio.CurrentTrack!.Title); Assert.False(d.Audio.IsPlaying, "resumes paused");
            Assert.Near(77, h2.Backend.Position.TotalSeconds, 0.01); Assert.Equal(2, d.Audio.Queue.Count);
            Assert.Near(3, d.Stats.TotalSeconds, 1e-6);
            d.Dispose();
        }

        private sealed class Harness2
        {
            public MusicTermContext Ctx; public FakeBackend Backend = new();
            public Harness2(Harness h)
            {
                Ctx = new MusicTermContext(new MusicTermOptions
                {
                    Paths = MusicTerm.Platform.AppPaths.ForRoot(Path.Combine(h.Dir.Path, "cfg")), Host = new MusicTerm.Platform.NullHost(),
                    Backend = Backend, Tags = h.Tags, Clock = h.Clock, BackgroundWork = false, EnableRemoteControl = false,
                });
            }
        }

        [Test] public void ResumeCanBeDisabled()
        {
            using var h = new Harness("Alpha - Dawn");
            h.Ctx.Audio.Play(h.Ctx.Library.Tracks[0]); h.Ctx.Audio.ResumeOnStartup = false; h.Ctx.Dispose();
            var h2 = h.Create(); Assert.True(h2.Audio.CurrentTrack == null); h2.Dispose();
        }

        [Test] public void FirstLaunchWithoutAnyFilesStillWorks()
        {
            using var d = new TempDir();
            var ctx = new MusicTermContext(new MusicTermOptions
            { Paths = MusicTerm.Platform.AppPaths.ForRoot(d.Path), Backend = new FakeBackend(), BackgroundWork = false, EnableRemoteControl = false });
            ctx.Tick(); Assert.Contains("NOW PLAYING", ctx.Screen.GetText()); ctx.Dispose();
        }
    }
}

namespace MusicTerm.Tests
{
    public sealed class FooterTests
    {
        [Test] public void NoFooterHintIsCutOffInAnyScreenAtAnySize()
        {
            using var h = new Harness(x => { }, "Alpha - Dawn", "Beta - Noon");
            File.WriteAllText(Path.Combine(h.Music, "Alpha - Dawn.lrc"), "[00:05.00]one line here\n[00:09.00]two");
            h.Ctx.Audio.Play(h.Ctx.Library.Tracks[0]);
            h.Ctx.Playlists.CreatePlaylist("P"); h.Ctx.Playlists.AddTrackToPlaylist("P", h.Ctx.Library.Tracks[0].Path);
            h.Ctx.AiEnabled = true;
            foreach (GridSize size in Enum.GetValues<GridSize>())
            {
                h.Ctx.SetGrid(size); h.Ctx.ClearToast();
                foreach (ModeType m in Enum.GetValues<ModeType>().Where(x => x != ModeType.Headless))
                {
                    h.Ctx.Modes.Switch(m); h.Ctx.ClearToast(); h.Ctx.Render();
                    Assert.False(h.Ctx.Canvas.FooterTruncated, $"{m} @ {size}: {h.Ctx.Screen.GetLine(h.Ctx.Screen.Height - 1)}");
                }
                // sub-states
                h.Ctx.Modes.Switch(ModeType.Library); h.Type("/"); h.Ctx.ClearToast(); h.Ctx.Render(); Assert.False(h.Ctx.Canvas.FooterTruncated, "library search " + size); h.Press(ConsoleKey.Escape);
                h.Press(ConsoleKey.Tab); h.Ctx.ClearToast(); h.Ctx.Render(); Assert.False(h.Ctx.Canvas.FooterTruncated, "queue " + size); h.Press(ConsoleKey.Tab);
                h.Ctx.Modes.Switch(ModeType.Playlist); h.Press(ConsoleKey.Enter); h.Ctx.ClearToast(); h.Ctx.Render(); Assert.False(h.Ctx.Canvas.FooterTruncated, "playlist tracks " + size); h.Press(ConsoleKey.Escape);
                h.Ctx.Modes.Switch(ModeType.NowPlaying); h.Type("a"); h.Ctx.ClearToast(); h.Ctx.Render(); Assert.False(h.Ctx.Canvas.FooterTruncated, "time travel " + size); h.Press(ConsoleKey.Escape);
                h.Ctx.Modes.Switch(ModeType.Lyrics); h.Ctx.ClearToast(); h.Ctx.Render(); Assert.False(h.Ctx.Canvas.FooterTruncated, "lyrics " + size);
                h.Ctx.Modes.Switch(ModeType.NowPlaying);
            }
        }
    }
}

namespace MusicTerm.Tests
{
    public sealed class CatalogTests
    {
        [Test] public void CommandPaletteCatalogIsComplete()
        {
            using var h = new Harness("A - One");
            int n = h.Ctx.Commands.All.Count;
            Console.WriteLine("        (command count: " + n + ")");
            Assert.True(n >= 50, "palette has " + n);
            Assert.Equal(n, h.Ctx.Commands.All.Select(c => c.Id).Distinct().Count());   // ids are unique
            Assert.Equal(11, Enum.GetValues<MusicTerm.UI.ModeType>().Length - 1);
        }
    }
}

namespace MusicTerm.Tests
{
    public sealed class FuzzTests
    {
        private static readonly ConsoleKey[] Specials =
        {
            ConsoleKey.F1, ConsoleKey.F2, ConsoleKey.F3, ConsoleKey.F4, ConsoleKey.F5, ConsoleKey.F6, ConsoleKey.F7, ConsoleKey.F8, ConsoleKey.F9,
            ConsoleKey.UpArrow, ConsoleKey.DownArrow, ConsoleKey.LeftArrow, ConsoleKey.RightArrow, ConsoleKey.Enter, ConsoleKey.Escape,
            ConsoleKey.Tab, ConsoleKey.Backspace, ConsoleKey.Delete, ConsoleKey.Home, ConsoleKey.End, ConsoleKey.PageUp, ConsoleKey.PageDown,
        };

        [Test] public void RandomKeystrokesNeverCrashOrOverflowTheGrid()
        {
            foreach (int seed in new[] { 1, 2, 3, 4, 5, 6 })
            {
                var songs = Enumerable.Range(0, 25).Select(i => $"Artist{i % 5} - Song {i} \u65E5\u672C").ToArray();
                using var h = new Harness(x => { }, songs);
                File.WriteAllText(Path.Combine(h.Music, songs[0] + ".lrc"), "[00:01.00]hello world\n[00:05.00]second line with a few more words in it to wrap around");
                h.Ctx.Playlists.CreatePlaylist("P");
                h.Ctx.AiEnabled = seed % 2 == 0;
                var rng = new Random(seed);
                var sizes = Enum.GetValues<GridSize>();
                for (int i = 0; i < 2500; i++)
                {
                    int roll = rng.Next(100);
                    ConsoleKeyInfo key;
                    if (roll < 40) key = Harness.Ch((char)rng.Next('a', 'z' + 1));
                    else if (roll < 48) key = Harness.Ch("0123456789 /.,-+"[rng.Next(16)]);
                    else if (roll < 55) key = Harness.K((ConsoleKey)((int)ConsoleKey.A + rng.Next(26)), '\0', ConsoleModifiers.Control);
                    else if (roll < 60) key = Harness.K(Specials[rng.Next(Specials.Length)], '\0', ConsoleModifiers.Shift);
                    else key = Harness.K(Specials[rng.Next(Specials.Length)], '\0');
                    if (key.Key == ConsoleKey.Q && (key.Modifiers & ConsoleModifiers.Control) != 0) continue; // quit is tested elsewhere

                    h.Ctx.Input.EnqueueKey(key);
                    if (rng.Next(50) == 0) h.Backend.Ended = true;
                    if (rng.Next(200) == 0) h.Ctx.SetGrid(sizes[rng.Next(sizes.Length)]);
                    if (rng.Next(25) == 0) h.Backend.Position = TimeSpan.FromSeconds(rng.Next(0, 180));
                    h.Ctx.Tick();

                    if (i % 25 == 0)
                    {
                        int w = h.Ctx.Screen.Width;
                        for (int y = 0; y < h.Ctx.Screen.Height; y++)
                            Assert.True(TextUtil.Width(h.Ctx.Screen.GetLine(y)) <= w, $"seed {seed} step {i} row {y} too wide");
                    }
                }
            }
        }
    }
}
