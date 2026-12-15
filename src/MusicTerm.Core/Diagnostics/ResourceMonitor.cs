using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace MusicTerm.Diagnostics
{
    public sealed class ResourceSample
    {
        public double? CpuPercent { get; init; }
        public double? RamPercent { get; init; }
        public int? BatteryPercent { get; init; }
        /// <summary>null when unknown or no battery (desktop).</summary>
        public bool? OnAc { get; init; }
        public double ProcessMemoryMb { get; init; }
    }

    /// <summary>
    /// System CPU / RAM / battery, ported from Loopback's resource monitor: delta-based CPU ticks from /proc/stat
    /// (Linux) or GetSystemTimes (Windows), and honest "unknown" values instead of invented numbers.
    /// </summary>
    public sealed class ResourceMonitor
    {
        private (ulong Idle, ulong Total)? _prevCpu;

        public ResourceSample Sample()
        {
            double? cpu = null, ram = null; int? bat = null; bool? ac = null;
            try
            {
                if (OperatingSystem.IsLinux())
                {
                    cpu = CpuLinux();
                    ram = ParseMeminfoUsedPercent(SafeRead("/proc/meminfo"));
                    (bat, ac) = BatteryLinux("/sys/class/power_supply");
                }
                else if (OperatingSystem.IsWindows())
                {
                    cpu = CpuWindows();
                    ram = RamWindows();
                    (bat, ac) = BatteryWindows();
                }
            }
            catch { /* every probe is best effort */ }

            double mb = 0;
            try { mb = Process.GetCurrentProcess().WorkingSet64 / 1048576.0; } catch { }
            return new ResourceSample { CpuPercent = cpu, RamPercent = ram, BatteryPercent = bat, OnAc = ac, ProcessMemoryMb = mb };
        }

        // ── parsers (pure, unit-tested) ──────────────────────────────────────

        /// <summary>Parses the first "cpu ..." line of /proc/stat into (idle, total) ticks.</summary>
        public static (ulong Idle, ulong Total)? ParseProcStat(string? text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            foreach (var line in text.Split('\n'))
            {
                if (!line.StartsWith("cpu ", StringComparison.Ordinal)) continue;
                var p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 5) return null;
                ulong total = 0, idle = 0;
                for (int i = 1; i < Math.Min(p.Length, 9); i++)
                {
                    if (!ulong.TryParse(p[i], out var v)) return null;
                    total += v;
                    if (i == 4 || i == 5) idle += v; // idle + iowait
                }
                return (idle, total);
            }
            return null;
        }

        public static double? CpuPercentBetween((ulong Idle, ulong Total) a, (ulong Idle, ulong Total) b)
        {
            if (b.Total <= a.Total) return null;
            double total = b.Total - a.Total, idle = b.Idle - a.Idle;
            return Math.Clamp((1 - idle / total) * 100, 0, 100);
        }

        public static double? ParseMeminfoUsedPercent(string? text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            double total = 0, avail = -1;
            foreach (var line in text.Split('\n'))
            {
                if (line.StartsWith("MemTotal:", StringComparison.Ordinal)) total = FirstNumber(line);
                else if (line.StartsWith("MemAvailable:", StringComparison.Ordinal)) avail = FirstNumber(line);
            }
            if (total <= 0 || avail < 0) return null;
            return Math.Clamp((1 - avail / total) * 100, 0, 100);
        }

        private static double FirstNumber(string line)
        {
            foreach (var part in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                if (double.TryParse(part, out var v)) return v;
            return 0;
        }

        // ── Linux ────────────────────────────────────────────────────────────

        private static string SafeRead(string path) { try { return File.ReadAllText(path); } catch { return string.Empty; } }

        private double? CpuLinux()
        {
            var now = ParseProcStat(SafeRead("/proc/stat"));
            if (now == null) return null;
            double? result = _prevCpu.HasValue ? CpuPercentBetween(_prevCpu.Value, now.Value) : null;
            _prevCpu = now;
            return result;
        }

        public static (int? Percent, bool? OnAc) BatteryLinux(string root)
        {
            if (!Directory.Exists(root)) return (null, null);
            int? pct = null; bool? ac = null; bool hasBattery = false;
            foreach (var dir in Directory.GetDirectories(root))
            {
                var type = SafeRead(Path.Combine(dir, "type")).Trim();
                if (type == "Battery")
                {
                    if (SafeRead(Path.Combine(dir, "scope")).Trim() == "Device") continue; // e.g. a wireless mouse
                    if (int.TryParse(SafeRead(Path.Combine(dir, "capacity")).Trim(), out var c)) { pct = c; hasBattery = true; }
                    var status = SafeRead(Path.Combine(dir, "status")).Trim();
                    if (status.Length > 0 && ac == null) ac = !status.Equals("Discharging", StringComparison.OrdinalIgnoreCase);
                }
                else if (type == "Mains")
                {
                    var online = SafeRead(Path.Combine(dir, "online")).Trim();
                    if (online == "1") ac = true;
                    else if (online == "0" && ac == null) ac = false;
                }
            }
            return hasBattery ? (pct, ac) : (null, null);
        }

        // ── Windows ──────────────────────────────────────────────────────────

        [StructLayout(LayoutKind.Sequential)] private struct FILETIME { public uint Lo, Hi; public ulong Value => ((ulong)Hi << 32) | Lo; }
        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength, dwMemoryLoad;
            public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
            public uint BatteryLifeTime, BatteryFullLifeTime;
        }

        [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);
        [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
        [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS s);

        private double? CpuWindows()
        {
            if (!GetSystemTimes(out var idle, out var kernel, out var user)) return null;
            var now = (Idle: idle.Value, Total: kernel.Value + user.Value); // kernel time includes idle
            double? result = _prevCpu.HasValue ? CpuPercentBetween(_prevCpu.Value, now) : null;
            _prevCpu = now;
            return result;
        }

        private static double? RamWindows()
        {
            var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            return GlobalMemoryStatusEx(ref m) ? m.dwMemoryLoad : null;
        }

        private static (int?, bool?) BatteryWindows()
        {
            if (!GetSystemPowerStatus(out var s)) return (null, null);
            if ((s.BatteryFlag & 128) != 0) return (null, null); // no system battery
            int? pct = s.BatteryLifePercent == 255 ? null : s.BatteryLifePercent;
            bool? ac = s.ACLineStatus == 255 ? null : s.ACLineStatus == 1;
            return (pct, ac);
        }
    }
}
