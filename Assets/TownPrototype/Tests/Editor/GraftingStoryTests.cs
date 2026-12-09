using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace TownPrototype.Tests
{
    /// <summary>
    /// Mabel's side quest, "Twine for the Grafts", end to end without a scene: Day 1 practice and study, Day 2 out of
    /// raffia, Day 3 blooms (helped) or slipped wool-bound grafts (not helped), what she carries, where she goes,
    /// what Otto says, the "Yesterday in town" lines, and save/load of each outcome. Also both side quests together.
    /// </summary>
    public class GraftingStoryTests
    {
        const string QuestId = "side_mabel_graft_roses";
        const string HoeQuestId = "side_rowan_repair_hoe";

        static GameSession NewSession()
        {
            var session = new GameSession(new LocalRuleContentProvider(DialogueTemplateSet.LoadFromResources()));
            session.StartNewGameAsync().GetAwaiter().GetResult();
            return session;
        }

        static void Sleep(GameSession s) => Assert.IsTrue(s.SleepAsync().GetAwaiter().GetResult(), "Sleep should advance the day");

        static DialogueModel Talk(GameSession s, string npcId)
        {
            var model = s.BeginDialogueAsync(npcId).GetAwaiter().GetResult();
            Assert.IsFalse(model.usedFallback, "Local template was rejected: " + string.Join("; ", model.rejectedReasons));
            return model;
        }

        /// <summary>Talks to a resident until a given line comes up (residents say their most pressing thing first).</summary>
        static DialogueModel TalkUntil(GameSession s, string npcId, string sourceId, int maxTalks = 4)
        {
            var seen = new List<string>();
            for (int i = 0; i < maxTalks; i++)
            {
                var m = Talk(s, npcId);
                if (m.sourceId == sourceId) return m;
                seen.Add(m.sourceId);
            }
            Assert.Fail($"{npcId} never said {sourceId}; said {string.Join(", ", seen)}");
            return null;
        }

        static int Choice(DialogueModel m, string actionPrefix)
        {
            for (int i = 0; i < m.choices.Count; i++)
                if (m.choices[i].action.StartsWith(actionPrefix)) return i;
            Assert.Fail($"No '{actionPrefix}' choice in {m.sourceId}");
            return -1;
        }

        static ScheduleEntry Now(GameSession s, string npcId) =>
            WorldSimulation.Resolve(TownDatabase.GetNpc(npcId), s.World, s.World.minute);

        static string Text(DialogueModel m) => string.Join(" ", m.lines);

        static void AdvanceTo(GameSession s, int hour, int minute = 0) =>
            s.AdvanceMinutes(hour * 60 + minute - s.World.minute);

        static string Yesterday(GameSession s) => string.Join("\n", QuestLogFormatter.BuildYesterdayLines(s.World));

        // ------------------------------------------------------------------ Day 1

        [Test]
        public void Day1_MabelPractisesGraftingCuts_AndStudiesHerBookInTheEvening()
        {
            var s = NewSession();
            var intro = Talk(s, "mabel");
            Assert.AreEqual("mabel_d1_intro", intro.sourceId);
            StringAssert.Contains("graft", Text(intro));

            AdvanceTo(s, 14);
            var e = Now(s, "mabel");
            Assert.AreEqual("graft_practice", e.activity);
            Assert.AreEqual("garden_roses", e.location);
            Assert.AreEqual("shears", ActivityCatalog.HeldPropFor(e.activity), "She practises with her shears");
            Assert.Less(s.World.GetCounter("mabel_twine"), 4, "Practice cuts use up her raffia");

            AdvanceTo(s, 19);
            e = Now(s, "mabel");
            Assert.AreEqual("study", e.activity, "Evenings with the grafting book");
            Assert.AreEqual("garden_bench", e.location);
            Assert.AreEqual("book", ActivityCatalog.HeldPropFor(e.activity));
            Assert.AreEqual(0, s.World.GetCounter("mabel_twine"), "The raffia is gone by evening");
            Assert.AreEqual("mabel_d1_low", TalkUntil(s, "mabel", "mabel_d1_low").sourceId);
        }

        // ------------------------------------------------------------------ Day 2

        [Test]
        public void Day2_MabelIsOutOfTwine_AsksOtto_AndAsksThePlayer()
        {
            var s = NewSession();
            Sleep(s);
            Assert.AreEqual(0, s.World.GetCounter("mabel_twine"));
            Assert.AreEqual(GoalStatus.Blocked, s.World.GetNpc("mabel").GetGoal("graft_roses").status);

            var quest = s.World.GetQuest(QuestId);
            Assert.IsNotNull(quest, "The local rules should turn Mabel's blocked goal into a request");
            Assert.AreEqual("Twine for the Grafts", quest.title);
            Assert.AreEqual(QuestState.Available, quest.state);
            Assert.AreEqual("local-rules", quest.origin);
            Assert.AreEqual("raffia", quest.objectives[0].itemId);
            Assert.IsNotNull(s.World.GetQuest(HoeQuestId), "Rowan's request still exists alongside");

            Assert.AreEqual("idle_worried", Now(s, "mabel").activity, "First thing: worrying over the cut grafts");
            AdvanceTo(s, 9, 30);
            Assert.AreEqual("ask_otto", Now(s, "mabel").activity);
            Assert.AreEqual("shop_front", Now(s, "mabel").location, "She goes to Otto's shop");
            Assert.AreEqual("shop_front", Now(s, "otto").location, "...and Otto steps out to meet her");
            AdvanceTo(s, 10, 5);
            Assert.IsTrue(s.World.GetNpc("otto").HasMemory("mabel_asked_twine"));

            Assert.AreEqual("otto_d2_clue", Talk(s, "otto").sourceId, "Rowan's clue comes first (regression)");
            var clue = TalkUntil(s, "otto", "otto_d2_twine_clue");
            StringAssert.Contains("hay cart", Text(clue));
            Assert.IsTrue(s.World.HasFlag("clue_raffia"));

            var offer = Talk(s, "mabel");
            Assert.AreEqual("mabel_d2_offer", offer.sourceId);
            Assert.AreEqual(QuestState.Offered, s.World.GetQuest(QuestId).state);
            Assert.AreEqual(3, offer.choices.Count, "Accept, decline, walk away");
        }

        // ------------------------------------------------------------------ Day 3, helped

        static GameSession PlayTwineHelpedToDay3()
        {
            var s = NewSession();
            Sleep(s);
            var offer = Talk(s, "mabel");
            s.Choose(offer, Choice(offer, "accept_quest"));
            Assert.AreEqual(QuestState.Accepted, s.World.GetQuest(QuestId).state);

            Assert.IsTrue(s.TryPickUp("pickup_raffia"));
            Assert.IsTrue(s.World.HasItem("raffia"));
            var give = Talk(s, "mabel");
            Assert.AreEqual("mabel_d2_has_twine", give.sourceId);
            s.Choose(give, Choice(give, "deliver_quest"));

            var q = s.World.GetQuest(QuestId);
            Assert.AreEqual(QuestState.Completed, q.state);
            Assert.AreEqual("Helped", q.outcome);
            Assert.AreEqual(15, s.World.coins);
            Assert.IsFalse(s.World.HasItem("raffia"));
            var now = Now(s, "mabel");
            Assert.AreEqual("graft", now.activity, "She binds the grafts straight away");
            Assert.AreEqual("garden_roses", now.location);
            Assert.AreEqual("raffia", ActivityCatalog.LeftPropFor(now.activity), "...with the raffia in her hand");
            Assert.IsTrue(ActivityCatalog.CarryWhileWalking(now.activity));

            Sleep(s);
            return s;
        }

        static void AssertTwineHelpedDay3(GameSession s)
        {
            Assert.AreEqual(3, s.World.day);
            Assert.IsTrue(s.World.HasFlag("grafting_learned"));
            Assert.IsFalse(s.World.HasFlag("grafts_partial"));
            Assert.AreEqual(3, s.World.GetCounter("garden_roses"), "All three grafts bloom");
            Assert.AreEqual(GoalStatus.Completed, s.World.GetNpc("mabel").GetGoal("graft_roses").status);
            Assert.AreEqual("Helped", s.World.GetQuest(QuestId).outcome);
            Assert.AreEqual(2, s.World.GetCounter("mabel_wool"), "Her wool stays in the basket");
            StringAssert.Contains("raffia", Yesterday(s));

            if (s.World.minute < 9 * 60)
            {
                Assert.AreEqual("tend_roses", Now(s, "mabel").activity);
                Assert.AreEqual("garden_roses", Now(s, "mabel").location);
                AdvanceTo(s, 9, 30);
            }
            var e = Now(s, "mabel");
            Assert.AreEqual("deliver_roses", e.activity, "She takes the first blooms to Otto");
            Assert.AreEqual("shop_front", e.location);
            Assert.AreEqual("roses", ActivityCatalog.HeldPropFor(e.activity));
            AdvanceTo(s, 10, 5);
            Assert.IsTrue(s.World.HasFlag("roses_gifted"), "Roses on Otto's counter");
            Assert.IsTrue(s.World.GetNpc("otto").HasMemory("got_roses"));

            var mabel = TalkUntil(s, "mabel", "mabel_d3_roses");
            StringAssert.Contains("Pink on white", Text(mabel));
            var otto = TalkUntil(s, "otto", "otto_d3_roses");
            StringAssert.Contains("counter", Text(otto));
        }

        [Test]
        public void Day3_Helped_GraftsBloom_AndMabelTakesRosesToOtto()
        {
            AssertTwineHelpedDay3(PlayTwineHelpedToDay3());
        }

        // ------------------------------------------------------------------ Day 3, not helped

        static void AssertTwineNotHelpedDay3(GameSession s)
        {
            Assert.AreEqual(3, s.World.day);
            var q = s.World.GetQuest(QuestId);
            Assert.AreEqual(QuestState.Expired, q.state);
            Assert.AreEqual("SubstituteMaterials", q.outcome);
            StringAssert.Contains("wool", TextTokens.Render(q.expireNote, s.World), "The quest log explains what happened");
            Assert.IsTrue(s.World.HasFlag("twine_substitute"));
            Assert.IsTrue(s.World.HasFlag("grafts_partial"));
            Assert.IsFalse(s.World.HasFlag("grafting_learned"));
            Assert.AreEqual(1, s.World.GetCounter("garden_roses"), "Only one graft took");
            Assert.AreEqual(1, s.World.GetCounter("mabel_wool"), "She used her own wool");
            Assert.AreEqual(GoalStatus.InProgress, s.World.GetNpc("mabel").GetGoal("graft_roses").status, "She keeps trying");
            StringAssert.Contains("wool", Yesterday(s));

            if (s.World.minute < 12 * 60)
            {
                var morning = Now(s, "mabel");
                Assert.AreEqual("regraft", morning.activity, "Redoing the slipped grafts");
                Assert.AreEqual("garden_roses", morning.location);
                Assert.AreEqual("wool", ActivityCatalog.LeftPropFor(morning.activity), "...with wool, not raffia");
                AdvanceTo(s, 9, 30);
                Assert.AreNotEqual("shop_front", Now(s, "mabel").location, "No roses to take to Otto");
                Assert.IsFalse(s.World.HasFlag("roses_gifted"));
            }

            AdvanceTo(s, 17, 30);
            var evening = Now(s, "mabel");
            Assert.AreEqual("order_twine", evening.activity, "She asks Otto to order proper twine");
            Assert.AreEqual("shop_front", evening.location);
            Assert.AreEqual("wool", ActivityCatalog.HeldPropFor(evening.activity), "...showing him the stretched wool");
            Assert.AreEqual("shop_front", Now(s, "otto").location, "Otto is at the shop front to hear it");
            AdvanceTo(s, 18, 5);
            Assert.IsTrue(s.World.GetNpc("otto").HasMemory("twine_order"));

            var mabel = TalkUntil(s, "mabel", "mabel_d3_partial");
            StringAssert.Contains("wool", Text(mabel));
            var otto = TalkUntil(s, "otto", "otto_d3_twine");
            StringAssert.Contains("order", Text(otto));
            Assert.AreEqual(0, s.World.coins);
        }

        [Test]
        public void Day3_Declined_MabelMakesDoWithWool_AndOnlyOneGraftTakes()
        {
            var s = NewSession();
            Sleep(s);
            var offer = Talk(s, "mabel");
            s.Choose(offer, Choice(offer, "decline_quest"));
            Assert.AreEqual(QuestState.Declined, s.World.GetQuest(QuestId).state);
            Sleep(s);
            AssertTwineNotHelpedDay3(s);
        }

        [Test]
        public void Day3_WalkedAway_SameWoolOutcome()
        {
            var s = NewSession();
            Sleep(s);
            Talk(s, "mabel");
            Assert.AreEqual(QuestState.Offered, s.World.GetQuest(QuestId).state);
            Sleep(s);
            AssertTwineNotHelpedDay3(s);
        }

        [Test]
        public void Day3_FoundRaffiaButNeverGaveIt_SameWoolOutcome()
        {
            var s = NewSession();
            Sleep(s);
            Assert.IsTrue(s.TryPickUp("pickup_raffia"));
            Sleep(s);
            AssertTwineNotHelpedDay3(s);
            Assert.IsTrue(s.World.HasItem("raffia"), "The raffia is still in your bag");
        }

        // ------------------------------------------------------------------ both side quests

        [Test]
        public void BothQuestsHelped_HoeAndRosesBothChangeDay3()
        {
            var s = NewSession();
            Sleep(s);
            var hoe = Talk(s, "rowan");
            s.Choose(hoe, Choice(hoe, "accept_quest"));
            Assert.IsTrue(s.TryPickUp("pickup_ash_offcuts"));
            var giveWood = Talk(s, "rowan");
            s.Choose(giveWood, Choice(giveWood, "deliver_quest"));

            var twine = Talk(s, "mabel");
            s.Choose(twine, Choice(twine, "accept_quest"));
            Assert.IsTrue(s.TryPickUp("pickup_raffia"));
            var giveTwine = Talk(s, "mabel");
            s.Choose(giveTwine, Choice(giveTwine, "deliver_quest"));
            Assert.AreEqual(30, s.World.coins);

            Sleep(s);
            Assert.IsTrue(s.World.HasFlag("hoe_repaired"));
            Assert.IsTrue(s.World.HasFlag("grafting_learned"));
            Assert.AreEqual("show_hoe", Now(s, "rowan").activity);
            Assert.AreEqual("tend_roses", Now(s, "mabel").activity);
            var y = Yesterday(s);
            StringAssert.Contains("Rowan", y);
            StringAssert.Contains("Mabel", y);

            AdvanceTo(s, 12, 30);
            Assert.IsTrue(s.World.HasFlag("hoe_with_mabel"));
            Assert.IsTrue(s.World.HasFlag("roses_gifted"));
            Assert.AreEqual("garden_work_hoe", Now(s, "mabel").activity, "Afternoon with her mended hoe");
            Assert.AreEqual("mabel_d3_hoe_back", Talk(s, "mabel").sourceId);
            Assert.AreEqual("mabel_d3_roses", Talk(s, "mabel").sourceId);
        }

        // ------------------------------------------------------------------ save / load

        static GameSession RoundTrip(GameSession s)
        {
            string json = SaveSystem.Serialize(new SaveData { world = s.World, playerPosition = new Vector3(-7f, 0f, 8f), playerYaw = 10f });
            var loaded = SaveSystem.Deserialize(json);
            Assert.IsNotNull(loaded);
            var restored = new GameSession(new LocalRuleContentProvider(DialogueTemplateSet.LoadFromResources()));
            restored.LoadWorld(loaded.world);

            var a = s.World;
            var b = restored.World;
            Assert.AreEqual(a.day, b.day, "day");
            Assert.AreEqual(a.minute, b.minute, "minute");
            Assert.AreEqual(a.coins, b.coins, "coins");
            CollectionAssert.AreEquivalent(a.flags, b.flags, "flags");
            foreach (var c in a.counters) Assert.AreEqual(c.value, b.GetCounter(c.key), c.key);
            foreach (var npc in a.npcs)
            {
                var other = b.GetNpc(npc.id);
                foreach (var skill in npc.skills) Assert.AreEqual(skill.level, other.GetSkill(skill.id), 0.0001f, $"{npc.id}.{skill.id}");
                foreach (var goal in npc.goals) Assert.AreEqual(goal.status, other.GetGoal(goal.id).status, $"{npc.id}.{goal.id}");
                Assert.AreEqual(npc.memories.Count, other.memories.Count, $"{npc.id} memories");
            }
            foreach (var q in a.quests)
            {
                var other = b.GetQuest(q.id);
                Assert.AreEqual(q.state, other.state, q.id);
                Assert.AreEqual(q.outcome, other.outcome, q.id);
                Assert.AreEqual(q.expireNote, other.expireNote, q.id);
            }
            Assert.AreEqual(a.diary.Count, b.diary.Count, "diary");
            Assert.AreEqual(Yesterday(s), Yesterday(restored), "Yesterday in town");
            Assert.AreEqual(Now(s, "mabel").activity, Now(restored, "mabel").activity, "Mabel's current activity");
            return restored;
        }

        [Test]
        public void SaveLoad_Helped_KeepsDateGraftingProgressAndOutcome()
        {
            var s = PlayTwineHelpedToDay3();
            AdvanceTo(s, 7, 40);
            AssertTwineHelpedDay3(RoundTrip(s));
        }

        [Test]
        public void SaveLoad_NotHelped_KeepsDateGraftingProgressAndOutcome()
        {
            var s = NewSession();
            Sleep(s);
            var offer = Talk(s, "mabel");
            s.Choose(offer, Choice(offer, "decline_quest"));
            Sleep(s);
            AdvanceTo(s, 8, 15);
            AssertTwineNotHelpedDay3(RoundTrip(s));
        }

        [Test]
        public void SaveLoad_MidDay2_RaffiaCanStillBeDeliveredAfterLoading()
        {
            var s = NewSession();
            Sleep(s);
            var offer = Talk(s, "mabel");
            s.Choose(offer, Choice(offer, "accept_quest"));
            Assert.IsTrue(s.TryPickUp("pickup_raffia"));
            AdvanceTo(s, 15, 10);

            var restored = RoundTrip(s);
            Assert.IsTrue(restored.World.HasItem("raffia"));
            var give = Talk(restored, "mabel");
            Assert.AreEqual("mabel_d2_has_twine", give.sourceId);
            restored.Choose(give, Choice(give, "deliver_quest"));
            Assert.AreEqual("graft", Now(restored, "mabel").activity);
            Sleep(restored);
            AssertTwineHelpedDay3(restored);
        }

        // ------------------------------------------------------------------ data checks

        [Test]
        public void YesterdayInTown_TellsWhatChangedOvernight()
        {
            var s = NewSession();
            Assert.IsEmpty(QuestLogFormatter.BuildYesterdayLines(s.World), "Nothing to report on Day 1");
            Sleep(s);
            var y = Yesterday(s);
            StringAssert.Contains("last of the smithy's wood", y);
            StringAssert.Contains("last of her raffia", y);
            StringAssert.Contains("Otto", y, "Otto's routine shows when nothing else happened to him");
        }

        [Test]
        public void EveryScheduledActivity_HasAnimationLabelAndKnownProps()
        {
            var props = new HashSet<string> { "hammer", "broom", "hoe", "watering_can", "book", "trowel", "paper", "file", "shears", "quill", "roses", "wool" };
            var leftProps = new HashSet<string> { "tongs", "raffia", "wool" };
            foreach (var npc in TownDatabase.Npcs)
            {
                foreach (var e in npc.schedule)
                {
                    string label = ActivityCatalog.Label(e.activity);
                    Assert.AreNotEqual(e.activity.Replace('_', ' '), label, $"'{e.activity}' needs a name-tag label in ActivityCatalog");
                    Assert.IsTrue(TownDatabase.IsLocation(e.location), $"Unknown location '{e.location}'");
                    string right = ActivityCatalog.HeldPropFor(e.activity);
                    string left = ActivityCatalog.LeftPropFor(e.activity);
                    if (right != null) Assert.IsTrue(props.Contains(right), $"No right-hand prop '{right}'");
                    if (left != null) Assert.IsTrue(leftProps.Contains(left), $"No left-hand prop '{left}'");
                    foreach (var fx in e.hourEffects)
                    {
                        var errors = new List<string>();
                        Assert.IsTrue(Effects.Validate(fx, EffectPermission.System, errors), $"{npc.id} {e.activity}: {fx} {string.Join("; ", errors)}");
                    }
                    var condErrors = new List<string>();
                    Assert.IsTrue(Conditions.Validate(e.condition, condErrors), $"{npc.id} {e.activity}: {string.Join("; ", condErrors)}");
                }
            }
            foreach (var rule in TownDatabase.OvernightRules)
            {
                var errors = new List<string>();
                Assert.IsTrue(Conditions.Validate(rule.condition, errors), string.Join("; ", errors));
                foreach (var fx in rule.effects) Assert.IsTrue(Effects.Validate(fx, EffectPermission.System, errors), $"{fx} {string.Join("; ", errors)}");
            }
        }

        [Test]
        public void SignatureWorkAnimations_AreDistinctPerResident()
        {
            Assert.AreEqual(AnimMode.Hammer, ActivityCatalog.ModeFor("practice_repair"));
            Assert.AreEqual(AnimMode.Prune, ActivityCatalog.ModeFor("tend_roses"));
            Assert.AreEqual(AnimMode.Graft, ActivityCatalog.ModeFor("graft"));
            Assert.AreEqual(AnimMode.Ledger, ActivityCatalog.ModeFor("ledger"));
            Assert.AreEqual("tongs", ActivityCatalog.LeftPropFor("practice_repair"));
            Assert.AreEqual("quill", ActivityCatalog.HeldPropFor("ledger"));
            Assert.AreEqual("shears", ActivityCatalog.HeldPropFor("tend_roses"));
        }

        [Test]
        public void LocalRules_MabelFallsBackOnHerOwnWool_RowanOnOttosCrates()
        {
            var w = TownDatabase.CreateNewWorld();
            var wool = LocalRuleContentProvider.FindSubstitute(w, "mabel", "binding");
            Assert.IsNotNull(wool);
            Assert.AreEqual("wool", wool.itemId);
            Assert.IsTrue(wool.selfSubstitute);
            var crates = LocalRuleContentProvider.FindSubstitute(w, "rowan", "wood");
            Assert.IsNotNull(crates);
            Assert.AreEqual("otto", crates.ownerNpcId);
            w.SetCounter("mabel_wool", 0);
            Assert.IsNull(LocalRuleContentProvider.FindSubstitute(w, "mabel", "binding"), "No wool, no substitute: the work is delayed instead");
        }
    }
}
