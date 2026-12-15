using System;
using System.IO;
using System.Threading;

namespace MusicTerm.Audio.Linux
{
    /// <summary>
    /// Playback for Linux (and a fallback anywhere ffmpeg is installed): ffmpeg decodes to PCM, the shared
    /// <see cref="Dsp.AudioChain"/> processes it, and an <see cref="IPcmSink"/> plays it.
    /// Seek and speed changes restart ffmpeg at the new position (fast with -ss); pause just stops feeding the sink.
    /// Speed uses ffmpeg's atempo, so pitch is preserved.
    /// </summary>
    public sealed class FfmpegPlaybackBackend : IPlaybackBackend
    {
        private const int Rate = 44100, Channels = 2, FrameBytes = 4 * Channels;
        private const int ChunkFrames = 2048;

        private readonly string _ffmpeg;
        private readonly IPcmSinkFactory _sinkFactory;
        private readonly object _gate = new();

        private string? _path;
        private IPcmSink? _sink;
        private Pipeline? _pipe;
        private TimeSpan _basePos;
        private TimeSpan _duration;
        private double _speed = 1.0;
        private bool _playing;
        private bool _open;
        private int _ended, _failed;
        private TimeSpan _lastPosition;

        public FfmpegPlaybackBackend(string ffmpegPath, IPcmSinkFactory sinkFactory)
        {
            _ffmpeg = ffmpegPath;
            _sinkFactory = sinkFactory;
        }

        public string Name => $"ffmpeg + {_sinkFactory.Name}";
        public Dsp.AudioChain Chain { get; set; } = new();
        public bool IsOpen => _open;
        public bool IsPlaying { get { lock (_gate) return _open && _playing; } }
        public TimeSpan Duration => _duration;
        public string? LastError { get; private set; }

        public TimeSpan Position
        {
            get
            {
                lock (_gate)
                {
                    if (!_open) return TimeSpan.Zero;
                    TimeSpan pos;
                    if (_pipe == null) pos = _basePos;
                    else
                    {
                        long heard = Math.Max(0, _pipe.FramesWritten - (_sink?.BufferedFrames ?? 0));
                        pos = _pipe.StartPos + TimeSpan.FromSeconds(heard / (double)Rate * _speed);
                    }
                    if (_duration > TimeSpan.Zero && pos > _duration) pos = _duration;
                    // never run backwards between seeks (latency estimates jitter)
                    if (_pipe != null && pos < _lastPosition && _lastPosition - pos < TimeSpan.FromSeconds(1)) pos = _lastPosition;
                    _lastPosition = pos;
                    return pos;
                }
            }
        }

        public void Open(string path, TimeSpan start, bool autoPlay, double speed, TimeSpan durationHint)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("File not found: " + path);
            lock (_gate)
            {
                StopPipelineLocked();
                _path = path; _basePos = start < TimeSpan.Zero ? TimeSpan.Zero : start; _lastPosition = _basePos;
                _duration = durationHint; _speed = speed;
                _open = true; _playing = autoPlay;
                Interlocked.Exchange(ref _ended, 0); Interlocked.Exchange(ref _failed, 0);
                LastError = null;
                EnsureSinkLocked();
                if (autoPlay) StartPipelineLocked(_basePos);
            }
        }

        private void EnsureSinkLocked()
        {
            if (_sink != null) return;
            _sink = _sinkFactory.Create(Rate, Channels);
        }

        public void Play()
        {
            lock (_gate)
            {
                if (!_open) return;
                _playing = true;
                if (_pipe == null) StartPipelineLocked(_basePos);
                else _pipe.Resume();
            }
        }

        public void Pause()
        {
            lock (_gate)
            {
                if (!_open) return;
                _playing = false;
                _pipe?.Pause();
            }
        }

        public void Seek(TimeSpan position)
        {
            lock (_gate)
            {
                if (!_open) return;
                _basePos = position < TimeSpan.Zero ? TimeSpan.Zero : position;
                _lastPosition = _basePos;
                StopPipelineLocked();
                // Paused seeks are lazy: the process starts when playback resumes.
                if (_playing) StartPipelineLocked(_basePos);
            }
        }

        public void SetSpeed(double speed)
        {
            lock (_gate)
            {
                if (Math.Abs(speed - _speed) < 1e-9) return;
                var pos = _open && _pipe != null ? PositionNoLock() : _basePos;
                _speed = speed;
                if (!_open) return;
                _basePos = pos; _lastPosition = pos;
                StopPipelineLocked();
                if (_playing) StartPipelineLocked(_basePos);
            }
        }

