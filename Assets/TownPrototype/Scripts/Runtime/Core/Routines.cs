using System.Collections.Generic;

namespace TownPrototype
{
    /// <summary>How sociable an activity is, for LifeSimulation.OnHour.</summary>
    public static class LifeActivities
    {
        /// <summary>0 = solitary. Two people in the same area both doing something with a weight spend time together.</summary>
        public static float Social(string activity)
        {
            switch (activity)
            {
                case "help_roof": return 3f;
                case "date_dinner":
                case "date_walk": return 2.5f;
                case "market":
                case "market_stall":
                case "wedding":
                case "wedding_vows": return 1.5f;
                case "stargazing":
                case "hike":
                case "fishing": return 1.2f;
                case "lunch_inn":
                case "dinner_inn":
                case "serve":
                case "wait_tables":
                case "chat":
                case "visit":
                case "lunch":
                case "play":
                case "rest":
                case "ask_otto":
                case "order_twine":
                case "deliver_roses":
                case "deliver_hoe": return 1f;
                case "home_inside":
                case "childcare": return 0.7f;
                case "practice_repair":
                case "fit_handle":
                case "work_bench":
                case "ledger":
                case "stock_shelves":
                case "garden_work":
                case "tend_roses":
                case "lessons":
                case "watch_and_learn":
                case "advise":
                case "open_up": return 0.5f;
                default: return 0f;
            }
        }

        /// <summary>Whether time spent this way can kindle feelings (meals, dates, the market, a roof in the rain; not work).</summary>
        public static bool Romantic(string activity)
        {
            switch (activity)
            {
                case "help_roof":
                case "date_dinner":
                case "date_walk":
                case "market":
                case "wedding":
                case "stargazing":
                case "hike":
                case "lunch_inn":
                case "dinner_inn":
                case "serve":
                case "chat":
                case "visit":
                case "home_inside": return true;
                default: return false;
            }
        }
    }

    /// <summary>
    /// Daily routines from who someone is today: their stage of life, work, home, partner and children. From Day 4
    /// (Day 1 for Wren, Hugo, Bram and everyone born in the game) these replace the handcrafted prototype schedules.
    /// Weekdays are work days, Saturday is market day, Sunday is for friends, dates and families.
    /// Hour effects make the time count: apprentices and children learn trades from the people they spend it with.
    /// </summary>
    public static class Routines
    {
        public const string Away = "away";
        public const string Gone = "gone";

        public static ScheduleEntry Resolve(NpcDefinition def, WorldState w, int minute)
        {
            int hour = minute / 60;
            var p = w.GetNpc(def.id);
            string home = p != null ? LifeSimulation.HomeOf(w, p) : def.homeLocation;
            if (string.IsNullOrEmpty(home)) home = def.homeLocation;
            if (p == null) return E(hour, home, ActivityCatalog.HomeInside);
            if (p.deceased) return E(hour, home, Gone);
            if (p.awayUntilDay > w.day) return E(hour, home, Away);
            if (hour < 7 || hour >= 22) return E(hour, home, ActivityCatalog.HomeInside);

            var stage = LifeSimulation.StageOf(w, p);
            var wedding = WeddingToday(w);
            if (wedding != null && hour >= 10 && hour < 14 && stage != LifeStage.Baby)
                return wedding.Involves(p.id) ? E(hour, "square_stage", "wedding_vows") : E(hour, "square", "wedding");

            switch (stage)
            {
                case LifeStage.Baby: return E(hour, home, ActivityCatalog.HomeInside);
                case LifeStage.Child: return Child(w, p, hour, home);
                case LifeStage.Teen: return Teen(w, p, hour, home);
                default: return p.retired ? Retired(w, p, hour, home) : Adult(w, p, hour, home);
            }
        }

        static ScheduleEntry E(int hour, string location, string activity, params string[] effects) =>
            new ScheduleEntry(hour, hour + 1, location, activity, null, effects);

