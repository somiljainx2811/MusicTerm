using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MusicTerm.Remote;

namespace MusicTerm.Input
{
    /// <summary>Command-line options: <c>musicterm --next</c> controls a running player, <c>--data-dir</c> selects a portable folder.</summary>
    public sealed class CliArgs
    {
        public string? DataDir { get; private set; }
        public string? Command { get; private set; }
        public bool Help { get; private set; }
        public bool Version { get; private set; }
        public string? Error { get; private set; }

        public static readonly string Usage =
@"MusicTerm - a terminal-style music player

Usage:
  musicterm [--data-dir <folder>]    start the player (portable if --data-dir is given)
  musicterm --<command>              control a running player

Commands:
  --play-pause  --play  --pause  --stop  --next  --prev
  --volume-up   --volume-down    --mute  --shuffle  --repeat
  --favorite    --status         --show  --toggle-top
  --sleep <minutes>              pause after N minutes (0 cancels)
  --quit

Other:
  --version, --help

Tip: bind these to media keys (GNOME Settings > Keyboard > Custom Shortcuts on Fedora).";

        private static readonly HashSet<string> Commands = BuildCommandSet();

        private static HashSet<string> BuildCommandSet()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var n in RemoteCommands.Names)
            {
                var name = n.Split(' ')[0];
                if (name != "ping") set.Add(name);
            }
            return set;
        }

        public static CliArgs Parse(string[] args)
        {
            var r = new CliArgs();
            for (int i = 0; i < args.Length; i++)
            {
                var a = args[i];
                if (a is "-h" or "--help" or "/?") { r.Help = true; continue; }
                if (a is "-v" or "--version") { r.Version = true; continue; }
                if (a == "--data-dir")
                {
                    if (i + 1 >= args.Length) { r.Error = "--data-dir needs a folder"; return r; }
                    r.DataDir = args[++i]; continue;
                }
                if (a.StartsWith("--data-dir=", StringComparison.Ordinal)) { r.DataDir = a["--data-dir=".Length..]; continue; }

                if (a.StartsWith("--", StringComparison.Ordinal) && Commands.Contains(a[2..]))
                {
                    var name = a[2..].ToLowerInvariant();
                    if (name == "sleep")
                    {
                        if (i + 1 < args.Length && int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var m) && m >= 0)
                        { r.Command = m == 0 ? "sleep" : "sleep " + m.ToString(CultureInfo.InvariantCulture); i++; }
                        else { r.Error = "--sleep needs a number of minutes"; return r; }
                    }
                    else r.Command = name;
                    continue;
                }
                r.Error = "Unknown option: " + a + "\n\n" + Usage;
                return r;
            }
            return r;
        }

        /// <summary>Instances with different data folders must not talk to each other, so the folder is part of the pipe name.</summary>
        public string PipeName
        {
            get
            {
                var baseName = RemoteControl.DefaultPipeName();
                if (string.IsNullOrWhiteSpace(DataDir)) return baseName;
                var hash = SHA1.HashData(Encoding.UTF8.GetBytes(System.IO.Path.GetFullPath(DataDir)));
                return baseName + "-" + Convert.ToHexString(hash, 0, 4).ToLowerInvariant();
            }
        }
    }
}
