using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace MusicTerm.Audio.Linux
{
    /// <summary>Where decoded float32 PCM goes. Write blocks until the device accepts the data (that paces playback).</summary>
    public interface IPcmSink : IDisposable
    {
        /// <summary>Write interleaved little-endian float32 samples.</summary>
        void Write(byte[] data, int count);

        /// <summary>Audio written but not yet heard, in frames (used to compute the true playback position).</summary>
        long BufferedFrames { get; }
    }

    public interface IPcmSinkFactory
    {
        string Name { get; }
        IPcmSink Create(int sampleRate, int channels);
    }

    /// <summary>PulseAudio "simple" API. On Fedora this is served by PipeWire (pipewire-pulseaudio), so it works on both.</summary>
    public sealed class PulseSink : IPcmSink
    {
        private const string Lib = "libpulse-simple.so.0";
        private const int PA_STREAM_PLAYBACK = 1;
        private const int PA_SAMPLE_FLOAT32LE = 5;

        [StructLayout(LayoutKind.Sequential)]
        private struct SampleSpec { public int Format; public uint Rate; public byte Channels; }

        [StructLayout(LayoutKind.Sequential)]
        private struct BufferAttr { public uint MaxLength, TLength, PreBuf, MinReq, FragSize; }

        [DllImport(Lib)] private static extern IntPtr pa_simple_new(string? server, string name, int dir, string? dev,
            string streamName, ref SampleSpec ss, IntPtr map, ref BufferAttr attr, out int error);
        [DllImport(Lib)] private static extern int pa_simple_write(IntPtr s, byte[] data, UIntPtr bytes, out int error);
        [DllImport(Lib)] private static extern ulong pa_simple_get_latency(IntPtr s, out int error);
        [DllImport(Lib)] private static extern int pa_simple_drain(IntPtr s, out int error);
        [DllImport(Lib)] private static extern void pa_simple_free(IntPtr s);

        private IntPtr _s;
        private readonly int _rate;
        private readonly int _frameBytes;

        private PulseSink(IntPtr s, int rate, int frameBytes) { _s = s; _rate = rate; _frameBytes = frameBytes; }

        public static PulseSink? TryCreate(int rate, int channels)
        {
            try
            {
                var ss = new SampleSpec { Format = PA_SAMPLE_FLOAT32LE, Rate = (uint)rate, Channels = (byte)channels };
                uint frameBytes = (uint)(4 * channels);
                // ~80 ms target buffer: low latency, so pause/seek feel instant.
                var attr = new BufferAttr
                {
                    MaxLength = uint.MaxValue, TLength = (uint)(rate * 0.08) * frameBytes,
                    PreBuf = uint.MaxValue, MinReq = uint.MaxValue, FragSize = uint.MaxValue
                };
                var s = pa_simple_new(null, "MusicTerm", PA_STREAM_PLAYBACK, null, "Music", ref ss, IntPtr.Zero, ref attr, out _);
                return s == IntPtr.Zero ? null : new PulseSink(s, rate, (int)frameBytes);
            }
            catch (DllNotFoundException) { return null; }
            catch (EntryPointNotFoundException) { return null; }
        }

        public void Write(byte[] data, int count)
        {
            if (_s == IntPtr.Zero) return;
            pa_simple_write(_s, data, (UIntPtr)count, out _);
        }

        public long BufferedFrames
        {
            get
            {
                if (_s == IntPtr.Zero) return 0;
                ulong usec = pa_simple_get_latency(_s, out int err);
                return err != 0 ? 0 : (long)(usec / 1_000_000.0 * _rate);
            }
        }

        public void Dispose()
        {
            var s = Interlocked.Exchange(ref _s, IntPtr.Zero);
            if (s != IntPtr.Zero) pa_simple_free(s);
        }
    }

    public sealed class PulseSinkFactory : IPcmSinkFactory
    {
        public string Name => "PulseAudio / PipeWire";
        public IPcmSink Create(int sampleRate, int channels) =>
            PulseSink.TryCreate(sampleRate, channels) ?? throw new InvalidOperationException(
                "Could not open PulseAudio/PipeWire (libpulse-simple missing or no sound server). On Fedora: sudo dnf install pulseaudio-libs pipewire-pulseaudio");
    }

    /// <summary>Fallback: pipe PCM to pw-cat or aplay. Latency is estimated, since these tools report none.</summary>
    public sealed class ProcessSink : IPcmSink
    {
        private readonly Process _p;
        private readonly Stream _stdin;
        private readonly int _frameBytes;
        private long _bytesWritten;
        private readonly long _startTicks = Stopwatch.GetTimestamp();
        private readonly int _rate;

        private ProcessSink(Process p, int rate, int frameBytes) { _p = p; _stdin = p.StandardInput.BaseStream; _rate = rate; _frameBytes = frameBytes; }

        public static ProcessSink? TryCreate(int rate, int channels)
        {
            foreach (var (exe, args) in new[]
            {
                ("pw-cat", $"--playback --format f32 --rate {rate} --channels {channels} -"),
                ("aplay", $"-q -t raw -f FLOAT_LE -r {rate} -c {channels} -"),
            })
            {
                var path = FfmpegLocator.FindOnPath(exe);
                if (path == null) continue;
                try
                {
                    var psi = new ProcessStartInfo(path, args)
                    { RedirectStandardInput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
                    var p = Process.Start(psi);
                    if (p != null) return new ProcessSink(p, rate, 4 * channels);
                }
                catch { /* try next */ }
            }
            return null;
        }

        public void Write(byte[] data, int count)
        {
            try { _stdin.Write(data, 0, count); _stdin.Flush(); _bytesWritten += count; }
            catch (IOException) { }
        }

        // The pipe blocks us roughly one device-buffer ahead; assume ~150 ms.
        public long BufferedFrames => (long)(_rate * 0.15);

        public void Dispose()
        {
            try { _stdin.Close(); } catch { }
            try { if (!_p.WaitForExit(300)) _p.Kill(true); } catch { }
            _p.Dispose();
        }
    }

    public sealed class ProcessSinkFactory : IPcmSinkFactory
    {
        public string Name => "pw-cat / aplay";
        public IPcmSink Create(int sampleRate, int channels) =>
            ProcessSink.TryCreate(sampleRate, channels) ?? throw new InvalidOperationException("No audio output tool found (pw-cat or aplay).");
    }

    /// <summary>Tries PulseAudio first, then pw-cat/aplay.</summary>
    public sealed class AutoSinkFactory : IPcmSinkFactory
    {
        private string _name = "auto";
        public string Name => _name;

        public IPcmSink Create(int sampleRate, int channels)
        {
            var pulse = PulseSink.TryCreate(sampleRate, channels);
            if (pulse != null) { _name = "PulseAudio / PipeWire"; return pulse; }
            var proc = ProcessSink.TryCreate(sampleRate, channels);
            if (proc != null) { _name = "pw-cat / aplay"; return proc; }
            throw new InvalidOperationException(
                "No audio output available. On Fedora: sudo dnf install pulseaudio-libs pipewire-pulseaudio");
        }
    }
}
