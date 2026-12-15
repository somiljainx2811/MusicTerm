using System;
using System.Runtime.InteropServices;
using MusicTerm.Core;
using MusicTerm.Rendering;

namespace MusicTerm.UI
{
    public sealed class AuthorMode : IMode
    {
        public const string Version = "2.0.0";
        public ModeType Type => ModeType.Author;

        public void OnEnter(MusicTermContext context) { }
        public void OnExit(MusicTermContext context) { }

        public void Render(MusicTermContext ctx)
        {
            var c = ctx.Canvas;
            c.Header("ABOUT");
            int y = Canvas.ContentTop;
            c.Row(y++, "  MusicTerm " + Version, Tone.Bright);
            c.Row(y++, "  A terminal-style music player", Tone.Dim);
            c.Row(y++, "  Created by Somil Jain", Tone.Normal);
            c.Row(y++, "  \u00A9 2026 All rights reserved", Tone.Dim);
            y++;
            c.Row(y++, "  Audio: " + ctx.Audio.BackendName, Tone.Dim);
            c.Row(y++, "  OS: " + RuntimeInformation.OSDescription, Tone.Dim);
            if (y < c.ContentBottom) c.Row(y++, "  Data: " + ctx.Paths.ConfigDir, Tone.Dim);
            c.Footer("F1 Now Playing  Ctrl+P Commands");
        }

        public bool HandleInput(ConsoleKeyInfo key, MusicTermContext ctx) => false;
    }
}
