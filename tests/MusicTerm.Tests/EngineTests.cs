using System;
using System.Linq;
using MusicTerm.Audio;
using MusicTerm.Library;

namespace MusicTerm.Tests
{
    public sealed class EngineTests
    {
        private static Track T(string n) => new() { Path = "/m/" + n + ".mp3", Title = n, Duration = TimeSpan.FromSeconds(100) };

        private static (AudioEngine e, FakeBackend b, FakeClock c) Make()
        {
            var b = new FakeBackend(); var c = new FakeClock();
            return (new AudioEngine(b, c, new Random(7)), b, c);
        }

        [Test] public void PlayStartsTrackAndRaisesEvent()
        {
            var (e, b, _) = Make(); Track? seen = null; e.TrackChanged += t => seen = t;
            e.Play(T("a"));
            Assert.True(e.IsPlaying); Assert.Equal("a", seen!.Title); Assert.Equal("/m/a.mp3", b.Path);
        }

        [Test] public void EndOfTrackAdvancesThroughQueue()
        {
            var (e, b, _) = Make();
            e.Play(T("a")); e.Queue.Enqueue(T("b")); e.Queue.Enqueue(T("c"));
            b.Ended = true; e.Tick(); Assert.Equal("b", e.CurrentTrack!.Title);
            b.Ended = true; e.Tick(); Assert.Equal("c", e.CurrentTrack!.Title);
            b.Ended = true; e.Tick();
            Assert.Equal("c", e.CurrentTrack!.Title, "stays loaded");
            Assert.False(e.IsPlaying, "but stops at the end");
            Assert.Equal(TimeSpan.Zero, e.Position);
        }

        [Test] public void RepeatTrackReplays()
        {
            var (e, b, _) = Make(); e.Play(T("a")); e.RepeatMode = RepeatMode.Track;
            b.Ended = true; e.Tick(); Assert.Equal(2, b.Opened.Count(p => p.EndsWith("a.mp3"))); Assert.True(e.IsPlaying);
        }

        [Test] public void RepeatPlaylistRefillsAndCycles()
        {
            var (e, b, _) = Make();
            e.PlayList(new[] { T("a"), T("b") }, shuffle: false);
            e.RepeatMode = RepeatMode.Playlist;
            b.Ended = true; e.Tick(); Assert.Equal("b", e.CurrentTrack!.Title);
            b.Ended = true; e.Tick(); Assert.True(e.IsPlaying, "wrapped around");
            Assert.True(e.CurrentTrack!.Title is "a" or "b");
        }

        [Test] public void PreviousRestartsThenGoesBackThroughHistory()
        {
            var (e, b, _) = Make();
            e.Play(T("a")); e.Play(T("b")); e.Play(T("c"));
            b.Position = TimeSpan.FromSeconds(10); e.PlayPrevious();
            Assert.Equal("c", e.CurrentTrack!.Title); Assert.Equal(TimeSpan.Zero, b.Position);
            e.PlayPrevious(); Assert.Equal("b", e.CurrentTrack!.Title);
            e.PlayPrevious(); Assert.Equal("a", e.CurrentTrack!.Title);
        }

        [Test] public void ShuffleDrawsFromQueueWithoutReorderingIt()
        {
            var (e, _, _) = Make(); e.IsShuffled = true;
            foreach (var n in "abcdef") e.Queue.Enqueue(T(n.ToString()));
            e.PlayNextFromQueue();
            Assert.Equal(5, e.Queue.Count);
            var all = e.Queue.Snapshot().Select(t => t.Title).Append(e.CurrentTrack!.Title).OrderBy(x => x).ToArray();
            Assert.Equal(new[] { "a", "b", "c", "d", "e", "f" }, all);
        }

        [Test] public void MissingFileSurfacesErrorWithoutCrashing()
        {
            var (e, _, _) = Make(); string? err = null; e.Error += m => err = m;
            e.Play(new Track { Path = "/m/missing.mp3", Title = "gone" });
            Assert.False(e.IsPlaying); Assert.Contains("not found", err!);
            Assert.Equal("gone", e.CurrentTrack!.Title);
        }

