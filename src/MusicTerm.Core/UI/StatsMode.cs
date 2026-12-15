using System;
using System.Linq;
using System.Text;
using MusicTerm.Core;
using MusicTerm.Rendering;

namespace MusicTerm.UI
{
    /// <summary>F9: listening statistics and the Resource Guardian's view of the machine. Tab switches pages.</summary>
    public sealed class StatsMode : IMode
    {
        public ModeType Type => ModeType.Stats;

        public void OnEnter(MusicTermContext context) { }
        public void OnExit(MusicTermContext context) { }

        private const string Sparks = " \u2581\u2582\u2583\u2584\u2585\u2586\u2587\u2588";

        /// <summary>One block character per value. Pass <paramref name="fixedMax"/> (e.g. 100 for percentages) for an absolute scale.</summary>
        public static string Spark(double[] values, double? fixedMax = null)
        {
            double max = fixedMax ?? (values.Length == 0 ? 0 : values.Max());
            var sb = new StringBuilder();
            foreach (var v in values)
            {
                int i = max <= 0 ? 1 : 1 + (int)Math.Round(v / max * 7);
                sb.Append(Sparks[Math.Clamp(i, 1, 8)]);
            }
            return sb.ToString();
        }

        public static string FormatDuration(double seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
            if (t.TotalHours >= 1) return $"{(int)t.TotalHours}h {t.Minutes:D2}m";
            return t.TotalMinutes >= 1 ? $"{t.Minutes}m {t.Seconds:D2}s" : $"{t.Seconds}s";
        }

        public void Render(MusicTermContext ctx)
        {
            var c = ctx.Canvas;
            c.Header("STATS");
            int page = ctx.StatsUi.Page;
            c.Text(2, Canvas.SubtitleRow, page == 0 ? "[Listening]" : " Listening ", page == 0 ? Tone.Accent : Tone.Dim);
            c.Text(14, Canvas.SubtitleRow, page == 1 ? "[System]" : " System ", page == 1 ? Tone.Accent : Tone.Dim);
            if (page == 0) RenderListening(ctx); else RenderSystem(ctx);
            c.Footer("Tab Switch page");
        }

        private static void RenderListening(MusicTermContext ctx)
        {
            var c = ctx.Canvas; int w = c.W; var s = ctx.Stats;
            int y = Canvas.ContentTop;
            c.Row(y++, $"  Total listened  {FormatDuration(s.TotalSeconds)}    Plays {s.TotalPlays}");
            var days = s.LastDays(7);
            c.Row(y, "  Last 7 days     ");
            c.Text(18, y, Spark(days), Tone.Spec2);
            c.Text(18 + 8, y, $" today {FormatDuration(days[^1])}", Tone.Dim);
            y++;
            if (y < c.ContentBottom) c.Row(y++, "  Top tracks", Tone.Accent);
            var top = s.MostPlayedPaths(Math.Max(1, c.ContentBottom - y)).ToList();
            if (top.Count == 0 && y < c.ContentBottom) c.Row(y, "  Play something and it shows up here.", Tone.Dim);
            for (int i = 0; i < top.Count && y < c.ContentBottom; i++, y++)
            {
                var t = ctx.Library.FindByPath(top[i]);
                string name = t != null ? $"{t.Title} \u2013 {t.Artist}" : System.IO.Path.GetFileNameWithoutExtension(top[i]);
                c.Row(y, $"  {i + 1}. {name.Ellipsize(w - 12)}  \u00D7{s.PlayCount(top[i])}");
            }
        }

        private static void RenderSystem(MusicTermContext ctx)
        {
            var c = ctx.Canvas; int w = c.W; var g = ctx.Guardian;
            var s = g.Last;
            int y = Canvas.ContentTop;
            int barW = Math.Clamp(w - 24, 6, 24);

            void Meter(string label, double? pct)
            {
                if (y >= c.ContentBottom) return;
                c.Row(y, "  " + label.PadCells(5));
                if (pct.HasValue)
                {
                    c.Bar(7, y, barW, pct.Value / 100.0, pct > 85 ? Tone.Error : pct > 60 ? Tone.Warn : Tone.Good);
                    c.Text(7 + barW + 1, y, $"{pct.Value,3:0}%", Tone.Dim);
                }
                else c.Text(7, y, "n/a", Tone.Dim);
                y++;
            }

            Meter("CPU", s?.CpuPercent);
            Meter("RAM", s?.RamPercent);

            if (y < c.ContentBottom)
            {
                string power = s?.BatteryPercent == null ? "no battery (desktop)"
                    : $"battery {s.BatteryPercent}% ({(s.OnAc == true ? "charging / AC" : "on battery")})";
                c.Row(y++, "  Power  " + power);
            }
            if (y < c.ContentBottom)
            {
                c.Row(y, "  Mode   ");
                c.Text(9, y, g.SaverActive ? $"BATTERY SAVER ({g.Reason})" : $"Normal ({g.Mode})", g.SaverActive ? Tone.Warn : Tone.Good);
                y++;
            }
            if (y < c.ContentBottom) c.Row(y++, $"  App    {(s?.ProcessMemoryMb ?? 0):0} MB   Library {ctx.Library.Tracks.Count} tracks", Tone.Dim);
            if (y < c.ContentBottom) c.Row(y++, ("  Audio  " + ctx.Audio.BackendName).Trunc(w), Tone.Dim);
            if (y < c.ContentBottom && g.CpuHistory.Count > 1)
            {
                c.Row(y, "  CPU    ");
                c.Text(9, y, Spark(g.CpuHistory.ToArray(), 100).Trunc(w - 10), Tone.Spec1);
            }
        }

        public bool HandleInput(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            if (key.Key == ConsoleKey.Tab) { ctx.StatsUi.Page = (ctx.StatsUi.Page + 1) % 2; return true; }
            return false;
        }
    }
}
