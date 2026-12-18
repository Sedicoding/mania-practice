using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Platform;

namespace osu.Game.Practice
{
    internal sealed class AICoachConfig
    {
        public bool Enabled { get; set; }
        public string Endpoint { get; set; } = "http://localhost:11434/v1/chat/completions";
        public string Model { get; set; } = "llama3.2";
        public string ApiKey { get; set; } = string.Empty;

        public bool IsConfigured => !string.IsNullOrWhiteSpace(Endpoint) && !string.IsNullOrWhiteSpace(Model);
    }

    /// <summary>
    /// Optional AI provider for the coach. Uses any OpenAI-compatible /chat/completions endpoint
    /// (Ollama, LM Studio, OpenAI, OpenRouter, etc.). Configuration lives locally next to the practice data.
    /// The app remains fully usable offline with the local rule-based coach when this is disabled or unavailable.
    /// </summary>
    internal static class PracticeAICoach
    {
        private const string config_file_name = "ai-coach.ini";

        private static readonly HttpClient http_client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(35),
        };

        public static AICoachConfig Load(Storage storage)
        {
            var config = new AICoachConfig();

            try
            {
                if (!storage.Exists(config_file_name))
                    return config;

                using var stream = storage.GetStream(config_file_name, FileAccess.Read, FileMode.Open);
                using var reader = new StreamReader(stream);

                string? line;

                while ((line = reader.ReadLine()) != null)
                {
                    int eq = line.IndexOf('=');

                    if (eq < 0)
                        continue;

                    string key = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1).Trim();

                    switch (key.ToLowerInvariant())
                    {
                        case "enabled":
                            config.Enabled = bool.TryParse(value, out bool enabled) && enabled;
                            break;

                        case "endpoint":
                            config.Endpoint = value;
                            break;

                        case "model":
                            config.Model = value;
                            break;

                        case "api_key":
                        case "apikey":
                            config.ApiKey = value;
                            break;
                    }
                }
            }
            catch
            {
                // Ignore malformed configuration and fall back to defaults/offline coach.
            }

            return config;
        }

        public static void Save(Storage storage, AICoachConfig config)
        {
            try
            {
                using var stream = storage.GetStream(config_file_name, FileAccess.Write, FileMode.Create);
                using var writer = new StreamWriter(stream);

                writer.WriteLine($"enabled={(config.Enabled ? "true" : "false")}");
                writer.WriteLine($"endpoint={config.Endpoint?.Trim() ?? string.Empty}");
                writer.WriteLine($"model={config.Model?.Trim() ?? string.Empty}");
                writer.WriteLine($"api_key={config.ApiKey?.Trim() ?? string.Empty}");
            }
            catch
            {
                // Ignore persistence failures.
            }
        }

        public static string NormalizeEndpoint(string? endpoint)
        {
            string value = (endpoint ?? string.Empty).Trim();

            if (string.IsNullOrEmpty(value))
                return string.Empty;

            if (!value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                value = "http://" + value;

            value = value.TrimEnd('/');

            if (value.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
                return value;

            if (value.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
                return value + "/chat/completions";

            if (value.EndsWith("/api", StringComparison.OrdinalIgnoreCase))
                return value + "/chat/completions";

            // Most OpenAI-compatible servers expose /v1/chat/completions under the host root.
            return value + "/v1/chat/completions";
        }

        public static async Task<string> AskAsync(AICoachConfig config, string systemPrompt, string userPrompt, CancellationToken cancellationToken = default)
        {
            if (!config.IsConfigured)
                throw new InvalidOperationException("AI endpoint and model are not configured.");

            string endpoint = NormalizeEndpoint(config.Endpoint);

            if (!Uri.TryCreate(endpoint, UriKind.Absolute, out Uri? uri))
                throw new InvalidOperationException("AI endpoint is not a valid URL.");

            object payload = new
            {
                model = config.Model.Trim(),
                temperature = 0.35,
                max_tokens = 500,
                messages = new object[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userPrompt },
                },
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, uri)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
            };

            if (!string.IsNullOrWhiteSpace(config.ApiKey))
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.ApiKey.Trim());

            if (uri.Host.EndsWith("openrouter.ai", StringComparison.OrdinalIgnoreCase))
            {
                // Recommended attribution headers for OpenRouter.
                request.Headers.TryAddWithoutValidation("HTTP-Referer", "https://github.com/Sedicoding/mania-practice");
                request.Headers.TryAddWithoutValidation("X-Title", "mania.practice");
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));

            using HttpResponseMessage response = await http_client.SendAsync(request, timeout.Token);
            string body = await response.Content.ReadAsStringAsync(timeout.Token);

            if (!response.IsSuccessStatusCode)
            {
                string detail = body.Length > 240 ? body.Substring(0, 240) + "..." : body;
                throw new InvalidOperationException($"AI endpoint returned HTTP {(int)response.StatusCode}. {detail}".Trim());
            }

            try
            {
                using JsonDocument document = JsonDocument.Parse(body);
                JsonElement root = document.RootElement;

                // OpenAI-compatible: choices[0].message.content
                if (root.TryGetProperty("choices", out JsonElement choices) && choices.ValueKind == JsonValueKind.Array && choices.GetArrayLength() > 0)
                {
                    if (choices[0].TryGetProperty("message", out JsonElement message) && message.TryGetProperty("content", out JsonElement content))
                    {
                        string? text = content.GetString()?.Trim();

                        if (!string.IsNullOrWhiteSpace(text))
                            return text!;
                    }
                }

                // Native Ollama fallback: message.content
                if (root.TryGetProperty("message", out JsonElement ollamaMessage) && ollamaMessage.TryGetProperty("content", out JsonElement ollamaContent))
                {
                    string? text = ollamaContent.GetString()?.Trim();

                    if (!string.IsNullOrWhiteSpace(text))
                        return text!;
                }
            }
            catch (JsonException)
            {
                throw new InvalidOperationException("AI endpoint returned a non-JSON response.");
            }

            throw new InvalidOperationException("AI endpoint returned an unexpected response format.");
        }
    }
}
