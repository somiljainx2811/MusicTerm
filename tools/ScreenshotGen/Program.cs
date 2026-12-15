using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MusicTerm.Audio;
using MusicTerm.Audio.Dsp;
using MusicTerm.Core;
using MusicTerm.Diagnostics;
using MusicTerm.Library;
using MusicTerm.Platform;
using MusicTerm.Rendering;
using MusicTerm.UI;

// Renders MusicTerm's real screens (the same code the app runs) into SVG files, using a made-up demo library.
// Window chrome is approximated; the grid content is exactly what the app draws.

var outDir = args.Length > 0 ? args[0] : "docs/screenshots";
Directory.CreateDirectory(outDir);

var work = Path.Combine(Path.GetTempPath(), "mt-shots-" + Guid.NewGuid().ToString("N")[..8]);
var music = Path.Combine(work, "music");
Directory.CreateDirectory(music);

string[] songs =
{
    "Aurora Lane - Midnight Signal", "Aurora Lane - Glass Rivers", "Velvet Harbor - Slow Tide",
    "Velvet Harbor - Paper Lanterns", "North Fields - Last Train Home", "North Fields - Open Sky",
    "Kite & Compass - Golden Hour", "Kite & Compass - Static Bloom", "Pale Orchard - Small Hours",
    "Pale Orchard - Violet Rain", "Neon Meadow - Afterglow", "Neon Meadow - City of Echoes",
};
foreach (var s in songs) File.WriteAllText(Path.Combine(music, s + ".mp3"), "x");

// original, made-up lyrics for the demo (not from any real song)
File.WriteAllText(Path.Combine(music, "Aurora Lane - Midnight Signal.lrc"), string.Join("\n", new[]
{
    "[00:08.00]Static on the window, city asleep",
    "[00:14.50]I keep a little light on for the signal I keep",
    "[00:21.00]Every wire hums a name I almost know",
    "[00:28.00]Tell me where the quiet goes",
    "[00:36.00]Midnight signal, carry me home",
    "[00:43.00]Through the glow of a thousand windows",
    "[00:50.00]Midnight signal, I'm not alone",
    "[00:57.00]Under the hum of the radio",
}));

var tags = new DemoTags();
var backend = new DemoBackend();
var host = new NullHost();
var ctx = new MusicTermContext(new MusicTermOptions
{
    Paths = AppPaths.ForRoot(Path.Combine(work, "cfg")), Host = host, Backend = backend, Tags = tags,
    BackgroundWork = false, EnableRemoteControl = false,
});
ctx.SetMusicFolder(music);
ctx.Tick();

// state for a lively demo
var lib = ctx.Library.Tracks;
Track Find(string title) => lib.First(t => t.Title == title);
ctx.Favorites.Toggle(Find("Midnight Signal").Path);
ctx.Favorites.Toggle(Find("Golden Hour").Path);
ctx.Favorites.Toggle(Find("Slow Tide").Path);
ctx.Playlists.CreatePlaylist("Late Night Drive");
foreach (var t in new[] { "Midnight Signal", "Afterglow", "City of Echoes", "Slow Tide" }) ctx.Playlists.AddTrackToPlaylist("Late Night Drive", Find(t).Path);
ctx.Playlists.CreatePlaylist("Focus");
foreach (var t in new[] { "Small Hours", "Open Sky", "Glass Rivers" }) ctx.Playlists.AddTrackToPlaylist("Focus", Find(t).Path);

var rng = new Random(11);
foreach (var (title, plays) in new[] { ("Midnight Signal", 9), ("Golden Hour", 6), ("Slow Tide", 4), ("Afterglow", 3) })
{
    for (int p = 0; p < plays; p++) { ctx.Stats.OnTrackStarted(Find(title).Path); for (int k = 0; k < 8; k++) ctx.Stats.AddListening(5, 200); }
}
foreach (var (d, secs) in new[] { (6, 1800.0), (5, 3600.0), (4, 900.0), (3, 5400.0), (2, 2700.0), (1, 4200.0), (0, 3000.0) })
    ctx.Stats.Daily[DateTime.Now.Date.AddDays(-d).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)] = secs;

ctx.Audio.Equalizer = EqPresets.ByName("Bass Boost");
for (int k = 0; k < 14; k++) ctx.Guardian.Apply(new ResourceSample { CpuPercent = 8 + (k * 37 % 29), RamPercent = 43, BatteryPercent = 78, OnAc = false });
ctx.Audio.Play(Find("Midnight Signal"));
ctx.Audio.Queue.Enqueue(Find("Afterglow"));
backend.Position = TimeSpan.FromSeconds(38);
backend.Duration = TimeSpan.FromSeconds(214);
ctx.Audio.Sleep.StartMinutes(30);

