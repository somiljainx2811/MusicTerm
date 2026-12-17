using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using MusicTerm.Platform;

#pragma warning disable CS0618 // IClipboard text helpers are marked obsolete in newer Avalonia 11.x, but still work

namespace MusicTerm
{
    /// <summary>The window side of <see cref="IHostServices"/>: native pickers, clipboard, window properties.</summary>
    internal sealed class AvaloniaHost : IHostServices
    {
        public const double ChromePixels = 7; // 1px border + 6px padding, each side

        private readonly Window _window;
        private readonly Action _quit;

        public AvaloniaHost(Window window, Action quit) { _window = window; _quit = quit; }

        public bool Topmost { get => _window.Topmost; set => _window.Topmost = value; }
        public double Opacity { get => _window.Opacity; set => _window.Opacity = value; }

        public void SetGridSize(int cols, int rows)
        {
            var (cw, ch) = TerminalView.CellSize;
            _window.Width = Math.Ceiling(cols * cw + 2 * ChromePixels);
            _window.Height = Math.Ceiling(rows * ch + 2 * ChromePixels);
        }

        public async Task<string?> PickFolderAsync(string title)
        {
            bool top = _window.Topmost;
            _window.Topmost = false; // a topmost window would otherwise cover the dialog on some Linux desktops
            try
            {
                var result = await _window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, AllowMultiple = false });
                return LocalPath(result.FirstOrDefault());
            }
            catch { return null; }
            finally { _window.Topmost = top; }
        }

        public async Task<string?> PickFileAsync(string title, string[] patterns)
        {
            bool top = _window.Topmost;
            _window.Topmost = false;
            try
            {
                var result = await _window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = title,
                    AllowMultiple = false,
                    FileTypeFilter = new[] { new FilePickerFileType("Supported files") { Patterns = patterns } },
                });
                return LocalPath(result.FirstOrDefault());
            }
            catch { return null; }
            finally { _window.Topmost = top; }
        }

        private static string? LocalPath(IStorageItem? item)
        {
            var uri = item?.Path;
            return uri != null && uri.IsAbsoluteUri && uri.IsFile ? uri.LocalPath : null;
        }

        public async Task<string?> GetClipboardTextAsync()
        {
            try { return _window.Clipboard == null ? null : await _window.Clipboard.TryGetTextAsync(); }
            catch { return null; }
        }

        public async Task SetClipboardTextAsync(string text)
        {
            try { if (_window.Clipboard != null) await _window.Clipboard.SetTextAsync(text); }
            catch { /* clipboard unavailable */ }
        }

        public void OpenFolder(string path)
        {
            try
            {
                var psi = new ProcessStartInfo { UseShellExecute = false };
                if (OperatingSystem.IsWindows()) psi.FileName = "explorer.exe";
                else if (OperatingSystem.IsMacOS()) psi.FileName = "open";
                else psi.FileName = "xdg-open";
                psi.ArgumentList.Add(path);
                Process.Start(psi);
            }
            catch { /* no file manager available */ }
        }

        public void RequestExit() => _quit();

        public void BringToFront()
        {
            if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
            _window.Activate();
        }
    }
}