        public static Bond WeddingToday(WorldState w)
        {
            foreach (var b in w.bonds)
                if (b.stage == BondStage.Engaged && b.weddingDay == w.day) return b;
            return null;
        }

        // ------------------------------------------------------------------ grown-ups

        static ScheduleEntry Adult(WorldState w, NpcState p, int hour, string home)
        {
            var owned = w.BusinessOwnedBy(p.id);
            var learning = owned == null ? w.BusinessApprenticing(p.id) : null;
            var business = owned ?? learning;
            var def = business != null ? TownDatabase.GetBusinessDefinition(business.id) : null;
            var profile = TownDatabase.GetProfile(p.id);
            var bond = w.PartnerBond(p.id);
            var partner = bond != null ? w.GetNpc(bond.Other(p.id)) : null;
            bool married = bond != null && bond.stage == BondStage.Married;
            bool courting = bond != null && (bond.stage == BondStage.Dating || bond.stage == BondStage.Engaged);
            bool innkeeper = owned != null && owned.id == "inn";
            bool partnerInnkeeper = partner != null && w.BusinessOwnedBy(partner.id)?.id == "inn";
            bool livesTogether = partner != null && LifeSimulation.HomeOf(w, partner) == home;
            bool lunchAtInn = profile != null && profile.lunchAtInn;
            bool supperAtInn = (profile != null && profile.supperAtInn) || (married && partnerInnkeeper);
            bool rest = GameCalendar.IsRestDay(w.day);
            bool market = GameCalendar.IsMarketDay(w.day);

            // The day after the storm: Wren and Hugo on the inn roof, then supper together.
            if (w.TryGetMark("storm", out int stormDay) && w.day == stormDay + 1 && (p.id == "wren" || p.id == "hugo"))
            {
                if (hour >= 9 && hour < 12) return E(hour, "inn_ladder", "help_roof");
                if (hour >= 19 && hour < 21) return E(hour, "inn_table", "date_dinner");
            }

            // WorldDao Event Line 1 (Herb Shortage): Clara adjusts her daily schedule to look for backup herbs.
            if (p.id == "clara" && w.HasFlag("herb_shortage_active"))
            {
                if (hour >= 8 && hour < 10) return E(hour, "garden_gate", "seek_herbs", "diary:clara:Asked Mabel at the garden gate about backup herbs.");
                if (hour >= 10 && hour < 12) return E(hour, "shop_front", "ask_otto", "diary:clara:Checked with Otto for dried herbs.");
                if (hour >= 13 && hour < 17) return E(hour, "clara_stall", "idle_worried");
            }

            // A baby at home: parents take turns (one afternoon each), or the only parent does every afternoon.
            if (HasBabyAtHome(w, p) && hour >= 13 && hour < 17)
            {
                bool myTurn = partner == null || !livesTogether || (w.day % 2 == 0) == (string.CompareOrdinal(p.id, partner.id) < 0);
                if (myTurn) return E(hour, home, "childcare");
            }

            // Saturday market: the shopkeeper keeps a stall, everyone else shops; couples linger together.
            if (market && hour >= 10 && hour < 12)
            {
                if (owned != null && owned.id == "shop") return E(hour, "square_market", "market_stall");
                bool sweethearts = bond != null || w.StageBetween(p.id, BestRomance(w, p)) == BondStage.Close;
                if (hour == 10 || sweethearts) return E(hour, "square_market", "market");
            }

            // Supper: sweethearts eat together at the inn (the innkeeper sits down for an hour).
            if (hour == 19)
            {
                if ((courting || (married && !livesTogether)) && (partnerInnkeeper || innkeeper || (partner != null && TownDatabase.GetProfile(partner.id)?.supperAtInn == true)))
                    return E(hour, "inn_table", "date_dinner", $"diary:{p.id}:Supper at the inn with {{npc:{partner.id}}}.");
                if (innkeeper) return E(hour, "inn_counter", "serve");
                if (supperAtInn) return E(hour, "inn_table", "dinner_inn");
                return E(hour, home, ActivityCatalog.HomeInside);
            }

            if (rest) return RestDay(w, p, hour, home, owned, partner, bond, lunchAtInn, supperAtInn);

            // ---- a working day
            if (hour == 7)
            {
                if (married && livesTogether && !innkeeper) return E(hour, home, ActivityCatalog.HomeInside);
                if (def != null) return E(hour, def.frontLocation, def.id == "ranger" ? "patrol" : "open_up");
                return E(hour, home, ActivityCatalog.HomeInside);
            }
            if (hour == 12)
            {
                if (innkeeper) return E(hour, "inn_counter", "serve");
                if (lunchAtInn) return E(hour, "inn_table", "lunch_inn");
                if (def != null && def.id == "forge") return E(hour, "square_bench", "lunch");
                if (def != null && def.id == "garden") return E(hour, "garden_bench", "lunch");
                return E(hour, def != null ? def.frontLocation : home, def != null ? "lunch" : ActivityCatalog.HomeInside);
            }
            if (hour >= 8 && hour < 17)
            {
                if (def != null) return Work(w, p, hour, business, def, owned != null);
                return E(hour, "square_bench", "rest");
            }
            if (hour >= 17 && hour < 19)
            {
                if (innkeeper) return E(hour, "inn_counter", "serve");
                // Couples who share the inn run it together in the evening.
                if (married && livesTogether && partnerInnkeeper) return E(hour, "inn_table", "wait_tables");
                if (courting && partnerInnkeeper) return E(hour, "inn_table", "visit");
                return Socialise(w, p, hour, home);
            }
            // 20-22: an evening by the hearth, or out under the stars.
            if (innkeeper) return hour < 21 ? E(hour, "inn_counter", "serve") : E(hour, home, ActivityCatalog.HomeInside);
            if (livesTogether && hour >= 21) return E(hour, home, ActivityCatalog.HomeInside);
            return Evening(w, p, hour, home, partner);
        }

