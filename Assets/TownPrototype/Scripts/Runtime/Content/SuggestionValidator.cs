using System;
using System.Collections.Generic;

namespace TownPrototype
{
    /// <summary>
    /// Gatekeeper between content providers and the world. Every suggestion — local templates included — is
    /// checked here before the game applies it: referenced characters, locations and items must exist, conditions
    /// must parse and hold, effects must stay inside what that kind of suggestion is allowed to change.
    /// </summary>
    public sealed class SuggestionValidator
    {
        public const int MaxLines = 8;
        public const int MaxChoices = 4;
        static readonly HashSet<string> ObjectiveTypes = new HashSet<string> { "deliver_item", "visit_location", "talk_to" };

        public bool ValidateDialogue(DialogueSuggestion s, DialogueRequest request, WorldState world, List<string> errors)
        {
            int before = errors.Count;
            if (s == null) { errors.Add("No dialogue suggestion."); return false; }
            if (!TownDatabase.IsNpc(s.speakerId)) errors.Add($"Unknown speaker '{s.speakerId}'.");
            else if (world.GetNpc(s.speakerId) is NpcState dead && dead.deceased) errors.Add($"'{s.speakerId}' has passed away.");
            if (request != null && s.speakerId != request.npcId) errors.Add($"Speaker '{s.speakerId}' does not match '{request.npcId}'.");
            if (s.lines == null || s.lines.Count == 0) errors.Add("Dialogue has no lines.");
            else if (s.lines.Count > MaxLines) errors.Add($"Dialogue has more than {MaxLines} lines.");
            else foreach (var line in s.lines) TextTokens.Validate(line, errors);

            foreach (var e in s.effects) Effects.Validate(e, EffectPermission.Dialogue, errors);

            QuestInstance offered = null;
            if (!string.IsNullOrEmpty(s.offerQuestId))
            {
                offered = world.GetQuest(s.offerQuestId);
                if (offered == null) errors.Add($"Offered quest '{s.offerQuestId}' does not exist.");
                else if (!QuestSystem.IsOpen(offered)) errors.Add($"Quest '{s.offerQuestId}' is no longer open.");
                else if (offered.giverNpcId != s.speakerId) errors.Add($"'{s.speakerId}' cannot offer {offered.giverNpcId}'s quest.");
            }

            bool hasNewQuest = s.newQuest != null && !string.IsNullOrEmpty(s.newQuest.id);
            if (hasNewQuest)
            {
                if (s.newQuest.giverNpcId != s.speakerId) errors.Add("A new quest must be offered by its giver.");
                ValidateQuest(s.newQuest, world, errors);
            }

            if (s.choices != null)
            {
                if (s.choices.Count > MaxChoices) errors.Add($"More than {MaxChoices} choices.");
                foreach (var c in s.choices) ValidateChoice(c, s, world, hasNewQuest, errors);
            }
            return errors.Count == before;
        }

        void ValidateChoice(DialogueChoiceSuggestion c, DialogueSuggestion s, WorldState world, bool hasNewQuest, List<string> errors)
        {
            if (c == null) { errors.Add("Null choice."); return; }
            TextTokens.Validate(c.label, errors);
            if (c.response != null) foreach (var r in c.response) TextTokens.Validate(r, errors);
            Conditions.Validate(c.condition, errors);

            if (string.IsNullOrEmpty(c.action) || c.action == "close") return;
            int colon = c.action.IndexOf(':');
            string verb = colon < 0 ? c.action : c.action.Substring(0, colon);
            string questId = colon < 0 ? null : c.action.Substring(colon + 1);
            if (verb != "accept_quest" && verb != "decline_quest" && verb != "deliver_quest")
            {
                errors.Add($"Unknown choice action '{c.action}'.");
                return;
            }
            bool known = (hasNewQuest && questId == s.newQuest.id) || world.GetQuest(questId) != null;
            if (!known) { errors.Add($"Choice refers to unknown quest '{questId}'."); return; }
            var existing = world.GetQuest(questId);
            if (existing != null && existing.giverNpcId != s.speakerId)
                errors.Add($"'{s.speakerId}' cannot resolve {existing.giverNpcId}'s quest.");
        }

