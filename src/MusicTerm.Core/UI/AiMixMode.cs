using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using MusicTerm.Ai;
using MusicTerm.Core;
using MusicTerm.Rendering;

namespace MusicTerm.UI
{
    /// <summary>Describe a mood; a local Ollama model assembles a mix from your library.</summary>
    public sealed class AiMixMode : IMode
    {
        public ModeType Type => ModeType.AiMix;

        private static List<string> _knownModels = new();

        public void OnEnter(MusicTermContext context) { }
        public void OnExit(MusicTermContext context) { }

        public static void CycleModel(MusicTermContext ctx, int delta)
        {
            if (_knownModels.Count == 0)
            {
                ctx.Toast("Looking for Ollama models...");
                _ = Task.Run(async () =>
                {
                    try
                    {
                        using var client = new OllamaClient(ctx.AiEndpoint);
                        var models = await client.ListModelsAsync().ConfigureAwait(false);
                        ctx.Post(() =>
                        {
                            _knownModels = models;
                            if (models.Count == 0) { ctx.Toast("No models. Run: ollama pull llama3.2", 5); return; }
                            ctx.AiModel = models[0]; ctx.MarkDirty(); ctx.Toast("AI model: " + models[0]);
                        });
                    }
                    catch { ctx.Post(() => ctx.Toast("Cannot reach Ollama at " + ctx.AiEndpoint, 5)); }
                });
                return;
            }
            int i = _knownModels.IndexOf(ctx.AiModel ?? "");
            i = ((i + delta) % _knownModels.Count + _knownModels.Count) % _knownModels.Count;
            ctx.AiModel = _knownModels[i]; ctx.MarkDirty(); ctx.Toast("AI model: " + ctx.AiModel);
        }

        public void Render(MusicTermContext ctx)
        {
            var c = ctx.Canvas; int w = c.W; var ui = ctx.AiUi;
            c.Header("AI MIX");
            int top = Canvas.ContentTop;

            if (!ctx.AiEnabled)
            {
                c.Row(top, "  AI mix is off.", Tone.Warn);
                c.Row(top + 1, "  Install Ollama, then switch it on in F4.", Tone.Dim);
                c.Row(top + 2, "  Everything stays on your computer.", Tone.Dim);
                c.Footer("F4 Settings  Esc Back");
                return;
            }

            switch (ui.Phase)
            {
                case AiPhase.Input:
                    c.Row(Canvas.SubtitleRow, "  Describe the mood:", Tone.Dim);
                    c.Row(top, ("  > " + ui.Query + "_").Trunc(w), Tone.Accent);
                    c.Row(top + 2, "  e.g. calm focus music for studying", Tone.Dim);
                    c.Row(top + 3, "       upbeat songs for a run", Tone.Dim);
                    c.Footer("Enter Create  Esc Back");
                    break;
                case AiPhase.Working:
                    string spin = "|/-\\"[(int)(DateTime.UtcNow.Ticks / 1_500_000 % 4)].ToString();
                    c.Row(top, $"  {spin} Asking {ctx.AiModel ?? "your local model"}...", Tone.Accent);
                    c.Row(top + 1, ("  \"" + ui.Query + "\"").Trunc(w), Tone.Dim);
                    c.Footer("Esc Cancel");
                    break;
                case AiPhase.Error:
                    var lines = TextUtil.Wrap(ui.Error, w - 4);
                    for (int i = 0; i < lines.Count && top + i < c.ContentBottom; i++) c.Row(top + i, "  " + lines[i], Tone.Error);
                    c.Footer("R Try again  Esc Back");
                    break;
                case AiPhase.Result:
                    var res = ui.Result!;
                    c.Row(Canvas.SubtitleRow, ("  " + res.Name + $" ({res.Tracks.Count})").Trunc(w), Tone.Accent);
                    int height = c.ContentBottom - top;
                    ui.Cursor = Math.Clamp(ui.Cursor, 0, Math.Max(0, res.Tracks.Count - 1));
                    int start = Canvas.ScrollStart(ui.Cursor, res.Tracks.Count, height);
                    for (int r = 0; r < height && start + r < res.Tracks.Count; r++)
                        c.ListRow(top + r, $"{res.Tracks[start + r].Title} \u2013 {res.Tracks[start + r].Artist}", start + r == ui.Cursor);
                    c.Footer("Enter Play  Q Queue  S Save  R Refine", "Enter Play  Q Queue  S Save  R Redo");
                    break;
            }
        }

