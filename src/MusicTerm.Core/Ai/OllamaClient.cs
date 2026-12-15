using System;
using System.IO;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace MusicTerm.Ai
{
    /// <summary>
    /// Minimal client for a local Ollama server (the same runtime Loopback and Communication Coach use).
    /// Requests carry a JSON Schema in <c>format</c> so the model's reply is constrained to the shape we parse.
    /// </summary>
    public sealed class OllamaClient : IDisposable
    {
        public const string DefaultEndpoint = "http://127.0.0.1:11434";

        private readonly HttpClient _http;
        public Uri BaseUri { get; }

        public OllamaClient(string? endpoint, HttpMessageHandler? handler = null)
        {
            BaseUri = new Uri(NormalizeEndpoint(endpoint));
            _http = handler != null ? new HttpClient(handler, disposeHandler: false) : new HttpClient();
            _http.Timeout = TimeSpan.FromMinutes(3);
        }

        /// <summary>Accepts "host:port", "http://host:port" or the OLLAMA_HOST convention; falls back to localhost.</summary>
        public static string NormalizeEndpoint(string? endpoint)
        {
            var e = string.IsNullOrWhiteSpace(endpoint) ? Environment.GetEnvironmentVariable("OLLAMA_HOST") : endpoint;
            if (string.IsNullOrWhiteSpace(e)) return DefaultEndpoint;
            e = e.Trim();
            if (!e.Contains("://", StringComparison.Ordinal)) e = "http://" + e;
            if (!Uri.TryCreate(e, UriKind.Absolute, out var uri)) return DefaultEndpoint;
            var host = uri.Host == "0.0.0.0" ? "127.0.0.1" : uri.Host;
            int port = uri.IsDefaultPort && uri.Scheme == "http" && !e.EndsWith(":80", StringComparison.Ordinal) ? 11434 : uri.Port;
            return $"{uri.Scheme}://{host}:{port}";
        }

        public async Task<List<string>> ListModelsAsync(CancellationToken ct = default)
        {
            using var resp = await _http.GetAsync(new Uri(BaseUri, "/api/tags"), ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var models = new List<string>();
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("models", out var arr) && arr.ValueKind == JsonValueKind.Array)
                foreach (var m in arr.EnumerateArray())
                    if (m.TryGetProperty("name", out var n) && n.GetString() is { Length: > 0 } name) models.Add(name);
            return models;
        }

        /// <summary>One non-streaming chat turn whose reply must match <paramref name="schema"/>. Returns the message content (JSON text).</summary>
        public async Task<string> ChatJsonAsync(string model, string system, string user, JsonObject schema,
            CancellationToken ct = default, double temperature = 0.4)
        {
            var body = new JsonObject
            {
                ["model"] = model,
                ["stream"] = false,
                ["format"] = schema.DeepClone(),
                ["options"] = new JsonObject { ["temperature"] = temperature, ["num_ctx"] = 8192 },
                ["keep_alive"] = "10m",
                ["messages"] = new JsonArray
                {
                    new JsonObject { ["role"] = "system", ["content"] = system },
                    new JsonObject { ["role"] = "user", ["content"] = user },
                },
            };

            using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
            using var resp = await _http.PostAsync(new Uri(BaseUri, "/api/chat"), content, ct).ConfigureAwait(false);
            var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
                throw new HttpRequestException($"Ollama returned {(int)resp.StatusCode}: {Truncate(text, 160)}");

            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.TryGetProperty("message", out var msg) && msg.TryGetProperty("content", out var c) && c.GetString() is { } s)
                return s;
            throw new InvalidDataException("Ollama reply had no message content.");
        }

        private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "...";

        public void Dispose() => _http.Dispose();
    }
}
