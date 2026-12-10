using System;
using System.Collections.Generic;
#if UNITY_WEBGL && !UNITY_EDITOR
using UnityEngine.Networking;
#else
using System.Net.Http;
using System.Net.Http.Headers;
#endif
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Live AI content provider talking to any OpenAI-compatible /v1/chat/completions endpoint
    /// (OpenAI, DeepSeek, Qwen, local Ollama, LM Studio, etc.).
    /// Routes ALL actual API requests through <see cref="AiCallGateway"/> (visibility gate, cache, budget,
    /// token accounting, call logging, and validation 1-retry). Background daily quest/news passes NEVER call AI.
    /// </summary>
    public sealed class OpenAiCompatibleContentProvider : IWorldContentProvider
    {
        public const string Origin = "ai-llm";
#if !UNITY_WEBGL || UNITY_EDITOR
        static readonly HttpClient SharedHttp = new HttpClient();
#endif

        readonly AiContentConfig config;
        readonly AiCallGateway gateway;

        public string Name => config != null && config.IsConfigured ? $"AI ({config.model})" : "AI (offline rules)";
        public AiContentConfig Config => config;
        public AiCallGateway Gateway => gateway;

        public OpenAiCompatibleContentProvider(AiContentConfig config, AiChatTransport customTransport = null)
        {
            this.config = config ?? new AiContentConfig();
            gateway = new AiCallGateway(this.config, customTransport ?? SendChatHttpAsync);
        }

        /// <summary>Called by GameSession during player-initiated conversations with live WorldState &amp; validator.</summary>
        public Task<DialogueSuggestion> RequestPlayerDialogueAsync(WorldState liveWorld, DialogueRequest request, SuggestionValidator validator) =>
            gateway.RequestDialogueAsync(liveWorld, request, validator, playerInitiated: true);

        // ------------------------------------------------------------------ IWorldContentProvider (background-safe)

        public Task<DialogueSuggestion> SuggestDialogueAsync(DialogueRequest request)
        {
            // Direct interface calls without liveWorld fall back safely if no live world attached.
            return gateway.RequestDialogueAsync(request?.snapshot, request, new SuggestionValidator(), playerInitiated: true);
        }

        /// <summary>Daily morning refresh &amp; fast-forward ALWAYS use local rules (0 API calls).</summary>
        public Task<List<QuestSuggestion>> SuggestQuestsAsync(WorldState snapshot) =>
            Task.FromResult(new List<QuestSuggestion>());

        /// <summary>Notice Board &amp; 天道纪事 ALWAYS use local events and templates (0 API calls).</summary>
        public Task<List<NewsSuggestion>> SuggestNewsAsync(WorldState snapshot) =>
            Task.FromResult(new List<NewsSuggestion>());

        public async Task<(bool ok, string message)> TestConnectionAsync()
        {
            if (!config.HasEndpoint)
                return (false, AiContentConfig.UsesWebRelay
                    ? GameLocalization.T("Open the game from its website first.", "请通过网站地址打开游戏后再测试。")
                    : GameLocalization.T("Please enter Base URL and Model first.", "请先填写 API 地址与模型名称。"));
            using (var cts = AiContentConfig.UsesWebRelay
                ? new CancellationTokenSource()
                : new CancellationTokenSource(TimeSpan.FromSeconds(Mathf.Clamp(config.timeoutSeconds, 4, 60))))
            {
                var res = await SendChatHttpAsync("Reply with OK.", "Ping", cts.Token, connectionTest: true);
                if (res.ok && !string.IsNullOrWhiteSpace(res.content))
                {
                    string tok = res.promptTokens >= 0
                        ? $" (tokens {res.promptTokens}/{res.completionTokens})"
                        : GameLocalization.T(" (tokens: not provided)", "（Token：未提供）");
                    return (true, GameLocalization.T($"Connected! Reply: {Truncate(res.content, 36)}{tok}", $"连接成功！回复：{Truncate(res.content, 36)}{tok}"));
                }
                if (res.timedOut)
                    return (false, GameLocalization.T("Connection timed out. Check that this device can reach the AI endpoint.",
                        "连接超时。请确认当前设备能访问 AI 接口。"));
                return (false, GameLocalization.T($"Failed: {res.error}", $"连接失败：{res.error}"));
            }
        }

        // ------------------------------------------------------------------ prompt & parsing

        public static string BuildWorldContext(WorldState w, string focusNpcId, string playerUtterance)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"DAY: {w.day} ({GameCalendar.LongLabel(w.day)}), TIME: {GameClock.FormatTime(w.minute)}, PLAYER_COINS: {w.coins}");

            if (!string.IsNullOrEmpty(focusNpcId))
            {
                var def = TownDatabase.GetNpc(focusNpcId);
                var npc = w.GetNpc(focusNpcId);
                if (def != null && npc != null)
                {
                    var now = WorldSimulation.Resolve(def, w, w.minute);
                    sb.AppendLine($"SPEAKER: id={def.id}, name={def.displayName}, role={LifeSimulation.RoleOf(w, def.id)}, age={LifeSimulation.Age(w, npc)}, doing={now.activity}@{now.location}, relToPlayer={npc.GetRelationship(TownDatabase.PlayerId)}");
                    var partnerBond = w.PartnerBond(def.id);
                    if (partnerBond != null)
                        sb.AppendLine($"ROMANCE: {partnerBond.stage} with {partnerBond.Other(def.id)}");
                    if (npc.children.Count > 0)
                        sb.AppendLine("CHILDREN: " + string.Join(", ", npc.children));
                    if (npc.retired) sb.AppendLine("STATUS: Retired");
                    if (npc.memories.Count > 0)
                    {
                        sb.Append("RECENT_MEMORIES: ");
                        int start = Math.Max(0, npc.memories.Count - 4);
                        for (int i = start; i < npc.memories.Count; i++)
                            sb.Append($"[D{npc.memories[i].day}] {npc.memories[i].text}; ");
                        sb.AppendLine();
                    }
                    foreach (var q in w.quests)
                    {
                        if (q.giverNpcId == def.id && QuestSystem.IsOpen(q))
                            sb.AppendLine($"OPEN_QUEST_BY_SPEAKER: id={q.id}, title={q.title}, state={q.state}, desc={q.description}");
                    }
                }
            }

            if (w.daoEvents != null && w.daoEvents.Count > 0)
            {
                sb.AppendLine("WORLD_DAO_EVENTS:");
                int start = Math.Max(0, w.daoEvents.Count - 5);
                for (int i = start; i < w.daoEvents.Count; i++)
                {
                    var de = w.daoEvents[i];
                    sb.AppendLine($"- [{de.status}] Day {de.startDay}-{de.endDay} {de.titleEn}: {de.causeEn} {(string.IsNullOrEmpty(de.outcomeEn) ? "" : "Outcome: " + de.outcomeEn)}");
                }
            }

            if (!string.IsNullOrWhiteSpace(playerUtterance))
                sb.AppendLine("PLAYER_SAID: " + playerUtterance);

            sb.Append("KNOWN_NPCS: ");
            foreach (var d in TownDatabase.Npcs) sb.Append($"{d.id}({d.displayName}), ");
            sb.AppendLine();

            sb.Append("KNOWN_ITEMS: ");
            foreach (var it in TownDatabase.Items) sb.Append($"{it.id}, ");
            sb.AppendLine();

            sb.Append("KNOWN_LOCATIONS: ");
            foreach (var loc in TownDatabase.Locations) sb.Append($"{loc.id}, ");
            sb.AppendLine();

            if (w.lifeEvents.Count > 0)
            {
                sb.AppendLine("RECENT_LIFE_EVENTS:");
                int start = Math.Max(0, w.lifeEvents.Count - 5);
                for (int i = start; i < w.lifeEvents.Count; i++)
                    sb.AppendLine($"- Day {w.lifeEvents[i].day}: {w.lifeEvents[i].text}");
            }
            return sb.ToString();
        }

        [Serializable]
        class AiDialoguePayload
        {
            public string topic;
            public string[] lines;
            public string[] effects;
            public string offerQuestId;
            public DialogueChoiceSuggestion[] choices;
        }

        [Serializable]
        class AiQuestListPayload { public QuestSuggestion[] quests; }

        [Serializable]
        class AiNewsListPayload { public NewsSuggestion[] news; }

        public static DialogueSuggestion ParseDialogueJson(string raw, string speakerId)
        {
            string clean = ExtractJsonObject(raw);
            if (string.IsNullOrEmpty(clean)) return null;
            AiDialoguePayload payload;
            try { payload = JsonUtility.FromJson<AiDialoguePayload>(clean); }
            catch { return null; }
            if (payload == null || payload.lines == null || payload.lines.Length == 0) return null;

            var s = new DialogueSuggestion
            {
                sourceId = $"ai_{speakerId}_{DateTime.UtcNow.Ticks % 100000}",
                origin = Origin,
                speakerId = speakerId,
                topic = string.IsNullOrWhiteSpace(payload.topic) ? "smalltalk" : payload.topic,
                offerQuestId = string.IsNullOrWhiteSpace(payload.offerQuestId) ? null : payload.offerQuestId,
                markSeen = false,
            };
            foreach (var l in payload.lines)
                if (!string.IsNullOrWhiteSpace(l)) s.lines.Add(l.Trim());
            if (payload.effects != null)
                foreach (var e in payload.effects)
                    if (!string.IsNullOrWhiteSpace(e)) s.effects.Add(e.Trim());
            if (payload.choices != null)
                foreach (var c in payload.choices)
                    if (c != null && !string.IsNullOrWhiteSpace(c.label)) s.choices.Add(c);
            return s.lines.Count > 0 ? s : null;
        }

        public static List<QuestSuggestion> ParseQuestsJson(string raw, int currentDay)
        {
            var result = new List<QuestSuggestion>();
            string clean = ExtractJsonObject(raw);
            if (string.IsNullOrEmpty(clean)) return result;
            var payload = JsonUtility.FromJson<AiQuestListPayload>(clean);
            if (payload?.quests == null) return result;
            foreach (var q in payload.quests)
            {
                if (q == null) continue;
                q.origin = Origin;
                if (q.deadlineDay < currentDay) q.deadlineDay = currentDay + 1;
                result.Add(q);
            }
            return result;
        }

        public static List<NewsSuggestion> ParseNewsJson(string raw)
        {
            var result = new List<NewsSuggestion>();
            string clean = ExtractJsonObject(raw);
            if (string.IsNullOrEmpty(clean)) return result;
            var payload = JsonUtility.FromJson<AiNewsListPayload>(clean);
            if (payload?.news == null) return result;
            foreach (var n in payload.news)
                if (n != null && !string.IsNullOrWhiteSpace(n.text)) result.Add(n);
            return result;
        }

        public static string ExtractJsonObject(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string s = raw.Trim();
            if (s.StartsWith("```"))
            {
                int firstNewline = s.IndexOf('\n');
                if (firstNewline >= 0) s = s.Substring(firstNewline + 1);
                int endFence = s.LastIndexOf("```", StringComparison.Ordinal);
                if (endFence >= 0) s = s.Substring(0, endFence);
                s = s.Trim();
            }
            int open = s.IndexOf('{');
            int close = s.LastIndexOf('}');
            if (open < 0 || close <= open) return null;
            return s.Substring(open, close - open + 1);
        }

        // ------------------------------------------------------------------ HTTP transport with token usage parsing

        [Serializable] class ChatMessage { public string role; public string content; }
        [Serializable] class ChatRequest { public string model; public float temperature = 0.7f; public ChatMessage[] messages; }
        [Serializable]
        class ReasoningChatRequest
        {
            public string model;
            public string reasoning_effort;
            public int max_completion_tokens;
            public ChatMessage[] messages;
        }
        [Serializable] class ChatChoice { public ChatMessage message; }
        [Serializable] class ChatUsage { public int prompt_tokens = -1; public int completion_tokens = -1; }
        [Serializable] class ChatResponse { public ChatChoice[] choices; public ChatUsage usage; }

        string BuildChatRequestJson(string systemPrompt, string userPrompt, bool connectionTest)
        {
            string model = AiContentConfig.UsesWebRelay ? AiContentConfig.DefaultModel : (config.model ?? string.Empty).Trim();
            var messages = new[]
            {
                new ChatMessage { role = "system", content = systemPrompt },
                new ChatMessage { role = "user", content = userPrompt },
            };

            if (AiContentConfig.SupportsReasoningEffort(model))
            {
                bool fastTest = connectionTest && string.Equals(model, AiContentConfig.DefaultModel, StringComparison.OrdinalIgnoreCase);
                return JsonUtility.ToJson(new ReasoningChatRequest
                {
                    model = model,
                    reasoning_effort = fastTest ? "none" : (config.reasoningEffort == "medium" ? "medium" : "low"),
                    max_completion_tokens = fastTest ? 64 : 2048,
                    messages = messages,
                });
            }

            return JsonUtility.ToJson(new ChatRequest { model = model, messages = messages });
        }

        Task<AiTransportResult> SendChatHttpAsync(string systemPrompt, string userPrompt, CancellationToken ct) =>
            SendChatHttpAsync(systemPrompt, userPrompt, ct, connectionTest: false);

        async Task<AiTransportResult> SendChatHttpAsync(string systemPrompt, string userPrompt, CancellationToken ct, bool connectionTest)
        {
            string json = BuildChatRequestJson(systemPrompt, userPrompt, connectionTest);
            try
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                using (var request = new UnityWebRequest(config.ChatCompletionsEndpoint(), UnityWebRequest.kHttpVerbPOST))
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.redirectLimit = 0;
                    var operation = request.SendWebRequest();
                    double deadline = Time.realtimeSinceStartupAsDouble + Mathf.Clamp(config.timeoutSeconds, 4, 60);
                    while (!operation.isDone)
                    {
                        if (ct.IsCancellationRequested || Time.realtimeSinceStartupAsDouble >= deadline)
                        {
                            request.Abort();
                            throw new OperationCanceledException();
                        }
                        await Task.Yield();
                    }

                    string body = request.downloadHandler.text;
                    if (request.result == UnityWebRequest.Result.Success) return ParseChatResponse(body);
                    return new AiTransportResult { error = request.responseCode > 0
                        ? DescribeHttpError((int)request.responseCode, body)
                        : request.error };
                }
