using System;
using System.Collections.Generic;
using MusicTerm.Library;

namespace MusicTerm.Audio
{
    public sealed class PlaybackQueue
    {
        private readonly List<Track> _queue = new();

        public int Count => _queue.Count;

        public void Enqueue(Track? track)
        {
            if (track != null) _queue.Add(track);
        }

        public Track? Dequeue()
        {
            if (_queue.Count == 0) return null;
            var t = _queue[0];
            _queue.RemoveAt(0);
            return t;
        }

        /// <summary>Remove and return a random entry (used by shuffle, so the visible queue order is not scrambled).</summary>
        public Track? DequeueRandom(Random rng)
        {
            if (_queue.Count == 0) return null;
            int i = rng.Next(_queue.Count);
            var t = _queue[i];
            _queue.RemoveAt(i);
            return t;
        }

        public void Clear() => _queue.Clear();

        public IEnumerable<Track> PeekAll() => _queue.ToArray();
        public IReadOnlyList<Track> Snapshot() => _queue.ToArray();

        public void InsertAt(int index, Track? track)
        {
            if (track == null) return;
            index = Math.Clamp(index, 0, _queue.Count);
            _queue.Insert(index, track);
        }

        public void RemoveAt(int index)
        {
            if (index < 0 || index >= _queue.Count) return;
            _queue.RemoveAt(index);
        }

        public void Move(int fromIndex, int delta)
        {
            if (fromIndex < 0 || fromIndex >= _queue.Count) return;
            int toIndex = Math.Clamp(fromIndex + delta, 0, _queue.Count - 1);
            if (toIndex == fromIndex) return;
            var item = _queue[fromIndex];
            _queue.RemoveAt(fromIndex);
            _queue.Insert(toIndex, item);
        }

        public void Shuffle(Random rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            for (int i = _queue.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (_queue[i], _queue[j]) = (_queue[j], _queue[i]);
            }
        }
    }
}
