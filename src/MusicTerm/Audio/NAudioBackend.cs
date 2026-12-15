using System;
using System.IO;
using System.Threading;
using MusicTerm.Audio;
using MusicTerm.Audio.Dsp;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace MusicTerm.Platform
{
    /// <summary>
    /// Windows playback: Media Foundation / AudioFileReader decode, WaveOut output (the pipeline the original MusicTerm used),
    /// with equalizer, analysis and volume done by the shared <see cref="AudioChain"/> so it behaves like the Linux backend.
    /// Playback speed uses the resampler (it changes pitch, as before); the Linux backend preserves pitch instead.
    /// </summary>
    public sealed class NAudioBackend : IPlaybackBackend
    {
        private WaveOutEvent? _out;
        private WaveStream? _reader;
        private double _speed = 1.0;
        private int _ended, _failed;

        public string Name => "NAudio (WaveOut)";
        public AudioChain Chain { get; set; } = new();
        public bool IsOpen => _reader != null;
        public bool IsPlaying => _out != null && _out.PlaybackState == NAudio.Wave.PlaybackState.Playing;
        public string? LastError { get; private set; }

        public TimeSpan Position
        {
            get { try { return _reader?.CurrentTime ?? TimeSpan.Zero; } catch { return TimeSpan.Zero; } }
        }

        public TimeSpan Duration
        {
            get { try { return _reader?.TotalTime ?? TimeSpan.Zero; } catch { return TimeSpan.Zero; } }
        }

        public void Open(string path, TimeSpan start, bool autoPlay, double speed, TimeSpan durationHint)
        {
            Close();
            _speed = speed; LastError = null;
            Interlocked.Exchange(ref _ended, 0); Interlocked.Exchange(ref _failed, 0);
            try
            {
                _reader = CreateReader(path);
                var total = _reader.TotalTime;
                if (start < TimeSpan.Zero) start = TimeSpan.Zero;
                if (total > TimeSpan.Zero && start > total) start = total;
                _reader.CurrentTime = start;
                BuildOutput();
                if (autoPlay) _out!.Play();
            }
            catch
            {
                Close();
                throw;
            }
        }

        private static WaveStream CreateReader(string path)
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext is ".mp3" or ".wav" or ".aif" or ".aiff") return new AudioFileReader(path);
            return new MediaFoundationReader(path); // m4a / aac / wma / flac ... on Windows
        }

        private void BuildOutput()
        {
            ISampleProvider source = _reader!.ToSampleProvider();
            if (Math.Abs(_speed - 1.0) > 1e-6)
            {
                int target = (int)Math.Clamp(source.WaveFormat.SampleRate * _speed, 8000, 192000);
                source = new WdlResamplingSampleProvider(source, target);
            }
            _out = new WaveOutEvent();
            _out.PlaybackStopped += OnStopped;
            _out.Init(new ChainProvider(source, Chain));
        }

        private void DisposeOutput()
        {
            var o = _out; _out = null;
            if (o == null) return;
            o.PlaybackStopped -= OnStopped;
            try { o.Stop(); } catch { }
            o.Dispose();
        }

        private void OnStopped(object? sender, StoppedEventArgs e)
        {
            if (e.Exception != null) { LastError = e.Exception.Message; Interlocked.Exchange(ref _failed, 1); }
            else Interlocked.Exchange(ref _ended, 1);
        }

        public void Play() => _out?.Play();
        public void Pause() => _out?.Pause();

        public void Seek(TimeSpan position)
        {
            if (_reader == null) return;
            var total = _reader.TotalTime;
            if (position < TimeSpan.Zero) position = TimeSpan.Zero;
            if (total > TimeSpan.Zero && position > total) position = total;
            _reader.CurrentTime = position;
        }

        public void SetSpeed(double speed)
        {
            if (_reader == null || Math.Abs(speed - _speed) < 1e-9) { _speed = speed; return; }
            bool wasPlaying = IsPlaying;
            var pos = Position;
            DisposeOutput();
            _speed = speed;
            _reader.CurrentTime = pos;
            BuildOutput();
            if (wasPlaying) _out!.Play();
        }

        public void Close()
        {
            DisposeOutput();
            _reader?.Dispose();
            _reader = null;
        }

        public bool TakeEnded() => Interlocked.Exchange(ref _ended, 0) == 1;
        public bool TakeFailed() => Interlocked.Exchange(ref _failed, 0) == 1;
        public void Dispose() => Close();

        /// <summary>Runs every buffer through the shared audio chain (EQ, analysis, volume).</summary>
        private sealed class ChainProvider : ISampleProvider
        {
            private readonly ISampleProvider _src;
            private readonly AudioChain _chain;
            public ChainProvider(ISampleProvider src, AudioChain chain) { _src = src; _chain = chain; }
            public WaveFormat WaveFormat => _src.WaveFormat;

            public int Read(float[] buffer, int offset, int count)
            {
                int n = _src.Read(buffer, offset, count);
                if (n > 0) _chain.Process(buffer, offset, n, WaveFormat.Channels, WaveFormat.SampleRate);
                return n;
            }
        }
    }
}
