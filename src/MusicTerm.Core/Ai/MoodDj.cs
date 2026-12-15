using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using MusicTerm.Library;

namespace MusicTerm.Ai
{
    public sealed record MixCandidate(int Id, Track Track);
    public sealed record MixResult(string Name, List<Track> Tracks);

    /// <summary>
    /// "Mood DJ": describe a vibe in words and a local model picks matching tracks from your own library.
    /// The model only ever sees tag text (title, artist, album, genre, year) of up to a few hundred songs, and its answer
    /// is validated against that list, so it cannot invent tracks you don't have.
    /// </summary>
    public static class MoodDj
    {
        public const int MaxCandidates = 300;

        public static JsonObject Schema() => new()
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["playlist_name"] = new JsonObject { ["type"] = "string" },
                ["track_ids"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "integer" } },
            },
            ["required"] = new JsonArray("playlist_name", "track_ids"),
        };

        /// <summary>Everything if the library is small; otherwise favorites and most-played first, then a random sample.</summary>
        public static List<MixCandidate> PickCandidates(IReadOnlyList<Track> library, Favorites favorites, ListeningStats stats,
            Random rng, int max = MaxCandidates)
        {
            IEnumerable<Track> chosen;
            if (library.Count <= max) chosen = library;
            else
            {
                var priority = library.Where(t => favorites.Contains(t.Path) || stats.PlayCount(t.Path) > 2).Take(max / 3).ToList();
                var set = new HashSet<string>(priority.Select(t => t.Path));
                var rest = library.Where(t => !set.Contains(t.Path)).OrderBy(_ => rng.Next()).Take(max - priority.Count);
                chosen = priority.Concat(rest);
            }
            int id = 1;
            return chosen.Select(t => new MixCandidate(id++, t)).ToList();
        }

        public static (string System, string User) BuildPrompt(string request, IReadOnlyList<MixCandidate> candidates, int wanted)
        {
            const string system =
                "You are a music DJ. You are given a request and a numbered list of songs from the listener's library. " +
                "Pick songs from the list that fit the request and order them as a good listening sequence. " +
                "Use only ids that appear in the list. Reply with JSON only.";

            var sb = new StringBuilder();
            sb.Append("Request: ").Append(request.Trim()).Append('\n');
            sb.Append("Pick up to ").Append(wanted).Append(" songs.\nSongs (id|artist|title|album|genre|year):\n");
            foreach (var c in candidates)
            {
                var t = c.Track;
                sb.Append(c.Id).Append('|').Append(Clean(t.Artist)).Append('|').Append(Clean(t.Title)).Append('|')
                  .Append(Clean(t.Album)).Append('|').Append(Clean(t.Genre)).Append('|').Append(t.Year == 0 ? "" : t.Year.ToString()).Append('\n');
            }
            return (system, sb.ToString());
        }

        private static string Clean(string s) => s.Replace('|', '/').Replace('\n', ' ').Trim();

        /// <summary>Parse and validate the model's JSON. Unknown ids and duplicates are dropped.</summary>
        public static MixResult ParseResponse(string json, IReadOnlyList<MixCandidate> candidates, int wanted)
        {
            json = StripFences(json);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            string name = "AI Mix";
            if (root.TryGetProperty("playlist_name", out var n) && n.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(n.GetString()))
                name = n.GetString()!.Trim();
            if (name.Length > 40) name = name[..40].TrimEnd();

            var byId = candidates.ToDictionary(c => c.Id, c => c.Track);
            var seen = new HashSet<int>();
            var tracks = new List<Track>();
            if (root.TryGetProperty("track_ids", out var ids) && ids.ValueKind == JsonValueKind.Array)
            {
                foreach (var e in ids.EnumerateArray())
                {
                    int id;
                    if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var i)) id = i;
                    else if (e.ValueKind == JsonValueKind.String && int.TryParse(e.GetString(), out var si)) id = si;
                    else continue;
                    if (byId.TryGetValue(id, out var track) && seen.Add(id)) tracks.Add(track);
                    if (tracks.Count >= wanted) break;
                }
            }
            return new MixResult(name, tracks);
        }

        private static string StripFences(string s)
        {
            s = s.Trim();
            if (s.StartsWith("```", StringComparison.Ordinal))
            {
                int nl = s.IndexOf('\n');
                if (nl > 0) s = s[(nl + 1)..];
                int end = s.LastIndexOf("```", StringComparison.Ordinal);
                if (end >= 0) s = s[..end];
            }
            return s.Trim();
        }

        public static async Task<MixResult> GenerateAsync(OllamaClient client, string model, string request,
            IReadOnlyList<Track> library, Favorites favorites, ListeningStats stats, int wanted = 15, CancellationToken ct = default)
        {
            var candidates = PickCandidates(library, favorites, stats, new Random());
            if (candidates.Count == 0) throw new InvalidOperationException("The library is empty.");
            var (system, user) = BuildPrompt(request, candidates, wanted);
            var json = await client.ChatJsonAsync(model, system, user, Schema(), ct).ConfigureAwait(false);
            var result = ParseResponse(json, candidates, wanted);
            if (result.Tracks.Count == 0) throw new InvalidDataException("The model did not pick any songs from your library. Try rephrasing, or a larger model.");
            return result;
        }
    }
}
