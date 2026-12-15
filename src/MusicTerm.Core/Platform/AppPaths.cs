using System;
using System.IO;

namespace MusicTerm.Platform
{
    /// <summary>
    /// Where MusicTerm keeps its files, following each platform's conventions:
    /// <list type="bullet">
    /// <item>Windows: <c>%APPDATA%\MusicTerm</c> (settings) and <c>%LOCALAPPDATA%\MusicTerm</c> (cache)</item>
    /// <item>Linux/Fedora: <c>$XDG_CONFIG_HOME/musicterm</c> (default <c>~/.config/musicterm</c>),
    /// <c>$XDG_DATA_HOME/musicterm</c>, <c>$XDG_CACHE_HOME/musicterm</c></item>
    /// <item>Portable: set <c>MUSICTERM_HOME</c> (or pass <c>--data-dir</c>) and everything lives in that one folder.</item>
    /// </list>
    /// </summary>
    public sealed class AppPaths
    {
        public string ConfigDir { get; }
        public string DataDir { get; }
        public string CacheDir { get; }

        public string StateFile => Path.Combine(ConfigDir, "state.json");
        public string StatsFile => Path.Combine(DataDir, "stats.json");
        public string LibraryCacheFile => Path.Combine(CacheDir, "library.cache.json");
        public string PlaylistExportDir => Path.Combine(DataDir, "playlists");

        public AppPaths(string configDir, string dataDir, string cacheDir)
        {
            ConfigDir = configDir;
            DataDir = dataDir;
            CacheDir = cacheDir;
        }

        /// <summary>One folder for everything (portable mode and tests).</summary>
        public static AppPaths ForRoot(string root) =>
            new(root, root, Path.Combine(root, "cache"));

        public static AppPaths Detect(string? overrideRoot = null)
        {
            var root = overrideRoot;
            if (string.IsNullOrWhiteSpace(root))
                root = Environment.GetEnvironmentVariable("MUSICTERM_HOME");
            if (!string.IsNullOrWhiteSpace(root))
                return ForRoot(Path.GetFullPath(root));

            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            if (OperatingSystem.IsWindows())
            {
                var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return new AppPaths(
                    Path.Combine(roaming, "MusicTerm"),
                    Path.Combine(roaming, "MusicTerm"),
                    Path.Combine(local, "MusicTerm", "cache"));
            }

            if (OperatingSystem.IsMacOS())
            {
                var support = Path.Combine(home, "Library", "Application Support", "MusicTerm");
                return new AppPaths(support, support, Path.Combine(home, "Library", "Caches", "MusicTerm"));
            }

            // Linux and other Unix: XDG base directories.
            string Xdg(string variable, string fallbackRelative)
            {
                var v = Environment.GetEnvironmentVariable(variable);
                return !string.IsNullOrWhiteSpace(v) && Path.IsPathRooted(v)
                    ? v
                    : Path.Combine(home, fallbackRelative);
            }

            return new AppPaths(
                Path.Combine(Xdg("XDG_CONFIG_HOME", ".config"), "musicterm"),
                Path.Combine(Xdg("XDG_DATA_HOME", Path.Combine(".local", "share")), "musicterm"),
                Path.Combine(Xdg("XDG_CACHE_HOME", ".cache"), "musicterm"));
        }

        /// <summary>The user's Music folder ("~/Music" on Fedora, "C:\Users\you\Music" on Windows).</summary>
        public static string DefaultMusicDir()
        {
            try
            {
                var m = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
                if (!string.IsNullOrWhiteSpace(m)) return m;
            }
            catch { /* fall through */ }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Music");
        }

        public void EnsureCreated()
        {
            Directory.CreateDirectory(ConfigDir);
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(CacheDir);
        }
    }
}
