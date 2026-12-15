using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using MusicTerm.Audio;
using MusicTerm.Audio.Dsp;
using MusicTerm.Audio.Linux;
using MusicTerm.Rendering;

namespace MusicTerm.Tests
{
    public sealed class DspTests
    {
        private static float[] Sine(double freq, int frames, int rate, int channels = 2, double amp = 0.5)
        {
            var b = new float[frames * channels];
            for (int i = 0; i < frames; i++)
            {
                float v = (float)(amp * Math.Sin(2 * Math.PI * freq * i / rate));
                for (int c = 0; c < channels; c++) b[i * channels + c] = v;
            }
            return b;
        }

        private static double Rms(float[] b, int skip)
        {
            double s = 0; int n = 0;
            for (int i = skip; i < b.Length; i++) { s += b[i] * (double)b[i]; n++; }
            return Math.Sqrt(s / n);
        }

        [Test] public void FftFindsSinePeakBin()
        {
            int n = 1024; var re = new float[n]; var im = new float[n];
            for (int i = 0; i < n; i++) re[i] = (float)Math.Sin(2 * Math.PI * 64 * i / n); // exactly bin 64
            Fft.Transform(re, im);
            int best = 0; double bm = 0;
            for (int k = 0; k < n / 2; k++) { double m = Math.Sqrt(re[k] * re[k] + im[k] * im[k]); if (m > bm) { bm = m; best = k; } }
            Assert.Equal(64, best);
        }

        [Test] public void FftRejectsNonPowerOfTwo() =>
            Assert.Throws<ArgumentException>(() => Fft.Transform(new float[100], new float[100]));

        [Test] public void EqualizerBoostsTheTargetBand()
        {
            var eq = new EqualizerFilter();
            var s = new EqSettings("t", 0, 0, 0, 0, 0, 12, 0, 0, 0, 0); // +12 dB at 1 kHz
            eq.Configure(s, 44100, 2);
            var buf = Sine(1000, 44100, 44100, 2, 0.1);
            double before = Rms(buf, 8000);
            eq.Process(buf, 0, buf.Length);
            double gainDb = 20 * Math.Log10(Rms(buf, 8000) / before);
            // preamp pulls the whole curve down by the max boost (12 dB), so net ~0 dB at the boosted band
            Assert.Near(0, gainDb, 1.0, "boosted band net gain");

            var off = Sine(100, 44100, 44100, 2, 0.1);
            var eq2 = new EqualizerFilter(); eq2.Configure(s, 44100, 2);
            double b2 = Rms(off, 8000); eq2.Process(off, 0, off.Length);
            double offDb = 20 * Math.Log10(Rms(off, 8000) / b2);
            Assert.True(offDb < -9, "far-away band is attenuated by the preamp: " + offDb);
        }

        [Test] public void FlatEqualizerIsBypassed()
        {
            var eq = new EqualizerFilter(); eq.Configure(EqPresets.Flat, 44100, 2);
            Assert.True(eq.Bypassed);
            var b = Sine(440, 1000, 44100); var c = (float[])b.Clone();
            eq.Process(b, 0, b.Length);
            for (int i = 0; i < b.Length; i++) Assert.Equal(c[i], b[i]);
        }

        [Test] public void ChainAppliesVolumeAndClamps()
        {
            var ch = new AudioChain { Volume = 0.5f };
            var b = Sine(440, 4096, 44100, 2, 0.8);
            ch.Process(b, 0, b.Length, 2, 44100);   // first buffer ramps from unity
            var b2 = Sine(440, 4096, 44100, 2, 0.8);
            ch.Process(b2, 0, b2.Length, 2, 44100);
            Assert.Near(0.4, Peak(b2), 0.02, "0.8 * 0.5");

            ch.Volume = 1f; ch.FadeGain = 1f;
            var loud = new float[512]; Array.Fill(loud, 5f);
            ch.Process(loud, 0, loud.Length, 2, 44100);
            Assert.True(Peak(loud) <= 1.0001f, "clamped");
        }

        private static float Peak(float[] b) { float m = 0; foreach (var v in b) m = Math.Max(m, Math.Abs(v)); return m; }

