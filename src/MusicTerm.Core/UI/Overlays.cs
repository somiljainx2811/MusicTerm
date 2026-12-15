using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MusicTerm.Commands;
using MusicTerm.Core;
using MusicTerm.Rendering;

namespace MusicTerm.UI
{
    /// <summary>
    /// A one-line text input drawn over the current mode. Replaces the old blocking <c>Console.ReadLine</c> prompts,
    /// which cannot exist in a GUI. Tab opens the native file/folder picker, Ctrl+V pastes from the clipboard.
    /// </summary>
    public sealed class PromptState
    {
        public bool Active { get; private set; }
        public string Title { get; private set; } = "";
        public string Text { get; private set; } = "";
        public string? Error { get; set; }
        private Action<string>? _onSubmit;
        private Func<Task<string?>>? _browse;

        public void Open(string title, string initial, Action<string> onSubmit, Func<Task<string?>>? browse = null)
        {
            Active = true; Title = title; Text = initial ?? ""; Error = null;
            _onSubmit = onSubmit; _browse = browse;
        }

        public void Close() { Active = false; _onSubmit = null; _browse = null; }

        public void SetText(string text) => Text = text;

        public bool HandleKey(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            bool ctrl = (key.Modifiers & ConsoleModifiers.Control) != 0;
            switch (key.Key)
            {
                case ConsoleKey.Escape: Close(); return true;
                case ConsoleKey.Enter:
                {
                    var text = Text.Trim().Trim('"');
                    if (text.Length == 0) { Close(); return true; }
                    var cb = _onSubmit; Close();
                    cb?.Invoke(text);
                    return true;
                }
                case ConsoleKey.Backspace:
                    if (ctrl) Text = TrimWord(Text);
                    else if (Text.Length > 0) Text = Text[..^1];
                    Error = null; return true;
                case ConsoleKey.Tab:
                    if (_browse != null)
                    {
                        var b = _browse;
                        _ = b().ContinueWith(t => ctx.Post(() => { if (t.IsCompletedSuccessfully && !string.IsNullOrEmpty(t.Result) && Active) Text = t.Result!; }));
                    }
                    return true;
                case ConsoleKey.V when ctrl:
                    _ = ctx.Host.GetClipboardTextAsync().ContinueWith(t => ctx.Post(() =>
                    {
                        if (t.IsCompletedSuccessfully && !string.IsNullOrEmpty(t.Result) && Active)
                            Text += t.Result!.Replace("\r", "").Replace("\n", "").Trim();
                    }));
                    return true;
                case ConsoleKey.U when ctrl: Text = ""; return true;
            }
            if (!ctrl && !char.IsControl(key.KeyChar)) { Text += key.KeyChar; Error = null; }
            return true; // modal: swallow everything else
        }

        private static string TrimWord(string s)
        {
            s = s.TrimEnd();
            int i = s.LastIndexOfAny(new[] { ' ', '/', '\\' });
            return i < 0 ? "" : s[..(i + 1)];
        }

        public void Draw(Canvas c)
        {
            if (!Active) return;
            int w = c.W, top = Canvas.ContentTop - 1;
            if (c.H < 9) top = 1;
            c.Row(top, "\u250C" + new string('\u2500', w - 2) + "\u2510", Tone.Accent);
            c.Row(top + 1, "\u2502" + (" " + Title).Trunc(w - 2).PadCells(w - 2) + "\u2502", Tone.Accent);

            string shown = "> " + Text;
            int room = w - 4;
            if (TextUtil.Width(shown) > room) shown = "\u2026" + shown[^Math.Max(1, room - 2)..];
            c.Row(top + 2, "\u2502 " + shown.Trunc(room).PadCells(room) + " \u2502", Tone.Bright);
            c.Buffer.Put(1 + 1 + TextUtil.Width(shown.Trunc(room)), top + 2, "_", Tone.Accent);

            string hint = Error ?? (_browse != null ? "Enter OK  Tab Browse  Ctrl+V Paste  Esc Cancel" : "Enter OK  Ctrl+V Paste  Esc Cancel");
            c.Row(top + 3, "\u2502 " + hint.Trunc(w - 4).PadCells(w - 4) + " \u2502", Error != null ? Tone.Error : Tone.Dim);
            c.Row(top + 4, "\u2514" + new string('\u2500', w - 2) + "\u2518", Tone.Accent);
        }
    }

    /// <summary>Ctrl+P: fuzzy-search every action in the app.</summary>
    public sealed class CommandPalette
    {
        public bool Active { get; private set; }
        public string Query { get; private set; } = "";
        public int Cursor { get; private set; }

        public void Open(MusicTermContext ctx) { Active = true; Query = ""; Cursor = 0; }
        public void Close() { Active = false; }

        public bool HandleKey(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            var results = ctx.Commands.Filter(Query);
            switch (key.Key)
            {
                case ConsoleKey.Escape: Close(); return true;
                case ConsoleKey.UpArrow: Cursor = results.Count == 0 ? 0 : (Cursor - 1 + results.Count) % results.Count; return true;
                case ConsoleKey.DownArrow: Cursor = results.Count == 0 ? 0 : (Cursor + 1) % results.Count; return true;
                case ConsoleKey.Enter:
                    if (results.Count > 0)
                    {
                        var cmd = results[Math.Clamp(Cursor, 0, results.Count - 1)];
                        Close();
                        cmd.Run(ctx);
                    }
                    return true;
                case ConsoleKey.Backspace:
                    if (Query.Length > 0) Query = Query[..^1];
                    Cursor = 0; return true;
            }
            if ((key.Modifiers & ConsoleModifiers.Control) == 0 && !char.IsControl(key.KeyChar)) { Query += key.KeyChar; Cursor = 0; }
            return true;
        }

        public void Draw(Canvas c, MusicTermContext ctx)
        {
            if (!Active) return;
            int w = c.W;
            var results = ctx.Commands.Filter(Query);
            Cursor = results.Count == 0 ? 0 : Math.Clamp(Cursor, 0, results.Count - 1);

            c.Row(0, "\u250C" + new string('\u2500', w - 2) + "\u2510", Tone.Accent);
            string q = "\u2502 > " + Query + "_";
            c.Row(1, (q.Trunc(w - 1).PadCells(w - 1)) + "\u2502", Tone.Bright);
            c.Row(2, "\u251C" + new string('\u2500', w - 2) + "\u2524", Tone.Accent);

            int top = 3, bottom = c.H - 2;
            int height = Math.Max(1, bottom - top);
            if (results.Count == 0) c.Row(top, "\u2502  No matching command", Tone.Dim);

            int start = Canvas.ScrollStart(Cursor, results.Count, height);
            for (int row = 0; row < height; row++)
            {
                int y = top + row;
                int i = start + row;
                if (i >= results.Count) { if (!(results.Count == 0 && row == 0)) c.Row(y, ""); continue; }
                var cmd = results[i];
                bool sel = i == Cursor;
                string hint = cmd.Hint;
                int labelRoom = w - 6 - (hint.Length > 0 ? TextUtil.Width(hint) + 1 : 0);
                string line = (sel ? "\u25B6 " : "  ") + cmd.Label.Trunc(labelRoom).PadCells(labelRoom + 1) + hint;
                c.Row(y, line.Trunc(w), sel ? Tone.Selected : Tone.Normal);
            }
            c.Row(c.H - 2, new string('\u2500', w), Tone.Accent);
            c.Row(c.H - 1, "Type to filter  \u2191\u2193  Enter Run  Esc Close".Trunc(w), Tone.Dim);
        }
    }
}
