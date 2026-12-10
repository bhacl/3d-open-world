using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TownPrototype
{
    public sealed class AiTransportResult
    {
        public bool ok;
        public bool timedOut;
        public string content;
        public string error;
        /// <summary>-1 when API did not report token usage.</summary>
        public int promptTokens = -1;
        /// <summary>-1 when API did not report token usage.</summary>
        public int completionTokens = -1;
    }

    public delegate Task<AiTransportResult> AiChatTransport(string systemPrompt, string userPrompt, CancellationToken ct);

    /// <summary>
    /// Single unified gateway for EVERY actual AI API call in the game.
    /// Enforces:
    ///  1. Active-need + AI-enabled gate
    ///  2. Live camera visibility + distance + wall-occlusion gate (0 API calls when invisible)
    ///  3. Same-event response caching (cache hits counted separately from API usage)
    ///  4. Daily request budget persisted in WorldState.aiUsage (survives Save/Load &amp; restart)
    ///  5. SuggestionValidator check + at most 1 retry (re-checking visibility &amp; budget first)
    ///  6. Structured call log entries &amp; token accounting ("未提供" when API omits usage)
    /// </summary>
    public sealed class AiCallGateway
    {
        readonly AiContentConfig config;
        readonly AiChatTransport transport;

        public AiContentConfig Config => config;

        public AiCallGateway(AiContentConfig config, AiChatTransport transport)
        {
            this.config = config ?? new AiContentConfig();
            this.transport = transport;
        }

        public async Task<DialogueSuggestion> RequestDialogueAsync(
            WorldState liveWorld,
            DialogueRequest request,
            SuggestionValidator validator,
            bool playerInitiated)
        {
            if (liveWorld == null || request == null || request.snapshot == null) return null;
            WorldDao.EnsureInitialized(liveWorld);
            var usage = liveWorld.aiUsage;
            usage.EnsureDay(liveWorld.day);

            // Background / non-interactive passes NEVER call AI.
            if (!playerInitiated) return null;

            // AI disabled or unconfigured -> template fallback (0 API calls).
            if (config == null || !config.IsConfigured || transport == null)
            {
                usage.templateFallbacks++;
                return null;
            }

            string npcId = request.npcId;

            // If a scripted deliverable quest can be handed in right now, let local rules handle exact delivery cleanly.
            foreach (var q in liveWorld.quests)
            {
                if (q.giverNpcId == npcId && QuestSystem.CanDeliver(liveWorld, q))
                {
                    usage.templateFallbacks++;
                    return null;
                }
            }

            // Condition 1: Must be currently visible in the active gameplay camera with no wall/terrain occlusion.
            if (!NpcVisibilityChecker.IsNpcVisible(npcId, out var visReason, config.maxVisibleDistance))
            {
                usage.skippedInvisible++;
                return null;
            }

            // Condition 2: Reuse cached validated response for the same NPC + active event + quest/language state.
            string eventKey = WorldDao.ActiveEventKeyForNpc(liveWorld, npcId);
            string cacheKey = BuildCacheKey(liveWorld, npcId, eventKey);
            var cached = usage.FindCache(cacheKey);
            if (cached != null)
            {
                var reused = ReconstructFromCache(cached);
                var cacheErrors = new List<string>();
                if (validator == null || validator.ValidateDialogue(reused, request, liveWorld, cacheErrors))
                {
                    usage.cacheHits++;
                    return reused;
                }
            }

            // Condition 3: Enforce daily request budget (saved in WorldState.aiUsage).
            if (config.dailyRequestLimit <= 0 || usage.todayRequests >= config.dailyRequestLimit)
            {
                usage.skippedBudget++;
                return null;
            }

            var eligibleOpenQuest = FindEligibleQuestForNpc(liveWorld, npcId);
            var purpose = eligibleOpenQuest != null ? AiCallPurpose.Quest : AiCallPurpose.Dialogue;

            string systemPrompt = BuildSystemPrompt(npcId, eligibleOpenQuest);
            string userPrompt = OpenAiCompatibleContentProvider.BuildWorldContext(request.snapshot, npcId, request.playerUtterance);

            // Attempt 1 + at most 1 retry on validation failure (after re-checking visibility and budget).
            string retryFeedback = null;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                bool isRetry = attempt > 0;
                if (isRetry)
                {
                    if (!NpcVisibilityChecker.IsNpcVisible(npcId, out _, config.maxVisibleDistance))
                    {
                        usage.skippedInvisible++;
                        usage.templateFallbacks++;
                        return null;
                    }
                    if (usage.todayRequests >= config.dailyRequestLimit)
                    {
                        usage.skippedBudget++;
                        usage.templateFallbacks++;
                        return null;
                    }
                }

                string finalUserPrompt = isRetry
                    ? userPrompt + "\nPREVIOUS OUTPUT FAILED VALIDATION: " + retryFeedback + "\nFix the JSON strictly using only valid IDs and allowed effects."
                    : userPrompt;

                var sw = Stopwatch.StartNew();
                AiTransportResult result;
                using (var cts = AiContentConfig.UsesWebRelay
                    ? new CancellationTokenSource()
                    : new CancellationTokenSource(TimeSpan.FromSeconds(Math.Max(3, Math.Min(60, config.timeoutSeconds)))))
                {
                    try
                    {
                        result = await transport(systemPrompt, finalUserPrompt, cts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        result = new AiTransportResult { ok = false, timedOut = true, error = "Request timed out." };
                    }
                    catch (Exception ex)
                    {
                        result = new AiTransportResult { ok = false, error = ex.Message };
                    }
                }
                sw.Stop();
                int elapsedMs = (int)sw.ElapsedMilliseconds;

                if (result == null)
                    result = new AiTransportResult { ok = false, error = "Null response." };

                if (result.timedOut)
                {
                    usage.RecordApiCall(MakeLog(liveWorld, npcId, purpose, elapsedMs, result, AiCallOutcome.Timeout, isRetry, result.error));
                    usage.templateFallbacks++;
                    return null;
                }

                if (!result.ok || string.IsNullOrWhiteSpace(result.content))
                {
                    usage.RecordApiCall(MakeLog(liveWorld, npcId, purpose, elapsedMs, result, AiCallOutcome.RequestFailed, isRetry, result.error ?? "Empty content"));
                    usage.templateFallbacks++;
                    return null;
                }

                var suggestion = OpenAiCompatibleContentProvider.ParseDialogueJson(result.content, npcId);
                var valErrors = new List<string>();
                bool valid = suggestion != null && (validator == null || validator.ValidateDialogue(suggestion, request, liveWorld, valErrors));

                if (valid)
                {
                    usage.RecordApiCall(MakeLog(liveWorld, npcId, purpose, elapsedMs, result, AiCallOutcome.Success, isRetry, "OK"));
                    usage.PutCache(ToCache(cacheKey, liveWorld.day, eventKey, suggestion));
                    return suggestion;
                }

                string reason = suggestion == null ? "Malformed JSON or empty lines." : string.Join("; ", valErrors);
                usage.RecordApiCall(MakeLog(liveWorld, npcId, purpose, elapsedMs, result, AiCallOutcome.ValidationFailed, isRetry, reason));
                retryFeedback = reason;
            }

            usage.templateFallbacks++;
            return null;
        }

        AiCallLogEntry MakeLog(WorldState w, string npcId, AiCallPurpose purpose, int elapsedMs,
            AiTransportResult res, AiCallOutcome outcome, bool isRetry, string detail)
        {
            return new AiCallLogEntry
            {
                day = w.day,
                minute = w.minute,
                realTime = DateTime.Now.ToString("HH:mm:ss"),
                npcId = npcId,
                model = config?.model ?? string.Empty,
                purpose = purpose,
                durationMs = elapsedMs,
                promptTokens = res != null ? res.promptTokens : -1,
                completionTokens = res != null ? res.completionTokens : -1,
                outcome = outcome,
                isRetry = isRetry,
                detail = Truncate(detail, 120),
            };
        }

        static QuestInstance FindEligibleQuestForNpc(WorldState w, string npcId)
        {
            foreach (var q in w.quests)
                if (q.giverNpcId == npcId && QuestSystem.IsOpen(q) && q.state != QuestState.Accepted)
                    return q;
            return null;
        }

        static string BuildCacheKey(WorldState w, string npcId, string eventKey)
        {
            var sb = new StringBuilder();
            sb.Append(npcId).Append('|').Append(eventKey).Append('|').Append(GameLocalization.LanguageCode).Append("|d").Append(w.day);
            foreach (var q in w.quests)
            {
                if (q.giverNpcId != npcId) continue;
                var normalized = q.state == QuestState.Offered ? QuestState.Available : q.state;
                sb.Append('|').Append(q.id).Append(':').Append((int)normalized);
            }
            return sb.ToString();
        }

        static AiCachedResponse ToCache(string key, int day, string eventId, DialogueSuggestion s)
        {
            var c = new AiCachedResponse
            {
                cacheKey = key,
                day = day,
                npcId = s.speakerId,
                eventId = eventId,
                topic = s.topic,
                offerQuestId = s.offerQuestId,
                lines = new List<string>(s.lines),
                effects = new List<string>(s.effects),
                choices = new List<DialogueChoiceSuggestion>(),
            };
            if (s.choices != null)
                foreach (var ch in s.choices)
                    c.choices.Add(new DialogueChoiceSuggestion
                    {
                        label = ch.label,
                        action = ch.action,
                        condition = ch.condition,
                        response = ch.response != null ? new List<string>(ch.response) : new List<string>(),
                    });
            return c;
        }

        static DialogueSuggestion ReconstructFromCache(AiCachedResponse c)
        {
            var s = new DialogueSuggestion
            {
                sourceId = "ai_cache_" + c.npcId,
                origin = OpenAiCompatibleContentProvider.Origin,
                speakerId = c.npcId,
                topic = c.topic,
                offerQuestId = c.offerQuestId,
                markSeen = false,
                lines = new List<string>(c.lines),
                effects = new List<string>(c.effects),
                choices = new List<DialogueChoiceSuggestion>(),
            };
            if (c.choices != null)
                foreach (var ch in c.choices)
                    s.choices.Add(new DialogueChoiceSuggestion
                    {
                        label = ch.label,
                        action = ch.action,
                        condition = ch.condition,
                        response = ch.response != null ? new List<string>(ch.response) : new List<string>(),
                    });
            return s;
        }

        static string BuildSystemPrompt(string npcId, QuestInstance eligibleQuest)
        {
            string lang = GameLocalization.IsChinese ? "Simplified Chinese (简体中文)" : "English";
            var sb = new StringBuilder();
            sb.AppendLine("You are writing in-character dialogue for a cozy 3D open-world countryside life-sim game.");
            sb.AppendLine($"Write ALL dialogue lines and choice labels in {lang}.");
            sb.AppendLine("STRICT RULES:");
            sb.AppendLine("1. Output ONLY raw JSON (no markdown, no explanation).");
            sb.AppendLine("2. Any entity token MUST use ONLY IDs listed in the world snapshot: {npc:id}, {item:id}, {loc:id}.");
            sb.AppendLine("3. Never invent unknown NPCs, items, locations, or quest IDs. Never grant coins, items, skills, or game-owned flags.");
            sb.AppendLine("4. Ground dialogue in what this NPC is doing right now, their memories, relationships, romance/marriage/family/age, and recent Heavenly Dao world events.");
            if (eligibleQuest != null)
            {
                sb.AppendLine($"5. This NPC has an open eligible quest '{eligibleQuest.id}' ({eligibleQuest.title}). Set \"offerQuestId\":\"{eligibleQuest.id}\" and invite the player in character.");
                sb.AppendLine("Schema: {\"topic\":\"quest_offer\",\"lines\":[\"...\",\"...\"],\"effects\":[\"rel:" + npcId + ":player:+1\"],\"offerQuestId\":\"" + eligibleQuest.id + "\"}");
            }
            else
            {
                sb.AppendLine("Schema: {\"topic\":\"smalltalk\",\"lines\":[\"...\",\"...\"],\"effects\":[\"rel:" + npcId + ":player:+1\"],\"offerQuestId\":\"\"}");
            }
            return sb.ToString();
        }

        static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s ?? string.Empty;
            return s.Substring(0, max) + "...";
        }
    }
}