        [Test] public void DecodeFailureSkipsToNextOrStops()
        {
            var (e, b, _) = Make(); e.Play(T("a")); e.Queue.Enqueue(T("b"));
            b.Failed = true; b.LastError = "bad"; e.Tick(); Assert.Equal("b", e.CurrentTrack!.Title);
            b.Failed = true; e.Tick(); Assert.False(e.IsPlaying);
        }

        [Test] public void SeekAndSpeedAreClamped()
        {
            var (e, b, _) = Make(); e.Play(T("a"));
            e.SeekToSeconds(9999); Assert.Equal(100.0, b.Position.TotalSeconds, "clamped to duration");
            e.SeekToSeconds(-5); Assert.Equal(0.0, b.Position.TotalSeconds);
            e.SetPlaybackSpeed(10); Assert.Equal(4.0, e.PlaybackSpeed); Assert.Equal(4.0, b.Speed);
            e.SetPlaybackSpeed(0.01); Assert.Equal(0.5, e.PlaybackSpeed);
            e.Volume = 3; Assert.Equal(1f, e.Volume); Assert.Equal(1f, e.Chain.Volume);
        }

        [Test] public void SleepTimerPausesAndRestoresGain()
        {
            var (e, _, c) = Make(); string? note = null; e.Notice += m => note = m;
            e.Play(T("a")); e.Sleep.FadeDuration = TimeSpan.FromSeconds(10); e.Sleep.StartMinutes(1);
            c.Advance(TimeSpan.FromSeconds(55)); e.Tick();
            Assert.Near(0.5, e.Chain.FadeGain, 0.02); Assert.True(e.IsPlaying);
            c.Advance(TimeSpan.FromSeconds(10)); e.Tick();
            Assert.False(e.IsPlaying); Assert.Equal(1f, e.Chain.FadeGain); Assert.Contains("Sleep", note!);
        }

        [Test] public void SleepAfterTrackStopsInsteadOfAdvancing()
        {
            var (e, b, _) = Make(); e.Play(T("a")); e.Queue.Enqueue(T("b")); e.Sleep.StartAfterTrack();
            b.Ended = true; e.Tick();
            Assert.Equal("a", e.CurrentTrack!.Title); Assert.False(e.IsPlaying); Assert.False(e.Sleep.IsActive); Assert.Equal(1, e.Queue.Count);
        }

        [Test] public void PlayListPlaysFirstAndQueuesTheRest()
        {
            var (e, _, _) = Make(); e.Queue.Enqueue(T("stale"));
            e.PlayList(new[] { T("a"), T("b"), T("c") }, false);
            Assert.Equal("a", e.CurrentTrack!.Title); Assert.Equal(new[] { "b", "c" }, e.Queue.Snapshot().Select(t => t.Title).ToArray());
        }

        [Test] public void PlayAtStartsAtOffsetAndTogglePlayPauseWorks()
        {
            var (e, b, _) = Make(); e.PlayAt(T("a"), TimeSpan.FromSeconds(42));
            Assert.Equal(42.0, b.Position.TotalSeconds);
            e.TogglePlayPause(); Assert.False(e.IsPlaying); e.TogglePlayPause(); Assert.True(e.IsPlaying);
        }

        [Test] public void QueueMoveInsertRemove()
        {
            var q = new PlaybackQueue(); foreach (var n in "abc") q.Enqueue(T(n.ToString()));
            q.Move(0, 5); Assert.Equal(new[] { "b", "c", "a" }, q.Snapshot().Select(t => t.Title).ToArray());
            q.InsertAt(0, T("z")); q.RemoveAt(1); Assert.Equal("z", q.Dequeue()!.Title); Assert.Equal("c", q.Dequeue()!.Title);
        }
    }
}