        static ScheduleEntry Work(WorldState w, NpcState p, int hour, BusinessState business, BusinessDefinition def, bool owner)
        {
            if (owner)
            {
                if (def.id == "ranger" && hour < 12) return E(hour, "west_woods", "patrol", $"skill:{p.id}.{def.skill}+=0.01");
                if (def.id == "garden" && hour >= 13) return E(hour, "garden_roses", "tend_roses", $"skill:{p.id}.{def.skill}+=0.01");
                return E(hour, def.workLocation, def.workActivity, $"skill:{p.id}.{def.skill}+=0.01", $"routine:{p.id}:Worked at {def.displayName}.");
            }
            // Apprentice: beside the master when they're in, at the master's place when they're not.
            bool masterIn = !string.IsNullOrEmpty(business.ownerId) && LifeSimulation.IsPresent(w, business.ownerId) &&
                            !w.GetNpc(business.ownerId).retired;
            string location = masterIn ? def.apprenticeLocation : def.workLocation;
            string activity = masterIn ? def.apprenticeActivity : def.workActivity;
            if (def.id == "forge")
                return E(hour, location, activity, $"skill:{p.id}.smithing+=0.08", $"skill:{p.id}.tool_repair+=0.04", $"routine:{p.id}:Learned at {def.displayName}.");
            return E(hour, location, activity, $"skill:{p.id}.{def.skill}+=0.08", $"routine:{p.id}:Learned at {def.displayName}.");
        }

