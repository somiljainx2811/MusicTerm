using System;
using System.Collections.Generic;

namespace MusicTerm.Diagnostics
{
    public enum BatterySaverMode { Off, Auto, On }

    /// <summary>
    /// The Resource Guardian (from Loopback): a deterministic policy that sits outside the UI and decides whether to
    /// run in battery-saver mode. Saver mode drops the frame rate and pauses the visualizer so a laptop playing music
    /// for hours spends as little power as possible. Includes hysteresis so it does not flap at the threshold.
    /// </summary>
    public sealed class Guardian
    {
        public const int EnterBelowPercent = 20;
        public const int LeaveAtPercent = 25;
        private const int HistoryLength = 40;

        private readonly Queue<double> _cpuHistory = new();

        public BatterySaverMode Mode { get; set; } = BatterySaverMode.Auto;
        public bool SaverActive { get; private set; }
        public ResourceSample? Last { get; private set; }
        public IReadOnlyCollection<double> CpuHistory => _cpuHistory;

        public string Reason { get; private set; } = "";

        public void Apply(ResourceSample sample)
        {
            Last = sample;
            if (sample.CpuPercent.HasValue)
            {
                _cpuHistory.Enqueue(sample.CpuPercent.Value);
                while (_cpuHistory.Count > HistoryLength) _cpuHistory.Dequeue();
            }
            Reevaluate();
        }

        public void Reevaluate()
        {
            var s = Last;
            switch (Mode)
            {
                case BatterySaverMode.Off:
                    SaverActive = false; Reason = "off"; return;
                case BatterySaverMode.On:
                    SaverActive = true; Reason = "always on"; return;
            }

            if (s?.BatteryPercent == null || s.OnAc != false)
            {
                SaverActive = false;
                Reason = s?.BatteryPercent == null ? "no battery" : "on AC power";
                return;
            }

            int pct = s.BatteryPercent.Value;
            if (!SaverActive && pct < EnterBelowPercent) { SaverActive = true; Reason = $"battery {pct}%"; }
            else if (SaverActive && pct >= LeaveAtPercent) { SaverActive = false; Reason = $"battery {pct}%"; }
            else if (SaverActive) Reason = $"battery {pct}%";
            else Reason = $"battery {pct}%";
        }
    }
}
