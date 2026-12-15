using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using MusicTerm.Ai;
using MusicTerm.Audio;
using MusicTerm.Commands;
using MusicTerm.Data;
using MusicTerm.Diagnostics;
using MusicTerm.Library;
using MusicTerm.Lyrics;
using MusicTerm.Platform;
using MusicTerm.Remote;
using MusicTerm.Rendering;

namespace MusicTerm.Tests
{
    public sealed class RenderingTests
    {
        [Test] public void ScreenBufferClipsAndPads()
        {
            var b = new ScreenBuffer(10, 2);
            b.Put(7, 0, "abcdef"); Assert.Equal("       abc", b.GetLine(0, false));
            b.Row(1, "hi"); Assert.Equal("hi        ", b.GetLine(1, false));
            Assert.Equal(0, b.Put(0, 5, "off screen"));
        }

        [Test] public void WideCharactersTakeTwoCells()
        {
            var b = new ScreenBuffer(8, 1);
            b.Put(0, 0, "\u65E5\u672C"); // 日本
            Assert.Equal("\u65E5\u672C", b.GetLine(0));
            Assert.True(b.IsContinuation(1, 0)); Assert.True(b.IsContinuation(3, 0));
            Assert.Equal(4, TextUtil.Width("\u65E5\u672C"));
            Assert.Equal("\u65E5", "\u65E5\u672C".Trunc(3)); // never splits a wide char
            b.Put(0, 0, "ab"); // overwrite first wide char: partner cell must not leave a half glyph
            Assert.Equal("ab\u672C", b.GetLine(0));
        }

        [Test] public void WideCharDoesNotStraddleTheEdge()
        {
            var b = new ScreenBuffer(3, 1);
            b.Put(2, 0, "\u65E5");
            Assert.Equal("", b.GetLine(0)); // replaced by a blank, nothing leaks
        }

        [Test] public void CombiningMarksAreZeroWidth() => Assert.Equal(1, TextUtil.Width("e\u0301"));

        [Test] public void WrapSplitsOnWordsAndHardSplitsLongWords()
        {
            var w = TextUtil.Wrap("hello wonderful world of music", 12);
            Assert.True(w.All(l => TextUtil.Width(l) <= 12), string.Join("|", w));
            Assert.Equal("hello", w[0]);
            var hard = TextUtil.Wrap(new string('x', 30), 10);
            Assert.Equal(3, hard.Count);
        }

        [Test] public void RunsGroupByTone()
        {
            var b = new ScreenBuffer(6, 1);
            b.Put(0, 0, "ab", Tone.Accent); b.Put(2, 0, "cd", Tone.Dim);
            var runs = b.Runs(0).ToList();
            Assert.Equal("ab", runs[0].Text); Assert.Equal(Tone.Accent, runs[0].Tone);
            Assert.Equal("cd", runs[1].Text);
        }

        [Test] public void ContentEqualsDetectsChanges()
        {
            var a = new ScreenBuffer(5, 2); var c = a.Clone();
            Assert.True(a.ContentEquals(c));
            c.Put(0, 0, "x"); Assert.False(a.ContentEquals(c));
            c.Put(0, 0, " "); c.Paint(0, 0, 1, Tone.Error); Assert.False(a.ContentEquals(c), "tone-only change counts");
        }

        [Test] public void EveryThemeDefinesEveryTone()
        {
            foreach (var t in Themes.All)
                foreach (Tone tone in Enum.GetValues<Tone>())
                    Assert.True(t.Color(tone).Hex.Length == 7, $"{t.Name}/{tone}");
            Assert.Equal("Fedora Blue", Themes.ByName("fedora blue").Name);
            Assert.Equal("Classic Dark", Themes.ByName("nonsense").Name);
        }

        [Test] public void ReactiveAccentShiftsColour()
        {
            var t = Themes.ClassicDark; var hot = t.WithReactiveAccent(1.0);
            Assert.False(t.Color(Tone.Accent) == hot.Color(Tone.Accent));
            Assert.True(ReferenceEquals(t, t.WithReactiveAccent(0)));
        }

        [Test] public void ThemeCycleWraps()
        {
            var t = Themes.All[^1];
            Assert.Equal(Themes.All[0].Name, Themes.Next(t, 1).Name);
            Assert.Equal(Themes.All[^1].Name, Themes.Next(Themes.All[0], -1).Name);
        }
    }

