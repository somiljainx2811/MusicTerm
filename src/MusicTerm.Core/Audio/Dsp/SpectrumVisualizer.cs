using System;
using MusicTerm.Rendering;

namespace MusicTerm.Audio.Dsp
{
    /// <summary>
    /// Turns FFT frames into smoothed, log-spaced bar levels with peak-hold, and draws them with Unicode block
    /// characters. (The old code computed an FFT on every buffer but nothing ever displayed it.)
    /// </summary>
    public sealed class SpectrumVisualizer
    {
        private static readonly char[] Blocks = { ' ', '\u2581', '\u2582', '\u2583', '\u2584', '\u2585', '\u2586', '\u2587', '\u2588' };

        private readonly double _fMin, _fMax;
        private float[] _levels;
        private float[] _peaks;
        private int[] _hold;

        public int Bands => _levels.Length;
        public float[] Levels => _levels;
        public float[] Peaks => _peaks;

        public SpectrumVisualizer(int bands, double fMin = 45, double fMax = 16000)
        {
            _fMin = fMin; _fMax = fMax;
            _levels = new float[Math.Max(1, bands)];
            _peaks = new float[_levels.Length];
            _hold = new int[_levels.Length];
        }

        public void Resize(int bands)
        {
            bands = Math.Max(1, bands);
            if (bands == _levels.Length) return;
            _levels = new float[bands]; _peaks = new float[bands]; _hold = new int[bands];
        }

        /// <summary>Frequency range [lo, hi) of band <paramref name="i"/> in Hz.</summary>
        public (double Lo, double Hi) BandRange(int i)
        {
            double ratio = _fMax / _fMin;
            return (_fMin * Math.Pow(ratio, i / (double)Bands), _fMin * Math.Pow(ratio, (i + 1) / (double)Bands));
        }

        public void Update(AudioFrame frame)
        {
            var spec = frame.Spectrum;
            double binHz = frame.SampleRate / (double)(spec.Length * 2);
            for (int i = 0; i < Bands; i++)
            {
                var (lo, hi) = BandRange(i);
                int b0 = (int)Math.Floor(lo / binHz);
                int b1 = (int)Math.Ceiling(hi / binHz);
                b0 = Math.Clamp(b0, 1, spec.Length - 1);
                b1 = Math.Clamp(Math.Max(b1, b0 + 1), b0 + 1, spec.Length);

                float mag = 0;
                for (int k = b0; k < b1; k++) if (spec[k] > mag) mag = spec[k];

                // Music rolls off ~3 dB/octave; compensate so the right half of the display is not always empty.
                double centre = Math.Sqrt(lo * hi);
                double tilt = 3.0 * Math.Log2(Math.Max(centre, 1) / 1000.0);
                double db = 20 * Math.Log10(Math.Max(mag, 1e-6)) + tilt;
                float target = (float)Math.Clamp((db + 58) / 58, 0, 1);

                Smooth(i, target);
            }
        }

        /// <summary>Let the bars fall when no new audio arrives (paused or stopped).</summary>
        public void Decay()
        {
            for (int i = 0; i < Bands; i++) Smooth(i, 0);
        }

        private void Smooth(int i, float target)
        {
            if (target > _levels[i]) _levels[i] += (target - _levels[i]) * 0.65f;
            else _levels[i] = Math.Max(target, _levels[i] - 0.07f);

            if (_levels[i] >= _peaks[i]) { _peaks[i] = _levels[i]; _hold[i] = 12; }
            else if (_hold[i] > 0) _hold[i]--;
            else _peaks[i] = Math.Max(_levels[i], _peaks[i] - 0.025f);
        }

        /// <summary>Draw into <paramref name="rows"/> rows starting at (x, y); bottom row is y+rows-1.</summary>
        public void Draw(Canvas c, int x, int y, int width, int rows)
        {
            if (rows <= 0 || width <= 0) return;
            int bands = Math.Max(1, width / 2); // one bar + one gap per band
            Resize(bands);

            for (int r = 0; r < rows; r++) c.Buffer.Fill(x, y + r, width, ' ', Tone.Normal);

            for (int i = 0; i < bands; i++)
            {
                int cx = x + i * 2;
                double units = _levels[i] * rows * 8;
                int peakRow = (int)Math.Round(_peaks[i] * rows * 8);

                for (int r = 0; r < rows; r++)
                {
                    int rowFromBottom = r;
                    double cellUnits = units - rowFromBottom * 8;
                    int blk = (int)Math.Clamp(Math.Floor(cellUnits), 0, 8);
                    int screenRow = y + rows - 1 - r;
                    var tone = r < rows / 3.0 ? Tone.Spec1 : (r < rows * 2 / 3.0 ? Tone.Spec2 : Tone.Spec3);
                    if (rows == 1) tone = _levels[i] > 0.8f ? Tone.Spec3 : (_levels[i] > 0.45f ? Tone.Spec2 : Tone.Spec1);
                    if (blk > 0) c.Buffer.Put(cx, screenRow, Blocks[blk].ToString(), tone);
                }

                // peak marker, only when it floats clearly above the bar
                int pr = peakRow / 8;
                if (rows > 1 && pr < rows && peakRow > units + 8 && pr >= 0)
                    c.Buffer.Put(cx, y + rows - 1 - pr, "\u2594", Tone.Bright);
            }
        }
    }
}