        [Test] public void ChainPublishesSpectrumWithPeakAtToneFrequency()
        {
            var ch = new AudioChain();
            var b = Sine(2000, 8192, 44100, 2, 0.9);
            ch.Process(b, 0, b.Length, 2, 44100);
            var f = ch.LatestFrame; Assert.NotNull(f);
            int best = 0; for (int k = 1; k < f!.Spectrum.Length; k++) if (f.Spectrum[k] > f.Spectrum[best]) best = k;
            double hz = best * 44100.0 / AudioChain.FftSize;
            Assert.Near(2000, hz, 60, "peak frequency");
            Assert.Near(0.9, f.Spectrum[best], 0.12, "full-scale-ish sine reads ~amplitude");
            Assert.Near(0.9 / Math.Sqrt(2), f.Rms, 0.03, "rms");
        }

        [Test] public void VisualizerLightsTheRightBand()
        {
            var ch = new AudioChain();
            var b = Sine(1000, 8192, 44100, 2, 0.8);
            ch.Process(b, 0, b.Length, 2, 44100);
            var vis = new SpectrumVisualizer(20);
            for (int i = 0; i < 6; i++) vis.Update(ch.LatestFrame!);
            int top = 0; for (int i = 1; i < vis.Bands; i++) if (vis.Levels[i] > vis.Levels[top]) top = i;
            var (lo, hi) = vis.BandRange(top);
            Assert.True(lo <= 1100 && hi >= 900, $"band {top} covers {lo:0}-{hi:0} Hz");
            for (int i = 0; i < 40; i++) vis.Decay();
            Assert.Near(0, vis.Levels[top], 0.01, "decays to silence");
        }

        [Test] public void VisualizerDrawsBlocksIntoCanvas()
        {
            var vis = new SpectrumVisualizer(8);
            Array.Fill(vis.Levels, 1f);
            var cv = new Canvas(new ScreenBuffer(20, 4));
            vis.Draw(cv, 0, 0, 16, 2);
            Assert.Contains("\u2588", cv.Buffer.GetText());
        }

        [Test] public void TempoFilterChainsBeyondTwo()
        {
            Assert.Equal("", FfmpegPcmSource.TempoFilter(1.0));
            Assert.Equal("atempo=1.5", FfmpegPcmSource.TempoFilter(1.5));
            Assert.Equal("atempo=2.0,atempo=1.5", FfmpegPcmSource.TempoFilter(3.0));
            Assert.Equal("atempo=2.0,atempo=2.0", FfmpegPcmSource.TempoFilter(4.0));
            Assert.Equal("atempo=0.5", FfmpegPcmSource.TempoFilter(0.5));
        }

        [Test] public void SleepTimerFadesAndExpires()
        {
            var clock = new FakeClock();
            var t = new SleepTimer(clock) { FadeDuration = TimeSpan.FromSeconds(10) };
            t.StartMinutes(1);
            Assert.Equal(1f, t.FadeGain());
            clock.Advance(TimeSpan.FromSeconds(55));
            Assert.Near(0.5, t.FadeGain(), 0.01);
            Assert.False(t.TakeExpired());
            clock.Advance(TimeSpan.FromSeconds(6));
            Assert.True(t.TakeExpired()); Assert.False(t.TakeExpired()); Assert.False(t.IsActive);
        }

        [Test] public void SleepTimerCyclesThroughPresets()
        {
            var t = new SleepTimer(new FakeClock());
            var seen = new List<string>();
            for (int i = 0; i < 6; i++) seen.Add(t.Cycle());
            Assert.Contains("15", seen[0]); Assert.Contains("30", seen[1]); Assert.Contains("45", seen[2]);
            Assert.Contains("60", seen[3] + ":" + "60"); Assert.Contains("after this track", seen[4]); Assert.Contains("off", seen[5]);
        }
    }

    public sealed class FakeClock : MusicTerm.Platform.IClock
    {
        public DateTime UtcNow { get; private set; } = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        public void Advance(TimeSpan t) => UtcNow += t;
    }

    /// <summary>Sink that accepts everything instantly and counts bytes.</summary>
    public sealed class CountingSink : IPcmSink, IPcmSinkFactory
    {
        public long Bytes;
        public string Name => "counting";
        public long BufferedFrames => 0;
        public void Write(byte[] data, int count) => Interlocked.Add(ref Bytes, count);
        public IPcmSink Create(int sampleRate, int channels) => this;
        public void Dispose() { }
    }

    public sealed class FfmpegBackendTests
    {
        private static string? Ffmpeg => FfmpegLocator.Find();

