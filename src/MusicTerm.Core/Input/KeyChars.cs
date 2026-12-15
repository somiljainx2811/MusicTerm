using System;

namespace MusicTerm.Input
{
    /// <summary>
    /// Maps a typed character to the ConsoleKeyInfo the modes expect. Typed text (not physical keys) drives hotkeys and
    /// text fields, so non-US keyboard layouts type the right characters; only the key code is approximated here.
    /// </summary>
    public static class KeyChars
    {
        public static ConsoleKeyInfo FromChar(char c)
        {
            ConsoleKey key;
            if (c >= 'a' && c <= 'z') key = ConsoleKey.A + (c - 'a');
            else if (c >= 'A' && c <= 'Z') key = ConsoleKey.A + (c - 'A');
            else if (c >= '0' && c <= '9') key = ConsoleKey.D0 + (c - '0');
            else key = c switch
            {
                ' ' => ConsoleKey.Spacebar,
                '/' => ConsoleKey.Oem2,
                ',' => ConsoleKey.OemComma,
                '.' => ConsoleKey.OemPeriod,
                '-' or '_' => ConsoleKey.OemMinus,
                '+' or '=' => ConsoleKey.OemPlus,
                '[' => ConsoleKey.Oem4,
                ']' => ConsoleKey.Oem6,
                ';' or ':' => ConsoleKey.Oem1,
                '\'' or '"' => ConsoleKey.Oem7,
                '\\' => ConsoleKey.Oem5,
                _ => ConsoleKey.NoName,
            };
            return new ConsoleKeyInfo(c, key, shift: char.IsUpper(c), alt: false, control: false);
        }
    }
}
