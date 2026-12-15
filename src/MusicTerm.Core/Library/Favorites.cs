using System;
using System.Collections.Generic;
using System.Linq;

namespace MusicTerm.Library
{
    /// <summary>Hearted tracks, keyed by file path.</summary>
    public sealed class Favorites
    {
        private readonly HashSet<string> _paths = new(LibraryService.PathComparer);

        public event Action? Changed;
        public int Count => _paths.Count;
        public bool Contains(string? path) => path != null && _paths.Contains(path);

        /// <summary>Returns the new state (true = now a favorite).</summary>
        public bool Toggle(string path)
        {
            bool added = _paths.Add(path);
            if (!added) _paths.Remove(path);
            Changed?.Invoke();
            return added;
        }

        public IReadOnlyList<string> ToList() => _paths.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();

        public void Load(IEnumerable<string>? paths)
        {
            _paths.Clear();
            if (paths != null) foreach (var p in paths) if (!string.IsNullOrWhiteSpace(p)) _paths.Add(p);
        }
    }
}