        private static string MakeTone(TempDir d, double seconds, string ext = "wav")
        {
            var path = Path.Combine(d.Path, "tone." + ext);
            var psi = new ProcessStartInfo(Ffmpeg!) { UseShellExecute = false, RedirectStandardError = true };
            foreach (var a in new[] { "-y", "-loglevel", "error", "-f", "lavfi", "-i", $"sine=frequency=440:duration={seconds}", path }) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!; p.WaitForExit();
            return path;
        }

        private static bool WaitFor(Func<bool> cond, int ms) { var sw = Stopwatch.StartNew(); while (sw.ElapsedMilliseconds < ms) { if (cond()) return true; Thread.Sleep(10); } return false; }

        [Test] public void PlaysAFileToTheEndAndReportsIt()
        {
            if (Ffmpeg == null) return;
            using var d = new TempDir(); var f = MakeTone(d, 2.0);
            var sink = new CountingSink();
            using var be = new FfmpegPlaybackBackend(Ffmpeg, sink) { Chain = new AudioChain() };
            be.Open(f, TimeSpan.Zero, true, 1.0, TimeSpan.FromSeconds(2));
            Assert.True(WaitFor(be.TakeEnded, 8000), "ended flag");
            double seconds = sink.Bytes / 8.0 / 44100;
            Assert.Near(2.0, seconds, 0.15, "decoded duration");
        }

        [Test] public void SeekStartsLaterAndSpeedShortensOutput()
        {
            if (Ffmpeg == null) return;
            using var d = new TempDir(); var f = MakeTone(d, 4.0);
            var sink = new CountingSink();
            using var be = new FfmpegPlaybackBackend(Ffmpeg, sink) { Chain = new AudioChain() };
            be.Open(f, TimeSpan.FromSeconds(2), true, 1.0, TimeSpan.FromSeconds(4));
            Assert.True(WaitFor(be.TakeEnded, 8000));
            Assert.Near(2.0, sink.Bytes / 8.0 / 44100, 0.15, "started at 2s of 4s");

            Interlocked.Exchange(ref sink.Bytes, 0);
            be.Open(f, TimeSpan.Zero, true, 2.0, TimeSpan.FromSeconds(4));
            Assert.True(WaitFor(be.TakeEnded, 8000));
            Assert.Near(2.0, sink.Bytes / 8.0 / 44100, 0.2, "2x speed halves output length");
        }

        [Test] public void PausedOpenDoesNotPlayUntilPlay()
        {
            if (Ffmpeg == null) return;
            using var d = new TempDir(); var f = MakeTone(d, 1.0);
            var sink = new CountingSink();
            using var be = new FfmpegPlaybackBackend(Ffmpeg, sink) { Chain = new AudioChain() };
            be.Open(f, TimeSpan.FromSeconds(0.5), false, 1.0, TimeSpan.FromSeconds(1));
            Thread.Sleep(300);
            Assert.Equal(0L, sink.Bytes); Assert.False(be.IsPlaying);
            Assert.Near(0.5, be.Position.TotalSeconds, 0.01);
            be.Seek(TimeSpan.FromSeconds(0.25));
            Assert.Near(0.25, be.Position.TotalSeconds, 0.01);
            be.Play();
            Assert.True(WaitFor(be.TakeEnded, 5000));
            Assert.Near(0.75, sink.Bytes / 8.0 / 44100, 0.1);
        }

        [Test] public void CorruptFileReportsFailureNotEnd()
        {
            if (Ffmpeg == null) return;
            using var d = new TempDir(); var f = d.File("bad.mp3", "this is not audio at all");
            using var be = new FfmpegPlaybackBackend(Ffmpeg, new CountingSink()) { Chain = new AudioChain() };
            be.Open(f, TimeSpan.Zero, true, 1.0, TimeSpan.Zero);
            Assert.True(WaitFor(be.TakeFailed, 8000), "failure flag");
            Assert.NotNull(be.LastError);
        }

        [Test] public void MissingFileThrows()
        {
            using var be = new FfmpegPlaybackBackend("ffmpeg", new CountingSink()) { Chain = new AudioChain() };
            Assert.Throws<FileNotFoundException>(() => be.Open("/nope/none.mp3", TimeSpan.Zero, true, 1, TimeSpan.Zero));
        }
    }
}