    public sealed class LyricsTests
    {
        [Test] public void LrcParsesMultipleTimestampsOffsetAndWordTags()
        {
            var doc = new LrcParser().ParseText("[ti:Song]\n[offset:500]\n[00:10.00][00:30.50]<00:10.00>Hello <00:11.00>world\n[00:20.5]Second\n");
            Assert.True(doc.IsSynced);
            Assert.Equal(3, doc.Lines.Count);
            Assert.Near(9.5, doc.Lines[0].Time, 0.001, "offset +500ms shifts earlier");
            Assert.Equal("Hello world", doc.Lines[0].Text);
            Assert.Near(20.0, doc.Lines[1].Time, 0.001);
            Assert.Near(30.0, doc.Lines[2].Time, 0.001);
        }

        [Test] public void LrcWithoutTimestampsIsUnsynced()
        {
            var doc = new LrcParser().ParseText("[ar:X]\nline one\nline two\n");
            Assert.False(doc.IsSynced); Assert.Equal(2, doc.Lines.Count); Assert.Equal(-1, doc.GetActiveIndex(5));
        }

        [Test] public void LrcAcceptsColonFractionAndShortFractions()
        {
            var doc = new LrcParser().ParseText("[01:02:50]a\n[00:05.5]b");
            Assert.Near(5.5, doc.Lines[0].Time, 0.001); Assert.Near(62.5, doc.Lines[1].Time, 0.001);
        }

        [Test] public void ActiveIndexBinarySearch()
        {
            var doc = new LyricsDocument(Enumerable.Range(0, 100).Select(i => new LyricLine(i * 2.0, "l" + i)));
            Assert.Equal(-1, doc.GetActiveIndex(-1)); Assert.Equal(0, doc.GetActiveIndex(0));
            Assert.Equal(0, doc.GetActiveIndex(1.9)); Assert.Equal(1, doc.GetActiveIndex(2));
            Assert.Equal(99, doc.GetActiveIndex(9999));
        }

        [Test] public void SrtStripsTagsAndAcceptsDots()
        {
            var doc = new SrtParser().ParseText("1\n00:00:01.500 --> 00:00:03,000\n<i>Hello</i>\n\n2\n00:00:04,000 --> 00:00:05,000\n{\\an8}World\n");
            Assert.Equal(2, doc.Lines.Count); Assert.Equal("Hello", doc.Lines[0].Text); Assert.Near(1.5, doc.Lines[0].Time, 0.001);
            Assert.Equal("World", doc.Lines[1].Text);
        }

        [Test] public void SrtRemovesYouTubeRollingCaptionDuplicates()
        {
            var srt = "1\n00:00:01,000 --> 00:00:03,000\nline A\n\n2\n00:00:02,000 --> 00:00:04,000\nline A\nline B\n\n3\n00:00:03,000 --> 00:00:05,000\nline B\nline C\n";
            var doc = new SrtParser().ParseText(srt);
            Assert.Equal(new[] { "line A", "line B", "line C" }, doc.Lines.Select(l => l.Text).ToArray());
        }

        [Test] public void ServiceFindsSidecarThenLyricsFolderThenEmbedded()
        {
            using var d = new TempDir();
            var song = d.File("music/a.mp3"); var track = new Track { Path = song, Title = "a" };
            var tags = new FakeTags(); var svc = new LyricsService { Tags = tags };
            Assert.True(svc.Resolve(track) == null);

            tags.EmbeddedLyrics[song] = "[00:01.00]embedded";
            Assert.Equal("embedded", svc.Resolve(track)!.Lines[0].Text);

            d.File("lyrics/a.lrc", "[00:01.00]folder"); svc.LyricsRootPath = Path.Combine(d.Path, "lyrics");
            Assert.Equal("folder", svc.Resolve(track)!.Lines[0].Text);

            d.File("music/a.lrc", "[00:01.00]sidecar");
            Assert.Equal("sidecar", svc.Resolve(track)!.Lines[0].Text);

            d.File("manual.lrc", "[00:01.00]manual"); svc.LyricsOverrides[Path.GetFullPath(song)] = Path.Combine(d.Path, "manual.lrc");
            Assert.Equal("manual", svc.Resolve(track)!.Lines[0].Text);
        }

        [Test] public void LatinEncodedLyricsAreStillReadable()
        {
            using var d = new TempDir();
            var p = Path.Combine(d.Path, "x.lrc");
            File.WriteAllBytes(p, Encoding.Latin1.GetBytes("[00:01.00]caf\u00E9 na\u00EFve"));
            Assert.Equal("caf\u00E9 na\u00EFve", new LrcParser().ParseFile(p).Lines[0].Text);
        }

        [Test] public void PerTrackOffsetShiftsActiveLine()
        {
            using var d = new TempDir();
            var song = d.File("a.mp3"); d.File("a.lrc", "[00:10.00]x");
            var svc = new LyricsService(); var t = new Track { Path = song, Title = "a" };
            svc.LoadForTrack(t);
            Assert.Equal(0, svc.GetActiveIndex(10.0));
            svc.AdjustOffsetForCurrentTrack(+1000);  // lyrics 1s later
            Assert.Equal(-1, svc.GetActiveIndex(10.5)); Assert.Equal(0, svc.GetActiveIndex(11.0));
        }
    }

