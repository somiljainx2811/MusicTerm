using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace MusicTerm.Audio.Linux
{
    public static class FfmpegLocator
    {
        /// <summary>Order: $MUSICTERM_FFMPEG, then PATH.</summary>
        public static string? Find()
        {
            var env = Environment.GetEnvironmentVariable("MUSICTERM_FFMPEG");
            if (!string.IsNullOrWhiteSpace(env) && File.Exists(env)) return env;
            return FindOnPath(OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg");
        }

        public static string? FindOnPath(string exe)
        {
            var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    var candidate = Path.Combine(dir.Trim(), exe);
                    if (File.Exists(candidate)) return candidate;
                }
                catch { /* bad PATH entry */ }
            }
            return null;
        }
    }

    /// <summary>One ffmpeg process decoding a file to raw float32 PCM on its stdout.</summary>
    public sealed class FfmpegPcmSource : IDisposable
    {
        private readonly Process _proc;
        private readonly StringBuilder _stderr = new();

        public Stream Output { get; private set; } = Stream.Null;
        public int SampleRate { get; }
        public int Channels { get; }

        private FfmpegPcmSource(Process p, int rate, int channels)
        {
            _proc = p; SampleRate = rate; Channels = channels;
        }

        /// <summary>atempo only accepts 0.5..2.0 per instance, so larger/smaller factors are chained.</summary>
        public static string TempoFilter(double speed)
        {
            speed = Math.Clamp(speed, 0.5, 4.0);
            if (Math.Abs(speed - 1.0) < 0.001) return string.Empty;
            var parts = new List<string>();
            while (speed > 2.0) { parts.Add("atempo=2.0"); speed /= 2.0; }
            while (speed < 0.5) { parts.Add("atempo=0.5"); speed /= 0.5; }
            parts.Add("atempo=" + speed.ToString("0.0###", CultureInfo.InvariantCulture));
            return string.Join(",", parts);
        }

        public static IReadOnlyList<string> BuildArguments(string path, TimeSpan from, double speed, int rate, int channels)
        {
            var args = new List<string> { "-hide_banner", "-loglevel", "error", "-nostdin" };
            if (from > TimeSpan.Zero)
            {
                args.Add("-ss");
                args.Add(from.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture));
            }
            args.AddRange(new[] { "-i", path, "-vn", "-sn", "-dn" });
            var tempo = TempoFilter(speed);
            if (tempo.Length > 0) { args.Add("-af"); args.Add(tempo); }
            args.AddRange(new[] { "-f", "f32le", "-acodec", "pcm_f32le", "-ac", channels.ToString(CultureInfo.InvariantCulture),
                                  "-ar", rate.ToString(CultureInfo.InvariantCulture), "pipe:1" });
            return args;
        }

        public static FfmpegPcmSource Start(string ffmpeg, string path, TimeSpan from, double speed, int rate, int channels)
        {
            var psi = new ProcessStartInfo(ffmpeg)
            {
                RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = false,
                UseShellExecute = false, CreateNoWindow = true,
            };
            foreach (var a in BuildArguments(path, from, speed, rate, channels)) psi.ArgumentList.Add(a);

            var p = new Process { StartInfo = psi };
            var src = new FfmpegPcmSource(p, rate, channels);
            p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (src._stderr) { if (src._stderr.Length < 4000) src._stderr.AppendLine(e.Data); } };
            p.Start();
            src.Output = p.StandardOutput.BaseStream;
            p.BeginErrorReadLine();
            return src;
        }

        public string ErrorText { get { lock (_stderr) return _stderr.ToString().Trim(); } }

        public int ExitCodeOrMinusOne
        {
            get { try { return _proc.HasExited ? _proc.ExitCode : -1; } catch { return -1; } }
        }

        public bool WaitForExit(int ms) { try { return _proc.WaitForExit(ms); } catch { return true; } }

        public void Dispose()
        {
            try { if (!_proc.HasExited) _proc.Kill(true); } catch { }
            try { _proc.Dispose(); } catch { }
        }
    }
}
