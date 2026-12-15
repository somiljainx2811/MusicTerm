using System;
using System.Collections.Generic;
using System.Linq;
using MusicTerm.Core;

namespace MusicTerm.Commands
{
    /// <summary>A named action for the command palette (the idea comes from AppShell's and Notes' Ctrl+P palette).</summary>
    public sealed class Command
    {
        public string Id { get; }
        public string Label { get; }
        public string Hint { get; }
        public Action<MusicTermContext> Run { get; }

        public Command(string id, string label, string hint, Action<MusicTermContext> run)
        { Id = id; Label = label; Hint = hint; Run = run; }
    }

    public sealed class CommandRegistry
    {
        private readonly List<Command> _commands = new();

        public IReadOnlyList<Command> All => _commands;

        public void Add(string id, string label, string hint, Action<MusicTermContext> run) =>
            _commands.Add(new Command(id, label, hint, run));

        public Command? Find(string id) => _commands.FirstOrDefault(c => c.Id == id);

        /// <summary>Fuzzy filter: the query's letters must appear in order. Consecutive and word-start matches score higher.</summary>
        public List<Command> Filter(string? query)
        {
            if (string.IsNullOrWhiteSpace(query)) return _commands.ToList();
            var q = query.Trim().ToLowerInvariant();
            var scored = new List<(Command C, int Score, int Order)>();
            for (int i = 0; i < _commands.Count; i++)
            {
                int s = FuzzyScore(_commands[i].Label.ToLowerInvariant(), q);
                if (s >= 0) scored.Add((_commands[i], s, i));
            }
            return scored.OrderByDescending(x => x.Score).ThenBy(x => x.Order).Select(x => x.C).ToList();
        }

        /// <summary>Returns -1 if <paramref name="q"/> is not a subsequence of <paramref name="text"/>.</summary>
        public static int FuzzyScore(string text, string q)
        {
            int score = 0, ti = 0, run = 0;
            foreach (char ch in q)
            {
                if (ch == ' ') { run = 0; continue; }
                int found = text.IndexOf(ch, ti);
                if (found < 0) return -1;
                bool wordStart = found == 0 || !char.IsLetterOrDigit(text[found - 1]);
                run = found == ti && ti > 0 ? run + 1 : 0;
                score += 10 + run * 6 + (wordStart ? 8 : 0) - Math.Min(found - ti, 6);
                ti = found + 1;
            }
            if (text.StartsWith(q, StringComparison.Ordinal)) score += 40;
            else if (text.Contains(q, StringComparison.Ordinal)) score += 20;
            return score;
        }
    }
}
