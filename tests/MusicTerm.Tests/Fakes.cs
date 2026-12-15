using System;
using System.Collections.Generic;
using System.IO;
using MusicTerm.Audio;
using MusicTerm.Audio.Dsp;
using MusicTerm.Core;
using MusicTerm.Library;
using MusicTerm.Platform;

namespace MusicTerm.Tests
{
    public sealed class FakeBackend : IPlaybackBackend
    {
        public string Name => "fake";
        public AudioChain Chain { get; set; } = new();
        public bool IsOpen { get; private set; }
        public bool IsPlaying { get; private set; }
        public TimeSpan Position { get; set; }
        public TimeSpan Duration { get; set; } = TimeSpan.FromSeconds(200);
        public string? LastError { get; set; }
        public string? Path; public double Speed = 1;
        public bool Ended, Failed;
        public List<string> Opened = new();

        public void Open(string path, TimeSpan start, bool autoPlay, double speed, TimeSpan durationHint)
        {
            if (path.Contains("missing")) throw new FileNotFoundException("File not found: " + path);
            Path = path; IsOpen = true; IsPlaying = autoPlay; Position = start; Speed = speed; Opened.Add(path);
            if (durationHint > TimeSpan.Zero) Duration = durationHint;
        }
        public void Play() => IsPlaying = true;
        public void Pause() => IsPlaying = false;
        public void Seek(TimeSpan p) => Position = p;
        public void SetSpeed(double s) => Speed = s;
        public void Close() { IsOpen = false; IsPlaying = false; }
        public bool TakeEnded() { var e = Ended; Ended = false; return e; }
        public bool TakeFailed() { var e = Failed; Failed = false; return e; }
        public void Dispose() { }
    }

    /// <summary>Reads "Artist - Title.ext" from the file name, so tests need no real audio.</summary>
    public sealed class FakeTags : ITagReader
    {
        public Dictionary<string, string> EmbeddedLyrics = new();
        public TrackInfo? Read(string path)
        {
            var n = System.IO.Path.GetFileNameWithoutExtension(path);
            var parts = n.Split(" - ", 2);
            return new TrackInfo
            {
                Artist = parts.Length == 2 ? parts[0] : null,
                Title = parts.Length == 2 ? parts[1] : n,
                Album = "Album " + (parts[0].Length % 3),
                Duration = TimeSpan.FromSeconds(180),
            };
        }
        public string? ReadLyrics(string path) => EmbeddedLyrics.TryGetValue(path, out var l) ? l : null;
    }

    public sealed class Harness : IDisposable
    {
        public TempDir Dir = new();
        public string Music => System.IO.Path.Combine(Dir.Path, "music");
        public FakeBackend Backend = new();
        public NullHost Host = new();
        public FakeTags Tags = new();
        public FakeClock Clock = new();
        public MusicTermContext Ctx;

        public Harness(params string[] songs) : this(null, songs) { }

        public Harness(Action<Harness>? beforeStart, params string[] songs)
        {
            Directory.CreateDirectory(Music);
            foreach (var s in songs) File.WriteAllText(System.IO.Path.Combine(Music, s + ".mp3"), "x");
            beforeStart?.Invoke(this);
            Ctx = Create();
            Ctx.SetMusicFolder(Music);   // BackgroundWork=false -> synchronous scan
            Ctx.Tick();
        }

        public MusicTermContext Create() => new(new MusicTermOptions
        {
            Paths = AppPaths.ForRoot(System.IO.Path.Combine(Dir.Path, "cfg")),
            Host = Host, Backend = Backend, Tags = Tags, Clock = Clock,
            BackgroundWork = false, EnableRemoteControl = false,
        });

        public static ConsoleKeyInfo K(ConsoleKey key, char ch = '\0', ConsoleModifiers m = 0) =>
            new(ch, key, (m & ConsoleModifiers.Shift) != 0, (m & ConsoleModifiers.Alt) != 0, (m & ConsoleModifiers.Control) != 0);

        public static ConsoleKeyInfo Ch(char c)
        {
            ConsoleKey k = char.IsLetter(c) ? ConsoleKey.A + (char.ToUpperInvariant(c) - 'A')
                : char.IsDigit(c) ? ConsoleKey.D0 + (c - '0')
                : c == ' ' ? ConsoleKey.Spacebar : c == '/' ? ConsoleKey.Oem2 : c == ',' ? ConsoleKey.OemComma
                : c == '.' ? ConsoleKey.OemPeriod : c == '-' ? ConsoleKey.OemMinus : c == '+' ? ConsoleKey.OemPlus : ConsoleKey.NoName;
            return new ConsoleKeyInfo(c, k, char.IsUpper(c), false, false);
        }

        public void Press(ConsoleKeyInfo key) { Ctx.Input.EnqueueKey(key); Ctx.Tick(); }
        public void Press(ConsoleKey key, ConsoleModifiers m = 0) => Press(K(key, key == ConsoleKey.Enter ? '\r' : '\0', m));
        public void Type(string text) { foreach (var c in text) Press(Ch(c)); }
        public void Ctrl(ConsoleKey key) => Press(K(key, '\0', ConsoleModifiers.Control));
        public string Screen => Ctx.Screen.GetText();
        public void Dispose() { try { Ctx.Dispose(); } catch { } Dir.Dispose(); }
    }
}