        public bool HandleInput(ConsoleKeyInfo key, MusicTermContext ctx)
        {
            var ui = ctx.AiUi;
            if (!ctx.AiEnabled) return false;

            switch (ui.Phase)
            {
                case AiPhase.Input:
                    if (key.Key == ConsoleKey.Enter) { if (ui.Query.Trim().Length > 0) Start(ctx); return true; }
                    if (key.Key == ConsoleKey.Backspace) { if (ui.Query.Length > 0) ui.Query = ui.Query[..^1]; return true; }
                    if (key.Key == ConsoleKey.Escape) return false;
                    if ((key.Modifiers & ConsoleModifiers.Control) == 0 && !char.IsControl(key.KeyChar)) { ui.Query += key.KeyChar; return true; }
                    return false;

                case AiPhase.Working:
                    if (key.Key == ConsoleKey.Escape) { ui.Cts?.Cancel(); ui.Phase = AiPhase.Input; return true; }
                    return true;

                case AiPhase.Error:
                    if (key.Key == ConsoleKey.R) { ui.Phase = AiPhase.Input; return true; }
                    return false;

                case AiPhase.Result:
                    var res = ui.Result!;
                    switch (key.Key)
                    {
                        case ConsoleKey.UpArrow: ui.Cursor = Math.Max(0, ui.Cursor - 1); return true;
                        case ConsoleKey.DownArrow: ui.Cursor = Math.Min(res.Tracks.Count - 1, ui.Cursor + 1); return true;
                        case ConsoleKey.Enter: ctx.Audio.PlayList(res.Tracks, false); ctx.Modes.Switch(ModeType.NowPlaying); return true;
                        case ConsoleKey.Q:
                            foreach (var t in res.Tracks) ctx.Audio.Queue.Enqueue(t);
                            ctx.Toast($"Queued {res.Tracks.Count} tracks"); return true;
                        case ConsoleKey.S: SavePlaylist(ctx, res); return true;
                        case ConsoleKey.R: ui.Phase = AiPhase.Input; return true;
                    }
                    return false;
            }
            return false;
        }

        private static void SavePlaylist(MusicTermContext ctx, MixResult res)
        {
            string name = res.Name; int n = 2;
            while (ctx.Playlists.GetPlaylist(name) != null) name = $"{res.Name} {n++}";
            ctx.Playlists.CreatePlaylist(name);
            foreach (var t in res.Tracks) ctx.Playlists.AddTrackToPlaylist(name, t.Path);
            ctx.Toast("Saved playlist: " + name);
        }

        private static void Start(MusicTermContext ctx)
        {
            var ui = ctx.AiUi;
            ui.Cts?.Cancel();
            var cts = new CancellationTokenSource();
            ui.Cts = cts; ui.Phase = AiPhase.Working;
            string query = ui.Query, endpoint = ctx.AiEndpoint;
            string? model = ctx.AiModel;
            var tracks = ctx.Library.Tracks;
            var fav = ctx.Favorites; var stats = ctx.Stats;

            _ = Task.Run(async () =>
            {
                using var client = new OllamaClient(endpoint);
                try
                {
                    if (model == null)
                    {
                        var models = await client.ListModelsAsync(cts.Token).ConfigureAwait(false);
                        model = models.FirstOrDefault() ?? throw new InvalidOperationException("No Ollama models installed. Run: ollama pull llama3.2");
                    }
                    var res = await MoodDj.GenerateAsync(client, model, query, tracks, fav, stats, 15, cts.Token).ConfigureAwait(false);
                    ctx.Post(() => { if (ui.Cts == cts) { ui.Result = res; ui.Cursor = 0; ui.Phase = AiPhase.Result; } });
                }
                catch (OperationCanceledException) { }
                catch (HttpRequestException)
                {
                    ctx.Post(() => { if (ui.Cts == cts) { ui.Error = $"Cannot reach Ollama at {endpoint}. Is it running? Try: ollama serve"; ui.Phase = AiPhase.Error; } });
                }
                catch (Exception ex)
                {
                    ctx.Post(() => { if (ui.Cts == cts) { ui.Error = ex.Message; ui.Phase = AiPhase.Error; } });
                }
            });
        }
    }
}
