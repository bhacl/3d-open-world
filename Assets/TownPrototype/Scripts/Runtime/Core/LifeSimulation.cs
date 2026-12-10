using System;
using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Villagers living their lives: ageing, friendships and courtship (each person has their own feelings, so both
    /// have a say), weddings, moving in together, children who grow up and learn trades from people in town,
    /// retirement, succession and death. Pure C#: it runs the same in play, in fast-forward and in the tests, and
    /// everything it decides is saved in WorldState.
    ///
    /// It runs at two points:
    ///   OnHour    (from WorldSimulation every in-game hour): people in the same area doing something sociable
    ///             spend time together. Friendship grows; between two compatible single adults, so can feelings.
    ///   RunNight  (from WorldSimulation.AdvanceToNextDay): what that time added up to. Relationships move on (or
    ///             end), babies arrive, birthdays change who people are, elders retire or pass away, businesses
    ///             change hands. Each change becomes a LifeEvent, news, diary lines and memories, and can wake up a
    ///             resident's goal, which the content provider turns into a request for the player.
    /// </summary>
    public static class LifeSimulation
    {
        // Courtship thresholds (romance is 0-100, one value per person).
        public const int FriendsAt = 20;
        public const float CloseAt = 25f;
        public const float AskOutAt = 55f;
        public const float AcceptDateAt = 45f;
        public const float AcceptFirstAskAt = 60f;
        public const float ProposeAt = 85f;
        public const float AcceptProposalAt = 80f;
        public const int MinDaysDatingBeforeEngagement = 14;
        public const int MinDaysEngaged = 7;
        public const int DaysMarriedBeforeFamily = 14;
        public const int DaysExpecting = 28;
        public const float MinOpenness = 0.3f;
        public const int MaxAgeGap = 12;
        public const int MinSharedInterests = 2;
        public const int FriendshipGainPerDay = 3;
        public const int RetireAge = 70;
        public const int HardRetireAge = 88;
        public const float SuccessorSkill = 2f;

        static readonly string[] ChildNames =
            { "Pip", "Elsie", "Clover", "Finn", "Maisie", "Tobin", "Ivy", "Alder", "Juniper", "Hazel", "Linnet", "Corin", "Bryony", "Ansel" };
        static readonly string[] ChildOutfits = { "#7A9CC6", "#C98B5A", "#8FB36B", "#C77DA0", "#D9B44A", "#6FA8A0" };

        // ------------------------------------------------------------------ setup

        /// <summary>Gives a fresh world its people, households, businesses and acquaintances.</summary>
        public static void InitializeNewWorld(WorldState w)
        {
            w.lifeDaysPerYear = GameCalendar.LifeDaysPerYear;
            foreach (var profile in TownDatabase.Profiles)
            {
                var p = w.GetNpc(profile.npcId);
                if (p == null) continue;
                ApplyProfile(w, p, profile);
            }
            w.homes.Clear();
            foreach (var h in TownDatabase.Homes) w.homes.Add(new HomeState { id = h.id });
            w.GetHome("player_home")?.residents.Add(TownDatabase.PlayerId);
            foreach (var p in w.npcs)
                if (p.lifeTracked && !string.IsNullOrEmpty(p.homeId)) w.GetHome(p.homeId)?.residents.Add(p.id);

            w.businesses.Clear();
            foreach (var b in TownDatabase.Businesses)
            {
                var state = new BusinessState { id = b.id, ownerSinceDay = 1 };
                foreach (var profile in TownDatabase.Profiles)
                {
                    if (profile.business == b.id) state.ownerId = profile.npcId;
                    if (profile.apprenticeAt == b.id) state.apprenticeId = profile.npcId;
                }
                state.closed = string.IsNullOrEmpty(state.ownerId);
                w.businesses.Add(state);
            }

            // A small town: everybody has at least met everybody.
            w.bonds.Clear();
            for (int i = 0; i < w.npcs.Count; i++)
                for (int j = i + 1; j < w.npcs.Count; j++)
                {
                    var bond = w.GetBond(w.npcs[i].id, w.npcs[j].id, true);
                    bond.stage = BondStage.Acquainted;
                    bond.metDay = 0;
                    bond.stageDay = 0;
                }
            TownDatabase.SyncResidents(w);
            w.Touch();
        }

        static void ApplyProfile(WorldState w, NpcState p, LifeProfile profile)
        {
            p.lifeTracked = true;
            p.birthDay = 1 - profile.ageAtStart * w.lifeDaysPerYear - profile.birthdayOffset;
            p.lifespan = profile.lifespan;
            p.openness = profile.openness;
            p.wantsChildren = profile.wantsChildren;
            p.maxChildren = profile.maxChildren;
            p.interests = new List<string>(profile.interests ?? new string[0]);
            p.hairColor = profile.hairColor;
            p.outfitColor = profile.outfitColor;
            p.homeId = profile.home;
            p.awayUntilDay = profile.awayUntilDay;
        }

        /// <summary>
        /// Brings a save from before the life simulation up to date (adds Wren, Hugo and Bram, ages, homes) and makes
        /// sure everyone born in the game is registered. Safe to call on any world.
        /// </summary>
        public static void EnsureLife(WorldState w)
        {
            if (w == null) return;
            if (w.version < WorldState.CurrentVersion || w.businesses.Count == 0)
            {
                var fresh = TownDatabase.CreateNewWorld();
                foreach (var npc in fresh.npcs)
                {
                    var existing = w.GetNpc(npc.id);
                    if (existing == null)
                    {
                        w.npcs.Add(JsonUtility.FromJson<NpcState>(JsonUtility.ToJson(npc)));
                        continue;
                    }
                    if (!existing.lifeTracked)
                    {
                        var profile = TownDatabase.GetProfile(npc.id);
                        if (profile != null) ApplyProfile(w, existing, profile);
                    }
                    foreach (var g in npc.goals)
                        if (existing.GetGoal(g.id) == null) existing.goals.Add(JsonUtility.FromJson<GoalState>(JsonUtility.ToJson(g)));
                    foreach (var r in npc.relationships)
                        if (existing.relationships.Find(x => x.targetId == r.targetId) == null) existing.AddRelationship(r.targetId, r.value);
                }
                foreach (var c in fresh.counters)
                    if (w.counters.Find(x => x.key == c.key) == null) w.SetCounter(c.key, c.value);
                foreach (var h in fresh.homes)
                    if (w.GetHome(h.id) == null) w.homes.Add(h);
                foreach (var b in fresh.businesses)
                    if (w.GetBusiness(b.id) == null) w.businesses.Add(b);
                foreach (var bond in fresh.bonds)
                    if (w.GetBond(bond.a, bond.b) == null) w.bonds.Add(bond);
                if (w.lifeDaysPerYear <= 0) w.lifeDaysPerYear = GameCalendar.LifeDaysPerYear;
                if (w.playerMaxHp <= 0) { w.playerMaxHp = 100; w.playerHp = 100; }
                if (w.playerMaxStamina <= 0f) { w.playerMaxStamina = 100f; w.playerStamina = 100f; }
                if (string.IsNullOrEmpty(w.equippedWeaponId)) w.equippedWeaponId = "wood_sword";
                w.version = WorldState.CurrentVersion;
                w.Touch();
            }
            TownDatabase.SyncResidents(w);
            WorldDao.EnsureInitialized(w);
        }

        // ------------------------------------------------------------------ queries

        public static int Age(WorldState w, NpcState p, int onDay)
        {
            if (p == null) return 0;
            int perYear = Math.Max(1, w.lifeDaysPerYear);
            int days = onDay - p.birthDay;
            return days >= 0 ? days / perYear : -((-days + perYear - 1) / perYear);
        }

        public static int Age(WorldState w, NpcState p) => Age(w, p, w.day);

        public static int Age(WorldState w, string id) => Age(w, w.GetNpc(id));

        public static LifeStage StageForAge(int age)
        {
            if (age < 4) return LifeStage.Baby;
            if (age < 13) return LifeStage.Child;
            if (age < 18) return LifeStage.Teen;
            if (age < 65) return LifeStage.Adult;
            return LifeStage.Elder;
        }

        public static LifeStage StageOf(WorldState w, NpcState p) => p == null || !p.lifeTracked ? LifeStage.Adult : StageForAge(Age(w, p));

        public static LifeStage StageOf(WorldState w, string id) => StageOf(w, w.GetNpc(id));

        public static bool IsGrownUp(WorldState w, NpcState p) { var s = StageOf(w, p); return s == LifeStage.Adult || s == LifeStage.Elder; }

        public static bool IsAlive(WorldState w, string id)
        {
            var p = w.GetNpc(id);
            return p != null && !p.deceased;
        }

        /// <summary>Alive and in town (not away at the fair).</summary>
        public static bool IsPresent(WorldState w, string id)
        {
            var p = w.GetNpc(id);
            return p != null && !p.deceased && p.awayUntilDay <= w.day;
        }

        public static string HomeOf(WorldState w, NpcState p)
        {
            if (p == null) return null;
            if (!string.IsNullOrEmpty(p.homeId)) return p.homeId;
            return TownDatabase.GetNpc(p.id)?.homeLocation;
        }

        /// <summary>The business someone owns or is apprenticed at.</summary>
        public static BusinessState WorkplaceOf(WorldState w, string id) => w.BusinessOwnedBy(id) ?? w.BusinessApprenticing(id);

        /// <summary>Current role for name tags and dialogue ("Blacksmith", "Retired shopkeeper", "Hugo and Wren's child").</summary>
        public static string RoleOf(WorldState w, string id)
        {
            var p = w.GetNpc(id);
            var def = TownDatabase.GetNpc(id);
            if (p == null) return GameLocalization.Role(def?.role ?? string.Empty);
            if (p.deceased) return GameLocalization.T("Remembered fondly", "深切怀念");
            var owned = w.BusinessOwnedBy(id);
            if (owned != null) return GameLocalization.Role(TownDatabase.GetBusinessDefinition(owned.id)?.ownerTitle ?? def?.role);
            var learning = w.BusinessApprenticing(id);
            if (learning != null) return GameLocalization.Role(TownDatabase.GetBusinessDefinition(learning.id)?.apprenticeTitle ?? def?.role);
            if (p.retired)
            {
                foreach (var b in w.businesses)
                    if (b.pastOwners.Contains(id))
                    {
                        string title = TownDatabase.GetBusinessDefinition(b.id)?.ownerTitle ?? "worker";
                        return GameLocalization.IsChinese
                            ? "退休" + GameLocalization.Role(title)
                            : "Retired " + title.ToLowerInvariant();
                    }
                return GameLocalization.Role("Retired");
            }
            var stage = StageOf(w, p);
            if ((stage == LifeStage.Baby || stage == LifeStage.Child || stage == LifeStage.Teen) && p.parents.Count > 0)
            {
                if (GameLocalization.IsChinese)
                {
                    string parentsZh = p.parents.Count == 2
                        ? $"{TownDatabase.NpcName(p.parents[0])}与{TownDatabase.NpcName(p.parents[1])}"
                        : TownDatabase.NpcName(p.parents[0]);
                    string kindZh = stage == LifeStage.Baby ? "的宝宝" : stage == LifeStage.Teen ? "的少年子女" : "的孩子";
                    return parentsZh + kindZh;
                }
                string parents = p.parents.Count == 2 ? $"{TownDatabase.NpcName(p.parents[0])} and {TownDatabase.NpcName(p.parents[1])}" : TownDatabase.NpcName(p.parents[0]);
                return stage == LifeStage.Baby ? $"{parents}'s baby" : $"{parents}'s {(stage == LifeStage.Teen ? "teenager" : "child")}";
            }
            return GameLocalization.Role(def?.role ?? string.Empty);
        }

        public static bool AreFamily(WorldState w, string a, string b)
        {
            var pa = w.GetNpc(a);
            var pb = w.GetNpc(b);
            if (pa == null || pb == null) return false;
            if (pa.parents.Contains(b) || pb.parents.Contains(a)) return true;
            foreach (var parent in pa.parents) if (pb.parents.Contains(parent)) return true;
            foreach (var parent in pa.parents)
            {
                var gp = w.GetNpc(parent);
                if (gp != null && gp.parents.Contains(b)) return true;
            }
            foreach (var parent in pb.parents)
            {
                var gp = w.GetNpc(parent);
                if (gp != null && gp.parents.Contains(a)) return true;
            }
            return false;
        }

        public static int SharedInterests(NpcState a, NpcState b)
        {
            int n = 0;
            foreach (var i in a.interests) if (b.interests.Contains(i)) n++;
            return n;
        }

        /// <summary>Whether feelings can grow between these two (both single grown-ups, open to it, not family, a lot in common).</summary>
        public static bool CanFeelRomance(WorldState w, NpcState a, NpcState b)
        {
            if (a == null || b == null || a.deceased || b.deceased || !a.lifeTracked || !b.lifeTracked) return false;
            if (!IsGrownUp(w, a) || !IsGrownUp(w, b)) return false;
            if (a.openness < MinOpenness || b.openness < MinOpenness) return false;
            if (!string.IsNullOrEmpty(a.partnerId) && a.partnerId != b.id) return false;
            if (!string.IsNullOrEmpty(b.partnerId) && b.partnerId != a.id) return false;
            if (AreFamily(w, a.id, b.id)) return false;
            if (Math.Abs(Age(w, a) - Age(w, b)) > MaxAgeGap) return false;
            var bond = w.GetBond(a.id, b.id);
            if (bond != null && bond.stage == BondStage.Separated) return false;
            return SharedInterests(a, b) >= MinSharedInterests;
        }

        // ------------------------------------------------------------------ every hour

        /// <summary>
        /// Called for every in-game hour with what each resident was doing. People in the same area doing something
        /// sociable spend time together: friendship grows (up to a few points a day per pair) and, for compatible
        /// pairs, each person's feelings grow by their own openness.
        /// </summary>
        public static void OnHour(WorldState w, int hour, List<KeyValuePair<NpcDefinition, ScheduleEntry>> doing)
        {
            for (int i = 0; i < doing.Count; i++)
            {
                var ei = doing[i].Value;
                float wi = LifeActivities.Social(ei.activity);
                if (wi <= 0f || string.IsNullOrEmpty(ei.location)) continue;
                string areaI = AreaOf(ei.location);
                for (int j = i + 1; j < doing.Count; j++)
                {
                    var ej = doing[j].Value;
                    float wj = LifeActivities.Social(ej.activity);
                    if (wj <= 0f || string.IsNullOrEmpty(ej.location) || AreaOf(ej.location) != areaI) continue;
                    var a = w.GetNpc(doing[i].Key.id);
                    var b = w.GetNpc(doing[j].Key.id);
                    if (a == null || b == null || a.deceased || b.deceased) continue;
                    // At home, only the household counts.
                    if (ei.activity == ActivityCatalog.HomeInside && HomeOf(w, a) != HomeOf(w, b)) continue;
                    SpendHourTogether(w, a, b, Mathf.Min(wi, wj), LifeActivities.Romantic(ei.activity) && LifeActivities.Romantic(ej.activity));
                }
            }
        }

        static string AreaOf(string location)
        {
            var def = TownDatabase.GetLocation(location);
            return def != null ? def.area : location;
        }

        static void SpendHourTogether(WorldState w, NpcState a, NpcState b, float weight, bool romantic)
        {
            var bond = w.GetBond(a.id, b.id, true);
            if (bond.stage == BondStage.Strangers)
            {
                bond.stage = BondStage.Acquainted;
                bond.stageDay = w.day;
                bond.metDay = w.day;
            }
            bond.moments++;
            bond.lastMomentDay = w.day;
            bond.hoursToday += 1f;
            if (bond.friendToday < FriendshipGainPerDay && weight >= 0.5f)
            {
                bond.friendToday++;
                a.AddRelationship(b.id, 1);
                b.AddRelationship(a.id, 1);
            }
            if (!romantic || !CanFeelRomance(w, a, b)) return;
            float shared = 1f + 0.25f * SharedInterests(a, b);
            bond.AddRomance(a.id, 1.6f * weight * a.openness * shared);
            bond.AddRomance(b.id, 1.6f * weight * b.openness * shared);
        }

        // ------------------------------------------------------------------ every night

        /// <summary>Everything that changes overnight. Runs before the day number moves on (events are dated today).</summary>
        public static void RunNight(WorldState w)
        {
            StoryEvents(w);
            foreach (var bond in w.bonds.ToArray()) UpdateBond(w, bond);
            Birthdays(w);
            Retirements(w);
            TidyRequests(w);
            foreach (var b in w.bonds)
            {
                b.hoursToday = 0f;
                b.friendToday = 0;
            }
            w.Touch();
        }

        // ---- scripted beginnings of the family story; everything after them is emergent.

        static void StoryEvents(WorldState w)
        {
            if (w.day == 4)
            {
                // Bram comes home from the fair tomorrow; the storm hits tonight.
                Event(w, "return", "{npc:bram} is back from the city fair, the long way round with the bridge out.", "bram", milestone: false,
                      newsFrom: "otto", diary: "Came home from the city fair.");
                Memory(w, "rowan", "bram_back", "Master Bram is back. He looked at my practice pieces and only winced twice.");
                w.SetFlag("roof_leaking");
                w.SetMark("storm", w.day);
                RaiseGoal(w, "hugo", "fix_roof");
                Event(w, "storm", "A spring storm tore shingles off the inn roof in the night. Rain is coming into the rooms.", "hugo",
                      newsFrom: "otto", diary: "Spent the night catching rain in buckets after the storm.");
                Memory(w, "hugo", "storm", "The storm took half the shingles off the back of the roof.");
            }
            if (w.TryGetMark("storm", out int stormDay) && w.day == stormDay + 1 && w.HasFlag("roof_leaking"))
            {
                // Wren spent the morning on the roof with Hugo whatever happened (Routines); the quest decides how well.
                w.ClearFlag("roof_leaking");
                if (w.HasFlag("shingles_delivered"))
                {
                    w.SetFlag("roof_fixed");
                    Event(w, "roof", "{npc:hugo} and {npc:wren} re-shingled the inn roof together. It's better than new.", "hugo", "wren",
                          newsFrom: "otto", diary: "Fixed the roof properly with the new shingles. Wren stayed for supper.");
                }
                else
                {
                    w.SetFlag("roof_patched");
                    Event(w, "roof", "{npc:wren} brought her spare planks and helped {npc:hugo} patch the inn roof. Dry, if not pretty.", "hugo", "wren",
                          newsFrom: "otto", diary: "Patched the roof with Wren's planks. She stayed for supper.");
                }
                var goal = w.GetNpc("hugo")?.GetGoal("fix_roof");
                if (goal != null) goal.status = GoalStatus.Completed;
                Memory(w, "wren", "roof_supper", "Helped Hugo with his roof. He cooked me supper after. I talked more than I have all year.");
                Memory(w, "hugo", "roof_supper", "Wren spent the morning on my roof and stayed for supper. She laughs like she's surprised by it.");
                w.SetMark("roof_supper_hugo_wren", w.day);
            }
        }

        // ---- relationships

        static void UpdateBond(WorldState w, Bond bond)
        {
            var a = w.GetNpc(bond.a);
            var b = w.GetNpc(bond.b);
            if (a == null || b == null || a.deceased || b.deceased) return;

            // Feelings fade when partners don't see each other for a week.
            if (bond.IsRomantic && bond.lastMomentDay >= 0 && w.day - bond.lastMomentDay > 7)
            {
                bond.AddRomance(a.id, -1f);
                bond.AddRomance(b.id, -1f);
            }

            switch (bond.stage)
            {
                case BondStage.Acquainted:
                    if (a.GetRelationship(b.id) >= FriendsAt && b.GetRelationship(a.id) >= FriendsAt)
                    {
                        SetStage(w, bond, BondStage.Friends);
                        if (CanFeelRomance(w, a, b))
                            Event(w, "friends", "{npc:" + a.id + "} and {npc:" + b.id + "} have become good friends.", a.id, b.id);
                    }
                    break;
                case BondStage.Friends:
                    if (bond.romanceA >= CloseAt && bond.romanceB >= CloseAt && CanFeelRomance(w, a, b))
                    {
                        SetStage(w, bond, BondStage.Close);
                        w.SetMark($"close_{bond.a}_{bond.b}", w.day);
                        Event(w, "close", "{npc:" + a.id + "} and {npc:" + b.id + "} have been seen together a lot lately. The whole street has noticed.", a.id, b.id,
                              newsFrom: Gossip(w, a.id, b.id));
                        Memory(w, a.id, $"close_{b.id}", $"I find excuses to see {{npc:{b.id}}}. I think {{npc:{b.id}}} does too.");
                        Memory(w, b.id, $"close_{a.id}", $"I keep thinking about {{npc:{a.id}}}.");
                    }
                    break;
                case BondStage.Close:
                    TryAskOut(w, bond, a, b);
                    break;
                case BondStage.Dating:
                    if (CheckParting(w, bond, a, b, 35f)) break;
                    TryPropose(w, bond, a, b);
                    break;
                case BondStage.Engaged:
                    if (CheckParting(w, bond, a, b, 35f)) break;
                    if (bond.weddingDay >= 0 && w.day >= bond.weddingDay) Marry(w, bond, a, b);
                    break;
                case BondStage.Married:
                    if (CheckParting(w, bond, a, b, 25f)) break;
                    PlanFamily(w, bond, a, b);
                    break;
            }
        }

        static void SetStage(WorldState w, Bond bond, BondStage stage)
        {
            bond.stage = stage;
            bond.stageDay = w.day;
            w.Touch();
        }

        static void TryAskOut(WorldState w, Bond bond, NpcState a, NpcState b)
        {
            if (w.day < bond.cooldownUntilDay || !CanFeelRomance(w, a, b)) return;
            var asker = bond.romanceA >= bond.romanceB ? a : b;
            var other = asker == a ? b : a;
            if (bond.RomanceOf(asker.id) < AskOutAt) return;
            // The other person has a say. The first time they're asked, only someone already sure says yes.
            float needed = bond.declined == 0 ? AcceptFirstAskAt : AcceptDateAt;
            if (bond.RomanceOf(other.id) >= needed && !WantsToLeave(other))
            {
                SetStage(w, bond, BondStage.Dating);
                a.partnerId = b.id;
                b.partnerId = a.id;
                w.SetMark($"dating_{bond.a}_{bond.b}", w.day);
                Event(w, "dating", "{npc:" + asker.id + "} asked {npc:" + other.id + "} to walk out together, and {npc:" + other.id + "} said yes.", asker.id, other.id,
                      newsFrom: Gossip(w, a.id, b.id), diaryFor: new[] { asker.id, other.id }, diary: "Walking out with someone now. Imagine.");
                Memory(w, asker.id, $"dating_{other.id}", $"I asked {{npc:{other.id}}} to walk out with me. Yes! {{npc:{other.id}}} said yes.");
                Memory(w, other.id, $"dating_{asker.id}", $"{{npc:{asker.id}}} asked me to walk out with them. I said yes before I'd thought about it.");
            }
            else
            {
                // The other person has a say: not yet.
                bond.declined++;
                bond.cooldownUntilDay = w.day + 5;
                bond.AddRomance(asker.id, -5f);
                w.SetMark($"not_yet_{bond.a}_{bond.b}", w.day);
                Event(w, "not_yet", "{npc:" + asker.id + "} asked {npc:" + other.id + "} out. {npc:" + other.id + "} said \"not yet\".", asker.id, other.id,
                      diaryFor: new[] { asker.id }, diary: "Asked, and was told \"not yet\". Not \"no\".");
                Memory(w, asker.id, $"not_yet_{other.id}_{bond.declined}", $"I asked {{npc:{other.id}}} out. \"Not yet.\" I can wait.");
                Memory(w, other.id, $"asked_by_{asker.id}_{bond.declined}", $"{{npc:{asker.id}}} asked me out. I like them. I'm just not ready.");
            }
        }

        static void TryPropose(WorldState w, Bond bond, NpcState a, NpcState b)
        {
            if (w.day < bond.cooldownUntilDay || w.day - bond.stageDay < MinDaysDatingBeforeEngagement) return;
            var asker = bond.romanceA >= bond.romanceB ? a : b;
            var other = asker == a ? b : a;
            if (bond.RomanceOf(asker.id) < ProposeAt) return;
            if (bond.RomanceOf(other.id) >= AcceptProposalAt && !WantsToLeave(other))
            {
                SetStage(w, bond, BondStage.Engaged);
                bond.weddingDay = GameCalendar.NextRestDay(w.day + 1 + MinDaysEngaged);
                w.SetMark($"engaged_{bond.a}_{bond.b}", w.day);
                w.SetMark($"wedding_day_{bond.a}_{bond.b}", bond.weddingDay);
                Event(w, "engaged", "{npc:" + asker.id + "} and {npc:" + other.id + "} are engaged! The wedding is on " + GameCalendar.LongLabel(bond.weddingDay) + ", in the square.",
                      asker.id, other.id, milestone: true, newsFrom: Gossip(w, a.id, b.id), diaryFor: new[] { asker.id, other.id }, diary: "Engaged!");
                Memory(w, asker.id, $"proposed_{other.id}", $"I asked {{npc:{other.id}}} to marry me, under the lanterns.");
                Memory(w, other.id, $"proposal_{asker.id}", $"{{npc:{asker.id}}} asked me to marry them. I said yes.");
                // A wedding needs flowers: a request grows out of it.
                RaiseGoalFor(w, new[] { a.id, b.id }, "wedding_flowers");
            }
            else
            {
                bond.cooldownUntilDay = w.day + 7;
                Memory(w, asker.id, $"proposal_wait_{w.day}", $"I nearly asked {{npc:{other.id}}} to marry me. Not yet, I think.");
            }
        }

        static void Marry(WorldState w, Bond bond, NpcState a, NpcState b)
        {
            SetStage(w, bond, BondStage.Married);
            w.SetMark($"wedding_{bond.a}_{bond.b}", w.day);
            Event(w, "wedding", "{npc:" + a.id + "} and {npc:" + b.id + "} were married in the square today. Everyone came.", a.id, b.id,
                  milestone: true, newsFrom: Gossip(w, a.id, b.id), diaryFor: new[] { a.id, b.id }, diary: "Got married. The whole town danced.");
            foreach (var p in w.npcs)
            {
                if (p.deceased || p.id == a.id || p.id == b.id || !IsPresent(w, p.id)) continue;
                if (StageOf(w, p) == LifeStage.Baby) continue;
                Memory(w, p.id, $"wedding_{bond.a}_{bond.b}", $"Danced at {{npc:{a.id}}} and {{npc:{b.id}}}'s wedding.");
                p.AddRelationship(a.id, 2);
                p.AddRelationship(b.id, 2);
            }
            foreach (var id in new[] { a.id, b.id })
            {
                var flowers = w.GetNpc(id)?.GetGoal("wedding_flowers");
                if (flowers != null && flowers.status != GoalStatus.Dormant) flowers.status = GoalStatus.Completed;
            }
            MoveInTogether(w, a, b);
        }

        /// <summary>A couple picks one home: the one tied to a business (the rooms above the inn), else the bigger one.</summary>
        static void MoveInTogether(WorldState w, NpcState a, NpcState b)
        {
            string homeA = HomeOf(w, a), homeB = HomeOf(w, b);
            if (homeA == homeB) return;
            var defA = TownDatabase.GetHomeDefinition(homeA);
            var defB = TownDatabase.GetHomeDefinition(homeB);
            bool aKeeps;
            if (defA != null && !string.IsNullOrEmpty(defA.businessId) && w.BusinessOwnedBy(a.id)?.id == defA.businessId) aKeeps = true;
            else if (defB != null && !string.IsNullOrEmpty(defB.businessId) && w.BusinessOwnedBy(b.id)?.id == defB.businessId) aKeeps = false;
            else aKeeps = (defA?.capacity ?? 1) >= (defB?.capacity ?? 1);
            var stays = aKeeps ? a : b;
            var moves = aKeeps ? b : a;
            string target = HomeOf(w, stays);
            string left = HomeOf(w, moves);
            w.MoveHome(moves.id, target);
            Event(w, "move_in", "{npc:" + moves.id + "} has moved in with {npc:" + stays.id + "} at {loc:" + target + "}.", moves.id, stays.id,
                  diaryFor: new[] { moves.id }, diary: "Moved my things into " + "{loc:" + target + "}.");
            var leftHome = w.GetHome(left);
            if (leftHome != null && leftHome.Vacant)
            {
                Event(w, "vacant", "{loc:" + left + "} stands empty now.", moves.id, newsFrom: Gossip(w, a.id, b.id));
                Memory(w, moves.id, $"left_{left}", $"Locked up {{loc:{left}}} for the last time. It felt like closing a good book.");
            }
        }

        static void PlanFamily(WorldState w, Bond bond, NpcState a, NpcState b)
        {
            if (bond.expectingSinceDay >= 0)
            {
                if (w.day - bond.expectingSinceDay >= DaysExpecting) Birth(w, bond, a, b);
                return;
            }
            if (!a.wantsChildren || !b.wantsChildren) return;
            if (w.day - bond.stageDay < DaysMarriedBeforeFamily) return;
            int maxKids = Math.Min(a.maxChildren, b.maxChildren);
            var kids = SharedChildren(w, a, b);
            if (kids.Count >= maxKids) return;
            foreach (var k in kids)
                if (Age(w, w.GetNpc(k)) < 2) return;
            bond.expectingSinceDay = w.day;
            Event(w, "expecting", "{npc:" + a.id + "} and {npc:" + b.id + "} are expecting a baby before the season is out.", a.id, b.id,
                  newsFrom: Gossip(w, a.id, b.id), diaryFor: new[] { a.id, b.id }, diary: "We're going to have a baby.");
            Memory(w, a.id, $"expecting_{w.day}", "A baby is coming. We've started clearing the little room.");
            Memory(w, b.id, $"expecting_{w.day}", "A baby is coming. I keep laughing at nothing.");
        }

        static List<string> SharedChildren(WorldState w, NpcState a, NpcState b)
        {
            var list = new List<string>();
            foreach (var c in a.children) if (b.children.Contains(c)) list.Add(c);
            return list;
        }

        static void Birth(WorldState w, Bond bond, NpcState a, NpcState b)
        {
            bond.expectingSinceDay = -1;
            string name = PickName(w);
            string id = UniqueId(w, name.ToLowerInvariant());
            var child = new NpcState
            {
                id = id,
                lifeTracked = true,
                birthDay = w.day + 1,
                lifespan = 80 + w.NextRandom(14),
                openness = 0.35f + w.NextRandom() * 0.5f,
                wantsChildren = w.NextRandom() < 0.7f,
                maxChildren = 2,
                hairColor = w.NextRandom() < 0.5f ? a.hairColor : b.hairColor,
                outfitColor = ChildOutfits[w.NextRandom(ChildOutfits.Length)],
                homeId = HomeOf(w, a),
            };
            child.parents.Add(a.id);
            child.parents.Add(b.id);
            if (a.interests.Count > 0) child.interests.Add(a.interests[w.NextRandom(a.interests.Count)]);
            if (b.interests.Count > 0)
            {
                string fromB = b.interests[w.NextRandom(b.interests.Count)];
                if (!child.interests.Contains(fromB)) child.interests.Add(fromB);
            }
            child.AddSkill("letters", 0f);
            child.AddRelationship(a.id, 60);
            child.AddRelationship(b.id, 60);
            a.children.Add(id);
            b.children.Add(id);
            a.AddRelationship(id, 80);
            b.AddRelationship(id, 80);
            foreach (var sibling in SharedChildren(w, a, b))
            {
                if (sibling == id) continue;
                child.AddRelationship(sibling, 30);
                w.GetNpc(sibling)?.AddRelationship(id, 30);
            }

            // Godparent: the parents' closest friend who has a trade to teach (and isn't godparent to a sibling).
            child.godparentId = ChooseGodparent(w, a, b);
            if (!string.IsNullOrEmpty(child.godparentId))
            {
                child.AddRelationship(child.godparentId, 40);
                w.GetNpc(child.godparentId)?.AddRelationship(id, 40);
            }

            w.npcs.Add(child);
            w.residents.Add(new ResidentRecord { id = id, displayName = name, role = $"{TownDatabase.NpcName(a.id)} and {TownDatabase.NpcName(b.id)}'s baby" });
            w.MoveHome(id, child.homeId);
            TownDatabase.SyncResidents(w);
            foreach (var other in w.npcs)
            {
                if (other.id == id) continue;
                var bondWith = w.GetBond(id, other.id, true);
                bondWith.stage = BondStage.Acquainted;
                bondWith.metDay = w.day;
            }

            int count = SharedChildren(w, a, b).Count;
            Event(w, "birth", "{npc:" + a.id + "} and {npc:" + b.id + "} welcomed a baby, {npc:" + id + "}." +
                  (string.IsNullOrEmpty(child.godparentId) ? string.Empty : " {npc:" + child.godparentId + "} is to be godparent."),
                  a.id, b.id, id, milestone: true, newsFrom: Gossip(w, a.id, b.id), diaryFor: new[] { a.id, b.id },
                  diary: "Our baby is here: {npc:" + id + "}.");
            Memory(w, a.id, $"born_{id}", $"{{npc:{id}}} was born tonight. Tiny, loud and perfect.");
            Memory(w, b.id, $"born_{id}", $"{{npc:{id}}} was born. I held them till dawn.");
            if (!string.IsNullOrEmpty(child.godparentId))
                Memory(w, child.godparentId, $"godparent_{id}", $"I'm to be godparent to {{npc:{id}}}. At my age!");
            w.SetMark($"born_{id}", w.day);

            // The first baby: the inn runs short of everything, which is a job for a neighbour (or Otto).
            if (count == 1) RaiseGoalFor(w, new[] { a.id, b.id }, "baby_supplies", "baby_supplies_ready");
        }

        static string ChooseGodparent(WorldState w, NpcState a, NpcState b)
        {
            var taken = new HashSet<string>();
            foreach (var c in SharedChildren(w, a, b))
            {
                var kid = w.GetNpc(c);
                if (kid != null && !string.IsNullOrEmpty(kid.godparentId)) taken.Add(kid.godparentId);
            }
            string parentsBusinessA = w.BusinessOwnedBy(a.id)?.id, parentsBusinessB = w.BusinessOwnedBy(b.id)?.id;
            string best = null;
            int bestScore = int.MinValue;
            foreach (var p in w.npcs)
            {
                if (p.deceased || !p.lifeTracked || p.id == a.id || p.id == b.id || taken.Contains(p.id)) continue;
                if (!IsGrownUp(w, p) || AreFamily(w, p.id, a.id) || AreFamily(w, p.id, b.id)) continue;
                var owned = w.BusinessOwnedBy(p.id);
                if (owned == null || owned.id == parentsBusinessA || owned.id == parentsBusinessB) continue;
                var def = TownDatabase.GetBusinessDefinition(owned.id);
                if (def == null || !def.inheritable) continue;
                int score = a.GetRelationship(p.id) + b.GetRelationship(p.id);
                // Parents think of the old friend with nobody to pass their trade to.
                if (StageOf(w, p) == LifeStage.Elder && string.IsNullOrEmpty(owned.apprenticeId) && !HasGrownChild(w, p)) score += 60;
                if (score > bestScore) { bestScore = score; best = p.id; }
            }
            return best;
        }

        static bool HasGrownChild(WorldState w, NpcState p)
        {
            foreach (var c in p.children)
            {
                var kid = w.GetNpc(c);
                if (kid != null && !kid.deceased && IsGrownUp(w, kid)) return true;
            }
            return false;
        }

        static string PickName(WorldState w)
        {
            for (int tries = 0; tries < 20; tries++)
            {
                string name = ChildNames[w.NextRandom(ChildNames.Length)];
                bool used = false;
                foreach (var r in w.residents) if (r.displayName == name) used = true;
                if (!used) return name;
            }
            return ChildNames[w.NextRandom(ChildNames.Length)] + " " + (w.residents.Count + 1);
        }

        static string UniqueId(WorldState w, string baseId)
        {
            var clean = new System.Text.StringBuilder();
            foreach (char ch in baseId) if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '_') clean.Append(ch);
            string id = clean.Length >= 2 ? clean.ToString() : "child";
            string candidate = id;
            int n = 2;
            while (w.GetNpc(candidate) != null || TownDatabase.GetNpc(candidate) != null || TownDatabase.IsLocation(candidate)) candidate = id + "_" + n++;
            return candidate;
        }

        // ---- parting ways: both people have a say

        /// <summary>Someone who has an active goal to leave town can't settle down here.</summary>
        static bool WantsToLeave(NpcState p)
        {
            foreach (var g in p.goals) if (g.needTag == "leave_town" && (g.status == GoalStatus.Active || g.status == GoalStatus.InProgress)) return true;
            return false;
        }

        /// <summary>Partners drift apart when either one's feelings fade, or when their goals pull different ways.</summary>
        static bool CheckParting(WorldState w, Bond bond, NpcState a, NpcState b, float floor)
        {
            bool fading = bond.romanceA < floor || bond.romanceB < floor;
            bool pulledApart = WantsToLeave(a) || WantsToLeave(b);
            if (pulledApart) bond.separations++;
            if (!fading && bond.separations < 7) return false;

            var leaver = bond.RomanceOf(a.id) <= bond.RomanceOf(b.id) ? a : b;
            if (WantsToLeave(a)) leaver = a;
            else if (WantsToLeave(b)) leaver = b;
            var other = leaver == a ? b : a;
            bool wasMarried = bond.stage == BondStage.Married;
            SetStage(w, bond, BondStage.Separated);
            bond.weddingDay = -1;
            bond.expectingSinceDay = -1;
            a.partnerId = null;
            b.partnerId = null;
            bond.separations = 0;
            string why = pulledApart ? "want different lives" : "have drifted apart";
            Event(w, "parted", "{npc:" + a.id + "} and {npc:" + b.id + "} have parted ways. They " + why + ", and they're being kind about it.",
                  a.id, b.id, milestone: wasMarried, newsFrom: Gossip(w, a.id, b.id), diaryFor: new[] { a.id, b.id }, diary: "We've parted ways.");
            Memory(w, leaver.id, $"parted_{other.id}_{w.day}", $"I ended it with {{npc:{other.id}}}. It was the right thing, and it still hurts.");
            Memory(w, other.id, $"parted_{leaver.id}_{w.day}", $"{{npc:{leaver.id}}} and I aren't together any more.");

            // Whoever moved in moves back out (to their old home if it's free, else any empty one).
            if (HomeOf(w, a) == HomeOf(w, b))
            {
                var mover = MovedIn(w, a, b);
                string home = FindHomeFor(w, mover);
                if (!string.IsNullOrEmpty(home))
                {
                    w.MoveHome(mover.id, home);
                    Event(w, "move_out", "{npc:" + mover.id + "} has moved to {loc:" + home + "}.", mover.id);
                }
            }
            return true;
        }

        static NpcState MovedIn(WorldState w, NpcState a, NpcState b)
        {
            var home = TownDatabase.GetHomeDefinition(HomeOf(w, a));
            if (home != null && !string.IsNullOrEmpty(home.businessId))
                return w.BusinessOwnedBy(a.id)?.id == home.businessId ? b : a;
            var pa = TownDatabase.GetProfile(a.id);
            return pa != null && pa.home == HomeOf(w, a) ? b : a;
        }

        static string FindHomeFor(WorldState w, NpcState p)
        {
            var profile = TownDatabase.GetProfile(p.id);
            if (profile != null && w.GetHome(profile.home) != null && w.GetHome(profile.home).Vacant) return profile.home;
            foreach (var def in TownDatabase.Homes)
            {
                if (def.id == "player_home" || !string.IsNullOrEmpty(def.businessId)) continue;
                var h = w.GetHome(def.id);
                if (h != null && h.Vacant) return def.id;
            }
            return null;
        }

        // ---- growing up and growing old

        static void Birthdays(WorldState w)
        {
            foreach (var p in w.npcs.ToArray())
            {
                if (!p.lifeTracked || p.deceased) continue;
                int today = Age(w, p, w.day), tomorrow = Age(w, p, w.day + 1);
                if (tomorrow >= p.lifespan && p.lifespan > 0)
                {
                    Die(w, p);
                    continue;
                }
                if (tomorrow == today) continue;
                var before = StageForAge(today);
                var after = StageForAge(tomorrow);
                if (before == after) continue;
                switch (after)
                {
                    case LifeStage.Child:
                        Event(w, "lessons", "{npc:" + p.id + "} has started lessons at the festival stage.", p.id, diary: "Started lessons today.");
                        break;
                    case LifeStage.Teen:
                        ChooseTrade(w, p);
                        break;
                    case LifeStage.Adult:
                        ComeOfAge(w, p);
                        break;
                    case LifeStage.Elder:
                        Event(w, "elder", "{npc:" + p.id + "} turned " + tomorrow + " and says they feel thirty.", p.id);
                        break;
                }
                w.Touch();
            }
        }

        /// <summary>At thirteen a young person picks the trade they're best at and apprentices with whoever runs it.</summary>
        static void ChooseTrade(WorldState w, NpcState p)
        {
            BusinessDefinition best = null;
            float bestSkill = -1f;
            foreach (var def in TownDatabase.Businesses)
            {
                var b = w.GetBusiness(def.id);
                if (b == null || b.closed || !string.IsNullOrEmpty(b.apprenticeId) || !def.inheritable) continue;
                if (string.IsNullOrEmpty(b.ownerId) || !IsPresent(w, b.ownerId)) continue;
                float skill = p.GetSkill(def.skill);
                if (skill > bestSkill) { bestSkill = skill; best = def; }
            }
            if (best == null)
            {
                Event(w, "teen", "{npc:" + p.id + "} is thirteen and still deciding what to be.", p.id);
                return;
            }
            var business = w.GetBusiness(best.id);
            business.apprenticeId = p.id;
            Event(w, "apprentice", "{npc:" + p.id + "} has been apprenticed at " + best.displayName + " under {npc:" + business.ownerId + "}.",
                  p.id, business.ownerId, milestone: true, newsFrom: business.ownerId, diaryFor: new[] { p.id }, diary: "Started my apprenticeship.");
            Memory(w, p.id, $"apprentice_{best.id}", $"I'm going to learn the trade at {best.displayName}, with {{npc:{business.ownerId}}}.");
            Memory(w, business.ownerId, $"took_apprentice_{p.id}", $"Took on {{npc:{p.id}}} as my apprentice. Good hands.");
        }

        static void ComeOfAge(WorldState w, NpcState p)
        {
            Event(w, "adult", "{npc:" + p.id + "} came of age today.", p.id, milestone: true, diaryFor: new[] { p.id }, diary: "Eighteen today.");
            // A grown child sets up on their own if there's an empty house in town.
            if (p.parents.Count > 0 && HomeOf(w, p) == HomeOf(w, w.GetNpc(p.parents[0])))
            {
                string home = FindHomeFor(w, p);
                if (!string.IsNullOrEmpty(home))
                {
                    w.MoveHome(p.id, home);
                    Event(w, "move_out", "{npc:" + p.id + "} has moved into {loc:" + home + "}, their own place at last.", p.id,
                          diaryFor: new[] { p.id }, diary: "Moved into my own place.");
                }
            }
            // A closed business with no owner goes to a grown-up who knows the trade.
            foreach (var def in TownDatabase.Businesses)
            {
                var b = w.GetBusiness(def.id);
                if (b == null || !b.closed || !def.inheritable || p.GetSkill(def.skill) < SuccessorSkill) continue;
                HandOver(w, b, null, p.id, reopened: true);
                break;
            }
        }

        static void Retirements(WorldState w)
        {
            foreach (var b in w.businesses)
            {
                if (b.closed || string.IsNullOrEmpty(b.ownerId)) continue;
                var def = TownDatabase.GetBusinessDefinition(b.id);
                var owner = w.GetNpc(b.ownerId);
                if (def == null || owner == null || owner.deceased || !def.inheritable) continue;
                int age = Age(w, owner);
                if (age < RetireAge) continue;
                var apprentice = string.IsNullOrEmpty(b.apprenticeId) ? null : w.GetNpc(b.apprenticeId);
                bool ready = apprentice != null && !apprentice.deceased && IsGrownUp(w, apprentice) && apprentice.GetSkill(def.skill) >= SuccessorSkill;
                if (ready)
                {
                    if (owner.id == "bram" && !BramsHammerReady(w)) continue;
                    HandOver(w, b, owner.id, apprentice.id, reopened: false);
                }
                else if (age >= HardRetireAge)
                {
                    string heir = FindHeir(w, owner, def);
                    if (heir != null) HandOver(w, b, owner.id, heir, reopened: false);
                    else Close(w, b, owner);
                }
            }
        }

        /// <summary>
        /// Master Bram won't hand over the forge without his old hammer. The first night he's ready he can't find it
        /// (a request for the player); two nights later it's handed down either way.
        /// </summary>
        static bool BramsHammerReady(WorldState w)
        {
            if (w.HasFlag("bram_hammer_on_wall")) return true;
            if (!w.TryGetMark("bram_retiring", out int since))
            {
                w.SetMark("bram_retiring", w.day);
                w.SetFlag("bram_hammer_lost");
                RaiseGoal(w, "bram", "hand_down_hammer");
                Event(w, "retiring", "{npc:bram} has decided it's time to hand the forge to {npc:rowan}, but he can't find his old hammer.", "bram", "rowan",
                      newsFrom: "otto", diary: "Turned the house upside down looking for my old hammer.");
                return false;
            }
            bool delivered = w.HasFlag("hammer_delivered");
            if (!delivered && w.day - since < 2) return false;
            w.ClearFlag("bram_hammer_lost");
            w.SetFlag("bram_hammer_on_wall");
            var goal = w.GetNpc("bram")?.GetGoal("hand_down_hammer");
            if (goal != null) goal.status = GoalStatus.Completed;
            if (delivered)
            {
                Event(w, "keepsake", "{npc:bram} handed {npc:rowan} his old hammer in front of the forge. Rowan hung it on the wall above the anvil.", "bram", "rowan",
                      milestone: true, diaryFor: new[] { "rowan" }, diary: "Master Bram gave me his hammer. It's on the wall now.");
                Memory(w, "rowan", "bram_hammer", "Master Bram put his old hammer in my hands in front of everyone. It hangs above the anvil now.");
            }
            else
            {
                Event(w, "keepsake", "{npc:bram} found his old hammer under the woodshed steps and gave it to {npc:rowan}. It hangs above the anvil.", "bram", "rowan",
                      milestone: true, diaryFor: new[] { "rowan" }, diary: "Master Bram found his hammer and gave it to me.");
                Memory(w, "rowan", "bram_hammer", "Master Bram found his old hammer and gave it to me. It hangs above the anvil now.");
            }
            return true;
        }

        static string FindHeir(WorldState w, NpcState owner, BusinessDefinition def)
        {
            foreach (var c in owner.children)
            {
                var kid = w.GetNpc(c);
                if (kid != null && !kid.deceased && IsGrownUp(w, kid) && w.BusinessOwnedBy(c) == null) return c;
            }
            if (!string.IsNullOrEmpty(owner.partnerId) && IsAlive(w, owner.partnerId) && w.BusinessOwnedBy(owner.partnerId) == null) return owner.partnerId;
            return null;
        }

        static void HandOver(WorldState w, BusinessState b, string fromId, string toId, bool reopened)
        {
            var def = TownDatabase.GetBusinessDefinition(b.id);
            if (!string.IsNullOrEmpty(fromId))
            {
                if (!b.pastOwners.Contains(fromId)) b.pastOwners.Add(fromId);
                var from = w.GetNpc(fromId);
                if (from != null && !from.deceased)
                {
                    from.retired = true;
                    from.retiredOnDay = w.day;
                }
            }
            b.ownerId = toId;
            b.closed = false;
            b.ownerSinceDay = w.day + 1;
            if (b.apprenticeId == toId) b.apprenticeId = null;
            var formerApprenticeship = w.BusinessApprenticing(toId);
            if (formerApprenticeship != null) formerApprenticeship.apprenticeId = null;
            string what = def != null ? def.displayName : b.id;
            if (reopened)
            {
                Event(w, "reopened", "{npc:" + toId + "} has reopened " + what + ".", toId, milestone: true, newsFrom: toId,
                      diaryFor: new[] { toId }, diary: "Reopened " + what + ".");
            }
            else
            {
                bool died = !string.IsNullOrEmpty(fromId) && w.GetNpc(fromId) != null && w.GetNpc(fromId).deceased;
                Event(w, died ? "inherited" : "retired",
                      died ? "{npc:" + toId + "} now runs " + what + ", as {npc:" + fromId + "} wanted."
                           : "{npc:" + fromId + "} has retired and handed " + what + " to {npc:" + toId + "}.",
                      fromId, toId, milestone: true, newsFrom: Gossip(w, fromId ?? toId, toId),
                      diaryFor: new[] { toId }, diary: "Took over " + what + ".");
                if (!died)
                {
                    Memory(w, fromId, $"retired_{b.id}", $"Handed {what} to {{npc:{toId}}}. My hands feel strange with nothing in them.");
                    Memory(w, toId, $"took_over_{b.id}", $"{{npc:{fromId}}} handed me {what}. I won't let it down.");
                }
            }
            w.Touch();
        }

        static void Close(WorldState w, BusinessState b, NpcState owner)
        {
            var def = TownDatabase.GetBusinessDefinition(b.id);
            if (!b.pastOwners.Contains(owner.id)) b.pastOwners.Add(owner.id);
            if (!owner.deceased)
            {
                owner.retired = true;
                owner.retiredOnDay = w.day;
            }
            b.ownerId = null;
            b.closed = true;
            b.apprenticeId = null;
            Event(w, "closed", (def != null ? def.displayName : b.id) + " has closed. Nobody was ready to take it on.", owner.id, milestone: true, newsFrom: "otto");
            w.Touch();
        }

        static void Die(WorldState w, NpcState p)
        {
            p.deceased = true;
            p.diedOnDay = w.day + 1;
            int age = Age(w, p, w.day + 1);
            foreach (var h in w.homes) h.residents.Remove(p.id);
            var partner = string.IsNullOrEmpty(p.partnerId) ? null : w.GetNpc(p.partnerId);
            if (partner != null) partner.partnerId = null;
            foreach (var b in w.businesses) if (b.apprenticeId == p.id) b.apprenticeId = null;
            w.SetMark($"died_{p.id}", w.day + 1);
            Event(w, "death", "{npc:" + p.id + "} passed away peacefully in the night, aged " + age + ". The town will miss them.",
                  p.id, milestone: true, newsFrom: MournerFor(w, p));
            foreach (var other in w.npcs)
            {
                if (other.deceased || other.id == p.id) continue;
                int closeness = other.GetRelationship(p.id);
                bool family = AreFamily(w, other.id, p.id);
                if (closeness < 30 && !family) continue;
                Memory(w, other.id, $"mourn_{p.id}", $"{{npc:{p.id}}} is gone. I keep expecting to see them about.");
                w.AddDiary(other.id, $"Said goodbye to {{npc:{p.id}}}.");
            }
            // What they ran passes on.
            var owned = w.BusinessOwnedBy(p.id);
            if (owned != null)
            {
                var def = TownDatabase.GetBusinessDefinition(owned.id);
                string heir = null;
                if (!string.IsNullOrEmpty(owned.apprenticeId) && IsAlive(w, owned.apprenticeId) && IsGrownUp(w, w.GetNpc(owned.apprenticeId)))
                    heir = owned.apprenticeId;
                if (heir == null && def != null && def.inheritable) heir = FindHeir(w, p, def);
                if (heir != null) HandOver(w, owned, p.id, heir, reopened: false);
                else Close(w, owned, p);
            }
            w.Touch();
        }

        static string MournerFor(WorldState w, NpcState p)
        {
            string best = null;
            int bestRel = int.MinValue;
            foreach (var o in w.npcs)
            {
                if (o.deceased || o.id == p.id) continue;
                int r = o.GetRelationship(p.id);
                if (r > bestRel) { bestRel = r; best = o.id; }
            }
            return best ?? "otto";
        }

        // ------------------------------------------------------------------ goals and requests

        /// <summary>Takes away pickups whose request has been dealt with.</summary>
        static void TidyRequests(WorldState w)
        {
            var supplies = w.GetNpc("hugo")?.GetGoal("baby_supplies");
            if (w.HasFlag("baby_supplies_ready") && (supplies == null || supplies.status != GoalStatus.Blocked)) w.ClearFlag("baby_supplies_ready");
        }

        /// <summary>Wakes up a resident's dormant goal as Blocked, so the content provider can turn it into a request.</summary>
        public static bool RaiseGoal(WorldState w, string npcId, string goalId, string readyFlag = null)
        {
            var npc = w.GetNpc(npcId);
            var goal = npc?.GetGoal(goalId);
            if (goal == null || (goal.status != GoalStatus.Dormant && goal.status != GoalStatus.Active)) return false;
            goal.status = GoalStatus.Blocked;
            goal.raisedDay = w.day;
            if (!string.IsNullOrEmpty(readyFlag)) w.SetFlag(readyFlag);
            return true;
        }

        /// <summary>Raises the goal on whichever of these people has it (the story's goals are defined on Hugo).</summary>
        static void RaiseGoalFor(WorldState w, string[] people, string goalId, string readyFlag = null)
        {
            foreach (var id in people)
                if (RaiseGoal(w, id, goalId, readyFlag)) return;
        }

        // ------------------------------------------------------------------ events

        static string Gossip(WorldState w, string a, string b)
        {
            // Otto hears everything first; if he's gone, whoever is closest to the pair.
            if (IsPresent(w, "otto") && a != "otto" && b != "otto") return "otto";
            foreach (var p in w.npcs)
                if (!p.deceased && p.id != a && p.id != b && IsGrownUp(w, p)) return p.id;
            return a;
        }

        static void Event(WorldState w, string kind, string text, string a = null, string b = null, string c = null, bool milestone = false,
                          string newsFrom = null, string[] diaryFor = null, string diary = null)
        {
            w.AddLifeEvent(kind, text, a, b, c, milestone);
            w.Log($"Life: {TextTokens.Render(text, w)}");
            if (!string.IsNullOrEmpty(newsFrom) && w.GetNpc(newsFrom) != null) Effects.Apply(w, $"news:{newsFrom}:{text}");
            if (!string.IsNullOrEmpty(diary))
            {
                if (diaryFor != null) foreach (var id in diaryFor) w.AddDiary(id, diary);
                else if (!string.IsNullOrEmpty(a)) w.AddDiary(a, diary);
            }
            else if (!string.IsNullOrEmpty(a) && w.GetNpc(a) != null)
            {
                w.AddDiary(a, text);
            }
        }

        static void Memory(WorldState w, string npcId, string tag, string text)
        {
            if (w.GetNpc(npcId) == null) return;
            string safe = tag.Length > 40 ? tag.Substring(0, 40) : tag;
            Effects.Apply(w, $"memory:{npcId}:{safe}:{text}");
        }

        // ------------------------------------------------------------------ chronicle

        /// <summary>Life events since a given day, oldest first, rendered for the player.</summary>
        public static List<string> Chronicle(WorldState w, int sinceDay, bool milestonesOnly = false)
        {
            var list = new List<string>();
            foreach (var e in w.lifeEvents)
            {
                if (e.day < sinceDay || (milestonesOnly && !e.milestone)) continue;
                list.Add($"Day {e.day} ({GameCalendar.ShortLabel(e.day)}): {TextTokens.Render(e.text, w)}");
            }
            return list;
        }
    }
}
