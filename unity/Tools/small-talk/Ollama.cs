using System;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Aphae.SmallTalkTool
{
    /// <summary>What a model sent back.</summary>
    sealed class Answer
    {
        public string Text = "";
        public bool Complete;
        public double Ms;
        public double LoadMs;
        public int PromptTokens, Tokens;
        public string Error = "";
    }

    /// <summary>
    /// The only network code there is. It talks to Ollama on this computer, at
    /// 127.0.0.1:11434 and nowhere else, goes round any proxy and follows no
    /// redirect. A model Ollama runs somewhere else is refused.
    /// </summary>
    sealed class Ollama : IDisposable
    {
        public const string Address = "http://127.0.0.1:11434";
        /// <summary>The longest talk there is still fits, and a small context takes less memory.</summary>
        const int Context = 2048;
        const int MostTokens = 48;

        readonly HttpClient _http = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false, UseCookies = false })
        {
            BaseAddress = new Uri(Address),
            Timeout = TimeSpan.FromMinutes(5),
        };
        readonly string _model;

        Ollama(string model) => _model = model;

        public static async Task<Ollama> Open(string model)
        {
            if (Environment.GetEnvironmentVariable("CI") != null)
                throw new InvalidOperationException("CI is set. No model may be called there.");
            var ollama = new Ollama(model);
            var tags = await ollama.Get("/api/tags");
            foreach (var found in tags["models"]?.AsArray() ?? new JsonArray())
            {
                if ((string)found["name"] != model)
                    continue;
                if (IsRemote(found) || IsRemote(found["details"]))
                    throw new InvalidOperationException($"{model} does not run on this computer.");
                return ollama;
            }
            throw new InvalidOperationException($"Ollama has no {model}. This script downloads nothing.");
        }

        static bool IsRemote(JsonNode node)
        {
            if (node is not JsonObject known)
                return false;
            foreach (var (name, value) in known)
                if (name.StartsWith("remote", StringComparison.OrdinalIgnoreCase) && value != null && value.ToString() is not ("" or "false"))
                    return true;
            return false;
        }

        public async Task<JsonNode> Get(string path)
        {
            using var reply = await _http.GetAsync(path);
            reply.EnsureSuccessStatusCode();
            return JsonNode.Parse(await reply.Content.ReadAsStringAsync());
        }

        /// <summary>One line. It never throws: an error is an answer without text.</summary>
        public async Task<Answer> Ask(string system, string user, int seed, CancellationToken drop, int tokens = MostTokens, bool stopAtLine = true)
        {
            var options = new JsonObject
            {
                ["temperature"] = 0.7, ["top_p"] = 0.9, ["top_k"] = 40, ["repeat_penalty"] = 1.1,
                ["num_ctx"] = Context, ["num_predict"] = tokens, ["seed"] = seed,
            };
            if (stopAtLine)
                options["stop"] = new JsonArray("\n");
            var body = new JsonObject
            {
                ["model"] = _model,
                ["stream"] = false,
                ["think"] = false,
                ["keep_alive"] = "5m",
                ["options"] = options,
                ["messages"] = new JsonArray(
                    new JsonObject { ["role"] = "system", ["content"] = system },
                    new JsonObject { ["role"] = "user", ["content"] = user }),
            };
            var answer = new Answer();
            var clock = Stopwatch.StartNew();
            try
            {
                using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
                using var reply = await _http.PostAsync("/api/chat", content, drop);
                answer = Read((int)reply.StatusCode, await reply.Content.ReadAsStringAsync(drop));
            }
            catch (OperationCanceledException)
            {
                answer.Error = "dropped";
            }
            catch (Exception e) when (e is HttpRequestException || e is JsonException)
            {
                answer.Error = e.GetType().Name;
            }
            answer.Ms = clock.Elapsed.TotalMilliseconds;
            return answer;
        }

        /// <summary>
        /// What a reply from /api/chat says. Anything but a 2xx status is an error,
        /// whatever text came with it, and so is an error field.
        /// </summary>
        internal static Answer Read(int status, string json)
        {
            var answer = new Answer();
            var said = JsonNode.Parse(json);
            answer.Error = (string)said?["error"] ?? "";
            if (status < 200 || status > 299)
                answer.Error = $"HTTP {status}" + (answer.Error != "" ? ": " + answer.Error : "");
            answer.Text = (string)said?["message"]?["content"] ?? "";
            answer.Complete = (string)said?["done_reason"] == "stop";
            answer.LoadMs = ((double?)said?["load_duration"] ?? 0) / 1e6;
            answer.PromptTokens = (int?)said?["prompt_eval_count"] ?? 0;
            answer.Tokens = (int?)said?["eval_count"] ?? 0;
            return answer;
        }

        /// <summary>Let go of the model's memory.</summary>
        public async Task Unload()
        {
            var body = new JsonObject { ["model"] = _model, ["keep_alive"] = 0 };
            using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
            using var reply = await _http.PostAsync("/api/generate", content);
            reply.EnsureSuccessStatusCode();
            for (int i = 0; i < 100; i++)
            {
                bool loaded = false;
                foreach (var running in (await Get("/api/ps"))["models"]?.AsArray() ?? new JsonArray())
                    loaded |= (string)running["name"] == _model;
                if (!loaded)
                    return;
                await Task.Delay(100);
            }
            throw new InvalidOperationException($"{_model} is still in memory.");
        }

        public void Dispose() => _http.Dispose();
    }
}