        static ScheduleEntry RestDay(WorldState w, NpcState p, int hour, string home, BusinessState owned, NpcState partner, Bond bond,
                                     bool lunchAtInn, bool supperAtInn)
        {
            bool innkeeper = owned != null && owned.id == "inn";
            if (innkeeper && (hour == 12 || hour == 13 || hour == 18 || hour == 20)) return E(hour, "inn_counter", "serve");
            if (hour < 9) return E(hour, home, ActivityCatalog.HomeInside);
            if (hour < 12) return Hobby(w, p, hour, home);
            if (hour == 12) return lunchAtInn ? E(hour, "inn_table", "lunch_inn") : E(hour, home, ActivityCatalog.HomeInside);
            if (hour >= 15 && hour < 17 && bond != null && bond.stage >= BondStage.Dating && bond.stage <= BondStage.Married)
                return E(hour, "square_bench2", "date_walk", $"diary:{p.id}:A Sunday walk with {{npc:{partner.id}}}.");
            if (hour < 17) return Socialise(w, p, hour, home);
            if (hour < 19) return E(hour, "square_well", "chat");
            return Evening(w, p, hour, home, partner);
        }

        static ScheduleEntry Hobby(WorldState w, NpcState p, int hour, string home)
        {
            if (p.interests.Contains("forest")) return E(hour, "west_woods", "hike");
            if (p.interests.Contains("gardening")) return E(hour, "garden_roses", "tend_roses");
            if (p.interests.Contains("fishing")) return E(hour, "east_bridge", "fishing");
            if (p.interests.Contains("metalwork")) return E(hour, "smithy_bench", "work_bench");
            if (p.interests.Contains("trade")) return E(hour, "shop_counter", "ledger");
            return E(hour, "square_bench", "rest");
        }

        static ScheduleEntry Evening(WorldState w, NpcState p, int hour, string home, NpcState partner)
        {
            if (p.interests.Contains("stargazing") && hour == 20) return E(hour, "east_bridge", "stargazing");
            if (p.interests.Contains("fishing") && hour == 20 && !GameCalendar.IsRestDay(w.day)) return E(hour, "east_bridge", "fishing");
            return E(hour, home, ActivityCatalog.HomeInside);
        }

        /// <summary>Late afternoon: off to see their closest friend (at their work, or by the well).</summary>
        static ScheduleEntry Socialise(WorldState w, NpcState p, int hour, string home)
        {
            string friend = BestFriend(w, p);
            if (friend != null)
            {
                var place = w.BusinessOwnedBy(friend);
                var def = place != null ? TownDatabase.GetBusinessDefinition(place.id) : null;
                if (def != null && def.id != "ranger") return E(hour, def.frontLocation, "chat");
            }
            return E(hour, "square_well", "chat");
        }

        public static string BestFriend(WorldState w, NpcState p)
        {
            string best = null;
            int bestValue = int.MinValue;
            foreach (var r in p.relationships)
            {
                if (r.targetId == TownDatabase.PlayerId || p.children.Contains(r.targetId) || p.parents.Contains(r.targetId)) continue;
                if (!LifeSimulation.IsPresent(w, r.targetId)) continue;
                var other = w.GetNpc(r.targetId);
                if (other == null || !LifeSimulation.IsGrownUp(w, other)) continue;
                if (r.value > bestValue) { bestValue = r.value; best = r.targetId; }
            }
            return best;
        }

        static string BestRomance(WorldState w, NpcState p)
        {
            string best = null;
            float bestValue = 0f;
            foreach (var b in w.bonds)
            {
                if (!b.Involves(p.id) || b.stage != BondStage.Close) continue;
                if (b.RomanceOf(p.id) > bestValue) { bestValue = b.RomanceOf(p.id); best = b.Other(p.id); }
            }
            return best;
        }