// a pink-ish mix of many tones with slow movement, so the spectrum looks like music rather than a few test tones
var tones = Enumerable.Range(0, 70).Select(i => (Freq: 55 * Math.Pow(2, i / 7.0), Phase: rng.NextDouble() * 6.28, Wob: 0.3 + rng.NextDouble() * 2.5)).ToArray();
var timeOffset = 0.0;
void Feed(int rounds)
{
    var buf = new float[4096 * 2];
    for (int r = 0; r < rounds; r++)
    {
        for (int i = 0; i < 4096; i++)
        {
            double t = timeOffset + i / 44100.0;
            double v = 0;
            foreach (var (f, ph, wob) in tones)
            {
                if (f > 15000) continue;
                double env = 0.5 + 0.5 * Math.Sin(t * wob + ph);
                v += Math.Sin(2 * Math.PI * f * t + ph) * env * 0.9 / Math.Sqrt(f / 55.0) / 9.0;
            }
            buf[i * 2] = buf[i * 2 + 1] = (float)Math.Clamp(v, -0.95, 0.95);
        }
        timeOffset += 4096 / 44100.0;
        ctx.Audio.Chain.Process((float[])buf.Clone(), 0, buf.Length, 2, 44100);
        ctx.Tick();
    }
}

void Shot(string name, Action? setup = null, Theme? theme = null)
{
    setup?.Invoke();
    Feed(4);
    // deterministic, laptop-on-battery numbers for the System page
    ctx.Guardian.Apply(new ResourceSample { CpuPercent = 14, RamPercent = 43, BatteryPercent = 78, OnAc = false, ProcessMemoryMb = 96 });
    ctx.ClearToast();
    ctx.Render();
    File.WriteAllText(Path.Combine(outDir, name + ".svg"), SvgWriter.Render(ctx.Screen, theme ?? ctx.PresentationTheme));
    Console.WriteLine("  " + name + ".svg");
}

ConsoleKeyInfo K(ConsoleKey k, char c = '\0', ConsoleModifiers m = 0) =>
    new(c, k, (m & ConsoleModifiers.Shift) != 0, false, (m & ConsoleModifiers.Control) != 0);
void Press(ConsoleKey k, char c = '\0', ConsoleModifiers m = 0) { ctx.Input.EnqueueKey(K(k, c, m)); ctx.Tick(); }
void Type(string s) { foreach (var ch in s) { ctx.Input.EnqueueKey(MusicTerm.Input.KeyChars.FromChar(ch)); ctx.Tick(); } }

Console.WriteLine("Rendering screens to " + outDir);
Shot("now-playing");
Shot("library", () => { Press(ConsoleKey.F2); Press(ConsoleKey.DownArrow); Press(ConsoleKey.DownArrow); });
Shot("lyrics", () => { Press(ConsoleKey.F3); });
Shot("visualizer", () => { Press(ConsoleKey.F8); });
Shot("stats", () => { Press(ConsoleKey.F9); });
Shot("stats-system", () => { Press(ConsoleKey.Tab); });
Shot("playlists", () => { Press(ConsoleKey.F6); });
Shot("settings", () => { Press(ConsoleKey.F4); Press(ConsoleKey.DownArrow); Press(ConsoleKey.DownArrow); Press(ConsoleKey.DownArrow); Press(ConsoleKey.DownArrow); });
Shot("palette", () => { Press(ConsoleKey.F1); Press(ConsoleKey.P, '\0', ConsoleModifiers.Control); Type("eq"); });
Shot("lyric-search", () => { Press(ConsoleKey.Escape); ctx.EnsureLyricIndex(); Press(ConsoleKey.F, '\0', ConsoleModifiers.Control); Type("signal"); });
Shot("help", () => { Press(ConsoleKey.Escape); Press(ConsoleKey.F5); });

// themes and sizes
ctx.Modes.Switch(ModeType.NowPlaying);
foreach (var t in new[] { Themes.FedoraBlue, Themes.PaperLight, Themes.SolarizedDark, Themes.AmberTerminal })
{
    ctx.SetTheme(t);
    Shot("theme-" + t.Name.ToLowerInvariant().Replace(' ', '-'), null);
}
ctx.SetTheme(Themes.FedoraBlue);
ctx.SetGrid(GridSize.Large);
Shot("now-playing-large", () => { Press(ConsoleKey.F1); });

try { Directory.Delete(work, true); } catch { }

// ── helpers ──────────────────────────────────────────────────────────────