namespace MusicTerm.Tests
{
    public sealed class MiscCoreTests
    {
        [Test] public void KeyCharsMapsTypedCharacters()
        {
            Assert.Equal(ConsoleKey.Q, MusicTerm.Input.KeyChars.FromChar('q').Key);
            Assert.Equal(ConsoleKey.Q, MusicTerm.Input.KeyChars.FromChar('Q').Key);
            Assert.True((MusicTerm.Input.KeyChars.FromChar('Q').Modifiers & ConsoleModifiers.Shift) != 0);
            Assert.Equal(ConsoleKey.Oem2, MusicTerm.Input.KeyChars.FromChar('/').Key);
            Assert.Equal(ConsoleKey.D5, MusicTerm.Input.KeyChars.FromChar('5').Key);
            Assert.Equal('\u00E4', MusicTerm.Input.KeyChars.FromChar('\u00E4').KeyChar);
        }

        [Test] public void UnavailableBackendExplainsInsteadOfCrashing()
        {
            using var h = new Harness("A - One");
            var ctx = new MusicTerm.Core.MusicTermContext(new MusicTerm.Core.MusicTermOptions
            {
                Paths = MusicTerm.Platform.AppPaths.ForRoot(Path.Combine(h.Dir.Path, "cfg2")),
                Backend = new UnavailableBackend(BackendFactory.FfmpegHelp), Tags = h.Tags, BackgroundWork = false, EnableRemoteControl = false,
            });
            ctx.SetMusicFolder(h.Music); ctx.Tick();
            ctx.Audio.Play(ctx.Library.Tracks[0]); ctx.Tick();
            Assert.Contains("ffmpeg was not found", ctx.Screen.GetText());
            Assert.False(ctx.Audio.IsPlaying); ctx.Dispose();
        }
    }
}

namespace MusicTerm.Tests
{
    public sealed class CliTests
    {
        [Test] public void ParsesCommandsAndOptions()
        {
            Assert.Equal("play-pause", MusicTerm.Input.CliArgs.Parse(new[] { "--play-pause" }).Command);
            Assert.Equal("sleep 30", MusicTerm.Input.CliArgs.Parse(new[] { "--sleep", "30" }).Command);
            Assert.Equal("sleep", MusicTerm.Input.CliArgs.Parse(new[] { "--sleep", "0" }).Command);
            Assert.Equal("/x", MusicTerm.Input.CliArgs.Parse(new[] { "--data-dir", "/x" }).DataDir);
            Assert.Equal("/y", MusicTerm.Input.CliArgs.Parse(new[] { "--data-dir=/y" }).DataDir);
            Assert.True(MusicTerm.Input.CliArgs.Parse(new[] { "--help" }).Help);
            Assert.True(MusicTerm.Input.CliArgs.Parse(new string[0]).Command == null);
        }

        [Test] public void RejectsUnknownAndIncompleteOptions()
        {
            Assert.Contains("Unknown option", MusicTerm.Input.CliArgs.Parse(new[] { "--bogus" }).Error!);
            Assert.NotNull(MusicTerm.Input.CliArgs.Parse(new[] { "--sleep" }).Error);
            Assert.NotNull(MusicTerm.Input.CliArgs.Parse(new[] { "--data-dir" }).Error);
            Assert.True(MusicTerm.Input.CliArgs.Parse(new[] { "--ping" }).Error != null, "ping is internal");
        }

        [Test] public void PortableInstancesGetTheirOwnPipe()
        {
            var a = MusicTerm.Input.CliArgs.Parse(new string[0]).PipeName;
            var b = MusicTerm.Input.CliArgs.Parse(new[] { "--data-dir", "/tmp/one" }).PipeName;
            var c = MusicTerm.Input.CliArgs.Parse(new[] { "--data-dir", "/tmp/two" }).PipeName;
            Assert.False(a == b); Assert.False(b == c);
        }
    }
}

namespace MusicTerm.Tests
{
    public sealed class StatsUiHelpers
    {
        [Test] public void SparklineScalesAndFormats()
        {
            Assert.Equal(3, MusicTerm.UI.StatsMode.Spark(new double[] { 0, 5, 10 }).Length);
            Assert.Equal("\u2581\u2581", MusicTerm.UI.StatsMode.Spark(new double[] { 0, 0 }));
            Assert.Equal("\u2588", MusicTerm.UI.StatsMode.Spark(new double[] { 100 }, 100));
            Assert.True(MusicTerm.UI.StatsMode.Spark(new double[] { 10 }, 100) != "\u2588", "absolute scale");
            Assert.Equal("1h 05m", MusicTerm.UI.StatsMode.FormatDuration(3900));
            Assert.Equal("2m 05s", MusicTerm.UI.StatsMode.FormatDuration(125));
            Assert.Equal("7s", MusicTerm.UI.StatsMode.FormatDuration(7));
        }
    }
}
