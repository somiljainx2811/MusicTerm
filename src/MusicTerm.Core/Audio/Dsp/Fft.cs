using System;

namespace MusicTerm.Audio.Dsp
{
    /// <summary>In-place radix-2 FFT (no external dependencies, so it works on every backend).</summary>
    public static class Fft
    {
        public static bool IsPowerOfTwo(int n) => n > 1 && (n & (n - 1)) == 0;

        /// <summary>Forward transform. <paramref name="re"/> and <paramref name="im"/> must have the same power-of-two length.</summary>
        public static void Transform(float[] re, float[] im)
        {
            int n = re.Length;
            if (im.Length != n || !IsPowerOfTwo(n)) throw new ArgumentException("Length must be a power of two and match.");

            // bit-reversal permutation
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j)
                {
                    (re[i], re[j]) = (re[j], re[i]);
                    (im[i], im[j]) = (im[j], im[i]);
                }
            }

            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = -2 * Math.PI / len;
                double wlr = Math.Cos(ang), wli = Math.Sin(ang);
                for (int i = 0; i < n; i += len)
                {
                    double wr = 1, wi = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int a = i + k, b = i + k + len / 2;
                        double xr = re[b] * wr - im[b] * wi;
                        double xi = re[b] * wi + im[b] * wr;
                        re[b] = (float)(re[a] - xr); im[b] = (float)(im[a] - xi);
                        re[a] = (float)(re[a] + xr); im[a] = (float)(im[a] + xi);
                        double nwr = wr * wlr - wi * wli;
                        wi = wr * wli + wi * wlr;
                        wr = nwr;
                    }
                }
            }
        }
    }
}
