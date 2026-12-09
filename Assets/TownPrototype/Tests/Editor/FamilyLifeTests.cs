using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace TownPrototype.Tests
{
    /// <summary>
    /// The first family story, run without a scene (Window > General > Test Runner > EditMode): Wren and Hugo meet,
    /// get closer, start walking out, marry and have children; Master Bram retires and hands the forge (and his
    /// hammer) to Rowan; children grow up and take over the shop and the garden; everything survives save and load.
    /// Most tests fast-forward the calendar (GameSession.FastForwardDays), which simulates every hour exactly as if
    /// the player had slept through them.
    /// </summary>
    public class FamilyLifeTests
    {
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

        /// <summary>Talks until the resident has nothing new to say today; returns every template they used.</summary>
        static List<string> TalkThrough(GameSession s, string npcId, int max = 6)
        {
            var seen = new List<string>();
            for (int i = 0; i < max; i++)
            {
                var m = Talk(s, npcId);
                seen.Add(m.sourceId);
                if (m.sourceId.EndsWith("_repeat") || m.sourceId.StartsWith("generic")) break;
            }
            return seen;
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

        static void AdvanceTo(GameSession s, int hour) => s.AdvanceMinutes(hour * 60 - s.World.minute);

        static Bond Couple(GameSession s) => s.World.GetBond("wren", "hugo");

        /// <summary>Lets days pass until a working day (Monday to Friday), so routines aren't the weekend ones.</summary>
        static void ToWeekday(GameSession s)
        {
            while (GameCalendar.Weekday(s.World.day) > 4) s.FastForwardDays(1);
        }

        /// <summary>Lets days pass one at a time until the condition holds; fails after maxDay.</summary>
        static int FastForwardUntil(GameSession s, Func<WorldState, bool> condition, int maxDay, string what)
        {
            while (!condition(s.World))
            {
                if (s.World.day >= maxDay) Assert.Fail($"{what} had not happened by Day {maxDay}.\n" + string.Join("\n", LifeSimulation.Chronicle(s.World, 1)));
                s.FastForwardDays(1);
            }
            return s.World.day;
        }

        static NpcState FirstChild(WorldState w)
        {
            var hugo = w.GetNpc("hugo");
            return hugo.children.Count > 0 ? w.GetNpc(hugo.children[0]) : null;
        }

        static string ChildRole(WorldState w, string business)
        {
            var b = w.GetBusiness(business);
            return b == null ? "missing" : b.closed ? "closed" : b.ownerId;
        }

        // ------------------------------------------------------------------ the calendar and the cast

        [Test]
        public void Calendar_RunsOnWithWeeksSeasonsAndMarketDays()
        {
            Assert.AreEqual("Mon, Spring 12", GameCalendar.ShortLabel(1));
            Assert.IsTrue(GameCalendar.IsMarketDay(6), "Day 6 is a Saturday");
            Assert.IsTrue(GameCalendar.IsRestDay(7), "Day 7 is a Sunday");
            Assert.AreEqual(7, GameCalendar.NextRestDay(1));
            Assert.AreEqual("Summer", GameCalendar.SeasonName(1 + GameCalendar.DaysPerSeason - GameCalendar.DayOfSeason(1) + 1));
            Assert.AreEqual(2, GameCalendar.Year(1 + GameCalendar.DaysPerYear));
        }

        [Test]
        public void NewWorld_HasTheFamilyStoryCast()
        {
            var w = NewSession().World;
            Assert.AreEqual(27, LifeSimulation.Age(w, "wren"));
            Assert.AreEqual(30, LifeSimulation.Age(w, "hugo"));
            Assert.AreEqual(69, LifeSimulation.Age(w, "bram"));
            Assert.AreEqual("wren_cabin", w.GetNpc("wren").homeId);
            Assert.AreEqual("inn_rooms", w.GetNpc("hugo").homeId);
            Assert.AreEqual("bram", w.GetBusiness("forge").ownerId);
            Assert.AreEqual("rowan", w.GetBusiness("forge").apprenticeId);
            Assert.AreEqual("hugo", w.GetBusiness("inn").ownerId);
            Assert.IsFalse(LifeSimulation.IsPresent(w, "bram"), "Master Bram is away at the fair until Day 5");
            Assert.AreEqual(BondStage.Acquainted, Couple(NewSession()).stage);
            Assert.AreEqual("Forest ranger", LifeSimulation.RoleOf(w, "wren"));
        }

        // ------------------------------------------------------------------ the storm and the roof (a request from a life event)

        static GameSession ToStormMorning()
        {
            var s = NewSession();
            for (int i = 0; i < 4; i++) Sleep(s);
            Assert.AreEqual(5, s.World.day);
            return s;
        }

        [Test]
        public void Day5_StormDamagedTheInn_HugoAsksForShingles_BramIsHome()
        {
            var s = ToStormMorning();
            Assert.IsTrue(s.World.HasFlag("roof_leaking"));
            Assert.IsTrue(LifeSimulation.IsPresent(s.World, "bram"));
            var q = s.World.GetQuest("side_hugo_fix_roof");
            Assert.IsNotNull(q, "The storm should turn into a request");
            Assert.IsTrue(QuestSystem.IsOpen(q));
            Assert.AreEqual(5, q.deadlineDay);

            var offer = Talk(s, "hugo");
            Assert.AreEqual("hugo_offer_fix_roof", offer.sourceId);
            Assert.AreEqual("bram_back", Talk(s, "bram").sourceId);
            CollectionAssert.Contains(TalkThrough(s, "wren"), "wren_storm");

            AdvanceTo(s, 10);
            Assert.AreEqual("help_roof", Now(s, "wren").activity);
            Assert.AreEqual("help_roof", Now(s, "hugo").activity);
            Assert.AreEqual("inn_ladder", Now(s, "wren").location);
        }

        [Test]
        public void Roof_Helped_NewShingles()
        {
            var s = ToStormMorning();
            var offer = Talk(s, "hugo");
            s.Choose(offer, Choice(offer, "accept_quest"));
            Assert.IsTrue(s.TryPickUp("pickup_shingles"));
            var give = Talk(s, "hugo");
            Assert.AreEqual("hugo_has_shingles", give.sourceId);
            s.Choose(give, Choice(give, "deliver_quest"));
            Assert.IsTrue(s.World.HasFlag("shingles_delivered"));
            Sleep(s);
            Assert.IsTrue(s.World.HasFlag("roof_fixed"));
            Assert.IsFalse(s.World.HasFlag("roof_leaking"));
            Assert.IsFalse(s.World.HasFlag("roof_patched"));
            Assert.AreEqual(GoalStatus.Completed, s.World.GetNpc("hugo").GetGoal("fix_roof").status);
        }

        [Test]
        public void Roof_NotHelped_WrenPatchesItWithHerPlanks()
        {
            var s = ToStormMorning();
            Assert.IsFalse(s.TryPickUp("pickup_wildflowers"), "Pickups only appear when their life event needs them");
            Sleep(s);
            Assert.IsTrue(s.World.HasFlag("roof_patched"));
            Assert.IsFalse(s.World.HasFlag("roof_fixed"));
            var q = s.World.GetQuest("side_hugo_fix_roof");
            Assert.AreEqual(QuestState.Expired, q.state);
            Assert.AreEqual("SubstituteMaterials", q.outcome);
            Assert.IsFalse(s.TryPickUp("pickup_shingles"), "The shingles are only there while the roof leaks");
        }

        // ------------------------------------------------------------------ courtship, both people having a say

        [Test]
        public void Courtship_MeetCloserDatingEngagedMarried_OnItsOwn()
        {
            var s = NewSession();
            int close = FastForwardUntil(s, w => Couple(s).stage >= BondStage.Close, 20, "Wren and Hugo getting close");
            int dating = FastForwardUntil(s, w => Couple(s).stage >= BondStage.Dating, 40, "Wren and Hugo walking out");
            Assert.Greater(Couple(s).declined, 0, "The first time Hugo asks, Wren says \"not yet\"");
            Assert.IsTrue(s.World.TryGetMark("not_yet_hugo_wren", out int notYet));
            Assert.Less(notYet, dating);
            Assert.AreEqual("hugo", s.World.GetNpc("wren").partnerId);

            int engaged = FastForwardUntil(s, w => Couple(s).stage >= BondStage.Engaged, 60, "the engagement");
            Assert.GreaterOrEqual(engaged - dating, LifeSimulation.MinDaysDatingBeforeEngagement);
            int weddingDay = Couple(s).weddingDay;
            Assert.IsTrue(GameCalendar.IsRestDay(weddingDay), "Weddings are on a Sunday");
            Assert.IsNotNull(s.World.GetQuest("side_hugo_wedding_flowers"), "The engagement turns into a request for flowers");

            int married = FastForwardUntil(s, w => Couple(s).stage == BondStage.Married, 80, "the wedding");
            Assert.AreEqual(weddingDay + 1, married, "Married on the wedding day (the change shows the next morning)");
            Assert.Less(close, dating);
            Assert.IsTrue(s.World.HasFlag("flowers_substitute") || s.World.HasFlag("flowers_delivered"));

            // Moving in: the rooms above the inn (tied to Hugo's business); Wren's cabin stands empty.
            Assert.AreEqual("inn_rooms", s.World.GetNpc("wren").homeId);
            Assert.IsTrue(s.World.GetHome("wren_cabin").Vacant);
            CollectionAssert.Contains(s.World.GetHome("inn_rooms").residents, "wren");
            Assert.IsTrue(s.World.GetNpc("otto").HasMemory("wedding_hugo_wren"), "Guests remember the wedding");
        }

        [Test]
        public void VisitingOnDifferentDays_DialogueAndSchedulesChange()
        {
            var s = NewSession();
            CollectionAssert.Contains(TalkThrough(s, "wren"), "wren_intro");
            CollectionAssert.Contains(TalkThrough(s, "hugo"), "hugo_intro");
            AdvanceTo(s, 19);
            Assert.AreEqual("dinner_inn", Now(s, "wren").activity, "Day 1: Wren eats supper at the inn");
            Assert.AreEqual("serve", Now(s, "hugo").activity, "Day 1: Hugo serves");

            FastForwardUntil(s, w => Couple(s).stage == BondStage.Close && w.day > 5, 30, "Close");
            var lines = TalkThrough(s, "wren");
            Assert.IsTrue(lines.Contains("wren_close") || lines.Contains("wren_after_roof") || lines.Contains("wren_not_yet"), string.Join(",", lines));

            FastForwardUntil(s, w => Couple(s).stage == BondStage.Dating, 45, "Dating");
            CollectionAssert.Contains(TalkThrough(s, "hugo"), "hugo_dating");
            ToWeekday(s);
            AdvanceTo(s, 19);
            Assert.AreEqual("date_dinner", Now(s, "wren").activity, "Walking out: supper together");
            Assert.AreEqual("date_dinner", Now(s, "hugo").activity, "Walking out: Hugo sits down with her");

            FastForwardUntil(s, w => Couple(s).stage == BondStage.Married, 90, "Married");
            CollectionAssert.Contains(TalkThrough(s, "wren"), "wren_new_home");
            AdvanceTo(s, 21);
            Assert.AreEqual(ActivityCatalog.HomeInside, Now(s, "wren").activity);
            Assert.AreEqual("inn_rooms", Now(s, "wren").location, "Married: home is the inn now");
            CollectionAssert.Contains(TalkThrough(s, "otto"), "otto_married");
        }

        [Test]
        public void FirstAsk_IsNotYet_ThenYesAfterTheCooldown()
        {
            var s = NewSession();
            var w = s.World;
            w.day = 12;
            var bond = Couple(s);
            bond.stage = BondStage.Close;
            bond.stageDay = 10;
            bond.romanceA = 70f; // hugo (ids are sorted: a = hugo, b = wren)
            bond.romanceB = 50f; // wren: fond of him, not sure yet
            LifeSimulation.RunNight(w);
            Assert.AreEqual(BondStage.Close, bond.stage);
            Assert.AreEqual(1, bond.declined);
            Assert.IsTrue(w.TryGetMark("not_yet_hugo_wren", out _));
            Assert.IsTrue(w.GetNpc("hugo").HasMemory("not_yet_wren_1"));

            w.day = bond.cooldownUntilDay;
            LifeSimulation.RunNight(w);
            Assert.AreEqual(BondStage.Dating, bond.stage, "Asked again after the cooldown, 50 is enough");
            Assert.AreEqual("wren", w.GetNpc("hugo").partnerId);
        }

        [Test]
        public void Couples_CanPartWays_AndWhoeverMovedInMovesBack()
        {
            var s = NewSession();
            var w = s.World;
            w.day = 40;
            var bond = Couple(s);
            bond.stage = BondStage.Married;
            bond.stageDay = 30;
            bond.romanceA = 20f;
            bond.romanceB = 60f;
            w.GetNpc("wren").partnerId = "hugo";
            w.GetNpc("hugo").partnerId = "wren";
            w.MoveHome("wren", "inn_rooms");
            LifeSimulation.RunNight(w);
            Assert.AreEqual(BondStage.Separated, bond.stage);
            Assert.IsTrue(string.IsNullOrEmpty(w.GetNpc("wren").partnerId));
            Assert.AreEqual("wren_cabin", w.GetNpc("wren").homeId, "Wren goes back to her cabin");
            Assert.IsFalse(LifeSimulation.CanFeelRomance(w, w.GetNpc("wren"), w.GetNpc("hugo")), "Parted couples don't drift back on their own");
            Assert.IsTrue(w.lifeEvents.Exists(e => e.kind == "parted"));
        }

        // ------------------------------------------------------------------ retirement and the hammer

        [Test]
        public void Bram_RetiresWithTheHammerKeepsake_RowanTakesTheForge()
        {
            var s = NewSession();
            FastForwardUntil(s, w => w.HasFlag("bram_hammer_lost"), 60, "Bram deciding to retire");
            var q = s.World.GetQuest("side_bram_hand_down_hammer");
            Assert.IsNotNull(q, "The retirement turns into a request: the old hammer");
            var offer = Talk(s, "bram");
            Assert.AreEqual("bram_offer_hand_down_hammer", offer.sourceId);
            s.Choose(offer, Choice(offer, "accept_quest"));
            Assert.IsTrue(s.TryPickUp("pickup_bram_hammer"));
            var give = Talk(s, "bram");
            s.Choose(give, Choice(give, "deliver_quest"));
            Sleep(s);

            var w2 = s.World;
            Assert.IsTrue(w2.HasFlag("bram_hammer_on_wall"));
            Assert.AreEqual("rowan", w2.GetBusiness("forge").ownerId);
            Assert.IsTrue(w2.GetNpc("bram").retired);
            CollectionAssert.Contains(w2.GetBusiness("forge").pastOwners, "bram");
            Assert.AreEqual("Blacksmith", LifeSimulation.RoleOf(w2, "rowan"));
            Assert.AreEqual("Retired blacksmith", LifeSimulation.RoleOf(w2, "bram"));
            Assert.IsTrue(w2.GetNpc("rowan").HasMemory("bram_hammer"));
            CollectionAssert.Contains(TalkThrough(s, "rowan"), "rowan_smith");
            ToWeekday(s);
            AdvanceTo(s, 10);
            Assert.AreEqual("practice_repair", Now(s, "rowan").activity, "Rowan works the anvil now");
            Assert.AreEqual("advise", Now(s, "bram").activity, "Bram sits by the forge and advises");
        }

        [Test]
        public void Bram_FindsTheHammerHimself_IfNobodyHelps()
        {
            var s = NewSession();
            int lost = FastForwardUntil(s, w => w.HasFlag("bram_hammer_lost"), 60, "Bram deciding to retire");
            FastForwardUntil(s, w => w.HasFlag("bram_hammer_on_wall"), lost + 4, "the hammer being handed down");
            Assert.AreEqual("rowan", s.World.GetBusiness("forge").ownerId);
            Assert.IsFalse(s.World.HasFlag("bram_hammer_lost"));
        }

        // ------------------------------------------------------------------ generations

        [Test]
        public void Generations_ChildrenGrowUp_EldersRetireAndPassOn_ShopsChangeHands()
        {
            var s = NewSession();
            FastForwardUntil(s, w => FirstChild(w) != null, 160, "the first baby");
            var w1 = s.World;
            var baby = FirstChild(w1);
            CollectionAssert.AreEquivalent(new[] { "hugo", "wren" }, baby.parents);
            Assert.AreEqual("inn_rooms", baby.homeId);
            Assert.AreEqual("otto", baby.godparentId, "The old shopkeeper with nobody to pass the shop to is asked to be godparent");
            Assert.IsNotNull(TownDatabase.GetNpc(baby.id), "Born residents are known to the rules");
            Assert.IsNotNull(w1.GetQuest("side_hugo_baby_supplies"), "A newborn turns into a request");
            Assert.AreEqual(LifeStage.Baby, LifeSimulation.StageOf(w1, baby));

            // A child: lessons in the morning, afternoons with the godparent; shared templates talk about real people.
            FastForwardUntil(s, w => LifeSimulation.StageOf(w, FirstChild(w)) == LifeStage.Child && GameCalendar.Weekday(w.day) < 5, 320, "the first child starting lessons");
            string kid = FirstChild(s.World).id;
            AdvanceTo(s, 9);
            Assert.AreEqual("lessons", Now(s, kid).activity);
            AdvanceTo(s, 14);
            Assert.AreEqual("watch_and_learn", Now(s, kid).activity);
            Assert.AreEqual("shop_front", Now(s, kid).location, "Afternoons at Otto's shop");
            var talk = Talk(s, kid);
            StringAssert.StartsWith("child_", talk.sourceId);
            Assert.IsFalse(string.Join(" ", talk.lines).Contains("@"), "Relational tokens are filled in");

            // A teenager: apprenticed to the trade they learned.
            FastForwardUntil(s, w => LifeSimulation.StageOf(w, FirstChild(w)) == LifeStage.Teen, 520, "the first child turning thirteen");
            Assert.AreEqual(kid, s.World.GetBusiness("shop").apprenticeId);
            StringAssert.Contains("Otto", string.Join(" ", Talk(s, kid).lines));

            // Two years on: Bram has passed away, the shop and the garden have new owners.
            s.FastForwardDays(Math.Max(0, 760 - s.World.day));
            var w = s.World;
            Assert.IsTrue(w.GetNpc("bram").deceased, "Master Bram passes away in old age");
            Assert.IsTrue(w.TryGetMark("died_bram", out _));
            Assert.AreEqual("rowan", w.GetBusiness("forge").ownerId);
            Assert.IsTrue(w.HasFlag("bram_hammer_on_wall"), "The old smith's hammer stays on the wall");
            Assert.AreEqual(kid, ChildRole(w, "shop"), "Otto's godchild runs the shop");
            var second = w.GetNpc("hugo").children.Count > 1 ? w.GetNpc("hugo").children[1] : null;
            Assert.IsNotNull(second, "A second child");
            Assert.AreEqual(second, ChildRole(w, "garden"), "Mabel's godchild runs the garden");
            Assert.AreEqual(LifeStage.Adult, LifeSimulation.StageOf(w, kid));
            Assert.AreNotEqual("inn_rooms", w.GetNpc(kid).homeId, "Grown children move out when a house is free");
            Assert.IsTrue(w.lifeEvents.Exists(e => e.kind == "apprentice"));
            Assert.IsTrue(w.lifeEvents.Exists(e => e.kind == "death" && e.a == "bram"));
            Assert.IsEmpty(s.RejectionLog, "Every request the town raised used real people, places and items:\n" + string.Join("\n", s.RejectionLog));
        }

        // ------------------------------------------------------------------ save / load

        static string Fingerprint(WorldState w)
        {
            var parts = new List<string> { $"day {w.day} min {w.minute} rng {w.rngState}" };
            foreach (var b in w.bonds)
                if (b.stage > BondStage.Acquainted) parts.Add($"{b.a}-{b.b} {b.stage}@{b.stageDay} {b.romanceA:F3}/{b.romanceB:F3}");
            foreach (var p in w.npcs)
                parts.Add($"{p.id} age {LifeSimulation.Age(w, p)} home {p.homeId} partner {p.partnerId} kids {string.Join("+", p.children)} " +
                          $"dead {p.deceased} retired {p.retired} mem {p.memories.Count} rels {p.relationships.Count}");
            foreach (var b in w.businesses) parts.Add($"{b.id} {b.ownerId}/{b.apprenticeId} closed {b.closed}");
            foreach (var e in w.lifeEvents) parts.Add($"Day {e.day} {e.kind}: {e.text}");
            foreach (var q in w.quests) parts.Add($"{q.id} {q.state} {q.outcome}");
            return string.Join("\n", parts);
        }

        static GameSession RoundTrip(GameSession s)
        {
            string json = SaveSystem.Serialize(new SaveData { world = s.World, playerPosition = Vector3.zero, playerYaw = 0f });
            var loaded = SaveSystem.Deserialize(json);
            Assert.IsNotNull(loaded);
            var restored = new GameSession(new LocalRuleContentProvider(DialogueTemplateSet.LoadFromResources()));
            restored.LoadWorld(loaded.world);
            Assert.AreEqual(Fingerprint(s.World), Fingerprint(restored.World), "Save and load keep the whole town");
            return restored;
        }

        [Test]
        public void SaveLoad_MidStory_ContinuesExactlyLikeAStraightRun()
        {
            var straight = NewSession();
            straight.FastForwardDays(120);

            var saved = NewSession();
            saved.FastForwardDays(45);
            var restored = RoundTrip(saved);
            restored.FastForwardDays(75);
            Assert.AreEqual(Fingerprint(straight.World), Fingerprint(restored.World));
        }

        [Test]
        public void SaveLoad_KeepsBornResidents_AndTheirSchedules()
        {
            var s = NewSession();
            FastForwardUntil(s, w => FirstChild(w) != null, 160, "the first baby");
            s.FastForwardDays(GameCalendar.LifeDaysPerYear * 5);
            var restored = RoundTrip(s);
            string kid = FirstChild(restored.World).id;
            Assert.IsNotNull(TownDatabase.GetNpc(kid));
            AdvanceTo(restored, 9);
            AdvanceTo(s, 9);
            Assert.AreEqual(Now(s, kid).activity, Now(restored, kid).activity);
            Assert.AreEqual(Now(s, kid).location, Now(restored, kid).location);
        }

        [Test]
        public void OldSaves_GetTheLifeSimulation()
        {
            var s = NewSession();
            var w = s.World;
            // A save from before the life simulation: no ranger, innkeeper or old smith, no ages or businesses.
            w.npcs.RemoveAll(n => n.id == "wren" || n.id == "hugo" || n.id == "bram");
            foreach (var n in w.npcs) n.lifeTracked = false;
            w.businesses.Clear();
            w.homes.Clear();
            w.bonds.Clear();
            w.version = 1;
            var restored = new GameSession(new LocalRuleContentProvider(DialogueTemplateSet.LoadFromResources()));
            restored.LoadWorld(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(w)));
            var r = restored.World;
            Assert.IsNotNull(r.GetNpc("wren"));
            Assert.AreEqual(19, LifeSimulation.Age(r, "rowan"));
            Assert.AreEqual("hugo", r.GetBusiness("inn").ownerId);
            Assert.IsNotNull(r.GetBond("wren", "hugo"));
            Assert.AreEqual(WorldState.CurrentVersion, r.version);
            restored.FastForwardDays(10);
            Assert.GreaterOrEqual(r.day, 11);
        }

        // ------------------------------------------------------------------ data checks

        [Test]
        public void EveryRoutineActivity_HasAnimationLabelAndKnownPlace()
        {
            var props = new HashSet<string> { "hammer", "broom", "hoe", "watering_can", "book", "trowel", "paper", "file", "shears", "quill", "roses", "wool" };
            var s = NewSession();
            var seen = new HashSet<string>();
            for (int day = 0; day < 200; day++)
            {
                foreach (int hour in new[] { 6, 7, 9, 12, 14, 17, 19, 20, 21, 23 })
                {
                    foreach (var def in TownDatabase.Npcs)
                    {
                        var e = Routines.Resolve(def, s.World, hour * 60);
                        Assert.IsTrue(TownDatabase.IsLocation(e.location), $"{def.id} at unknown place '{e.location}' ({e.activity})");
                        if (!seen.Add(e.activity)) continue;
                        Assert.AreNotEqual(e.activity.Replace('_', ' '), ActivityCatalog.Label(e.activity), $"'{e.activity}' needs a name-tag label in ActivityCatalog");
                        string right = ActivityCatalog.HeldPropFor(e.activity);
                        if (right != null) Assert.IsTrue(props.Contains(right), $"No right-hand prop '{right}'");
                        foreach (var fx in e.hourEffects)
                        {
                            var errors = new List<string>();
                            Assert.IsTrue(Effects.Validate(fx, EffectPermission.System, errors), string.Join("; ", errors));
                        }
                    }
                }
                s.FastForwardDays(1);
            }
            Assert.Contains("date_dinner", new List<string>(seen));
            Assert.Contains("wedding_vows", new List<string>(seen));
        }

        [Test]
        public void FamilyTemplates_UseOnlyKnownPeoplePlacesAndConditions()
        {
            var set = DialogueTemplateSet.LoadFromResources();
            Assert.IsEmpty(set.ValidateAll(), string.Join("\n", set.ValidateAll()));
            int family = 0;
            foreach (var t in set.templates)
                if (t.speaker == "wren" || t.speaker == "hugo" || t.speaker == "bram" || t.speaker.StartsWith("@")) family++;
            Assert.Greater(family, 30);
        }
    }
}