sealed class DemoTags : ITagReader
{
    public TrackInfo? Read(string path)
    {
        var n = Path.GetFileNameWithoutExtension(path);
        var parts = n.Split(" - ", 2);
        int h = Math.Abs(n.GetHashCode());
        return new TrackInfo
        {
            Artist = parts[0], Title = parts.Length > 1 ? parts[1] : n, Album = parts[0] + " (Deluxe)",
            Duration = TimeSpan.FromSeconds(170 + (n.Length * 7) % 90), Genre = "Demo", Year = 2024,
        };
    }
    public string? ReadLyrics(string path) => null;
}

sealed class DemoBackend : IPlaybackBackend
{
    public string Name => "ffmpeg + PulseAudio / PipeWire";
    public AudioChain Chain { get; set; } = new();
    public bool IsOpen { get; private set; }
    public bool IsPlaying { get; private set; }
    public TimeSpan Position { get; set; }
    public TimeSpan Duration { get; set; } = TimeSpan.FromSeconds(200);
    public string? LastError => null;
    public void Open(string path, TimeSpan start, bool autoPlay, double speed, TimeSpan durationHint) { IsOpen = true; IsPlaying = autoPlay; Position = start; }
    public void Play() => IsPlaying = true;
    public void Pause() => IsPlaying = false;
    public void Seek(TimeSpan p) => Position = p;
    public void SetSpeed(double s) { }
    public void Close() { IsOpen = false; IsPlaying = false; }
    public bool TakeEnded() => false;
    public bool TakeFailed() => false;
    public void Dispose() { }
}

static class SvgWriter
{
    const double CellW = 7.4, CellH = 16, Pad = 14;

    public static string Render(ScreenBuffer b, Theme theme)
    {
        double w = b.Width * CellW + Pad * 2, h = b.Height * CellH + Pad * 2;
        var sb = new StringBuilder();
        var inv = CultureInfo.InvariantCulture;
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{w.ToString("0.#", inv)}\" height=\"{h.ToString("0.#", inv)}\" viewBox=\"0 0 {w.ToString("0.#", inv)} {h.ToString("0.#", inv)}\" role=\"img\" aria-label=\"MusicTerm screenshot\">\n");
        sb.Append("<defs><filter id=\"s\" x=\"-10%\" y=\"-10%\" width=\"120%\" height=\"130%\"><feDropShadow dx=\"0\" dy=\"4\" stdDeviation=\"6\" flood-color=\"#000\" flood-opacity=\"0.35\"/></filter></defs>\n");
        sb.Append($"<rect x=\"3\" y=\"3\" width=\"{(w - 6).ToString("0.#", inv)}\" height=\"{(h - 6).ToString("0.#", inv)}\" rx=\"8\" fill=\"{theme.Background.Hex}\" stroke=\"{theme.Border.Hex}\" stroke-width=\"1.5\" filter=\"url(#s)\"/>\n");
        sb.Append("<g font-family=\"'JetBrains Mono','Cascadia Mono','DejaVu Sans Mono','Consolas',monospace\" font-size=\"12.5\" xml:space=\"preserve\">\n");

        for (int y = 0; y < b.Height; y++)
        {
            double baseline = Pad + y * CellH + CellH * 0.74;
            foreach (var run in b.Runs(y))
            {
                if (run.Tone == Tone.Selected)
                    sb.Append($"<rect x=\"{(Pad + run.X * CellW).ToString("0.##", inv)}\" y=\"{(Pad + y * CellH).ToString("0.##", inv)}\" width=\"{(run.Cells * CellW).ToString("0.##", inv)}\" height=\"{CellH}\" fill=\"{theme.SelectionBackground.Hex}\"/>\n");
                if (run.Text.Trim().Length == 0) continue;

                // one <text> per character keeps every glyph on its cell, whatever font the viewer substitutes
                int cell = run.X;
                foreach (var rune in run.Text.EnumerateRunes())
                {
                    int cw = TextUtil.CellWidth(rune);
                    if (cw == 0) continue;
                    if (rune.Value != ' ')
                    {
                        var ch = System.Net.WebUtility.HtmlEncode(rune.ToString());
                        sb.Append($"<text x=\"{(Pad + cell * CellW).ToString("0.##", inv)}\" y=\"{baseline.ToString("0.##", inv)}\" fill=\"{theme.Color(run.Tone).Hex}\">{ch}</text>");
                    }
                    cell += cw;
                }
                sb.Append('\n');
            }
        }
        sb.Append("</g>\n</svg>\n");
        return sb.ToString();
    }
}
