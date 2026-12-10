using System;
using System.Collections.Generic;

namespace TownPrototype
{
    public enum DaoEventStatus { Active, ResolvedByPlayer, ResolvedByTown }

    public enum AiCallOutcome { Success, Timeout, RequestFailed, ValidationFailed }

    public enum AiCallPurpose { Dialogue, Quest }

    [Serializable]
    public class DaoChronicleNote
    {
        public int day;
        public string textEn;
        public string textZh;
    }

    /// <summary>
    /// One structured world event recorded or driven by the Heavenly Dao (天道):
    /// clear cause, duration, status, outcome, quest/reward idempotency guards, and player discovery flag.
    /// </summary>
    [Serializable]
    public class DaoEventRecord
    {
        public string id;
        public string kind;
        public string titleEn;
        public string titleZh;
        public string causeEn;
        public string causeZh;
        public int startDay;
        public int durationDays;
        public int endDay;
        public DaoEventStatus status;
        public string outcomeEn;
        public string outcomeZh;
        public bool discoveredByPlayer;
        public bool postedToBoard;
        public bool questIssued;
        public bool rewardSettled;
        public string questId;
        public string locationId;
        public List<string> relatedNpcIds = new List<string>();
        public List<DaoChronicleNote> notes = new List<DaoChronicleNote>();

        public string Title => GameLocalization.T(titleEn, titleZh);
        public string Cause => GameLocalization.T(causeEn, causeZh);
        public string Outcome => GameLocalization.T(outcomeEn, outcomeZh);

        public void AddNote(int day, string en, string zh)
        {
            foreach (var n in notes)
                if (n.day == day && n.textEn == en) return;
            notes.Add(new DaoChronicleNote { day = day, textEn = en, textZh = zh });
        }
    }

    /// <summary>One actual API request (or retry) executed by AiCallGateway.</summary>
    [Serializable]
    public class AiCallLogEntry
    {
        public int day;
        public int minute;
        public string realTime;
        public string npcId;
        public string model;
        public AiCallPurpose purpose;
        public int durationMs;
        /// <summary>-1 means the API provider did not return token usage.</summary>
        public int promptTokens = -1;
        public int completionTokens = -1;
        public AiCallOutcome outcome;
        public bool isRetry;
        public string detail;
    }

    /// <summary>Validated AI dialogue/quest payload cached for reuse on the same NPC + event/context.</summary>
    [Serializable]
    public class AiCachedResponse
    {
        public string cacheKey;
        public int day;
        public string npcId;
        public string eventId;
        public string topic;
        public string offerQuestId;
        public List<string> lines = new List<string>();
        public List<string> effects = new List<string>();
        public List<DialogueChoiceSuggestion> choices = new List<DialogueChoiceSuggestion>();
    }

    /// <summary>
    /// Persisted in WorldState so daily AI API usage, budget consumption, token totals, local stats
    /// and generated-content caches survive Save/Load and game restarts.
    /// </summary>
    [Serializable]
    public class AiUsageState
    {
        public int currentDay = 1;
        public int todayRequests;
        public int totalRequests;
        public bool todayTokensProvided;
        public int todayPromptTokens;
        public int todayCompletionTokens;
        public bool totalTokensProvided;
        public int totalPromptTokens;
        public int totalCompletionTokens;

        // Local handling statistics (counted separately, NEVER counted as API usage).
        public int cacheHits;
        public int templateFallbacks;
        public int skippedInvisible;
        public int skippedBudget;

        public List<AiCallLogEntry> callLogs = new List<AiCallLogEntry>();
        public List<AiCachedResponse> cache = new List<AiCachedResponse>();

        public int Remaining(int dailyLimit) => Math.Max(0, dailyLimit - todayRequests);

        public void EnsureDay(int worldDay)
        {
            if (worldDay <= 0) worldDay = 1;
            if (currentDay == worldDay) return;
            currentDay = worldDay;
            todayRequests = 0;
            todayTokensProvided = false;
            todayPromptTokens = 0;
            todayCompletionTokens = 0;
        }

        public void RecordApiCall(AiCallLogEntry entry)
        {
            if (entry == null) return;
            EnsureDay(entry.day);
            todayRequests++;
            totalRequests++;
            if (entry.promptTokens >= 0 || entry.completionTokens >= 0)
            {
                int p = entry.promptTokens >= 0 ? entry.promptTokens : 0;
                int c = entry.completionTokens >= 0 ? entry.completionTokens : 0;
                todayTokensProvided = true;
                totalTokensProvided = true;
                todayPromptTokens += p;
                todayCompletionTokens += c;
                totalPromptTokens += p;
                totalCompletionTokens += c;
            }
            callLogs.Add(entry);
            if (callLogs.Count > 120) callLogs.RemoveAt(0);
        }

        public AiCachedResponse FindCache(string cacheKey)
        {
            if (string.IsNullOrEmpty(cacheKey)) return null;
            foreach (var c in cache) if (c.cacheKey == cacheKey) return c;
            return null;
        }

        public void PutCache(AiCachedResponse item)
        {
            if (item == null || string.IsNullOrEmpty(item.cacheKey)) return;
            for (int i = 0; i < cache.Count; i++)
            {
                if (cache[i].cacheKey == item.cacheKey) { cache[i] = item; return; }
            }
            cache.Add(item);
            if (cache.Count > 48) cache.RemoveAt(0);
        }
    }

    public partial class WorldState
    {
        public List<DaoEventRecord> daoEvents = new List<DaoEventRecord>();
        public AiUsageState aiUsage = new AiUsageState();
        public List<string> weddingNotifiedNpcs = new List<string>();

        public DaoEventRecord GetDaoEvent(string id)
        {
            foreach (var e in daoEvents) if (e.id == id) return e;
            return null;
        }
    }
}
