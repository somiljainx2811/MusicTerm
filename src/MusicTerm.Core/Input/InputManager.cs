using System;
using System.Collections.Concurrent;
using MusicTerm.Audio;
using MusicTerm.Core;
using MusicTerm.UI;

namespace MusicTerm.Input
{
    /// <summary>
    /// Routes keys. Order: text prompt, command palette, Ctrl shortcuts, the active mode, then global keys.
    /// Keys are queued by the window (any thread) and handled on the UI thread in <see cref="Poll"/>.
    /// </summary>
    public sealed class InputManager
    {
        private readonly MusicTermContext _context;
        private readonly ConcurrentQueue<ConsoleKeyInfo> _queued = new();

        public event EventHandler? InputProcessed;

        public InputManager(MusicTermContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        public void EnqueueKey(ConsoleKeyInfo key) => _queued.Enqueue(key);

        public void Poll()
        {
            int budget = 64; // never let a key-repeat flood starve rendering
            while (budget-- > 0 && _queued.TryDequeue(out var key))
            {
                _context.UiContext.NotifyInput();
                if (Dispatch(key)) InputProcessed?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool Dispatch(ConsoleKeyInfo key)
        {
            if (_context.Prompt.Active) return _context.Prompt.HandleKey(key, _context);
            if (_context.Palette.Active) return _context.Palette.HandleKey(key, _context);

            if ((key.Modifiers & ConsoleModifiers.Control) != 0 && HandleControl(key)) return true;

            if (_context.Modes.Active?.HandleInput(key, _context) == true) return true;
            return HandleGlobal(key);
        }

        private bool HandleControl(ConsoleKeyInfo key)
        {
            switch (key.Key)
            {
                case ConsoleKey.P: _context.Palette.Open(_context); return true;
                case ConsoleKey.F: _context.Modes.Switch(ModeType.LyricSearch); return true;
                case ConsoleKey.Q: _context.RequestExit(); return true;
                case ConsoleKey.UpArrow: _context.Audio.AdjustVolume(0.05f); return true;
                case ConsoleKey.DownArrow: _context.Audio.AdjustVolume(-0.05f); return true;
                case ConsoleKey.RightArrow: _context.Audio.SeekRelative(TimeSpan.FromSeconds(30)); return true;
                case ConsoleKey.LeftArrow: _context.Audio.SeekRelative(TimeSpan.FromSeconds(-30)); return true;
            }
            return false;
        }

        private bool HandleGlobal(ConsoleKeyInfo key)
        {
            var a = _context.Audio;
            bool shift = (key.Modifiers & ConsoleModifiers.Shift) != 0;

            switch (key.Key)
            {
                case ConsoleKey.Escape:
                    // Esc steps back to Now Playing; from Now Playing it quits (as in the original).
                    if (_context.Modes.Active?.Type != ModeType.NowPlaying) _context.Modes.Switch(ModeType.NowPlaying);
                    else _context.RequestExit();
                    return true;
                case ConsoleKey.Q: _context.RequestExit(); return true;

                case ConsoleKey.F1: _context.Modes.Switch(ModeType.NowPlaying); return true;
                case ConsoleKey.F2: _context.Modes.Switch(ModeType.Library); return true;
                case ConsoleKey.F3: _context.Modes.Switch(ModeType.Lyrics); return true;
                case ConsoleKey.F4: _context.Modes.Switch(ModeType.Settings); return true;
                case ConsoleKey.F5: _context.Modes.Switch(ModeType.Instruction); return true;
                case ConsoleKey.F6: _context.Modes.Switch(ModeType.Playlist); return true;
                case ConsoleKey.F7: _context.Modes.Switch(ModeType.Author); return true;
                case ConsoleKey.F8: _context.Modes.Switch(ModeType.Visualizer); return true;
                case ConsoleKey.F9: _context.Modes.Switch(ModeType.Stats); return true;

                case ConsoleKey.Spacebar: a.TogglePlayPause(); return true;

                case ConsoleKey.LeftArrow: a.SeekRelative(TimeSpan.FromSeconds(shift ? -30 : -5)); return true;
                case ConsoleKey.RightArrow: a.SeekRelative(TimeSpan.FromSeconds(shift ? 30 : 5)); return true;
                // Library / Playlist modes scroll with the arrows themselves; if we get here the mode declined.
                case ConsoleKey.UpArrow: a.AdjustVolume(0.05f); return true;
                case ConsoleKey.DownArrow: a.AdjustVolume(-0.05f); return true;

                case ConsoleKey.Add:
                case ConsoleKey.OemPlus: a.AdjustPlaybackSpeed(0.1); return true;
                case ConsoleKey.Subtract:
                case ConsoleKey.OemMinus: a.AdjustPlaybackSpeed(-0.1); return true;
                case ConsoleKey.D0: a.SetPlaybackSpeed(1.0); _context.Toast("Speed 1.0x"); return true;

                case ConsoleKey.R:
                    a.RepeatMode = (RepeatMode)(((int)a.RepeatMode + 1) % 3);
                    _context.Toast("Repeat: " + a.RepeatMode); return true;
                case ConsoleKey.S:
                    a.IsShuffled = !a.IsShuffled;
                    _context.Toast("Shuffle " + (a.IsShuffled ? "on" : "off")); return true;
                case ConsoleKey.M:
                    a.Volume = a.Volume > 0 ? 0f : 1f; return true;
                case ConsoleKey.N: a.PlayNext(); return true;
                case ConsoleKey.P: a.PlayPrevious(); return true;

                case ConsoleKey.F: _context.ToggleFavoriteCurrent(); return true;
                case ConsoleKey.T: _context.Toast(a.Sleep.Cycle()); return true;
                case ConsoleKey.E:
                    a.Equalizer = Audio.Dsp.EqPresets.Next(a.Equalizer);
                    _context.MarkDirty();
                    _context.Toast("EQ: " + a.Equalizer.Name); return true;
                case ConsoleKey.Y: _context.CopyNowPlaying(); return true;
            }
            return false;
        }
    }
}
