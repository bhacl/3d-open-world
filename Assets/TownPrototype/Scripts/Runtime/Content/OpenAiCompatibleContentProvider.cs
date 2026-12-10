using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Live AI content provider talking to any OpenAI-compatible /v1/chat/completions endpoint
    /// (OpenAI, DeepSeek, Qwen, local Ollama, LM Studio, etc.).
    /// Generates context-aware NPC dialogue, side-quest proposals and town news grounded in WorldState
    /// (schedules, memories, relationships, courtship/marriage/family/age). Every suggestion is still
    /// checked by <see cref="SuggestionValidator"/> and seamlessly falls back to <see cref="LocalRuleContentProvider"/>.
    /// </summary>
    public sealed class OpenAiCompatibleContentProvider : IWorldContentProvider
    {
        public const string Origin = "ai-llm";
        static readonly HttpClient SharedHttp = new HttpClient();

        readonly AiContentConfig config;

        public string Name => config != null && config.IsConfigured ? $"AI ({config.model})" : "AI (unconfigured)";
        public AiContentConfig Config => config;

        public OpenAiCompatibleContentProvider(AiContentConfig config)
        {
            this.config = config ?? new AiContentConfig();
        }

        // ------------------------------------------------------------------ IWorldContentProvider

        public async Task<DialogueSuggestion> SuggestDialogueAsync(DialogueRequest request)
        {
            if (config == null || !config.IsConfigured || request == null || request.snapshot == null)
                return null;

            var w = request.snapshot;
            // If an open quest can be delivered right now or has a scripted Day 1-3 story beat, let local rules handle
            // exact quest delivery choices unless the player is just chatting.
            foreach (var q in w.quests)
            {
                if (q.giverNpcId == request.npcId && QuestSystem.CanDeliver(w, q))
                    return null;
            }

            string lang = GameLocalization.IsChinese ? "Simplified Chinese (简体中文)" : "English";
            string systemPrompt =
                "You are the dialogue writer for a warm, cozy 3D countryside life-simulation town game.\n" +
                $"Write all natural dialogue lines in {lang}.\n" +
                "STRICT RULES:\n" +
                "1. Output ONLY raw JSON (no markdown, no explanation).\n" +
                "2. Whenever referencing a character, item or place by token, ONLY use valid IDs from the provided world snapshot: {npc:id}, {item:id}, {loc:id}.\n" +
                "3. Never invent characters, items, places or quest IDs.\n" +
                "4. Keep lines short (1-3 lines, each under 140 chars), charming, grounded in what the NPC is doing right now, recent town events, their relationships/romance/family/age, and how well they know the player.\n" +
                "5. Output schema: {\"topic\":\"smalltalk\",\"lines\":[\"...\"],\"effects\":[\"rel:<npcId>:player:+1\"],\"offerQuestId\":\"\"}\n" +
                "Only include offerQuestId if an open Available/Offered quest by this speaker is listed in the snapshot.";

            string userPrompt = BuildWorldContext(w, request.npcId, request.playerUtterance);
            string content = await CallChatAsync(systemPrompt, userPrompt);
            if (string.IsNullOrWhiteSpace(content)) return null;
            return ParseDialogueJson(content, request.npcId);
        }

        public async Task<List<QuestSuggestion>> SuggestQuestsAsync(WorldState snapshot)
        {
            if (config == null || !config.IsConfigured || snapshot == null)
                return new List<QuestSuggestion>();

            // Only query AI if at least one living resident has a Blocked goal without a quest yet.
            var blockedGoals = new List<string>();
            foreach (var npc in snapshot.npcs)
            {
                if (npc.deceased || !LifeSimulation.IsPresent(snapshot, npc.id)) continue;
                foreach (var g in npc.goals)
                {
                    if (g.status != GoalStatus.Blocked) continue;
                    string sg = npc.id + "." + g.id;
                    if (QuestSystem.FindBySourceGoal(snapshot, sg) == null)
                        blockedGoals.Add($"{sg} (needTag={g.needTag}, desc={g.description})");
                }
            }
            if (blockedGoals.Count == 0) return new List<QuestSuggestion>();

            string lang = GameLocalization.IsChinese ? "Simplified Chinese (简体中文)" : "English";
            string systemPrompt =
                "You generate grounded side-quest proposals for a cozy countryside life-sim game.\n" +
                $"Write title, description and hint in {lang}.\n" +
                "STRICT RULES:\n" +
                "1. Output ONLY JSON: {\"quests\":[{\"id\":\"side_ai_...\",\"title\":\"...\",\"description\":\"...\",\"giverNpcId\":\"...\",\"sourceGoal\":\"npc.goal\",\"sourceEvent\":\"...\",\"availabilityCondition\":\"goal:npc.goal==Blocked\",\"objectives\":[{\"type\":\"deliver_item\",\"itemId\":\"...\",\"targetNpcId\":\"...\",\"count\":1}],\"deadlineDay\":2,\"rewardTier\":1,\"hint\":\"...\",\"onCompleteEffects\":[\"rel:<npc>:player:+8\",\"goal:<npc>.<goal>=InProgress\"]}]}\n" +
                "2. ONLY use existing NPCs, items, locations and blocked goals listed in the snapshot.\n" +
                "3. Never include coins, item grants, skills or game-owned flags in effects.";

            var sb = new StringBuilder(BuildWorldContext(snapshot, null, null));
            sb.AppendLine("BLOCKED GOALS NEEDING QUESTS:");
            foreach (var bg in blockedGoals) sb.AppendLine("- " + bg);

            string content = await CallChatAsync(systemPrompt, sb.ToString());
            if (string.IsNullOrWhiteSpace(content)) return new List<QuestSuggestion>();
            return ParseQuestsJson(content, snapshot.day);
        }

        public async Task<List<NewsSuggestion>> SuggestNewsAsync(WorldState snapshot)
        {
            if (config == null || !config.IsConfigured || snapshot == null)
                return new List<NewsSuggestion>();

            string lang = GameLocalization.IsChinese ? "Simplified Chinese (简体中文)" : "English";
            string systemPrompt =
                "You write 1 short cozy town notice-board entry summarizing recent town events or villager life milestones.\n" +
                $"Write in {lang}. Output ONLY JSON: {{\"news\":[{{\"id\":\"ai_news_d{snapshot.day}\",\"sourceNpcId\":\"otto\",\"text\":\"...\"}}]}}.\n" +
                "Only reference known NPCs/locations/items with tokens {npc:id} {loc:id} {item:id} or plain text.";

            string content = await CallChatAsync(systemPrompt, BuildWorldContext(snapshot, null, null));
            if (string.IsNullOrWhiteSpace(content)) return new List<NewsSuggestion>();
            return ParseNewsJson(content);
        }

        public async Task<(bool ok, string message)> TestConnectionAsync()
        {
            if (config == null || string.IsNullOrWhiteSpace(config.baseUrl) || string.IsNullOrWhiteSpace(config.model))
                return (false, GameLocalization.T("Please enter Base URL and Model first.", "请先填写 API 地址与模型名称。"));
            try
            {
                string reply = await CallChatAsync("Reply with OK.", "Ping", ignoreEnabledFlag: true);
                if (!string.IsNullOrWhiteSpace(reply))
                    return (true, GameLocalization.T($"Connected! Reply: {Truncate(reply, 40)}", $"连接成功！回复：{Truncate(reply, 40)}"));
                return (false, GameLocalization.T("Empty response from server.", "服务器返回为空。"));
            }
            catch (Exception ex)
            {
                return (false, GameLocalization.T($"Failed: {ex.Message}", $"连接失败：{ex.Message}"));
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
                sb.AppendLine("RECENT_TOWN_EVENTS:");
                int start = Math.Max(0, w.lifeEvents.Count - 6);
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
        class AiQuestListPayload
        {
            public QuestSuggestion[] quests;
        }

        [Serializable]
        class AiNewsListPayload
        {
            public NewsSuggestion[] news;
        }

        public static DialogueSuggestion ParseDialogueJson(string raw, string speakerId)
        {
            string clean = ExtractJsonObject(raw);
            if (string.IsNullOrEmpty(clean)) return null;
            var payload = JsonUtility.FromJson<AiDialoguePayload>(clean);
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

        // ------------------------------------------------------------------ HTTP transport

        [Serializable]
        class ChatMessage
        {
            public string role;
            public string content;
        }

        [Serializable]
        class ChatRequest
        {
            public string model;
            public float temperature = 0.7f;
            public ChatMessage[] messages;
        }

        [Serializable]
        class ReasoningChatRequest
        {
            public string model;
            public string reasoning_effort;
            public ChatMessage[] messages;
        }

        [Serializable]
        class ChatChoice
        {
            public ChatMessage message;
        }

        [Serializable]
        class ChatResponse
        {
            public ChatChoice[] choices;
        }

        async Task<string> CallChatAsync(string systemPrompt, string userPrompt, bool ignoreEnabledFlag = false)
        {
            if (config == null || (!ignoreEnabledFlag && !config.IsConfigured)) return null;

            string model = config.model.Trim();
            var messages = new[]
            {
                new ChatMessage { role = "system", content = systemPrompt },
                new ChatMessage { role = "user", content = userPrompt },
            };

            string json = AiContentConfig.SupportsReasoningEffort(model)
                ? JsonUtility.ToJson(new ReasoningChatRequest
                {
                    model = model,
                    reasoning_effort = config.reasoningEffort == "medium" ? "medium" : "low",
                    messages = messages,
                })
                : JsonUtility.ToJson(new ChatRequest { model = model, messages = messages });
            using (var httpReq = new HttpRequestMessage(HttpMethod.Post, config.ChatCompletionsEndpoint()))
            {
                httpReq.Content = new StringContent(json, Encoding.UTF8, "application/json");
                if (!string.IsNullOrWhiteSpace(config.apiKey))
                    httpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.apiKey.Trim());

                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(Mathf.Clamp(config.timeoutSeconds, 4, 60))))
                {
                    var resp = await SharedHttp.SendAsync(httpReq, cts.Token).ConfigureAwait(false);
                    string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!resp.IsSuccessStatusCode)
                        throw new Exception($"HTTP {(int)resp.StatusCode}: {Truncate(body, 120)}");

                    var parsed = JsonUtility.FromJson<ChatResponse>(body);
                    if (parsed?.choices != null && parsed.choices.Length > 0 && parsed.choices[0]?.message != null)
                        return parsed.choices[0].message.content;
                    return null;
                }
            }
        }

        static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s ?? string.Empty;
            return s.Substring(0, max) + "...";
        }
    }
}
