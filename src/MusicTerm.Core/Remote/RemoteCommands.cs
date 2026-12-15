using System;
using System.Globalization;
using MusicTerm.Audio;
using MusicTerm.Core;
using MusicTerm.Rendering;

namespace MusicTerm.Remote
{
    /// <summary>The text commands understood over the control pipe (<c>musicterm --next</c> sends "next").</summary>
    public static class RemoteCommands
    {
        public static readonly string[] Names =
        {
            "ping", "play-pause", "play", "pause", "stop", "next", "prev", "volume-up", "volume-down", "mute",
            "shuffle", "repeat", "favorite", "status", "show", "toggle-top", "sleep <minutes>", "quit"
        };

        public static string Execute(MusicTermContext ctx, string line)
        {
            var parts = (line ?? string.Empty).Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "error: empty command";
            var a = ctx.Audio;

            switch (parts[0].ToLowerInvariant())
            {
                case "ping": return "pong";
                case "play-pause": a.TogglePlayPause(); return Status(ctx);
                case "play": a.Play(); return Status(ctx);
                case "pause": a.Pause(); return Status(ctx);
                case "stop": a.Pause(); a.SeekToSeconds(0); return Status(ctx);
                case "next": a.PlayNext(); return Status(ctx);
                case "prev": a.PlayPrevious(); return Status(ctx);
                case "volume-up": a.AdjustVolume(0.05f); return Status(ctx);
                case "volume-down": a.AdjustVolume(-0.05f); return Status(ctx);
                case "mute": a.Volume = a.Volume > 0 ? 0f : 1f; return Status(ctx);
                case "shuffle": a.IsShuffled = !a.IsShuffled; return Status(ctx);
                case "repeat": a.RepeatMode = (RepeatMode)(((int)a.RepeatMode + 1) % 3); return Status(ctx);
                case "favorite": ctx.ToggleFavoriteCurrent(); return Status(ctx);
                case "toggle-top": ctx.SetTopmost(!ctx.Host.Topmost); return "always on top: " + (ctx.Host.Topmost ? "on" : "off");
                case "show": ctx.Host.BringToFront(); return "ok";
                case "status": return Status(ctx);
                case "sleep":
                    if (parts.Length > 1 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var m) && m > 0)
                    { a.Sleep.StartMinutes(m); return a.Sleep.Describe(); }
                    a.Sleep.Cancel(); return a.Sleep.Describe();
                case "quit": ctx.RequestExit(); return "bye";
                default: return "error: unknown command '" + parts[0] + "'";
            }
        }

        public static string Status(MusicTermContext ctx)
        {
            var a = ctx.Audio;
            var t = a.CurrentTrack;
            if (t == null) return "stopped";
            return $"{(a.IsPlaying ? "playing" : "paused")}: {t.Display} [{TextUtil.FormatTime(a.Position)}/{TextUtil.FormatTime(a.Duration)}] vol {(int)Math.Round(a.Volume * 100)}%";
        }
    }
}
