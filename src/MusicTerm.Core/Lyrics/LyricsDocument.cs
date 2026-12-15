using System.Collections.Generic;
using System.Linq;

namespace MusicTerm.Lyrics
{
    public sealed class LyricsDocument
    {
        public IReadOnlyList<LyricLine> Lines { get; }

        /// <summary>False for plain-text lyrics without timestamps; they are shown static and scrolled by hand.</summary>
        public bool IsSynced { get; }

        public string? Source { get; set; }

        public LyricsDocument(IEnumerable<LyricLine> lines, bool isSynced = true)
        {
            IsSynced = isSynced;
            Lines = isSynced ? lines.OrderBy(l => l.Time).ToList() : lines.ToList();
        }

        /// <summary>Index of the line being sung at <paramref name="seconds"/> (binary search), or -1 before the first line.</summary>
        public int GetActiveIndex(double seconds)
        {
            if (!IsSynced || Lines.Count == 0) return -1;
            int lo = 0, hi = Lines.Count - 1, ans = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >>> 1;
                if (seconds >= Lines[mid].Time) { ans = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            return ans;
        }
    }
}