    public sealed class LyricsIndexTests
    {
        private static LyricsIndex Build()
        {
            var ix = new LyricsIndex(); var p = new LrcParser();
            ix.AddDocument("/a.mp3", p.ParseText("[00:05.00]We found love in a hopeless place\n[00:10.00]Yellow diamonds in the light"));
            ix.AddDocument("/b.mp3", p.ParseText("[00:07.00]Hopeless romantic, always dreaming\n[00:12.00]Another unrelated line here"));
            ix.AddDocument("/c.mp3", p.ParseText("[00:03.00]\u6211\u4EEC\u5728\u7EBF\u6C38\u8FDC\n[00:09.00]\u3053\u3093\u306B\u3061\u306F\u4E16\u754C"));
            return ix;
        }

        [Test] public void FindsSongByRememberedPhraseAndGivesTimestamp()
        {
            var hits = Build().Search("found love hopeless place");
            Assert.Equal("/a.mp3", hits[0].TrackPath); Assert.Near(5.0, hits[0].Time, 0.001);
        }

        [Test] public void RareTermsOutrankCommonOnes()
        {
            var hits = Build().Search("hopeless diamonds");
            Assert.Equal("/a.mp3", hits[0].TrackPath);
        }

        [Test] public void ReturnsOneBestLinePerTrackFirst()
        {
            var hits = Build().Search("hopeless");
            Assert.Equal(2, hits.Select(h => h.TrackPath).Distinct().Count());
        }

        [Test] public void CjkIsSearchableByCharacter()
        {
            var hits = Build().Search("\u4E16\u754C");
            Assert.Equal("/c.mp3", hits[0].TrackPath);
        }

        [Test] public void ApostrophesAndCaseAreIgnored()
        {
            var ix = new LyricsIndex();
            ix.AddDocument("/x", new LrcParser().ParseText("[00:01.00]Don\u2019t Stop Believin"));
            Assert.Equal(1, ix.Search("DONT stop").Count);
        }

        [Test] public void UnsyncedLyricsAreNotIndexedAndEmptyQueryIsEmpty()
        {
            var ix = new LyricsIndex(); ix.AddDocument("/x", new LrcParser().ParseText("just text"));
            Assert.Equal(0, ix.LineCount); Assert.Equal(0, Build().Search("   ").Count);
        }
    }

    public sealed class LibraryTests
    {
        [Test] public void ScansSortsAndCaches()
        {
            using var d = new TempDir();
            d.File("m/B - Beta.mp3"); d.File("m/A - Alpha.flac"); d.File("m/sub/C - Gamma.m4a"); d.File("m/notes.txt");
            var cache = Path.Combine(d.Path, "cache.json");
            var lib = new LibraryService(new FakeTags(), cache);
            lib.Rescan(Path.Combine(d.Path, "m"));
            Assert.Equal(3, lib.Tracks.Count);
            Assert.Equal("Alpha", lib.Tracks[0].Title);
            lib.SetSort(SortMode.Artist); Assert.Equal("A", lib.Tracks[0].Artist);
            Assert.True(File.Exists(cache));

            var lib2 = new LibraryService(null, cache);   // no tag reader: must come entirely from the cache
            Assert.True(lib2.LoadCache(Path.Combine(d.Path, "m")));
            Assert.Equal(3, lib2.Tracks.Count); Assert.Equal("Gamma", lib2.FindByPath(Path.Combine(d.Path, "m", "sub", "C - Gamma.m4a"))!.Title);
        }

        [Test] public void IncrementalRescanOnlyReadsChangedFiles()
        {
            using var d = new TempDir();
            var f = d.File("m/A - One.mp3"); d.File("m/B - Two.mp3");
            var counting = new CountingTags();
            var lib = new LibraryService(counting, Path.Combine(d.Path, "c.json"));
            lib.Rescan(Path.Combine(d.Path, "m")); Assert.Equal(2, counting.Reads);
            lib.Rescan(Path.Combine(d.Path, "m")); Assert.Equal(2, counting.Reads);   // all cached
            File.WriteAllText(f, "changed content"); File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddMinutes(5));
            lib.Rescan(Path.Combine(d.Path, "m")); Assert.Equal(3, counting.Reads);
        }

        private sealed class CountingTags : ITagReader
        {
            public int Reads;
            public TrackInfo? Read(string path) { Reads++; return new TrackInfo { Title = Path.GetFileNameWithoutExtension(path) }; }
            public string? ReadLyrics(string path) => null;
        }

