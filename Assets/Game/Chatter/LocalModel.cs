using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Rts.Chatter
{
    /// <summary>
    /// A small language model in a llama.cpp server process on this machine. The process listens only on 127.0.0.1 with a
    /// random port and key, belongs to this object and dies with it, or with the game.
    /// </summary>
    public sealed class LocalModel : IChatModel
    {
        public sealed class Options
        {
            /// <summary>Contains the model (*.gguf) and llama-server, directly or in a subfolder.</summary>
            public string Folder = "Models";
            /// <summary>A certain file in the folder. Null takes the only one, or the first by name.</summary>
            public string ModelFile;
            /// <summary>CPU threads. More than 4 hardly helps and takes them from the game.</summary>
            public int Threads = 3;
            /// <summary>Layers on the graphics card, with a llama-server that supports it. 0 leaves the card to the game.</summary>
            public int GpuLayers;
            public int LoadTimeoutSeconds = 60;
            /// <summary>How often a crashed server is started again.</summary>
            public int Restarts = 2;
            /// <summary>Where the server writes its messages. Null throws them away.</summary>
            public string LogFile;

            public int MaxTokens = 36;
            public float Temperature = 0.7f, MinP = 0.08f, TopP = 1f, RepeatPenalty = 1.05f;
        }

        private readonly Options options;
        private readonly HttpClient http;
        private readonly object gate = new object();
        private ChildProcess process;
        private string address, key;
        private int restartsLeft;
        private volatile bool disposed, usable;

        /// <summary>Tokens and times of the last answer, from the server.</summary>
        public Timing LastTiming { get; private set; }
        public string Error { get; private set; }
        public int ProcessId { get { lock (gate) { return process?.Id ?? 0; } } }
        public bool IsUsable => usable && !disposed;

        public struct Timing { public int PromptTokens, CachedTokens, Tokens; public double PromptMs, PredictedMs; }

        public LocalModel(Options options)
        {
            this.options = options;
            restartsLeft = options.Restarts;
            // Straight to this machine, whatever proxy the system uses
            http = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false }) { Timeout = Timeout.InfiniteTimeSpan };
        }

        public static string FindServer(string folder) => Find(folder, Environment.OSVersion.Platform == PlatformID.Win32NT ? "llama-server.exe" : "llama-server");

        private static string Find(string folder, string pattern)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) { return null; }
            string[] files = Directory.GetFiles(folder, pattern, SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);
            return files.Length > 0 ? Path.GetFullPath(files[0]) : null;
        }

        public bool Start()
        {
            try { usable = Launch(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException || e is SocketException || e is System.ComponentModel.Win32Exception || e is PlatformNotSupportedException)
            {
                Error = e.Message;
                Stop();
            }
            return usable;
        }

        private bool Launch()
        {
            string server = FindServer(options.Folder);
            string model = options.ModelFile != null ? Path.Combine(options.Folder, options.ModelFile) : Find(options.Folder, "*.gguf");
            if (server == null || model == null || !File.Exists(model)) { Error = "no model in " + options.Folder; return false; }

            var random = new byte[24];
            using (var source = RandomNumberGenerator.Create()) { source.GetBytes(random); }
            key = BitConverter.ToString(random).Replace("-", "").ToLowerInvariant();
            int port = FreePort();
            address = "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture);

            string threads = Math.Max(1, options.Threads).ToString(CultureInfo.InvariantCulture);
            var arguments = new List<string>
            {
                "-m", Path.GetFullPath(model), "--host", "127.0.0.1", "--port", port.ToString(CultureInfo.InvariantCulture),
                "-c", "3072", "-np", "1", "-b", "512", "-t", threads, "-tb", threads, "--threads-http", "2",
                // Give the processor back between requests instead of spinning, and stay behind the game
                "--poll", "0", "--prio", "-1",
                "-ngl", options.GpuLayers.ToString(CultureInfo.InvariantCulture),
                "--load-mode", "none", "--offline", "--no-ui", "--no-slots", "--reasoning", "off", "--no-chat-input-special",
                // Keeps the state after the fixed part of the prompt, which hybrid models can't rewind to otherwise
                "--checkpoint-min-step", "64", "--ctx-checkpoints", "4", "--cache-ram", "0"
            };
            if (options.LogFile != null) { arguments.Add("--log-file"); arguments.Add(Path.GetFullPath(options.LogFile)); }

            // The key goes through the environment, where other users can't read it, not through the command line
            var environment = new Dictionary<string, string> { ["LLAMA_API_KEY"] = key };
            lock (gate)
            {
                if (disposed) { return false; }
                process = ChildProcess.Start(server, arguments, environment);
            }

            var clock = Stopwatch.StartNew();
            while (clock.Elapsed.TotalSeconds < options.LoadTimeoutSeconds)
            {
                if (disposed) { return false; }
                if (process.HasExited) { Error = "llama-server ended while it was loading"; Stop(); return false; }
                if (IsHealthy()) { return true; }
                Thread.Sleep(100);
            }
            Error = "llama-server took too long to load";
            Stop();
            return false;
        }

        private static int FreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try { return ((IPEndPoint)listener.LocalEndpoint).Port; }
            finally { listener.Stop(); }
        }

        private bool IsHealthy()
        {
            try
            {
                using (var limit = new CancellationTokenSource(1000))
                using (HttpResponseMessage response = http.GetAsync(address + "/health", limit.Token).GetAwaiter().GetResult())
                {
                    return response.StatusCode == HttpStatusCode.OK;
                }
            }
            catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException || e is ObjectDisposedException) { return false; }
        }

        public string Complete(ChatPrompt prompt, int timeoutMilliseconds)
        {
            if (!IsUsable) { return null; }
            if (process.HasExited && !Restart()) { return null; }
            try
            {
                using (var limit = new CancellationTokenSource(timeoutMilliseconds))
                using (var message = new HttpRequestMessage(HttpMethod.Post, address + "/v1/chat/completions"))
                {
                    message.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);
                    message.Content = new StringContent(ToJson(prompt), Encoding.UTF8, "application/json");
                    using (HttpResponseMessage response = http.SendAsync(message, limit.Token).GetAwaiter().GetResult())
                    {
                        string body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                        if (!response.IsSuccessStatusCode) { Error = "llama-server: " + (int)response.StatusCode; return null; }
                        LastTiming = new Timing
                        {
                            PromptTokens = (int)Json.Number(body, "prompt_n"), CachedTokens = (int)Json.Number(body, "cache_n"), Tokens = (int)Json.Number(body, "predicted_n"),
                            PromptMs = Json.Number(body, "prompt_ms"), PredictedMs = Json.Number(body, "predicted_ms")
                        };
                        return Json.Text(body, "content");
                    }
                }
            }
            catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException || e is ObjectDisposedException || e is IOException)
            {
                // Closing the connection also stops the server's work on this request
                Error = e is OperationCanceledException ? "timed out" : e.Message;
                return null;
            }
        }

        private bool Restart()
        {
            Stop();
            if (disposed || restartsLeft-- <= 0) { usable = false; return false; }
            return Start();
        }

        private string ToJson(ChatPrompt prompt)
        {
            var json = new StringBuilder(4096);
            json.Append("{\"messages\":[{\"role\":\"system\",\"content\":");
            Json.Write(json, prompt.System);
            foreach ((string situation, string line) in prompt.Examples)
            {
                json.Append("},{\"role\":\"user\",\"content\":");
                Json.Write(json, situation);
                json.Append("},{\"role\":\"assistant\",\"content\":");
                Json.Write(json, line);
            }
            json.Append("},{\"role\":\"user\",\"content\":");
            Json.Write(json, prompt.Situation);
            json.Append("}],\"stream\":false,\"cache_prompt\":true,\"timings_per_token\":false,\"stop\":[\"\\n\"],\"chat_template_kwargs\":{\"enable_thinking\":false}")
                .Append(",\"max_tokens\":").Append(options.MaxTokens)
                .Append(",\"temperature\":").Append(options.Temperature.ToString(CultureInfo.InvariantCulture))
                .Append(",\"min_p\":").Append(options.MinP.ToString(CultureInfo.InvariantCulture))
                .Append(",\"top_p\":").Append(options.TopP.ToString(CultureInfo.InvariantCulture))
                .Append(",\"top_k\":0,\"repeat_penalty\":").Append(options.RepeatPenalty.ToString(CultureInfo.InvariantCulture))
                .Append(",\"seed\":").Append(prompt.Seed & 0x7fffffff).Append('}');
            return json.ToString();
        }

        private void Stop()
        {
            lock (gate) { process?.Dispose(); process = null; }
        }

        public void Dispose()
        {
            disposed = true;
            usable = false;
            Stop();
            http.Dispose();
        }
    }

    /// <summary>The little JSON that is needed, so that the library needs no package.</summary>
    internal static class Json
    {
        public static void Write(StringBuilder json, string text)
        {
            json.Append('"');
            foreach (char c in text)
            {
                switch (c)
                {
                    case '"': json.Append("\\\""); break;
                    case '\\': json.Append("\\\\"); break;
                    case '\n': json.Append("\\n"); break;
                    default:
                        if (c < ' ' || char.IsSurrogate(c)) { json.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture)); } else { json.Append(c); }
                        break;
                }
            }
            json.Append('"');
        }

        /// <summary>The first string with this name, or null.</summary>
        public static string Text(string json, string name)
        {
            int at = Value(json, name);
            if (at < 0 || json[at] != '"') { return null; }
            var result = new StringBuilder();
            for (int i = at + 1; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"') { return result.ToString(); }
                if (c != '\\') { result.Append(c); continue; }
                if (++i >= json.Length) { return null; }
                switch (json[i])
                {
                    case 'n': result.Append('\n'); break;
                    case 'r': result.Append('\r'); break;
                    case 't': result.Append('\t'); break;
                    case 'b': case 'f': break;
                    case 'u':
                        if (i + 4 >= json.Length || !int.TryParse(json.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code)) { return null; }
                        result.Append((char)code);
                        i += 4;
                        break;
                    default: result.Append(json[i]); break;
                }
            }
            return null;
        }

        public static double Number(string json, string name)
        {
            int at = Value(json, name);
            if (at < 0) { return 0; }
            int end = at;
            while (end < json.Length && "+-.0123456789eE".IndexOf(json[end]) >= 0) { end++; }
            return double.TryParse(json.Substring(at, end - at), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : 0;
        }

        private static int Value(string json, string name)
        {
            int at = json.IndexOf("\"" + name + "\":", StringComparison.Ordinal);
            if (at < 0) { return -1; }
            at += name.Length + 3;
            while (at < json.Length && json[at] == ' ') { at++; }
            return at < json.Length ? at : -1;
        }
    }
}
