using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TownPrototype
{
    /// <summary>
    /// Source of dialogue, news and side quests. The first build uses <see cref="LocalRuleContentProvider"/>
    /// (offline rules + JSON templates). A future AI provider implements the same interface: it receives a
    /// snapshot of the world and returns *suggestions*. The game validates every suggestion with
    /// <see cref="SuggestionValidator"/> and falls back to the local provider when one is rejected.
    ///
    /// Rules for providers:
    ///  - Mention characters, items and places with tokens: {npc:id} {item:id} {loc:id}.
    ///  - Never change time, skills, quest state, rewards or saves. Propose effects; the game decides.
    ///  - Quest suggestions must point at a real NPC goal (sourceGoal) and use known objective types.
    /// </summary>
    public interface IWorldContentProvider
    {
        string Name { get; }
        Task<DialogueSuggestion> SuggestDialogueAsync(DialogueRequest request);
        Task<List<QuestSuggestion>> SuggestQuestsAsync(WorldState snapshot);
        Task<List<NewsSuggestion>> SuggestNewsAsync(WorldState snapshot);
    }

    [Serializable]
    public class DialogueRequest
    {
        public string npcId;
        /// <summary>A deep copy of the world. Providers may read it freely; changes are ignored.</summary>
        public WorldState snapshot;
        /// <summary>Reserved for free-text input in a future build.</summary>
        public string playerUtterance;
    }

    [Serializable]
    public class DialogueChoiceSuggestion
    {
        public string label;
        /// <summary>accept_quest:id, decline_quest:id, deliver_quest:id or close.</summary>
        public string action;
        /// <summary>Optional condition; the choice is only shown when it holds.</summary>
        public string condition;
        public List<string> response = new List<string>();
    }

    [Serializable]
    public class DialogueSuggestion
    {
        public string sourceId;
        public string origin;
        public string speakerId;
        /// <summary>update, rumor, clue, news, quest_offer, progress, smalltalk.</summary>
        public string topic;
        public List<string> lines = new List<string>();
        public List<DialogueChoiceSuggestion> choices = new List<DialogueChoiceSuggestion>();
        /// <summary>Side effects applied when the conversation starts (Dialogue permission).</summary>
        public List<string> effects = new List<string>();
        /// <summary>Id of an existing quest this conversation offers.</summary>
        public string offerQuestId;
        /// <summary>A brand-new quest proposed inside the conversation (AI providers).</summary>
        public QuestSuggestion newQuest;
        /// <summary>If false, the conversation is not recorded as "seen" (used for repeatable offers).</summary>
        public bool markSeen = true;
    }

    [Serializable]
    public class QuestSuggestion
    {
        public string id;
        public string origin;
        public string title;
        public string description;
        public string giverNpcId;
        /// <summary>"npc.goal" that motivates the quest. Must exist in the world.</summary>
        public string sourceGoal;
        /// <summary>Plain-language account of what happened in the world.</summary>
        public string sourceEvent;
        /// <summary>Condition that must be true right now for the quest to be accepted into the world.</summary>
        public string availabilityCondition;
        public List<QuestObjective> objectives = new List<QuestObjective>();
        public int deadlineDay;
        /// <summary>0-3. The game turns this into coins; providers never set reward amounts.</summary>
        public int rewardTier;
        public string hint;
        public string hintFlag;
        public List<string> onCompleteEffects = new List<string>();
        public List<string> onExpireEffects = new List<string>();
        public string completeOutcome;
        public string expireOutcome;
        /// <summary>Quest-log line shown if the town resolves the request without the player.</summary>
        public string expireNote;
    }

    [Serializable]
    public class NewsSuggestion
    {
        public string id;
        public string sourceNpcId;
        public string text;
    }
}
