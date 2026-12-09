using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace TownPrototype.Tests
{
    /// <summary>
    /// Plays the apprentice's side quest end to end without a scene (Window > General > Test Runner > EditMode).
    /// Covers both Day 3 outcomes and save/load of each.
    /// </summary>
    public class SideQuestFlowTests
    {
        const string QuestId = "side_rowan_repair_hoe";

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

        // ------------------------------------------------------------------ Day 1 and 2

        [Test]
        public void DialogueTemplates_AreAllValid()
        {
            var errors = DialogueTemplateSet.LoadFromResources().ValidateAll();
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void Day1_ApprenticeIsLearningToRepairTools_AndPracticesInTheWorkshop()
        {
            var s = NewSession();
            Assert.AreEqual(1, s.World.day);
            Assert.AreEqual("smithy_front", Now(s, "rowan").location, "Day 1 starts with Rowan outside the workshop");

            var m = Talk(s, "rowan");
            Assert.AreEqual("rowan_d1_intro", m.sourceId);
            StringAssert.Contains("repair tools", Text(m));

            AdvanceTo(s, 8, 30);
            Assert.AreEqual("practice_repair", Now(s, "rowan").activity);
            Assert.AreEqual("smithy_anvil", Now(s, "rowan").location);
            float before = s.World.GetNpc("rowan").GetSkill("tool_repair");
            AdvanceTo(s, 11);
            Assert.Greater(s.World.GetNpc("rowan").GetSkill("tool_repair"), before, "Practice should raise the skill");
            Assert.Less(s.World.GetCounter("smithy_wood"), 8, "Practice uses wood");
        }

        [Test]
        public void Day2_ApprenticeRunsOutOfWood_AndShopkeeperGivesAClue()
        {
            var s = NewSession();
            Sleep(s);
            Assert.AreEqual(2, s.World.day);
            Assert.AreEqual(0, s.World.GetCounter("smithy_wood"));
            Assert.AreEqual(GoalStatus.Blocked, s.World.GetNpc("rowan").GetGoal("repair_hoe").status);
            Assert.AreEqual("idle_worried", Now(s, "rowan").activity);

            var quest = s.World.GetQuest(QuestId);
            Assert.IsNotNull(quest, "The local rules should generate a request from Rowan's blocked goal");
            Assert.AreEqual(QuestState.Available, quest.state);
            Assert.AreEqual("local-rules", quest.origin);

            var otto = Talk(s, "otto");
            Assert.AreEqual("otto_d2_clue", otto.sourceId);
            StringAssert.Contains("festival stage", Text(otto));
            Assert.IsTrue(s.World.HasFlag("clue_ash_wood"));

            var rowan = Talk(s, "rowan");
            Assert.AreEqual("rowan_d2_offer", rowan.sourceId);
            Assert.AreEqual(QuestState.Offered, s.World.GetQuest(QuestId).state);
            Assert.AreEqual(3, rowan.choices.Count, "Accept, decline, walk away");
        }

        // ------------------------------------------------------------------ Day 3, helped

        static GameSession PlayHelpedPathToDay3()
        {
            var s = NewSession();
            Sleep(s);
            var offer = Talk(s, "rowan");
            s.Choose(offer, Choice(offer, "accept_quest"));
            Assert.AreEqual(QuestState.Accepted, s.World.GetQuest(QuestId).state);

            Assert.IsTrue(s.TryPickUp("pickup_ash_offcuts"));
            Assert.IsTrue(s.World.HasItem("ash_wood"));

            var give = Talk(s, "rowan");
            Assert.AreEqual("rowan_d2_has_wood", give.sourceId);
            s.Choose(give, Choice(give, "deliver_quest"));

            var q = s.World.GetQuest(QuestId);
            Assert.AreEqual(QuestState.Completed, q.state);
            Assert.AreEqual("Helped", q.outcome);
            Assert.AreEqual(15, s.World.coins, "Reward is set by the game from the tier");
            Assert.IsFalse(s.World.HasItem("ash_wood"));
            Assert.AreEqual("fit_handle", Now(s, "rowan").activity, "Rowan starts on the handle right away");

            Sleep(s);
            return s;
        }

        static void AssertHelpedDay3(GameSession s, bool talk = true)
        {
            Assert.AreEqual(3, s.World.day);
            Assert.IsTrue(s.World.HasFlag("hoe_repaired"));
            Assert.IsFalse(s.World.HasFlag("substitute_planned"));
            Assert.AreEqual(GoalStatus.Completed, s.World.GetNpc("rowan").GetGoal("repair_hoe").status);
            Assert.AreEqual("Helped", s.World.GetQuest(QuestId).outcome);
            Assert.AreEqual(4, s.World.GetCounter("otto_crates"), "Otto's crates stay at the shop");
            Assert.IsTrue(Conditions.Evaluate("flag:ash_delivered", s.World), "Ash logs show in the woodpile");

            var morning = Now(s, "rowan");
            Assert.AreEqual("show_hoe", morning.activity);
            Assert.AreEqual("smithy_front", morning.location);

            if (talk)
            {
                var m = Talk(s, "rowan");
                Assert.AreEqual("rowan_d3_helped_show", m.sourceId);
                StringAssert.Contains("ash handle", Text(m));
            }

            AdvanceTo(s, 12, 30);
            Assert.IsTrue(s.World.HasFlag("hoe_with_mabel"), "Rowan delivers the hoe before lunch");
            Assert.AreEqual("garden_work_hoe", Now(s, "mabel").activity);
            Assert.AreEqual("mabel_d3_hoe_back", Talk(s, "mabel").sourceId);
        }

        [Test]
        public void Day3_Helped_ApprenticeShowsTheRepairedHoe()
        {
            AssertHelpedDay3(PlayHelpedPathToDay3());
        }

        // ------------------------------------------------------------------ Day 3, not helped

        static void AssertSubstituteDay3(GameSession s, string expectedRowanLine = "rowan_d3_substitute")
        {
            Assert.AreEqual(3, s.World.day);
            var q = s.World.GetQuest(QuestId);
            Assert.AreEqual(QuestState.Expired, q.state);
            Assert.AreEqual("SubstituteMaterials", q.outcome);
            Assert.IsTrue(s.World.HasFlag("substitute_planned"));
            Assert.IsFalse(s.World.HasFlag("hoe_repaired"));
            Assert.AreEqual(GoalStatus.InProgress, s.World.GetNpc("rowan").GetGoal("repair_hoe").status, "Work continues, delayed");

            Assert.AreEqual("collect_slats", Now(s, "rowan").activity, "Rowan fetches Otto's crate slats first thing");
            AdvanceTo(s, 8);
            Assert.IsTrue(s.World.HasFlag("smithy_has_slats"));
            Assert.AreEqual(1, s.World.GetCounter("otto_crates"), "Three crates leave the shop");
            Assert.AreEqual(3, s.World.GetCounter("smithy_slats"), "...and appear in the workshop");
            Assert.AreEqual("work_bench", Now(s, "rowan").activity);

            var m = Talk(s, "rowan");
            Assert.AreEqual(expectedRowanLine, m.sourceId);
            StringAssert.Contains(expectedRowanLine == "rowan_d3_substitute" ? "crate slats" : "slats", Text(m));
            Assert.AreEqual("mabel_d3_waiting", Talk(s, "mabel").sourceId);
            Assert.AreEqual("otto_d3_substitute", Talk(s, "otto").sourceId);
            Assert.AreEqual(0, s.World.coins);
        }

        [Test]
        public void Day3_Declined_ApprenticeKeepsWorkingWithSubstituteMaterials()
        {
            var s = NewSession();
            Sleep(s);
            var offer = Talk(s, "rowan");
            s.Choose(offer, Choice(offer, "decline_quest"));
            Assert.AreEqual(QuestState.Declined, s.World.GetQuest(QuestId).state);
            Sleep(s);
            AssertSubstituteDay3(s);
        }

        [Test]
        public void Day3_WalkedAway_TownResolvesItWithoutThePlayer()
        {
            var s = NewSession();
            Sleep(s);
            Talk(s, "rowan");
            Assert.AreEqual(QuestState.Offered, s.World.GetQuest(QuestId).state);
            Sleep(s);
            AssertSubstituteDay3(s);
        }

        [Test]
        public void Day3_FoundWoodButNeverGaveIt_StillSubstitute()
        {
            var s = NewSession();
            Sleep(s);
            Assert.IsTrue(s.TryPickUp("pickup_ash_offcuts"));
            Sleep(s);
            AssertSubstituteDay3(s, "rowan_d3_late_ash");
        }

        // ------------------------------------------------------------------ save / load

        static GameSession RoundTrip(GameSession s, out SaveData loaded)
        {
            string json = SaveSystem.Serialize(new SaveData { world = s.World, playerPosition = new Vector3(1f, 0f, 2f), playerYaw = 90f });
            loaded = SaveSystem.Deserialize(json);
            Assert.IsNotNull(loaded);
            var restored = new GameSession(new LocalRuleContentProvider(DialogueTemplateSet.LoadFromResources()));
            restored.LoadWorld(loaded.world);
            AssertSameWorld(s.World, restored.World);
            return restored;
        }

        static void AssertSameWorld(WorldState a, WorldState b)
        {
            Assert.AreEqual(a.day, b.day, "day");
            Assert.AreEqual(a.minute, b.minute, "minute");
            Assert.AreEqual(a.coins, b.coins, "coins");
            CollectionAssert.AreEquivalent(a.flags, b.flags, "flags");
            foreach (var c in a.counters) Assert.AreEqual(c.value, b.GetCounter(c.key), c.key);
            foreach (var npc in a.npcs)
            {
                var other = b.GetNpc(npc.id);
                Assert.IsNotNull(other, npc.id);
                foreach (var skill in npc.skills) Assert.AreEqual(skill.level, other.GetSkill(skill.id), 0.0001f, $"{npc.id}.{skill.id}");
                foreach (var goal in npc.goals) Assert.AreEqual(goal.status, other.GetGoal(goal.id).status, $"{npc.id}.{goal.id}");
                foreach (var rel in npc.relationships) Assert.AreEqual(rel.value, other.GetRelationship(rel.targetId), $"{npc.id}->{rel.targetId}");
                Assert.AreEqual(npc.memories.Count, other.memories.Count, $"{npc.id} memories");
            }
            Assert.AreEqual(a.quests.Count, b.quests.Count, "quest count");
            foreach (var q in a.quests)
            {
                var other = b.GetQuest(q.id);
                Assert.AreEqual(q.state, other.state, q.id);
                Assert.AreEqual(q.outcome, other.outcome, q.id);
                CollectionAssert.AreEqual(q.onExpireEffects, other.onExpireEffects, q.id);
            }
            Assert.AreEqual(a.dialogueSeen.Count, b.dialogueSeen.Count, "dialogue history");
        }

        [Test]
        public void SaveLoad_HelpedPath_KeepsDateProgressionAndOutcome()
        {
            var s = PlayHelpedPathToDay3();
            AdvanceTo(s, 7, 45);
            var restored = RoundTrip(s, out var data);
            Assert.AreEqual(new Vector3(1f, 0f, 2f), data.playerPosition);
            AssertHelpedDay3(restored);
        }

        [Test]
        public void SaveLoad_SubstitutePath_KeepsDateProgressionAndOutcome()
        {
            var s = NewSession();
            Sleep(s);
            var offer = Talk(s, "rowan");
            s.Choose(offer, Choice(offer, "decline_quest"));
            Sleep(s);
            var restored = RoundTrip(s, out _);
            AssertSubstituteDay3(restored);
        }

        [Test]
        public void SaveLoad_MidDay2_RequestCanStillBeCompletedAfterLoading()
        {
            var s = NewSession();
            Sleep(s);
            var offer = Talk(s, "rowan");
            s.Choose(offer, Choice(offer, "accept_quest"));
            s.TryPickUp("pickup_ash_offcuts");
            AdvanceTo(s, 14, 20);

            var restored = RoundTrip(s, out _);
            Assert.IsTrue(restored.World.HasItem("ash_wood"));
            var give = Talk(restored, "rowan");
            restored.Choose(give, Choice(give, "deliver_quest"));
            Sleep(restored);
            AssertHelpedDay3(restored);
        }

        // ------------------------------------------------------------------ the town lives without the player

        [Test]
        public void SleepingEarlyOrLate_LeadsToTheSameMorning()
        {
            var early = NewSession();
            Sleep(early);
            var late = NewSession();
            AdvanceTo(late, 22);
            Sleep(late);

            Assert.AreEqual(early.World.GetCounter("smithy_wood"), late.World.GetCounter("smithy_wood"));
            foreach (var id in new[] { "rowan", "mabel", "otto" })
                foreach (var skill in early.World.GetNpc(id).skills)
                    Assert.AreEqual(skill.level, late.World.GetNpc(id).GetSkill(skill.id), 0.0001f, $"{id}.{skill.id}");
        }

        [Test]
        public void GardenerGraftsOnlyTakeWithProperTwine_NotOnTheirOwn()
        {
            // Grafting used to succeed on its own. Now it depends on Mabel's side quest (see GraftingStoryTests).
            var s = NewSession();
            Sleep(s);
            Assert.IsFalse(s.World.HasFlag("grafting_learned"), "Not yet on Day 2");
            Assert.AreEqual(0, s.World.GetCounter("garden_roses"));
            Sleep(s);
            Assert.IsFalse(s.World.HasFlag("grafting_learned"), "Without raffia the wool-bound grafts mostly slip");
            Assert.AreEqual(1, s.World.GetCounter("garden_roses"), "...one of three takes");
            AdvanceTo(s, 14);
            Assert.AreEqual("regraft", Now(s, "mabel").activity, "...and Mabel spends the afternoon redoing them");
        }

        [Test]
        public void TalkingAgainTheSameDay_GivesNewThenRepeatLines()
        {
            var s = NewSession();
            var seen = new List<string>();
            for (int i = 0; i < 4; i++) seen.Add(Talk(s, "otto").sourceId);
            Assert.AreEqual("otto_d1_intro", seen[0]);
            Assert.AreEqual("otto_d1_more", seen[1]);
            Assert.AreEqual("otto_repeat", seen[2]);
            Assert.AreEqual("otto_repeat", seen[3]);
        }

        [Test]
        public void TheCalendarKeepsGoingAfterTheFirstThreeDays()
        {
            var s = NewSession();
            Sleep(s);
            Sleep(s);
            Assert.IsTrue(s.CanSleep);
            Assert.IsTrue(s.SleepAsync().GetAwaiter().GetResult());
            Assert.AreEqual(GameClock.PrototypeDays + 1, s.World.day);
            Assert.AreEqual("Thu, Spring 15", GameCalendar.ShortLabel(s.World.day));
        }
    }
}