#else
                using (var httpReq = new HttpRequestMessage(HttpMethod.Post, config.ChatCompletionsEndpoint()))
                {
                    httpReq.Content = new StringContent(json, Encoding.UTF8, "application/json");
                    if (!string.IsNullOrWhiteSpace(config.apiKey))
                        httpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.apiKey.Trim());

                    using (var resp = await SharedHttp.SendAsync(httpReq, ct).ConfigureAwait(false))
                    {
                        string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        return resp.IsSuccessStatusCode ? ParseChatResponse(body)
                            : new AiTransportResult { error = DescribeHttpError((int)resp.StatusCode, body) };
                    }
                }
#endif
            }
            catch (OperationCanceledException)
            {
                return new AiTransportResult { timedOut = true, error = "Timed out" };
            }
            catch (Exception ex)
            {
                return new AiTransportResult { error = ex.Message };
            }
        }

        static AiTransportResult ParseChatResponse(string body)
        {
            var parsed = JsonUtility.FromJson<ChatResponse>(body);
            string text = parsed?.choices != null && parsed.choices.Length > 0 ? parsed.choices[0]?.message?.content : null;
            bool hasUsage = body.Contains("\"usage\"") && parsed?.usage != null &&
                            (body.Contains("\"prompt_tokens\"") || body.Contains("\"completion_tokens\""));
            return new AiTransportResult
            {
                ok = !string.IsNullOrWhiteSpace(text),
                content = text,
                error = string.IsNullOrWhiteSpace(text) ? "Empty choices content." : null,
                promptTokens = hasUsage ? parsed.usage.prompt_tokens : -1,
                completionTokens = hasUsage ? parsed.usage.completion_tokens : -1,
            };
        }

        [Serializable] class ChatError { public ChatErrorDetails error; }
        [Serializable] class ChatErrorDetails { public string message; }

        string DescribeHttpError(int code, string body)
        {
            if (AiContentConfig.UsesWebRelay && code == 404)
                return GameLocalization.T("HTTP 404: The site AI endpoint is not configured.", "HTTP 404：网站尚未部署 AI 接口。");

            string detail = null;
            if (!string.IsNullOrWhiteSpace(body) && body.TrimStart().StartsWith("{", StringComparison.Ordinal))
            {
                try { detail = JsonUtility.FromJson<ChatError>(body)?.error?.message; }
                catch (ArgumentException) { }
            }
            if (string.IsNullOrWhiteSpace(detail)) return $"HTTP {code}";
            if (!string.IsNullOrWhiteSpace(config.apiKey)) detail = detail.Replace(config.apiKey.Trim(), "[redacted]");
            return $"HTTP {code}: {Truncate(detail, 128)}";
        }

        static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s ?? string.Empty;
            return s.Substring(0, max) + "...";
        }
    }
}