        public bool ValidateQuest(QuestSuggestion q, WorldState world, List<string> errors)
        {
            int before = errors.Count;
            if (q == null) { errors.Add("No quest suggestion."); return false; }
            if (string.IsNullOrEmpty(q.id) || !TownDatabase.IsValidFlagKey(q.id)) errors.Add($"Bad quest id '{q.id}'.");
            else if (world.GetQuest(q.id) != null) errors.Add($"Quest '{q.id}' already exists.");
            if (!TownDatabase.IsNpc(q.giverNpcId)) errors.Add($"Unknown quest giver '{q.giverNpcId}'.");
            else if (!LifeSimulation.IsPresent(world, q.giverNpcId)) errors.Add($"Quest giver '{q.giverNpcId}' is not in town.");
            TextTokens.Validate(q.title, errors);
            TextTokens.Validate(q.description, errors);
            if (!string.IsNullOrEmpty(q.hint)) TextTokens.Validate(q.hint, errors);
            if (!string.IsNullOrEmpty(q.expireNote)) TextTokens.Validate(q.expireNote, errors);
            if (!string.IsNullOrEmpty(q.hintFlag) && !TownDatabase.IsValidFlagKey(q.hintFlag)) errors.Add($"Bad hint flag '{q.hintFlag}'.");

            // The quest must be motivated by something real: an existing goal of an existing character.
            if (string.IsNullOrEmpty(q.sourceGoal)) errors.Add("Quest has no source goal.");
            else
            {
                int dot = q.sourceGoal.IndexOf('.');
                string npcId = dot < 0 ? null : q.sourceGoal.Substring(0, dot);
                string goalId = dot < 0 ? null : q.sourceGoal.Substring(dot + 1);
                var npc = npcId == null ? null : world.GetNpc(npcId);
                if (npc == null || npc.GetGoal(goalId) == null) errors.Add($"Source goal '{q.sourceGoal}' does not exist.");
                else if (npc.GetGoal(goalId).status == GoalStatus.Completed) errors.Add($"Source goal '{q.sourceGoal}' is already complete.");
                if (QuestSystem.FindBySourceGoal(world, q.sourceGoal) != null) errors.Add($"A quest for '{q.sourceGoal}' already exists.");
            }

            if (Conditions.Validate(q.availabilityCondition, errors) && !Conditions.Evaluate(q.availabilityCondition, world))
                errors.Add($"Quest condition '{q.availabilityCondition}' is not true right now.");

            if (q.objectives == null || q.objectives.Count == 0) errors.Add("Quest has no objectives.");
            else
            {
                foreach (var o in q.objectives)
                {
                    if (!ObjectiveTypes.Contains(o.type)) { errors.Add($"Unsupported objective type '{o.type}'."); continue; }
                    if (o.type == "deliver_item")
                    {
                        if (!TownDatabase.IsItem(o.itemId)) errors.Add($"Objective item '{o.itemId}' does not exist.");
                        if (!TownDatabase.IsNpc(o.targetNpcId)) errors.Add($"Objective recipient '{o.targetNpcId}' does not exist.");
                        else if (!LifeSimulation.IsPresent(world, o.targetNpcId)) errors.Add($"Objective recipient '{o.targetNpcId}' is not in town.");
                        if (o.count < 1 || o.count > 10) errors.Add("Objective count out of range.");
                        if (TownDatabase.IsItem(o.itemId) && !IsObtainable(world, o.itemId)) errors.Add($"'{o.itemId}' cannot be obtained in the world right now.");
                    }
                    else if (o.type == "visit_location")
                    {
                        if (!TownDatabase.IsLocation(o.locationId)) errors.Add($"Objective location '{o.locationId}' does not exist.");
                    }
                    else if (o.type == "talk_to")
                    {
                        if (!TownDatabase.IsNpc(o.targetNpcId)) errors.Add($"Objective character '{o.targetNpcId}' does not exist.");
                        else if (!LifeSimulation.IsPresent(world, o.targetNpcId)) errors.Add($"Objective character '{o.targetNpcId}' is not in town.");
                    }
                }
            }

            if (q.deadlineDay < world.day || q.deadlineDay > world.day + 7) errors.Add($"Deadline day {q.deadlineDay} is out of range.");
            if (q.rewardTier < 0 || q.rewardTier > 3) errors.Add($"Reward tier {q.rewardTier} is out of range.");
            foreach (var e in q.onCompleteEffects) Effects.Validate(e, EffectPermission.Quest, errors);
            foreach (var e in q.onExpireEffects) Effects.Validate(e, EffectPermission.Quest, errors);
            return errors.Count == before;
        }

        public bool ValidateNews(NewsSuggestion n, WorldState world, List<string> errors)
        {
            int before = errors.Count;
            if (n == null) { errors.Add("No news suggestion."); return false; }
            if (!TownDatabase.IsNpc(n.sourceNpcId)) errors.Add($"Unknown news source '{n.sourceNpcId}'.");
            TextTokens.Validate(n.text, errors);
            return errors.Count == before;
        }

        static bool IsObtainable(WorldState world, string itemId)
        {
            if (world.HasItem(itemId)) return true;
            foreach (var p in TownDatabase.Pickups)
                if (p.itemId == itemId && !world.HasFlag(p.takenFlag) &&
                    (string.IsNullOrEmpty(p.availableWhen) || Conditions.Evaluate(p.availableWhen, world))) return true;
            return false;
        }
    }
}