        private TimeSpan PositionNoLock()
        {
            if (_pipe == null) return _basePos;
            long heard = Math.Max(0, _pipe.FramesWritten - (_sink?.BufferedFrames ?? 0));
            return _pipe.StartPos + TimeSpan.FromSeconds(heard / (double)Rate * _speed);
        }

        public void Close()
        {
            lock (_gate)
            {
                StopPipelineLocked();
                _sink?.Dispose(); _sink = null;
                _open = false; _playing = false; _path = null;
            }
        }

        public bool TakeEnded() => Interlocked.Exchange(ref _ended, 0) == 1;
        public bool TakeFailed() => Interlocked.Exchange(ref _failed, 0) == 1;

        public void Dispose() => Close();

        private void StartPipelineLocked(TimeSpan from)
        {
            if (_path == null || _sink == null) return;
            var src = FfmpegPcmSource.Start(_ffmpeg, _path, from, _speed, Rate, Channels);
            var pipe = new Pipeline(this, src, _sink, from, Chain);
            _pipe = pipe;
            pipe.Start();
        }

        private void StopPipelineLocked()
        {
            var p = _pipe;
            _pipe = null;
            p?.Stop();
        }

        private void OnPipelineFinished(Pipeline p, bool failed, string? error)
        {
            lock (_gate)
            {
                if (!ReferenceEquals(_pipe, p)) return; // superseded by a seek
                if (failed) { LastError = error; Interlocked.Exchange(ref _failed, 1); }
                else Interlocked.Exchange(ref _ended, 1);
                _playing = false;
            }
        }

        /// <summary>One decode+output run, from a start position until EOF or Stop().</summary>
        private sealed class Pipeline
        {
            private readonly FfmpegPlaybackBackend _owner;
            private readonly FfmpegPcmSource _src;
            private readonly IPcmSink _sink;
            private readonly Dsp.AudioChain _chain;
            private readonly Thread _thread;
            private readonly ManualResetEventSlim _go = new(true);
            private volatile bool _stop;
            private long _frames;

            public TimeSpan StartPos { get; }
            public long FramesWritten => Interlocked.Read(ref _frames);

            public Pipeline(FfmpegPlaybackBackend owner, FfmpegPcmSource src, IPcmSink sink, TimeSpan start, Dsp.AudioChain chain)
            {
                _owner = owner; _src = src; _sink = sink; StartPos = start; _chain = chain;
                _thread = new Thread(Run) { IsBackground = true, Name = "MusicTerm audio" };
            }

            public void Start() => _thread.Start();
            public void Pause() => _go.Reset();
            public void Resume() => _go.Set();

            public void Stop()
            {
                _stop = true;
                _go.Set();
                _src.Dispose();                      // kills ffmpeg, which unblocks the read
                if (Thread.CurrentThread != _thread) _thread.Join(1500);
            }

            private void Run()
            {
                var raw = new byte[ChunkFrames * FrameBytes];
                var samples = new float[ChunkFrames * Channels];
                bool any = false;
                try
                {
                    while (!_stop)
                    {
                        _go.Wait();
                        if (_stop) break;

                        int got = ReadFull(_src.Output, raw);
                        if (got <= 0) break;
                        any = true;
                        int frames = got / FrameBytes;
                        int n = frames * Channels;
                        Buffer.BlockCopy(raw, 0, samples, 0, frames * FrameBytes);
                        _chain.Process(samples, 0, n, Channels, Rate);
                        Buffer.BlockCopy(samples, 0, raw, 0, frames * FrameBytes);
                        _sink.Write(raw, frames * FrameBytes);
                        Interlocked.Add(ref _frames, frames);
                    }
                }
                catch (Exception) when (_stop) { return; }
                catch (Exception ex)
                {
                    if (!_stop) _owner.OnPipelineFinished(this, true, ex.Message);
                    return;
                }

                if (_stop) return;
                _src.WaitForExit(500);
                if (any && !_stop)
                {
                    // let the sink play out what is still buffered so the last notes are not cut off
                    int ms = (int)Math.Min(400, _sink.BufferedFrames * 1000L / Rate);
                    if (ms > 0) Thread.Sleep(ms);
                }
                bool failed = !any && _src.ExitCodeOrMinusOne > 0;
                _owner.OnPipelineFinished(this, failed,
                    failed ? (_src.ErrorText.Length > 0 ? _src.ErrorText : "ffmpeg could not decode this file") : null);
            }

            private static int ReadFull(Stream s, byte[] buf)
            {
                int total = 0;
                while (total < buf.Length)
                {
                    int r = s.Read(buf, total, buf.Length - total);
                    if (r <= 0) break;
                    total += r;
                }
                return total;
            }
        }
    }
}
