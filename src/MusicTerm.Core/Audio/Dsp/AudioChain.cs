using System;
using System.Threading;

namespace MusicTerm.Audio.Dsp
{
    /// <summary>The most recent analysis window of the audio that is playing.</summary>
    public sealed class AudioFrame
    {
        /// <summary>FFT magnitudes, <c>FftSize/2</c> bins, scaled so a full-scale sine reads about 1.0.</summary>
        public float[] Spectrum { get; }
        public float Rms { get; }
        public float Peak { get; }
        public int SampleRate { get; }
        public AudioFrame(float[] spectrum, float rms, float peak, int sampleRate)
        { Spectrum = spectrum; Rms = rms; Peak = peak; SampleRate = sampleRate; }
    }

    /// <summary>
    /// The processing every backend runs on decoded audio: equalizer, analysis (RMS / peak / FFT for the visualizer),
    /// then volume and fade. Backends only decode and output; this class is identical on Windows and Linux.
    /// </summary>
    public sealed class AudioChain
    {
        public const int FftSize = 1024;

        private readonly EqualizerFilter _eq = new();
        private EqSettings _eqSettings = EqPresets.Flat;
        private volatile bool _eqDirty = true;
        private int _eqRate = 44100, _eqChannels = 2;

        private readonly float[] _window = new float[FftSize];
        private readonly float[] _re = new float[FftSize];
        private readonly float[] _im = new float[FftSize];
        private int _fill;
        private double _sumSq;
        private float _peak;

        private readonly object _frameLock = new();
        private AudioFrame? _latest;
        private long _frameCounter;

        private float _lastGain = 1f;

        public AudioChain()
        {
            for (int i = 0; i < FftSize; i++)
                _window[i] = (float)(0.5 * (1 - Math.Cos(2 * Math.PI * i / (FftSize - 1)))); // Hann
        }

        /// <summary>Master volume 0..1 (set from the UI thread, read on the audio thread).</summary>
        public volatile float Volume = 1f;

        /// <summary>Extra gain 0..1 for fades (the sleep timer fades the music out).</summary>
        public volatile float FadeGain = 1f;

        public EqSettings Equalizer
        {
            get => _eqSettings;
            set { _eqSettings = value; _eqDirty = true; }
        }

        public long FrameCounter => Interlocked.Read(ref _frameCounter);

        /// <summary>Copy of the latest analysis window, or null if nothing has played yet.</summary>
        public AudioFrame? LatestFrame { get { lock (_frameLock) return _latest; } }

        public void Reset()
        {
            _fill = 0; _sumSq = 0; _peak = 0;
            lock (_frameLock) _latest = null;
            _eqDirty = true;
        }

        /// <summary>Run the chain over interleaved float samples, in place.</summary>
        public void Process(float[] buffer, int offset, int count, int channels, int sampleRate)
        {
            if (count <= 0) return;
            channels = Math.Max(1, channels);

            if (_eqDirty || sampleRate != _eqRate || channels != _eqChannels)
            {
                _eqRate = sampleRate; _eqChannels = channels; _eqDirty = false;
                _eq.Configure(_eqSettings, sampleRate, channels);
            }
            _eq.Process(buffer, offset, count);

            Analyze(buffer, offset, count, channels, sampleRate);

            float target = Math.Clamp(Volume, 0f, 1f) * Math.Clamp(FadeGain, 0f, 1f);
            float start = _lastGain;
            int frames = count / channels;
            for (int f = 0; f < frames; f++)
            {
                // Linear ramp over the buffer avoids zipper noise when the volume changes.
                float g = frames > 1 ? start + (target - start) * (f / (float)(frames - 1)) : target;
                for (int c = 0; c < channels; c++)
                {
                    int i = offset + f * channels + c;
                    float v = buffer[i] * g;
                    buffer[i] = v > 1f ? 1f : (v < -1f ? -1f : v);
                }
            }
            _lastGain = target;
        }

        private void Analyze(float[] buffer, int offset, int count, int channels, int sampleRate)
        {
            int frames = count / channels;
            for (int f = 0; f < frames; f++)
            {
                float mono = 0;
                for (int c = 0; c < channels; c++) mono += buffer[offset + f * channels + c];
                mono /= channels;

                _re[_fill] = mono * _window[_fill];
                _im[_fill] = 0;
                _sumSq += mono * (double)mono;
                float a = Math.Abs(mono);
                if (a > _peak) _peak = a;
                _fill++;

                if (_fill >= FftSize)
                {
                    float rms = (float)Math.Sqrt(_sumSq / FftSize);
                    float peak = _peak;
                    Fft.Transform(_re, _im);
                    var spec = new float[FftSize / 2];
                    const float norm = 4f / FftSize; // a full-scale sine -> ~1.0 after the Hann window
                    for (int k = 0; k < spec.Length; k++)
                        spec[k] = (float)Math.Sqrt(_re[k] * (double)_re[k] + _im[k] * (double)_im[k]) * norm;

                    lock (_frameLock) _latest = new AudioFrame(spec, rms, peak, sampleRate);
                    Interlocked.Increment(ref _frameCounter);
                    _fill = 0; _sumSq = 0; _peak = 0;
                }
            }
        }
    }
}