        static bool HasBabyAtHome(WorldState w, NpcState p)
        {
            foreach (var c in p.children)
            {
                var kid = w.GetNpc(c);
                if (kid != null && !kid.deceased && LifeSimulation.StageOf(w, kid) == LifeStage.Baby && LifeSimulation.HomeOf(w, kid) == LifeSimulation.HomeOf(w, p))
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ retired

        static ScheduleEntry Retired(WorldState w, NpcState p, int hour, string home)
        {
            var profile = TownDatabase.GetProfile(p.id);
            string former = null;
            foreach (var b in w.businesses)
                if (b.pastOwners.Contains(p.id) && !b.closed) former = b.id;
            var def = former != null ? TownDatabase.GetBusinessDefinition(former) : null;
            if (hour < 8) return E(hour, home, ActivityCatalog.HomeInside);
            if (hour < 10) return E(hour, home, "potter");
            if (hour < 12) return def != null ? E(hour, def.frontLocation, "advise") : E(hour, "square_bench", "rest");
            if (hour == 12) return profile != null && profile.lunchAtInn ? E(hour, "inn_table", "lunch_inn") : E(hour, home, ActivityCatalog.HomeInside);
            if (hour < 16) return p.interests.Contains("fishing") ? E(hour, "east_bridge", "fishing") : E(hour, "square_bench", "rest");
            if (hour < 18) return Socialise(w, p, hour, home);
            if (hour == 18 || hour == 19) return profile != null && profile.supperAtInn ? E(hour, "inn_table", "dinner_inn") : E(hour, home, ActivityCatalog.HomeInside);
            return E(hour, home, ActivityCatalog.HomeInside);
        }

        // ------------------------------------------------------------------ children and teenagers

        static ScheduleEntry Child(WorldState w, NpcState p, int hour, string home)
        {
            bool rest = GameCalendar.IsRestDay(w.day) || GameCalendar.IsMarketDay(w.day);
            if (hour == 7 || hour == 12 || hour >= 18) return E(hour, home, ActivityCatalog.HomeInside);
            if (rest) return hour < 12 ? E(hour, "square", "play") : VisitParent(w, p, hour, home);
            if (hour < 12) return E(hour, "square_stage", "lessons", $"skill:{p.id}.letters+=0.05");
            if (hour < 16)
            {
                // Afternoons with their godparent (or a parent) at work: how children pick up a trade.
                var mentor = Mentor(w, p);
                if (mentor != null)
                    return E(hour, mentor.workLocation == "west_woods" ? "ranger_post" : mentor.frontLocation, "watch_and_learn", $"skill:{p.id}.{mentor.skill}+=0.05");
            }
            return E(hour, "square", "play");
        }

        static ScheduleEntry VisitParent(WorldState w, NpcState p, int hour, string home)
        {
            foreach (var parentId in p.parents)
            {
                var place = w.BusinessOwnedBy(parentId);
                if (place == null || !LifeSimulation.IsPresent(w, parentId)) continue;
                var def = TownDatabase.GetBusinessDefinition(place.id);
                if (def != null && def.id != "ranger") return E(hour, def.frontLocation, "visit");
            }
            return E(hour, home, ActivityCatalog.HomeInside);
        }

        static BusinessDefinition Mentor(WorldState w, NpcState p)
        {
            var candidates = new List<string>();
            if (!string.IsNullOrEmpty(p.godparentId)) candidates.Add(p.godparentId);
            candidates.AddRange(p.parents);
            foreach (var id in candidates)
            {
                if (!LifeSimulation.IsPresent(w, id)) continue;
                var place = w.BusinessOwnedBy(id);
                if (place != null) return TownDatabase.GetBusinessDefinition(place.id);
            }
            return null;
        }

        static ScheduleEntry Teen(WorldState w, NpcState p, int hour, string home)
        {
            var learning = w.BusinessApprenticing(p.id);
            var def = learning != null ? TownDatabase.GetBusinessDefinition(learning.id) : null;
            bool rest = GameCalendar.IsRestDay(w.day);
            if (hour == 7 || hour == 12 || hour >= 19) return E(hour, home, ActivityCatalog.HomeInside);
            if (!rest && def != null && hour < 17) return Work(w, p, hour, learning, def, false);
            if (!rest && hour < 12) return E(hour, "square_stage", "lessons", $"skill:{p.id}.letters+=0.04");
            if (rest && hour < 12) return Hobby(w, p, hour, home);
            return E(hour, "square_well", "chat");
        }
    }
}
