using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MusicTerm.Remote
{
    /// <summary>
    /// A tiny local control channel over a named pipe (a Unix domain socket on Linux). It gives MusicTerm
    /// single-instance behaviour and lets the command line drive a running player:
    /// <c>musicterm --play-pause</c>, <c>--next</c>, <c>--status</c>... Bind those to media keys in GNOME Settings (Fedora)
    /// or an AutoHotkey script / PowerToys on Windows.
    /// </summary>
    public sealed class RemoteControl : IDisposable
    {
        private readonly string _pipeName;
        private readonly Func<string, Task<string>> _handler;
        private readonly CancellationTokenSource _cts = new();
        private Task? _loop;

        public RemoteControl(string pipeName, Func<string, Task<string>> handler)
        {
            _pipeName = pipeName;
            _handler = handler;
        }

        public static string DefaultPipeName()
        {
            var user = new StringBuilder();
            foreach (var ch in Environment.UserName) user.Append(char.IsLetterOrDigit(ch) ? ch : '_');
            return "musicterm-" + user;
        }

        public void Start() => _loop = Task.Run(() => RunAsync(_cts.Token));

        private async Task RunAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    using var server = new NamedPipeServerStream(_pipeName, PipeDirection.InOut, 1,
                        PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                    await server.WaitForConnectionAsync(ct).ConfigureAwait(false);

                    using var reader = new StreamReader(server, Encoding.UTF8, false, 1024, leaveOpen: true);
                    var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                    string reply;
                    try { reply = await _handler(line ?? string.Empty).ConfigureAwait(false); }
                    catch (Exception ex) { reply = "error: " + ex.Message; }

                    var bytes = Encoding.UTF8.GetBytes(reply.Replace('\n', ' ') + "\n");
                    await server.WriteAsync(bytes, ct).ConfigureAwait(false);
                    await server.FlushAsync(ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) { return; }
                catch (IOException) { await Task.Delay(200, CancellationToken.None).ConfigureAwait(false); }
                catch (Exception) { await Task.Delay(500, CancellationToken.None).ConfigureAwait(false); }
            }
        }

        /// <summary>
        /// Send one command to a running instance. Returns false if nobody is listening. Retries briefly, because the
        /// server re-creates its pipe between connections.
        /// </summary>
        public static bool TrySend(string pipeName, string command, out string response, int timeoutMs = 600)
        {
            response = string.Empty;
            var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (true)
            {
                try
                {
                    using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.None);
                    int remaining = (int)Math.Max(50, (deadline - DateTime.UtcNow).TotalMilliseconds);
                    client.Connect(Math.Min(remaining, 250));
                    var bytes = Encoding.UTF8.GetBytes(command.Replace('\n', ' ') + "\n");
                    client.Write(bytes, 0, bytes.Length);
                    client.Flush();
                    using var reader = new StreamReader(client, Encoding.UTF8);
                    response = reader.ReadLine() ?? string.Empty;
                    return true;
                }
                catch
                {
                    if (DateTime.UtcNow >= deadline) return false;
                    Thread.Sleep(25);
                }
            }
        }

        public void Dispose()
        {
            _cts.Cancel();
            try { _loop?.Wait(500); } catch { /* shutting down */ }
            _cts.Dispose();
        }
    }
}
