using System;
using System.IO;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Local user configuration for the optional OpenAI-compatible AI content provider
    /// (OpenAI, DeepSeek, Qwen/DashScope, local Ollama, etc.) including configurable daily API budget
    /// and maximum NPC camera visibility distance.
    /// Stored in Application.persistentDataPath/TownPrototype/ai_config.json so API keys never enter Git or saves.
    /// </summary>
    [Serializable]
    public class AiContentConfig
    {
        public const string DefaultBaseUrl = "https://api.openai.com/v1";
        public const string DefaultModel = "gpt-6-luna";
        public const string WebRelayBasePath = "/api/town-ai";
        public const int DefaultTimeoutSeconds = 40;
        public const int DefaultDailyRequestLimit = 20;
        public const float DefaultMaxVisibleDistance = 16f;

        public bool enabled;
        public string baseUrl = DefaultBaseUrl;
        public string model = DefaultModel;
        public string reasoningEffort = "low";
        public string apiKey = "";
        public int timeoutSeconds = DefaultTimeoutSeconds;
        public int dailyRequestLimit = DefaultDailyRequestLimit;
        public float maxVisibleDistance = DefaultMaxVisibleDistance;

        public static bool UsesWebRelay
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            get => true;
#else
            get => false;
#endif
        }

        public bool HasEndpoint => UsesWebRelay
            ? !string.IsNullOrEmpty(ChatCompletionsEndpoint())
            : !string.IsNullOrWhiteSpace(baseUrl) && !string.IsNullOrWhiteSpace(model);

        public bool IsConfigured => enabled && HasEndpoint;

        public static bool SupportsReasoningEffort(string modelName)
        {
            if (string.IsNullOrWhiteSpace(modelName)) return false;
            string m = modelName.Trim().ToLowerInvariant();
            return m.StartsWith("gpt-5") || m.StartsWith("gpt-6") || m.StartsWith("o1") || m.StartsWith("o3") || m.StartsWith("o4");
        }

        public static string ConfigPath =>
            Path.Combine(Application.persistentDataPath, "TownPrototype", "ai_config.json");

        public static AiContentConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    var cfg = JsonUtility.FromJson<AiContentConfig>(File.ReadAllText(ConfigPath));
                    if (cfg != null)
                    {
                        if (string.IsNullOrWhiteSpace(cfg.baseUrl)) cfg.baseUrl = "https://api.openai.com/v1";
                        if (string.IsNullOrWhiteSpace(cfg.model)) cfg.model = DefaultModel;
                        if (cfg.timeoutSeconds <= 0 || cfg.timeoutSeconds == 18) cfg.timeoutSeconds = DefaultTimeoutSeconds;
                        if (cfg.dailyRequestLimit < 0) cfg.dailyRequestLimit = 20;
                        if (cfg.maxVisibleDistance <= 0f) cfg.maxVisibleDistance = 16f;
                        cfg.ApplyWebDefaults();
                        return cfg;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TownPrototype] Failed to load ai_config.json: " + ex.Message);
            }
            var defaults = new AiContentConfig();
            defaults.ApplyWebDefaults();
            return defaults;
        }

        public bool Save(out string error)
        {
            error = null;
            try
            {
                ApplyWebDefaults();
                string path = ConfigPath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, JsonUtility.ToJson(this, true));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public string ChatCompletionsEndpoint()
        {
            if (UsesWebRelay)
            {
                if (Uri.TryCreate(Application.absoluteURL, UriKind.Absolute, out var page) &&
                    (page.Scheme == Uri.UriSchemeHttps || page.Scheme == Uri.UriSchemeHttp))
                    return new Uri(page, WebRelayBasePath + "/chat/completions").AbsoluteUri;
                return string.Empty;
            }

            string b = (baseUrl ?? string.Empty).Trim().TrimEnd('/');
            if (b.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)) return b;
            return b + "/chat/completions";
        }

        void ApplyWebDefaults()
        {
            if (!UsesWebRelay) return;
            baseUrl = WebRelayBasePath;
            model = DefaultModel;
            apiKey = string.Empty;
        }
    }
}
