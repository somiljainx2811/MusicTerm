using System;
using System.Runtime.InteropServices;
using Avalonia;
using MusicTerm.Input;
using MusicTerm.Remote;

namespace MusicTerm
{
    internal sealed record LaunchInfo(string? DataDir, string PipeName);

    internal static class Program
    {
        public static LaunchInfo Launch { get; private set; } = new(null, RemoteControl.DefaultPipeName());

        [DllImport("kernel32.dll")] private static extern bool AttachConsole(int processId);

        [STAThread]
        public static int Main(string[] args)
        {
            var cli = CliArgs.Parse(args);

            if (cli.Error != null) { Print(cli.Error); return 2; }
            if (cli.Help) { Print(CliArgs.Usage); return 0; }
            if (cli.Version) { Print("musicterm 2.0.0"); return 0; }

            var pipe = cli.PipeName;

            // "musicterm --next": talk to the running player and exit.
            if (cli.Command != null)
            {
                if (RemoteControl.TrySend(pipe, cli.Command, out var reply))
                {
                    Print(reply);
                    return reply.StartsWith("error", StringComparison.Ordinal) ? 1 : 0;
                }
                Print("MusicTerm is not running.");
                return 3;
            }

            // Already running: bring that window forward instead of starting a second player on the same files.
            if (RemoteControl.TrySend(pipe, "ping", out var pong, 300) && pong == "pong")
            {
                RemoteControl.TrySend(pipe, "show", out _);
                return 0;
            }

            Launch = new LaunchInfo(cli.DataDir, pipe);
            try
            {
                BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Error starting MusicTerm: {ex}");
                return 1;
            }
        }

        // Avalonia configuration, don't remove; also used by the visual designer.
        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .LogToTrace();

        /// <summary>A GUI-subsystem exe on Windows has no console unless we attach to the parent's.</summary>
        private static void Print(string text)
        {
            if (OperatingSystem.IsWindows())
            {
                try { AttachConsole(-1); } catch { /* not a console launch */ }
            }
            Console.WriteLine(text);
        }
    }
}
