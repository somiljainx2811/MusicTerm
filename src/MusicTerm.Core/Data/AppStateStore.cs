using System;
using System.IO;
using System.Text.Json;
using MusicTerm.Platform;

namespace MusicTerm.Data
{
    /// <summary>Reads and writes state.json atomically, with a backup and a one-time import of the old Windows-era file.</summary>
    public sealed class AppStateStore
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };

        private readonly string _file;
        public string? LegacyFile { get; set; }

        public AppStateStore(string file) { _file = file; }

        public AppState? Load()
        {
            if (AtomicFile.TryReadWithBackup(_file, IsValid, out var json))
                return Parse(json);

            // First run of the new version: pick up the state.json the old build wrote next to the program.
            if (LegacyFile != null && File.Exists(LegacyFile))
            {
                try { return Parse(File.ReadAllText(LegacyFile)); } catch { return null; }
            }
            return null;
        }

        private static bool IsValid(string json) => Parse(json) != null;

        private static AppState? Parse(string json)
        {
            try { return JsonSerializer.Deserialize<AppState>(json, Options); }
            catch { return null; }
        }

        public void Save(AppState state) => AtomicFile.WriteAllText(_file, JsonSerializer.Serialize(state, Options));
    }
}
