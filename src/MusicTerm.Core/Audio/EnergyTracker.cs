using System.Collections.Generic;
using System.Linq;

namespace MusicTerm.Audio
{
    /// <summary>Rolling average of recent RMS levels; drives the optional reactive accent colour.</summary>
    public sealed class EnergyTracker
    {
        private readonly Queue<float> _history = new();
        private const int Window = 20;

        public float Current { get; private set; }

        public void Update(float rms)
        {
            _history.Enqueue(rms);
            if (_history.Count > Window) _history.Dequeue();
            Current = _history.Average();
        }

        public void Reset() { _history.Clear(); Current = 0; }
    }
}
