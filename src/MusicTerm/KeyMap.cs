using System;
using Avalonia.Input;
using MusicTerm.Input;

namespace MusicTerm
{
    /// <summary>Avalonia key events to the ConsoleKeyInfo the core understands.</summary>
    internal static class KeyMap
    {
        /// <summary>
        /// Keys that are not text (function keys, arrows, Enter...) and any key pressed with Ctrl or Alt. Plain letters,
        /// digits and punctuation return null here: they arrive through TextInput so that every keyboard layout types
        /// the right character.
        /// </summary>
        public static ConsoleKeyInfo? FromKeyDown(Key key, KeyModifiers mods)
        {
            bool ctrl = (mods & KeyModifiers.Control) != 0, alt = (mods & KeyModifiers.Alt) != 0, shift = (mods & KeyModifiers.Shift) != 0;

            ConsoleKey? special = key switch
            {
                Key.F1 => ConsoleKey.F1, Key.F2 => ConsoleKey.F2, Key.F3 => ConsoleKey.F3, Key.F4 => ConsoleKey.F4,
                Key.F5 => ConsoleKey.F5, Key.F6 => ConsoleKey.F6, Key.F7 => ConsoleKey.F7, Key.F8 => ConsoleKey.F8,
                Key.F9 => ConsoleKey.F9, Key.F10 => ConsoleKey.F10, Key.F11 => ConsoleKey.F11, Key.F12 => ConsoleKey.F12,
                Key.Up => ConsoleKey.UpArrow, Key.Down => ConsoleKey.DownArrow, Key.Left => ConsoleKey.LeftArrow, Key.Right => ConsoleKey.RightArrow,
                Key.Enter => ConsoleKey.Enter, Key.Escape => ConsoleKey.Escape, Key.Tab => ConsoleKey.Tab, Key.Back => ConsoleKey.Backspace,
                Key.Delete => ConsoleKey.Delete, Key.Home => ConsoleKey.Home, Key.End => ConsoleKey.End,
                Key.PageUp => ConsoleKey.PageUp, Key.PageDown => ConsoleKey.PageDown, Key.Space => ConsoleKey.Spacebar,
                _ => null,
            };

            if (special != null)
            {
                char ch = special switch
                {
                    ConsoleKey.Enter => '\r', ConsoleKey.Escape => '\u001b', ConsoleKey.Tab => '\t',
                    ConsoleKey.Backspace => '\b', ConsoleKey.Spacebar => ' ', _ => '\0',
                };
                if (ctrl && ch == ' ') ch = '\0';
                return new ConsoleKeyInfo(ch, special.Value, shift, alt, ctrl);
            }

            if (!ctrl && !alt) return null;

            ConsoleKey? chord = key switch
            {
                >= Key.A and <= Key.Z => ConsoleKey.A + (key - Key.A),
                >= Key.D0 and <= Key.D9 => ConsoleKey.D0 + (key - Key.D0),
                Key.OemPlus => ConsoleKey.OemPlus, Key.OemMinus => ConsoleKey.OemMinus,
                Key.OemComma => ConsoleKey.OemComma, Key.OemPeriod => ConsoleKey.OemPeriod,
                _ => null,
            };
            return chord == null ? null : new ConsoleKeyInfo('\0', chord.Value, shift, alt, ctrl);
        }

        /// <summary>Text typed by the user; control characters and keys already handled by KeyDown are skipped.</summary>
        public static bool TryFromText(char c, out ConsoleKeyInfo info)
        {
            info = default;
            if (char.IsControl(c) || c == ' ') return false;
            info = KeyChars.FromChar(c);
            return true;
        }
    }
}
