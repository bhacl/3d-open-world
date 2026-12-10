using System;
using System.Collections.Generic;

namespace TownPrototype
{
    /// <summary>The game owns quest state and rewards. Providers can only propose quests; this class decides what happens.</summary>
    public static class QuestSystem
    {
        public static bool IsOpen(QuestInstance q) =>
            q != null && (q.state == QuestState.Available || q.state == QuestState.Offered ||
                          q.state == QuestState.Accepted || q.state == QuestState.Declined);

        public static int RewardCoinsForTier(int tier) => tier <= 0 ? 0 : Math.Min(5 + tier * 10, 35);

        public static QuestInstance AddFromSuggestion(WorldState w, QuestSuggestion s)
        {
            if (w == null || s == null || string.IsNullOrEmpty(s.id)) return null;
            var existing = w.GetQuest(s.id);
            if (existing != null) return existing;
            if (!string.IsNullOrEmpty(s.sourceGoal) && FindBySourceGoal(w, s.sourceGoal) != null)
                return FindBySourceGoal(w, s.sourceGoal);
            string daoEventId = WorldDao.ResolveEventIdForQuest(w, s.id, s.sourceGoal, s.sourceEvent);
            if (!string.IsNullOrEmpty(daoEventId) && !WorldDao.CanIssueQuestForEvent(w, daoEventId))
            {
                var evt = w.GetDaoEvent(daoEventId);
                return evt != null && !string.IsNullOrEmpty(evt.questId) ? w.GetQuest(evt.questId) : null;
            }

            var q = new QuestInstance
            {
                id = s.id,
                kind = QuestKind.Side,
                title = s.title,
                description = s.description,
                giverNpcId = s.giverNpcId,
                sourceGoal = s.sourceGoal,
                sourceEvent = s.sourceEvent,
                origin = s.origin,
                objectives = new List<QuestObjective>(s.objectives),
                createdDay = w.day,
                deadlineDay = s.deadlineDay,
                rewardTier = s.rewardTier,
                hint = s.hint,
                hintFlag = s.hintFlag,
                onCompleteEffects = new List<string>(s.onCompleteEffects),
                onExpireEffects = new List<string>(s.onExpireEffects),
                completeOutcome = string.IsNullOrEmpty(s.completeOutcome) ? "Helped" : s.completeOutcome,
                expireOutcome = string.IsNullOrEmpty(s.expireOutcome) ? "ResolvedWithoutPlayer" : s.expireOutcome,
                expireNote = s.expireNote ?? string.Empty,
                outcome = string.Empty,
                state = QuestState.Available,
            };
            w.quests.Add(q);
            WorldDao.OnQuestAdded(w, q);
            w.Log($"Quest '{q.id}' became available ({q.origin}).");
            return q;
        }

        public static bool MarkOffered(WorldState w, string id)
        {
            var q = w.GetQuest(id);
            if (q == null || q.state != QuestState.Available) return false;
            q.state = QuestState.Offered;
            return true;
        }

        public static bool Accept(WorldState w, string id)
        {
            var q = w.GetQuest(id);
            if (!IsOpen(q) || q.state == QuestState.Accepted) return false;
            q.state = QuestState.Accepted;
            Effects.Apply(w, $"memory:{q.giverNpcId}:accepted_{q.id}:The neighbor said they'd help with '{q.title}'.");
            Effects.Apply(w, $"rel:{q.giverNpcId}:{TownDatabase.PlayerId}:+2");
            w.Log($"Quest '{q.id}' accepted.");
            return true;
        }

        public static bool Decline(WorldState w, string id)
        {
            var q = w.GetQuest(id);
            if (!IsOpen(q)) return false;
            q.state = QuestState.Declined;
            Effects.Apply(w, $"memory:{q.giverNpcId}:declined_{q.id}:The neighbor couldn't help with '{q.title}'.");
            w.Log($"Quest '{q.id}' declined.");
            return true;
        }

        public static bool CanDeliver(WorldState w, QuestInstance q)
        {
            if (!IsOpen(q)) return false;
            bool any = false;
            foreach (var o in q.objectives)
            {
                if (o.type != "deliver_item") continue;
                any = true;
                if (!w.HasItem(o.itemId, Math.Max(1, o.count))) return false;
            }
            return any;
        }

        public static bool TryDeliver(WorldState w, string id, out string message)
        {
            var q = w.GetQuest(id);
            if (q == null) { message = "There is no such request."; return false; }
            if (!CanDeliver(w, q)) { message = "You don't have what they need."; return false; }

            foreach (var o in q.objectives)
                if (o.type == "deliver_item") w.RemoveItem(o.itemId, Math.Max(1, o.count));

            q.state = QuestState.Completed;
            q.outcome = q.completeOutcome;
            q.resolvedDay = w.day;
            q.rewardCoins = RewardCoinsForTier(q.rewardTier);
            w.coins += q.rewardCoins;
            Effects.ApplyAll(w, q.onCompleteEffects);
            WorldDao.OnQuestCompleted(w, q);
            w.Log($"Quest '{q.id}' completed. Outcome {q.outcome}, +{q.rewardCoins} coins.");
            message = $"Request complete: {q.title}  (+{q.rewardCoins} coins)";
            return true;
        }

        /// <summary>Quests the player didn't finish in time are resolved by the town: someone else steps in, or the work is delayed.</summary>
        public static void ExpireOverdue(WorldState w, int newDay)
        {
            foreach (var q in w.quests)
            {
                if (!IsOpen(q) || q.deadlineDay >= newDay) continue;
                q.state = QuestState.Expired;
                q.outcome = q.expireOutcome;
                q.resolvedDay = newDay;
                Effects.ApplyAll(w, q.onExpireEffects);
                w.Log($"Quest '{q.id}' expired. Outcome {q.outcome}.");
            }
        }

        public static QuestInstance FindBySourceGoal(WorldState w, string sourceGoal)
        {
            foreach (var q in w.quests) if (q.sourceGoal == sourceGoal) return q;
            return null;
        }
    }
}
