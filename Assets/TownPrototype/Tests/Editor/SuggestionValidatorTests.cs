using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;

namespace TownPrototype.Tests
{
    /// <summary>The game must reject suggestions that reference things that don't exist or reach into game-owned state.</summary>
    public class SuggestionValidatorTests
    {
        readonly SuggestionValidator validator = new SuggestionValidator();

        static WorldState Day2World()
        {
            var s = new GameSession(new LocalRuleContentProvider(DialogueTemplateSet.LoadFromResources()));
            s.StartNewGameAsync().GetAwaiter().GetResult();
            s.SleepAsync().GetAwaiter().GetResult();
            return s.World;
        }

        static QuestSuggestion ValidQuest(WorldState w) => new QuestSuggestion
        {
            id = "side_test_quest",
            origin = "test",
            title = "Help {npc:mabel}",
            description = "Bring {item:ash_wood} to {npc:mabel} at {loc:garden}.",
            giverNpcId = "mabel",
            sourceGoal = "mabel.get_hoe_back",
            availabilityCondition = "day==2",
            objectives = new List<QuestObjective> { new QuestObjective { type = "deliver_item", itemId = "ash_wood", targetNpcId = "mabel", count = 1 } },
            deadlineDay = w.day,
            rewardTier = 1,
            onCompleteEffects = new List<string> { "memory:mabel:test_help:The neighbor helped.", "rel:mabel:player:+5" },
        };

        [Test]
        public void ValidQuest_IsAccepted()
        {
            var w = Day2World();
            var errors = new List<string>();
            Assert.IsTrue(validator.ValidateQuest(ValidQuest(w), w, errors), string.Join("; ", errors));
        }

        [Test]
        public void Quest_WithUnknownCharacterItemOrLocation_IsRejected()
        {
            var w = Day2World();

            var q = ValidQuest(w);
            q.giverNpcId = "ghost";
            Assert.IsFalse(validator.ValidateQuest(q, w, new List<string>()), "unknown giver");

            q = ValidQuest(w);
            q.objectives[0].itemId = "golden_hammer";
            Assert.IsFalse(validator.ValidateQuest(q, w, new List<string>()), "unknown item");

            q = ValidQuest(w);
            q.description = "Meet me at {loc:castle}.";
            Assert.IsFalse(validator.ValidateQuest(q, w, new List<string>()), "unknown location");
        }

        [Test]
        public void Quest_WhoseConditionIsFalseOrGoalMissing_IsRejected()
        {
            var w = Day2World();
            var q = ValidQuest(w);
            q.availabilityCondition = "day==5";
            Assert.IsFalse(validator.ValidateQuest(q, w, new List<string>()), "condition not true now");

            q = ValidQuest(w);
            q.sourceGoal = "mabel.become_mayor";
            Assert.IsFalse(validator.ValidateQuest(q, w, new List<string>()), "goal does not exist");

            q = ValidQuest(w);
            q.availabilityCondition = "weather==rain";
            Assert.IsFalse(validator.ValidateQuest(q, w, new List<string>()), "unknown condition term");
        }

        [Test]
        public void Quest_CannotTouchGameOwnedState()
        {
            var w = Day2World();
            foreach (var effect in new[] { "coins:+500", "item:+ash_wood", "skill:rowan.tool_repair+=5", "flag:+hoe_repaired", "rel:mabel:player:+50" })
            {
                var q = ValidQuest(w);
                q.onCompleteEffects.Add(effect);
                Assert.IsFalse(validator.ValidateQuest(q, w, new List<string>()), effect);
            }
            var tier = ValidQuest(w);
            tier.rewardTier = 9;
            Assert.IsFalse(validator.ValidateQuest(tier, w, new List<string>()), "reward tier");
        }

        [Test]
        public void Dialogue_WithUnknownTokenOrStolenQuest_IsRejected()
        {
            var w = Day2World();
            var request = new DialogueRequest { npcId = "otto", snapshot = w.Clone() };

            var s = new DialogueSuggestion { speakerId = "otto", sourceId = "t" };
            s.lines.Add("Have you met {npc:ghost}?");
            Assert.IsFalse(validator.ValidateDialogue(s, request, w, new List<string>()), "unknown npc token");

            s = new DialogueSuggestion { speakerId = "otto", sourceId = "t", offerQuestId = "side_rowan_repair_hoe" };
            s.lines.Add("I need wood.");
            Assert.IsFalse(validator.ValidateDialogue(s, request, w, new List<string>()), "Otto can't offer Rowan's quest");

            s = new DialogueSuggestion { speakerId = "otto", sourceId = "t" };
            s.lines.Add("Here, take some coins.");
            s.effects.Add("coins:+100");
            Assert.IsFalse(validator.ValidateDialogue(s, request, w, new List<string>()), "dialogue can't pay rewards");
        }

        /// <summary>Stand-in for a future AI provider that returns something invalid.</summary>
        sealed class BadProvider : IWorldContentProvider
        {
            public string Name => "Bad test provider";

            public Task<DialogueSuggestion> SuggestDialogueAsync(DialogueRequest request)
            {
                var s = new DialogueSuggestion { speakerId = request.npcId, sourceId = "bad", origin = "test-ai" };
                s.lines.Add("Meet me at {loc:moon_base} with {item:laser}.");
                return Task.FromResult(s);
            }

            public Task<List<QuestSuggestion>> SuggestQuestsAsync(WorldState snapshot) =>
                Task.FromResult(new List<QuestSuggestion> { new QuestSuggestion { id = "bad_quest", giverNpcId = "nobody", title = "x", description = "y" } });

            public Task<List<NewsSuggestion>> SuggestNewsAsync(WorldState snapshot) =>
                Task.FromResult(new List<NewsSuggestion> { new NewsSuggestion { id = "bad_news", sourceNpcId = "nobody", text = "Fake news" } });
        }

        [Test]
        public void InvalidProviderOutput_FallsBackToLocalRules()
        {
            var local = new LocalRuleContentProvider(DialogueTemplateSet.LoadFromResources());
            var session = new GameSession(local, new BadProvider());
            session.StartNewGameAsync().GetAwaiter().GetResult();

            var model = session.BeginDialogueAsync("rowan").GetAwaiter().GetResult();
            Assert.IsTrue(model.usedFallback);
            Assert.AreEqual("rowan_d1_intro", model.sourceId, "Local template used instead");
            Assert.IsNotEmpty(model.rejectedReasons);

            session.SleepAsync().GetAwaiter().GetResult();
            Assert.IsNull(session.World.GetQuest("bad_quest"), "Invalid quest never enters the world");
            Assert.IsNotNull(session.World.GetQuest("side_rowan_repair_hoe"), "Local rules still generate the real one");
            foreach (var n in session.World.news) Assert.AreNotEqual("Fake news", n.text);
        }
    }
}
