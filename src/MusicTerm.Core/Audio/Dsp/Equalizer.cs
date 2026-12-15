using System;
using System.Collections.Generic;

namespace MusicTerm.Audio.Dsp
{
    /// <summary>A 10-band graphic EQ curve: gain in dB per band (31 Hz ... 16 kHz).</summary>
    public sealed class EqSettings
    {
        public const int BandCount = 10;
        public static readonly float[] Frequencies = { 31.25f, 62.5f, 125f, 250f, 500f, 1000f, 2000f, 4000f, 8000f, 16000f };

        public string Name { get; }
        public float[] GainsDb { get; }

        public EqSettings(string name, params float[] gainsDb)
        {
            if (gainsDb.Length != BandCount) throw new ArgumentException($"Need {BandCount} bands.");
            Name = name;
            GainsDb = new float[BandCount];
            for (int i = 0; i < BandCount; i++) GainsDb[i] = Math.Clamp(gainsDb[i], -12f, 12f);
        }

        public bool IsFlat
        {
            get { foreach (var g in GainsDb) if (Math.Abs(g) > 0.01f) return false; return true; }
        }

        public float MaxBoostDb
        {
            get { float m = 0; foreach (var g in GainsDb) if (g > m) m = g; return m; }
        }
    }

    public static class EqPresets
    {
        public static readonly EqSettings Flat = new("Flat", 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        public static readonly IReadOnlyList<EqSettings> All = new[]
        {
            Flat,
            new EqSettings("Bass Boost",   6, 5, 4, 2, 0, 0, 0, 0, 0, 0),
            new EqSettings("Treble Boost", 0, 0, 0, 0, 0, 1, 2, 4, 5, 6),
            new EqSettings("Vocal",       -2, -2, -1, 1, 3, 4, 3, 1, 0, -1),
            new EqSettings("Rock",         4, 3, 1, -1, -2, -1, 1, 3, 4, 4),
            new EqSettings("Electronic",   5, 4, 1, 0, -2, 2, 1, 2, 4, 5),
            new EqSettings("Classical",    3, 2, 1, 1, -1, -1, 0, 1, 2, 3),
            new EqSettings("Loudness",     6, 4, 1, 0, -1, 0, 0, -1, 3, 5),
            new EqSettings("Warm",         1, 1, 1, 0, 0, 0, -1, -2, -3, -4),
        };

        public static EqSettings ByName(string? name)
        {
            if (!string.IsNullOrWhiteSpace(name))
                foreach (var p in All)
                    if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p;
            return Flat;
        }

        public static EqSettings Next(EqSettings current, int delta = 1)
        {
            int i = 0;
            for (int k = 0; k < All.Count; k++) if (All[k].Name == current.Name) i = k;
            return All[((i + delta) % All.Count + All.Count) % All.Count];
        }
    }

    /// <summary>
    /// Ten peaking biquad filters (RBJ cookbook) applied to interleaved float audio. Shared by the Windows and
    /// Linux backends, so the equalizer sounds the same everywhere and is unit-tested without any audio device.
    /// </summary>
    public sealed class EqualizerFilter
    {
        private const double Q = 1.41421356; // one-octave bandwidth

        private sealed class Band
        {
            public double B0, B1, B2, A1, A2;
            public double[] Z1 = Array.Empty<double>(), Z2 = Array.Empty<double>();
        }

        private Band[] _bands = Array.Empty<Band>();
        private double _preamp = 1.0;
        private int _channels = 2;

        public bool Bypassed { get; private set; } = true;

        public void Configure(EqSettings settings, int sampleRate, int channels)
        {
            _channels = Math.Max(1, channels);
            if (settings.IsFlat) { Bypassed = true; _bands = Array.Empty<Band>(); _preamp = 1; return; }

            var list = new List<Band>();
            for (int i = 0; i < EqSettings.BandCount; i++)
            {
                double gain = settings.GainsDb[i];
                double f0 = EqSettings.Frequencies[i];
                if (Math.Abs(gain) < 0.01 || f0 >= sampleRate * 0.45) continue;

                double A = Math.Pow(10, gain / 40.0);
                double w0 = 2 * Math.PI * f0 / sampleRate;
                double alpha = Math.Sin(w0) / (2 * Q);
                double cos = Math.Cos(w0);
                double b0 = 1 + alpha * A, b1 = -2 * cos, b2 = 1 - alpha * A;
                double a0 = 1 + alpha / A, a1 = -2 * cos, a2 = 1 - alpha / A;
                list.Add(new Band
                {
                    B0 = b0 / a0, B1 = b1 / a0, B2 = b2 / a0, A1 = a1 / a0, A2 = a2 / a0,
                    Z1 = new double[_channels], Z2 = new double[_channels]
                });
            }

            _bands = list.ToArray();
            // Leave headroom for the loudest boost so the curve itself does not clip.
            _preamp = Math.Pow(10, -Math.Max(0, settings.MaxBoostDb) / 20.0);
            Bypassed = _bands.Length == 0;
        }

        /// <summary>Process interleaved samples in place.</summary>
        public void Process(float[] buffer, int offset, int count)
        {
            if (Bypassed) return;
            int ch = _channels;
            foreach (var band in _bands)
            {
                for (int i = 0; i < count; i++)
                {
                    int c = i % ch;
                    double x = buffer[offset + i];
                    double y = band.B0 * x + band.Z1[c];
                    band.Z1[c] = band.B1 * x - band.A1 * y + band.Z2[c];
                    band.Z2[c] = band.B2 * x - band.A2 * y;
                    buffer[offset + i] = (float)y;
                }
            }
            if (_preamp != 1.0)
                for (int i = 0; i < count; i++) buffer[offset + i] = (float)(buffer[offset + i] * _preamp);
        }
    }
}
