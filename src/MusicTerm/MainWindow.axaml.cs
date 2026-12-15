using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using MusicTerm.Audio;
using MusicTerm.Core;
using MusicTerm.Platform;
using MusicTerm.Rendering;

namespace MusicTerm
{
    public partial class MainWindow : Window
    {
        private readonly MusicTermContext _ctx;
        private readonly DispatcherTimer _timer;
        private int _intervalMs = 60;
        private string _chromeTheme = "";
        private Theme? _lastShownTheme;
        private bool _opened;

        public MainWindow() : this(new LaunchInfo(null, "musicterm-designer")) { }

        internal MainWindow(LaunchInfo launch)
        {
            InitializeComponent();

            var host = new AvaloniaHost(this, () => Dispatcher.UIThread.Post(Close));
            var backend = CreateBackend();

            _ctx = new MusicTermContext(new MusicTermOptions
            {
                Paths = AppPaths.Detect(launch.DataDir),
                Host = host,
                Backend = backend,
                Tags = new TagLibReader(),
                PipeName = launch.PipeName,
                LegacyStateFile = FindLegacyState(),
            });

            AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
            TextInput += OnTextInput;
            PointerPressed += OnPointerPressed;
            PointerWheelChanged += OnWheel;
            PositionChanged += OnPositionChanged;
            Opened += OnOpened;
            Closing += OnClosing;

            _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(_intervalMs), DispatcherPriority.Render, OnTick);
            ApplyChrome(true);
            UpdateMenu();
        }

        private static IPlaybackBackend CreateBackend()
        {
            bool forceFfmpeg = string.Equals(Environment.GetEnvironmentVariable("MUSICTERM_BACKEND"), "ffmpeg", StringComparison.OrdinalIgnoreCase);
            if (OperatingSystem.IsWindows() && !forceFfmpeg) return new NAudioBackend();
            return BackendFactory.CreateFfmpegBackend();
        }

        /// <summary>The state.json the old Windows-only build kept next to the program or in the working folder.</summary>
        private static string? FindLegacyState()
        {
            foreach (var dir in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                var p = Path.Combine(dir, "state.json");
                if (File.Exists(p)) return p;
            }
            return null;
        }

        // ── lifecycle ────────────────────────────────────────────────────────

        private void OnOpened(object? sender, EventArgs e)
        {
            _opened = true;
            if (_ctx.WindowX is int x && _ctx.WindowY is int y)
            {
                var p = new PixelPoint(x, y);
                if (Screens.All.Any(s => s.WorkingArea.Contains(p))) Position = p;
            }
            Term.Focus();
            _timer.Start();
            OnTick(null, EventArgs.Empty);
        }

        private void OnClosing(object? sender, WindowClosingEventArgs e)
        {
            _timer.Stop();
            _ctx.Dispose();
        }

        private void OnPositionChanged(object? sender, PixelPointEventArgs e)
        {
            if (!_opened) return;
            _ctx.WindowX = e.Point.X;
            _ctx.WindowY = e.Point.Y;
            _ctx.MarkDirty();
        }

        // ── frame loop ───────────────────────────────────────────────────────

        private void OnTick(object? sender, EventArgs e)
        {
            try
            {
                bool changed = _ctx.Tick();
                var theme = _ctx.PresentationTheme;
                if (changed || !ReferenceEquals(theme, _lastShownTheme))
                {
                    Term.Present(_ctx.Screen, theme);
                    _lastShownTheme = theme;
                }
                ApplyChrome(false);

                int ms = _ctx.SuggestedIntervalMs;
                if (ms != _intervalMs) { _intervalMs = ms; _timer.Interval = TimeSpan.FromMilliseconds(ms); }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("MusicTerm frame error: " + ex);
            }
        }

        /// <summary>Window background and border follow the theme.</summary>
        private void ApplyChrome(bool force)
        {
            var t = _ctx.Theme;
            if (!force && t.Name == _chromeTheme) return;
            _chromeTheme = t.Name;
            var bg = new SolidColorBrush(Color.FromRgb(t.Background.R, t.Background.G, t.Background.B));
            var border = new SolidColorBrush(Color.FromRgb(t.Border.R, t.Border.G, t.Border.B));
            Background = bg; Frame.Background = bg; Frame.BorderBrush = border;
        }

        // ── input ────────────────────────────────────────────────────────────

        private void OnKeyDown(object? sender, KeyEventArgs e)
        {
            var info = KeyMap.FromKeyDown(e.Key, e.KeyModifiers);
            if (info == null) return;
            _ctx.Input.EnqueueKey(info.Value);
            e.Handled = true;
        }

        private void OnTextInput(object? sender, TextInputEventArgs e)
        {
            if (string.IsNullOrEmpty(e.Text)) return;
            foreach (var ch in e.Text)
                if (KeyMap.TryFromText(ch, out var info)) _ctx.Input.EnqueueKey(info);
            e.Handled = true;
        }

        private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;

            // Clicks on the grid below the header go to the active screen; the header box (and the frame) drag the window.
            if (Term.TryHit(e.GetPosition(Term), out int col, out int row) && row >= MusicTerm.Rendering.Canvas.HeaderRows)
            {
                _ctx.Click(col, row);
                e.Handled = true;
                return;
            }
            BeginMoveDrag(e);
        }

        private void OnWheel(object? sender, PointerWheelEventArgs e)
        {
            _ctx.Audio.AdjustVolume(e.Delta.Y > 0 ? 0.05f : -0.05f);
            e.Handled = true;
        }

        // ── context menu ─────────────────────────────────────────────────────

        private void UpdateMenu() =>
            AlwaysOnTopMenuItem.Header = _ctx.Host.Topmost ? "\u2713 Always on top" : "Always on top";

        private void ToggleAlwaysOnTopMenu(object? sender, RoutedEventArgs e)
        {
            _ctx.SetTopmost(!_ctx.Host.Topmost);
            UpdateMenu();
        }

        private void OpenPalette(object? sender, RoutedEventArgs e) => _ctx.Palette.Open(_ctx);
        private void CloseWindow(object? sender, RoutedEventArgs e) => Close();
    }
}