        [Test] public void UnreadableTagsFallBackToFileName()
        {
            using var d = new TempDir(); d.File("m/weird.mp3");
            var lib = new LibraryService(null); lib.Rescan(Path.Combine(d.Path, "m"));
            Assert.Equal("weird", lib.Tracks[0].Title); Assert.Equal("Unknown Artist", lib.Tracks[0].Artist);
        }

        [Test] public void MissingFolderYieldsEmptyLibrary()
        {
            var lib = new LibraryService(null); lib.Rescan("/definitely/not/here");
            Assert.Equal(0, lib.Tracks.Count); Assert.True(lib.SelectedTrack == null);
        }

        [Test] public void FavoritesToggleAndPersist()
        {
            var f = new Favorites(); int changes = 0; f.Changed += () => changes++;
            Assert.True(f.Toggle("/a")); Assert.True(f.Contains("/a")); Assert.False(f.Toggle("/a"));
            Assert.Equal(2, changes);
            f.Toggle("/b"); var g = new Favorites(); g.Load(f.ToList()); Assert.True(g.Contains("/b"));
        }
    }

    public sealed class PlaylistTests
    {
        private static (LibraryService lib, TempDir d) Lib()
        {
            var d = new TempDir();
            d.File("m/A - One.mp3"); d.File("m/B - Two.mp3"); d.File("m/sub/C - Three.mp3");
            var lib = new LibraryService(new FakeTags()); lib.Rescan(Path.Combine(d.Path, "m"));
            return (lib, d);
        }

        [Test] public void CreateRenameDeleteAndRejectDuplicates()
        {
            var pm = new PlaylistManager(); int ch = 0; pm.Changed += () => ch++;
            pm.CreatePlaylist("Chill"); Assert.Throws<ArgumentException>(() => pm.CreatePlaylist("chill"));
            Assert.Throws<ArgumentException>(() => pm.CreatePlaylist("  "));
            pm.Rename("Chill", "Calm"); Assert.True(pm.GetPlaylist("calm") != null);
            Assert.True(pm.DeletePlaylist("Calm")); Assert.False(pm.DeletePlaylist("Calm"));
            Assert.True(ch >= 3);
        }

        [Test] public void AddRemoveMoveAndNoDuplicates()
        {
            var pm = new PlaylistManager(); pm.CreatePlaylist("p");
            foreach (var t in new[] { "/1", "/2", "/3", "/2" }) pm.AddTrackToPlaylist("p", t);
            Assert.Equal(3, pm.GetPlaylist("p")!.TrackPaths.Count);
            pm.MoveTrack("p", 0, 2); Assert.Equal("/1", pm.GetPlaylist("p")!.TrackPaths[2]);
            Assert.True(pm.RemoveTrackFromPlaylist("p", "/3"));
        }

        [Test] public void SurvivesDtoRoundTrip()
        {
            var pm = new PlaylistManager(); pm.CreatePlaylist("p"); pm.AddTrackToPlaylist("p", "/x");
            var pm2 = new PlaylistManager(); pm2.Load(pm.ToDtos());
            Assert.Equal("/x", pm2.GetPlaylist("p")!.TrackPaths[0]);
        }

        [Test] public void ExportsRelativePathsAndImportsThemBack()
        {
            var (lib, d) = Lib(); using var _ = d;
            var paths = lib.Tracks.Select(t => t.Path).ToList();
            var file = Path.Combine(d.Path, "m", "list.m3u8");
            PlaylistManager.ExportM3u8(file, paths, lib);
            var text = File.ReadAllText(file);
            Assert.Contains("#EXTM3U", text); Assert.Contains("#EXTINF:180,A - One", text);
            Assert.False(text.Contains(d.Path), "paths under the playlist folder are relative");

            var pm = new PlaylistManager(); var r = pm.ImportM3u8(file, lib);
            Assert.Equal(3, r.Found); Assert.Equal(0, r.Missing); Assert.Equal("list", r.Playlist.Name);
        }

        [Test] public void ImportsWindowsPathsByFileNameAndCountsMissing()
        {
            var (lib, d) = Lib(); using var _ = d;
            var file = d.File("win.m3u8", "#EXTM3U\r\nC:\\Users\\me\\Music\\A - One.mp3\r\n\\\\server\\x\\B - Two.mp3\r\nD:\\gone\\Nope.mp3\r\n");
            var pm = new PlaylistManager(); var r = pm.ImportM3u8(file, lib);
            Assert.Equal(2, r.Found); Assert.Equal(1, r.Missing);
            var again = pm.ImportM3u8(file, lib); Assert.Equal("win (2)", again.Playlist.Name);
        }
    }

    public sealed class StatsTests
    {
        [Test] public void CountsAPlayAfter30SecondsOnce()
        {
            var clock = new FakeClock(); var s = new ListeningStats(clock);
            s.OnTrackStarted("/a");
            for (int i = 0; i < 25; i++) s.AddListening(1, 200);
            Assert.Equal(0, s.PlayCount("/a"));
            for (int i = 0; i < 10; i++) s.AddListening(1, 200);
            Assert.Equal(1, s.PlayCount("/a"));
            for (int i = 0; i < 100; i++) s.AddListening(1, 200);
            Assert.Equal(1, s.PlayCount("/a"), "only once per play");
            s.OnTrackStarted("/a"); for (int i = 0; i < 31; i++) s.AddListening(1, 200);
            Assert.Equal(2, s.PlayCount("/a"));
        }

        [Test] public void ShortTrackCountsAtHalfLength()
        {
            var s = new ListeningStats(new FakeClock()); s.OnTrackStarted("/s");
            for (int i = 0; i < 5; i++) s.AddListening(1, 20);
            Assert.Equal(0, s.PlayCount("/s")); s.AddListening(1, 20); Assert.Equal(0, s.PlayCount("/s"));
            for (int i = 0; i < 5; i++) s.AddListening(1, 20); Assert.Equal(1, s.PlayCount("/s"));
        }

        [Test] public void LongStallsAreClampedAndDaysAccumulate()
        {
            var clock = new FakeClock(); var s = new ListeningStats(clock);
            s.OnTrackStarted("/a"); s.AddListening(500, 200);
            Assert.Near(5, s.TotalSeconds, 0.001);
            Assert.Near(5, s.LastDays(7)[6], 0.001);
        }

        [Test] public void RankingAndJsonRoundTrip()
        {
            var s = new ListeningStats(new FakeClock());
            foreach (var (p, n) in new[] { ("/a", 1), ("/b", 3), ("/c", 2) })
                for (int k = 0; k < n; k++) { s.OnTrackStarted(p); s.AddListening(5, 20); s.AddListening(5, 20); }
            Assert.Equal(new[] { "/b", "/c", "/a" }, s.MostPlayedPaths(5).ToArray());
            var s2 = new ListeningStats(new FakeClock()); Assert.True(s2.LoadJson(s.ToJson()));
            Assert.Equal(3, s2.PlayCount("/b")); Assert.False(s2.LoadJson("not json"));
        }
    }

    public sealed class PersistenceTests
    {
        [Test] public void AtomicWriteKeepsBackupAndRecoversFromCorruption()
        {
            using var d = new TempDir(); var f = Path.Combine(d.Path, "s.json");
            AtomicFile.WriteAllText(f, "{\"v\":1}"); AtomicFile.WriteAllText(f, "{\"v\":2}");
            Assert.True(File.Exists(f + ".bak")); Assert.False(File.Exists(f + ".tmp"));
            File.WriteAllText(f, "{ corrupt");
            Assert.True(AtomicFile.TryReadWithBackup(f, s => s.TrimEnd().EndsWith("}") && !s.Contains("corrupt"), out var text));
            Assert.Equal("{\"v\":1}", text);
        }

        [Test] public void StateRoundTripsAndToleratesUnknownFields()
        {
            using var d = new TempDir(); var store = new AppStateStore(Path.Combine(d.Path, "state.json"));
            var s = new AppState { Volume = 0.4f, Theme = "Fedora Blue", GridSize = GridSize.Large, EqPreset = "Rock", WindowX = 10 };
            s.Favorites.Add("/f"); s.QueuePaths.Add("/q");
            store.Save(s);
            var back = store.Load()!;
            Assert.Near(0.4, back.Volume, 1e-6); Assert.Equal("Fedora Blue", back.Theme); Assert.Equal(GridSize.Large, back.GridSize);
            Assert.Equal(10, back.WindowX); Assert.Equal("/f", back.Favorites[0]);
        }

        [Test] public void ImportsTheOldWindowsEraStateFile()
        {
            using var d = new TempDir();
            var legacy = d.File("old/state.json", "{\"Volume\":0.7,\"PlaybackSpeed\":1.5,\"IsShuffled\":true,\"RepeatMode\":2,\"MusicRootPath\":\"C:\\\\Music\"," +
                "\"LyricsOffsetMs\":200,\"CurrentTrackPath\":\"C:\\\\Music\\\\x.m4a\",\"PlaybackSeconds\":12.5,\"QueuePaths\":[\"C:\\\\Music\\\\y.m4a\"],\"SomethingNew\":1}");
            var store = new AppStateStore(Path.Combine(d.Path, "new/state.json")) { LegacyFile = legacy };
            var s = store.Load()!;
            Assert.Near(0.7, s.Volume, 1e-6); Assert.Equal(RepeatMode.Playlist, s.RepeatMode); Assert.True(s.IsShuffled);
            Assert.Equal(200, s.LyricsOffsetMs); Assert.Near(12.5, s.PlaybackSeconds, 1e-9);
        }

        [Test] public void MissingOrGarbageStateYieldsNull()
        {
            using var d = new TempDir();
            Assert.True(new AppStateStore(Path.Combine(d.Path, "none.json")).Load() == null);
            var p = d.File("bad.json", "%%%"); Assert.True(new AppStateStore(p).Load() == null);
        }

        [Test] public void PathsFollowPlatformConventions()
        {
            var r = AppPaths.ForRoot("/tmp/mt");
            Assert.Equal("/tmp/mt/state.json", r.StateFile.Replace('\\', '/'));
            if (OperatingSystem.IsLinux())
            {
                var old = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME"); var oldHome = Environment.GetEnvironmentVariable("MUSICTERM_HOME");
                try
                {
                    Environment.SetEnvironmentVariable("MUSICTERM_HOME", null);
                    Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", "/tmp/xdgc");
                    Assert.Equal("/tmp/xdgc/musicterm", AppPaths.Detect().ConfigDir);
                    Environment.SetEnvironmentVariable("MUSICTERM_HOME", "/tmp/portable");
                    Assert.Equal("/tmp/portable", AppPaths.Detect().ConfigDir);
                }
                finally { Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", old); Environment.SetEnvironmentVariable("MUSICTERM_HOME", oldHome); }
            }
        }
    }

    public sealed class DiagnosticsTests
    {
        [Test] public void ParsesProcStatAndComputesCpuDelta()
        {
            var a = ResourceMonitor.ParseProcStat("cpu  100 0 100 800 0 0 0 0 0 0\ncpu0 1 1 1 1")!.Value;
            var b = ResourceMonitor.ParseProcStat("cpu  200 0 200 1600 0 0 0 0 0 0")!.Value;
            Assert.Equal(1000UL, a.Total); Assert.Equal(800UL, a.Idle);
            Assert.Near(20, ResourceMonitor.CpuPercentBetween(a, b)!.Value, 0.01);
            Assert.True(ResourceMonitor.ParseProcStat("garbage") == null);
        }

        [Test] public void ParsesMeminfo() =>
            Assert.Near(25, ResourceMonitor.ParseMeminfoUsedPercent("MemTotal:  8000000 kB\nMemFree: 1 kB\nMemAvailable:  6000000 kB\n")!.Value, 0.01);

        [Test] public void ReadsSysfsBatteryAndAc()
        {
            using var d = new TempDir();
            d.File("BAT0/type", "Battery\n"); d.File("BAT0/capacity", "42\n"); d.File("BAT0/status", "Discharging\n");
            d.File("AC/type", "Mains\n"); d.File("AC/online", "0\n");
            var (pct, ac) = ResourceMonitor.BatteryLinux(d.Path);
            Assert.Equal(42, pct); Assert.Equal(false, ac);
            Assert.True(ResourceMonitor.BatteryLinux("/no/such/dir").Percent == null);
        }

        [Test] public void MonitorSampleDoesNotThrowOnThisMachine()
        {
            var m = new ResourceMonitor(); m.Sample(); var s = m.Sample();
            Assert.True(s.ProcessMemoryMb > 0);
        }

        private static ResourceSample Bat(int pct, bool ac) => new() { BatteryPercent = pct, OnAc = ac };

        [Test] public void GuardianHasHysteresis()
        {
            var g = new Guardian { Mode = BatterySaverMode.Auto };
            g.Apply(Bat(50, false)); Assert.False(g.SaverActive);
            g.Apply(Bat(19, false)); Assert.True(g.SaverActive);
            g.Apply(Bat(22, false)); Assert.True(g.SaverActive, "stays on between 20 and 25");
            g.Apply(Bat(26, false)); Assert.False(g.SaverActive);
            g.Apply(Bat(10, true)); Assert.False(g.SaverActive, "never on AC power");
        }

        [Test] public void GuardianModesOverride()
        {
            var g = new Guardian { Mode = BatterySaverMode.On }; g.Apply(Bat(100, true)); Assert.True(g.SaverActive);
            g.Mode = BatterySaverMode.Off; g.Apply(Bat(5, false)); Assert.False(g.SaverActive);
            g.Mode = BatterySaverMode.Auto; g.Apply(new ResourceSample()); Assert.False(g.SaverActive, "desktop without battery");
        }
    }

    public sealed class CommandTests
    {
        [Test] public void FuzzyMatchesSubsequencesAndRanksPrefixesFirst()
        {
            var r = new CommandRegistry();
            r.Add("a", "Go to Library", "", _ => { }); r.Add("b", "Play / Pause", "", _ => { }); r.Add("c", "Toggle shuffle", "", _ => { });
            Assert.Equal("Go to Library", r.Filter("lib")[0].Label);
            Assert.Equal("Toggle shuffle", r.Filter("tgsh")[0].Label);
            Assert.Equal(0, r.Filter("zzz").Count);
            Assert.Equal(3, r.Filter("").Count);
            Assert.Equal("Play / Pause", r.Filter("play")[0].Label);
        }

        [Test] public void FuzzyScoreRejectsOutOfOrder() => Assert.Equal(-1, CommandRegistry.FuzzyScore("abc", "ca"));
    }

    public sealed class OllamaTests
    {
        private sealed class Handler : HttpMessageHandler
        {
            public string? LastBody; public string? LastPath; public Func<HttpRequestMessage, HttpResponseMessage>? Reply;
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
            {
                LastPath = req.RequestUri!.AbsolutePath;
                LastBody = req.Content == null ? null : await req.Content.ReadAsStringAsync(ct);
                return Reply!(req);
            }
        }

        private static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK) =>
            new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

        [Test] public void NormalizesEndpoints()
        {
            Assert.Equal("http://127.0.0.1:11434", OllamaClient.NormalizeEndpoint("localhost:11434").Replace("localhost", "127.0.0.1"));
            Assert.Equal("http://192.168.1.5:11434", OllamaClient.NormalizeEndpoint("192.168.1.5"));
            Assert.Equal("http://127.0.0.1:11434", OllamaClient.NormalizeEndpoint("0.0.0.0:11434"));
            Assert.Equal("http://10.0.0.2:8080", OllamaClient.NormalizeEndpoint("http://10.0.0.2:8080"));
        }

        [Test] public void ListsModels()
        {
            var h = new Handler { Reply = _ => Json("{\"models\":[{\"name\":\"llama3.2:latest\"},{\"name\":\"qwen2.5:7b\"}]}") };
            using var c = new OllamaClient("http://127.0.0.1:11434", h);
            var m = c.ListModelsAsync().GetAwaiter().GetResult();
            Assert.Equal(2, m.Count); Assert.Equal("/api/tags", h.LastPath);
        }

        private static List<MixCandidate> Cands(int n) =>
            Enumerable.Range(1, n).Select(i => new MixCandidate(i, new Track { Path = "/t" + i, Title = "T" + i, Artist = "Ar" })).ToList();

        [Test] public void MoodDjSendsSchemaAndValidatesAnswer()
        {
            var tracks = Cands(5).Select(c => c.Track).ToList();
            var h = new Handler { Reply = _ => Json("{\"message\":{\"content\":\"{\\\"playlist_name\\\":\\\"Calm\\\",\\\"track_ids\\\":[3,1,99,3,\\\"2\\\"]}\"}}") };
            using var client = new OllamaClient("http://127.0.0.1:11434", h);
            var res = MoodDj.GenerateAsync(client, "m", "calm", tracks, new Favorites(), new ListeningStats(new FakeClock()), 15).GetAwaiter().GetResult();
            Assert.Equal("Calm", res.Name);
            Assert.Equal(new[] { "/t3", "/t1", "/t2" }, res.Tracks.Select(t => t.Path).ToArray());   // 99 unknown, duplicate 3 dropped
            var body = JsonNode.Parse(h.LastBody!)!;
            Assert.Equal("/api/chat", h.LastPath); Assert.Equal(false, body["stream"]!.GetValue<bool>());
            Assert.Equal("object", body["format"]!["type"]!.GetValue<string>());
            Assert.Contains("T3", body["messages"]![1]!["content"]!.GetValue<string>());
        }

        [Test] public void ParseToleratesFencedJsonAndTrimsToWanted()
        {
            var r = MoodDj.ParseResponse("```json\n{\"playlist_name\":\"X\",\"track_ids\":[1,2,3,4]}\n```", Cands(5), 2);
            Assert.Equal(2, r.Tracks.Count);
        }

        [Test] public void EmptyPickIsAnError()
        {
            var h = new Handler { Reply = _ => Json("{\"message\":{\"content\":\"{\\\"playlist_name\\\":\\\"x\\\",\\\"track_ids\\\":[]}\"}}") };
            using var client = new OllamaClient(null, h);
            Assert.Throws<InvalidDataException>(() => MoodDj.GenerateAsync(client, "m", "q", Cands(3).Select(c => c.Track).ToList(),
                new Favorites(), new ListeningStats(new FakeClock())).GetAwaiter().GetResult());
        }

        [Test] public void ServerErrorsSurface()
        {
            var h = new Handler { Reply = _ => Json("{\"error\":\"model not found\"}", HttpStatusCode.NotFound) };
            using var client = new OllamaClient(null, h);
            Assert.Throws<HttpRequestException>(() => client.ChatJsonAsync("m", "s", "u", MoodDj.Schema()).GetAwaiter().GetResult());
        }

        [Test] public void LargeLibrariesAreSampledWithFavoritesFirst()
        {
            var lib = Enumerable.Range(0, 1000).Select(i => new Track { Path = "/p" + i, Title = "t" + i }).ToList();
            var fav = new Favorites(); fav.Toggle("/p999");
            var c = MoodDj.PickCandidates(lib, fav, new ListeningStats(new FakeClock()), new Random(1), 300);
            Assert.Equal(300, c.Count); Assert.True(c.Any(x => x.Track.Path == "/p999"));
            Assert.Equal(300, c.Select(x => x.Id).Distinct().Count());
        }
    }

    public sealed class RemoteTests
    {
        [Test] public void PipeRoundTripAndNoServerIsFalse()
        {
            var name = "mt-test-" + Guid.NewGuid().ToString("N")[..8];
            Assert.False(RemoteControl.TrySend(name, "ping", out _, 150));
            using var server = new RemoteControl(name, cmd => Task.FromResult(cmd == "ping" ? "pong" : "echo:" + cmd));
            server.Start();
            string resp = ""; bool ok = false;
            for (int i = 0; i < 30 && !ok; i++) { ok = RemoteControl.TrySend(name, "ping", out resp, 300); if (!ok) Thread.Sleep(50); }
            Assert.True(ok, "connected"); Assert.Equal("pong", resp);
            Assert.True(RemoteControl.TrySend(name, "next", out resp)); Assert.Equal("echo:next", resp);
        }

        [Test] public void CommandsDriveTheRealPlayer()
        {
            using var h = new Harness("A - One", "B - Two", "C - Three");
            h.Ctx.Audio.Play(h.Ctx.Library.Tracks[0]);
            Assert.Contains("playing", RemoteCommands.Execute(h.Ctx, "status"));
            Assert.Contains("paused", RemoteCommands.Execute(h.Ctx, "play-pause"));
            RemoteCommands.Execute(h.Ctx, "play-pause");
            h.Ctx.Audio.Queue.Enqueue(h.Ctx.Library.Tracks[1]);
            RemoteCommands.Execute(h.Ctx, "next"); Assert.Equal("Three", h.Ctx.Audio.CurrentTrack!.Title);
            Assert.Contains("vol 95%", RemoteCommands.Execute(h.Ctx, "volume-down"));
            Assert.Contains("Sleep in", RemoteCommands.Execute(h.Ctx, "sleep 20"));
            Assert.Contains("unknown", RemoteCommands.Execute(h.Ctx, "bogus"));
            Assert.Equal("pong", RemoteCommands.Execute(h.Ctx, "ping"));
            RemoteCommands.Execute(h.Ctx, "quit"); Assert.True(h.Host.ExitRequested);
        }
    }
}

