using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using MusicTerm.Platform;

namespace MusicTerm.Library
{
    public sealed class TrackStat
    {
        public int PlayCount { get; set; }
        public DateTime LastPlayedUtc { get; set; }
        public double ListenSeconds { get; set; }
    }

    /// <summary>
    /// Play counts, last-played times and listening time per day. A play counts once the listener has heard
    /// 30 seconds or half of the track (whichever is shorter), like scrobbling services do.
    /// </summary>
    public sealed class ListeningStats
    {
        private readonly IClock _clock;
        private string? _currentPath;
        private double _heard;
        private bool _counted;

        public Dictionary<string, TrackStat> Tracks { get; private set; } = new(LibraryService.PathComparer);
        public Dictionary<string, double> Daily { get; private set; } = new();
        public bool Dirty { get; set; }

        public ListeningStats(IClock clock) { _clock = clock; }

        public double TotalSeconds => Tracks.Values.Sum(t => t.ListenSeconds);
        public int TotalPlays => Tracks.Values.Sum(t => t.PlayCount);

        public void OnTrackStarted(string? path)
        {
            _currentPath = path; _heard = 0; _counted = false;
        }

        /// <summary>Add <paramref name="seconds"/> of real listening time to the current track.</summary>
        public void AddListening(double seconds, double trackSeconds)
        {
            if (_currentPath == null || seconds <= 0 || !double.IsFinite(seconds)) return;
            seconds = Math.Min(seconds, 5); // a stalled UI must not credit minutes at once

            if (!Tracks.TryGetValue(_currentPath, out var st)) Tracks[_currentPath] = st = new TrackStat();
            st.ListenSeconds += seconds;
            _heard += seconds;

            var day = _clock.UtcNow.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Daily[day] = Daily.TryGetValue(day, out var d) ? d + seconds : seconds;

            double threshold = trackSeconds > 0 ? Math.Min(30, trackSeconds / 2) : 30;
            if (!_counted && _heard >= threshold)
            {
                _counted = true;
                st.PlayCount++;
                st.LastPlayedUtc = _clock.UtcNow;
            }
            Dirty = true;
        }

        public int PlayCount(string path) => Tracks.TryGetValue(path, out var s) ? s.PlayCount : 0;

        public IEnumerable<string> RecentPaths(int max) =>
            Tracks.Where(kv => kv.Value.LastPlayedUtc != default).OrderByDescending(kv => kv.Value.LastPlayedUtc).Take(max).Select(kv => kv.Key);

        public IEnumerable<string> MostPlayedPaths(int max) =>
            Tracks.Where(kv => kv.Value.PlayCount > 0).OrderByDescending(kv => kv.Value.PlayCount)
                  .ThenByDescending(kv => kv.Value.ListenSeconds).Take(max).Select(kv => kv.Key);

        /// <summary>Listening seconds for each of the last <paramref name="days"/> days, oldest first.</summary>
        public double[] LastDays(int days)
        {
            var result = new double[days];
            var today = _clock.UtcNow.ToLocalTime().Date;
            for (int i = 0; i < days; i++)
            {
                var key = today.AddDays(-(days - 1 - i)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                result[i] = Daily.TryGetValue(key, out var v) ? v : 0;
            }
            return result;
        }

        private sealed class Data
        {
            public int Version { get; set; } = 1;
            public Dictionary<string, TrackStat> Tracks { get; set; } = new();
            public Dictionary<string, double> Daily { get; set; } = new();
        }

        public string ToJson() =>
            JsonSerializer.Serialize(new Data { Tracks = new(Tracks), Daily = new(Daily) }, new JsonSerializerOptions { WriteIndented = true });

        public bool LoadJson(string json)
        {
            try
            {
                var d = JsonSerializer.Deserialize<Data>(json);
                if (d == null) return false;
                Tracks = new Dictionary<string, TrackStat>(d.Tracks, LibraryService.PathComparer);
                Daily = d.Daily ?? new();
                return true;
            }
            catch { return false; }
        }

        public void Save(string file)
        {
            AtomicFile.WriteAllText(file, ToJson());
            Dirty = false;
        }

        public void Load(string file)
        {
            if (AtomicFile.TryReadWithBackup(file, s => { var t = new ListeningStats(_clock); return t.LoadJson(s); }, out var json))
                LoadJson(json);
        }
    }
}
