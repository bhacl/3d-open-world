using System;
using System.IO;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Local user configuration for the optional OpenAI-compatible AI content provider
    /// (OpenAI, DeepSeek, Qwen/DashScope, local Ollama, etc.). Stored outside the project repo
    /// in Application.persistentDataPath/TownPrototype/ai_config.json so API keys never enter Git or saves.
    /// </summary>
    [Serializable]
    public class AiContentConfig
    {
        public const string DefaultBaseUrl = "https://api.openai.com/v1";
        public const string DefaultModel = "gpt-6-luna";

        public bool enabled;
        public string baseUrl = DefaultBaseUrl;
        public string model = DefaultModel;
        public string reasoningEffort = "low";
        public string apiKey = "";
        public int timeoutSeconds = 18;

        public bool IsConfigured =>
            enabled && !string.IsNullOrWhiteSpace(baseUrl) && !string.IsNullOrWhiteSpace(model);

        public static bool SupportsReasoningEffort(string model) =>
            string.Equals(model?.Trim(), DefaultModel, StringComparison.OrdinalIgnoreCase);

        public static string ConfigPath =>
            Path.Combine(Application.persistentDataPath, "TownPrototype", "ai_config.json");

        public static AiContentConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    var cfg = new AiContentConfig { reasoningEffort = null };
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(ConfigPath), cfg);
                    if (string.IsNullOrWhiteSpace(cfg.baseUrl)) cfg.baseUrl = DefaultBaseUrl;
                    if (string.IsNullOrWhiteSpace(cfg.model)) cfg.model = DefaultModel;
                    if (cfg.timeoutSeconds <= 0) cfg.timeoutSeconds = 18;

                    // Upgrade the old OpenAI default when loading settings saved before reasoning was configurable.
                    if (cfg.reasoningEffort == null &&
                        string.Equals(cfg.model.Trim(), "gpt-4o-mini", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(cfg.ChatCompletionsEndpoint(), DefaultBaseUrl + "/chat/completions", StringComparison.OrdinalIgnoreCase))
                    {
                        cfg.model = DefaultModel;
                    }

                    cfg.reasoningEffort = cfg.reasoningEffort == "medium" ? "medium" : "low";
                    return cfg;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TownPrototype] Failed to load ai_config.json: " + ex.Message);
            }
            return new AiContentConfig();
        }

        public bool Save(out string error)
        {
            error = null;
            try
            {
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
            string b = (baseUrl ?? string.Empty).Trim().TrimEnd('/');
            if (b.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)) return b;
            return b + "/chat/completions";
        }
    }
}