namespace MusicTerm.Tests
{
    public sealed class PortabilityTests
    {
        [Test] public void ExportedRelativePathsUseForwardSlashes()
        {
            using var d = new TempDir();
            d.File("m/sub/C - Three.mp3");
            var lib = new LibraryService(new FakeTags()); lib.Rescan(Path.Combine(d.Path, "m"));
            var file = Path.Combine(d.Path, "m", "list.m3u8");
            PlaylistManager.ExportM3u8(file, lib.Tracks.Select(t => t.Path), lib);
            Assert.Contains("sub/C - Three.mp3", File.ReadAllText(file));
            Assert.False(File.ReadAllText(file).Contains("\\"), "no backslashes in a relative path");
        }
    }
}

namespace MusicTerm.Tests
{
    public sealed class EnvTests
    {
        [Test] public void OllamaHostEnvironmentVariableIsHonouredUnlessEndpointIsCustom()
        {
            var old = Environment.GetEnvironmentVariable("OLLAMA_HOST");
            try
            {
                Environment.SetEnvironmentVariable("OLLAMA_HOST", "192.168.1.20:11434");
                using (var h = new Harness("A - One")) Assert.Equal("http://192.168.1.20:11434", h.Ctx.AiEndpoint);

                Environment.SetEnvironmentVariable("OLLAMA_HOST", null);
                using (var h = new Harness("A - One")) Assert.Equal("http://127.0.0.1:11434", h.Ctx.AiEndpoint);
            }
            finally { Environment.SetEnvironmentVariable("OLLAMA_HOST", old); }
        }
    }
}
