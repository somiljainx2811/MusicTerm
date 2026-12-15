using System;
using MusicTerm.Core;

namespace MusicTerm.UI
{
    public interface IMode
    {
        ModeType Type { get; }
        void OnEnter(MusicTermContext context);
        void OnExit(MusicTermContext context);

        /// <summary>Draw into <c>context.Canvas</c>. The screen is cleared before every frame.</summary>
        void Render(MusicTermContext context);

        bool HandleInput(ConsoleKeyInfo key, MusicTermContext context);

        /// <summary>A left click on a grid cell (below the draggable header). Return true if handled.</summary>
        bool HandleClick(int col, int row, MusicTermContext context) => false;
    }
}
