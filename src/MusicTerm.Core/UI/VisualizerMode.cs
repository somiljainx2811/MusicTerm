using System;
using MusicTerm.Core;
using MusicTerm.Rendering;

namespace MusicTerm.UI
{
    /// <summary>F8: a full-window spectrum analyzer with level meters.</summary>
    public sealed class VisualizerMode : IMode
    {
        public ModeType Type => ModeType.Visualizer;

        public void OnEnter(MusicTermContext context) { }
        public void OnExit(MusicTermContext context) { }

        private static double ToFraction(double linear)
        {
            if (linear <= 1e-6) return 0;
            return Math.Clamp((20 * Math.Log10(linear) + 60) / 60, 0, 1);
        }

        public void Render(MusicTermContext ctx)
        {
            var c = ctx.Canvas; int w = c.W; var a = ctx.Audio;
            c.Header("VISUALIZER");
            var t = a.CurrentTrack;
            c.Row(Canvas.SubtitleRow, t == null ? "  No track playing" : ("  " + t.Display).Trunc(w), Tone.Dim);

            int top = Canvas.ContentTop;
            int meterRows = c.ContentHeight >= 5 ? 2 : 1;
            int specRows = Math.Max(1, c.ContentBottom - top - meterRows);

            if (ctx.Guardian.SaverActive)
                c.Row(top, "  Battery saver is on: visualizer paused.", Tone.Warn);
            else if (!ctx.VisualizerEnabled)
                c.Row(top, "  Visualizer is off (F4 to enable).", Tone.Dim);
            else
                ctx.Spectrum.Draw(c, 1, top, w - 2, specRows);

            var f = a.IsPlaying ? a.Chain.LatestFrame : null;
            double rms = f?.Rms ?? 0, peak = f?.Peak ?? 0;
            int barW = Math.Max(4, w - 22);
            int y = c.ContentBottom - meterRows;
            c.Row(y, "  RMS  ");
            c.Bar(7, y, barW, ToFraction(rms), Tone.Good);
            c.Text(7 + barW + 1, y, rms > 1e-6 ? $"{20 * Math.Log10(rms),5:0.0} dB" : "  -inf", Tone.Dim);
            if (meterRows == 2)
            {
                c.Row(y + 1, "  Peak ");
                c.Bar(7, y + 1, barW, ToFraction(peak), peak > 0.98 ? Tone.Error : Tone.Warn);
                c.Text(7 + barW + 1, y + 1, peak > 1e-6 ? $"{20 * Math.Log10(peak),5:0.0} dB" : "  -inf", Tone.Dim);
            }
            c.Footer($"E EQ: {a.Equalizer.Name}   F4 Visualizer on/off", $"E EQ: {a.Equalizer.Name}  F4 Settings", $"E EQ: {a.Equalizer.Name}");
        }

        public bool HandleInput(ConsoleKeyInfo key, MusicTermContext ctx) => false;
    }
}
