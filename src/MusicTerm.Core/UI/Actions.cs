using System;
using System.IO;
using MusicTerm.Core;

namespace MusicTerm.UI
{
    /// <summary>Operations shared by the settings screen, the command palette and the library.</summary>
    internal static class Actions
    {
        public static void PromptMusicFolder(MusicTermContext ctx)
        {
            ctx.Prompt.Open("Music folder", ctx.Library.RootPath ?? "", path =>
            {
                if (!Directory.Exists(path)) { ctx.Toast("Folder not found"); return; }
                ctx.SetMusicFolder(path);
            }, () => ctx.Host.PickFolderAsync("Choose your music folder"));
        }

        public static void PromptLyricsFolder(MusicTermContext ctx)
        {
            ctx.Prompt.Open("Lyrics folder (.lrc / .srt)", ctx.LyricsRootPath ?? "", path =>
            {
                if (!Directory.Exists(path)) { ctx.Toast("Folder not found"); return; }
                ctx.SetLyricsFolder(path);
            }, () => ctx.Host.PickFolderAsync("Choose your lyrics folder"));
        }
    }
}
