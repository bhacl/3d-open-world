using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace TownPrototype
{
    /// <summary>One block of an NPC's day. The first entry whose hours and condition match wins.</summary>
    public sealed class ScheduleEntry
    {
        public readonly int fromHour;
        public readonly int toHour;
        public readonly string location;
        public readonly string activity;
        public readonly string condition;
        /// <summary>Effects applied by the simulation for every full hour spent on this entry (skills, resources, memories).</summary>
        public readonly string[] hourEffects;

        public ScheduleEntry(int fromHour, int toHour, string location, string activity, string condition = null, params string[] hourEffects)
        {
            this.fromHour = fromHour;
            this.toHour = toHour;
            this.location = location;
            this.activity = activity;
            this.condition = condition;
            this.hourEffects = hourEffects ?? new string[0];
        }
    }

    public sealed class NpcDefinition
    {
        public string id;
        public string displayName;
        public string role;
        public string homeLocation;
        public string jobLocation;
        public List<ScheduleEntry> schedule = new List<ScheduleEntry>();
    }

    public sealed class GoalDefinition
    {
        public string npcId;
        public string id;
        public string description;
        public string needTag;
        /// <summary>Flag set when the player supplies what the goal needs (used by generated quests).</summary>
        public string suppliedFlag;
        /// <summary>Flag set when another resident steps in with a substitute.</summary>
        public string substituteFlag;
        public string questTitle;
        public string questDescription;
    }

    public sealed class LocationDefinition
    {
        public string id;
        public string displayName;
        public LocationDefinition(string id, string displayName) { this.id = id; this.displayName = displayName; }
    }

    public sealed class ItemDefinition
    {
        public string id;
        public string displayName;
        public string[] tags;
        public ItemDefinition(string id, string displayName, params string[] tags) { this.id = id; this.displayName = displayName; this.tags = tags; }
    }

    public sealed class PickupDefinition
    {
        public string id;
        public string itemId;
        public string locationId;
        public string takenFlag;
        public string promptText;
    }

    /// <summary>A resident who can step in with a substitute when the player doesn't help.</summary>
    public sealed class SubstituteSource
    {
        public string needTag;
        public string ownerNpcId;
        public string counterKey;
        public string itemId;
        public int minRelationship;
    }

    public sealed class MainQuestDefinition
    {
        public string id;
        public string title;
        public string summary;
        public string visibleCondition;
    }

    public sealed class OvernightRule
    {
        public string condition;
        public string[] effects;
        public OvernightRule(string condition, params string[] effects) { this.condition = condition; this.effects = effects; }
    }

    /// <summary>
    /// Handcrafted, static town data: residents, schedules, places, items and the rules that run overnight.
    /// Everything dynamic lives in WorldState.
    /// </summary>
    public static class TownDatabase
    {
        public const string PlayerId = "player";

        public static readonly List<NpcDefinition> Npcs = new List<NpcDefinition>();
        public static readonly List<GoalDefinition> Goals = new List<GoalDefinition>();
        public static readonly List<LocationDefinition> Locations = new List<LocationDefinition>();
        public static readonly List<ItemDefinition> Items = new List<ItemDefinition>();
        public static readonly List<PickupDefinition> Pickups = new List<PickupDefinition>();
        public static readonly List<SubstituteSource> SubstituteSources = new List<SubstituteSource>();
        public static readonly List<MainQuestDefinition> MainQuests = new List<MainQuestDefinition>();
        public static readonly List<OvernightRule> OvernightRules = new List<OvernightRule>();
        public static readonly HashSet<string> Skills = new HashSet<string>();
        public static readonly HashSet<string> Counters = new HashSet<string>();

        /// <summary>Flags only the game's own rules may set. Suggestions (AI or templates) can never set these.</summary>
        public static readonly HashSet<string> GameOwnedFlags = new HashSet<string>
        {
            "hoe_repaired", "hoe_with_mabel", "grafting_learned", "smithy_has_slats", "ash_taken"
        };

        static readonly Regex FlagKeyPattern = new Regex("^[a-z0-9_]{2,40}$");

        static TownDatabase()
        {
            BuildLocations();
            BuildItems();
            BuildNpcs();
            BuildRules();
        }

        static ScheduleEntry E(int from, int to, string location, string activity, string condition = null, params string[] effects)
            => new ScheduleEntry(from, to, location, activity, condition, effects);

        static void BuildLocations()
        {
            void L(string id, string name) => Locations.Add(new LocationDefinition(id, name));
            L("player_home", "your cottage");
            L("rowan_home", "Rowan's cottage");
            L("mabel_home", "Mabel's cottage");
            L("otto_home", "Otto's house");
            L("smithy", "the smithy");
            L("smithy_front", "the smithy yard");
            L("smithy_anvil", "the anvil");
            L("smithy_bench", "the smithy workbench");
            L("smithy_woodpile", "the smithy woodpile");
            L("shop", "Otto's General Goods");
            L("shop_front", "the shop front");
            L("shop_counter", "the shop counter");
            L("garden", "Mabel's garden");
            L("garden_beds", "the vegetable beds");
            L("garden_roses", "the rose bed");
            L("garden_gate", "the garden gate");
            L("garden_bench", "the garden bench");
            L("square", "the town square");
            L("square_bench", "the square benches");
            L("square_bench2", "the bench under the lanterns");
            L("square_well", "the well");
            L("square_noticeboard", "the notice board");
            L("square_stage", "the festival stage");
            L("east_bridge", "the east bridge");
        }

        static void BuildItems()
        {
            Items.Add(new ItemDefinition("ash_wood", "seasoned ash offcuts", "wood"));
            Items.Add(new ItemDefinition("crate_slats", "old crate slats", "substitute_wood"));
            Items.Add(new ItemDefinition("hoe", "Mabel's hoe", "tool"));

            Pickups.Add(new PickupDefinition
            {
                id = "pickup_ash_offcuts",
                itemId = "ash_wood",
                locationId = "square_stage",
                takenFlag = "ash_taken",
                promptText = "Pick up seasoned ash offcuts"
            });

            SubstituteSources.Add(new SubstituteSource
            {
                needTag = "wood",
                ownerNpcId = "otto",
                counterKey = "otto_crates",
                itemId = "crate_slats",
                minRelationship = 10
            });

            foreach (var c in new[] { "smithy_wood", "smithy_slats", "otto_crates", "garden_roses" }) Counters.Add(c);
            foreach (var s in new[] { "tool_repair", "smithing", "gardening", "grafting", "bookkeeping", "gossip" }) Skills.Add(s);
        }

        static void BuildNpcs()
        {
            // ---------------------------------------------------------------- Rowan, the blacksmith's apprentice
            var rowan = new NpcDefinition
            {
                id = "rowan",
                displayName = "Rowan",
                role = "Blacksmith's apprentice",
                homeLocation = "rowan_home",
                jobLocation = "smithy",
            };
            rowan.schedule.AddRange(new[]
            {
                // Day 3, the player helped: proud, delivers the hoe, back to practice.
                E(7, 11, "smithy_front", "show_hoe", "day==3 & flag:hoe_repaired"),
                E(11, 12, "garden_gate", "deliver_hoe", "day==3 & flag:hoe_repaired & !flag:hoe_with_mabel",
                    "flag:+hoe_with_mabel", "rel:mabel:rowan:+5",
                    "memory:mabel:got_hoe_back:Rowan brought my hoe back with a beautiful ash handle.",
                    "memory:rowan:delivered_hoe:Delivered Mabel's hoe. She said 'about time', which is high praise.",
                    "news:mabel:Mabel has her hoe back, good as new."),
                E(11, 12, "garden_gate", "chat", "day==3 & flag:hoe_repaired"),
                E(12, 13, "square_bench", "lunch", "day==3 & flag:hoe_repaired"),
                E(13, 18, "smithy_anvil", "practice_repair", "day==3 & flag:hoe_repaired", "skill:rowan.tool_repair+=0.25"),
                E(18, 21, "square_well", "chat", "day==3 & flag:hoe_repaired"),

                // Day 3, nobody brought wood: Otto's crate slats, slow and delayed.
                E(7, 8, "shop_front", "collect_slats", "day==3 & flag:substitute_planned & !flag:smithy_has_slats",
                    "counter:otto_crates-=3", "counter:smithy_slats+=3", "flag:+smithy_has_slats",
                    "memory:rowan:carried_slats:Carried Otto's crate slats to the smithy."),
                E(7, 21, "smithy_bench", "work_bench", "day==3 & flag:substitute_planned", "skill:rowan.tool_repair+=0.15"),

                // Day 2, the player brought ash: fits the handle for the rest of the day.
                E(7, 21, "smithy_anvil", "fit_handle", "day==2 & flag:ash_delivered", "skill:rowan.tool_repair+=0.3"),

                // Day 2, out of wood.
                E(7, 9, "smithy_woodpile", "idle_worried", "day==2"),
                E(9, 12, "smithy_bench", "work_bench", "day==2", "skill:rowan.tool_repair+=0.1"),
                E(12, 13, "square_bench", "lunch", "day==2"),
                E(13, 17, "smithy_bench", "work_bench", "day==2", "skill:rowan.tool_repair+=0.1"),
                E(17, 19, "smithy_front", "idle_worried", "day==2"),
                E(19, 21, "square_well", "chat", "day==2"),

                // Default (Day 1): practice burns through the wood stock.
                E(7, 8, "smithy_front", "sweep"),
                E(8, 12, "smithy_anvil", "practice_repair", "counter:smithy_wood>=1", "counter:smithy_wood-=1", "skill:rowan.tool_repair+=0.25"),
                E(8, 12, "smithy_bench", "work_bench"),
                E(12, 13, "square_bench", "lunch"),
                E(13, 17, "smithy_anvil", "practice_repair", "counter:smithy_wood>=1", "counter:smithy_wood-=1", "skill:rowan.tool_repair+=0.25"),
                E(13, 17, "smithy_bench", "work_bench"),
                E(17, 19, "smithy_front", "sweep"),
                E(19, 21, "square_well", "chat", null, "rel:rowan:mabel:+1"),
                E(21, 24, "rowan_home", "home_inside"),
            });
            Npcs.Add(rowan);

            // ---------------------------------------------------------------- Mabel, the gardener
            var mabel = new NpcDefinition
            {
                id = "mabel",
                displayName = "Mabel",
                role = "Gardener",
                homeLocation = "mabel_home",
                jobLocation = "garden",
            };
            mabel.schedule.AddRange(new[]
            {
                E(12, 17, "garden_beds", "garden_work_hoe", "flag:hoe_with_mabel", "skill:mabel.gardening+=0.1"),
                E(13, 17, "garden_roses", "tend_roses", "flag:grafting_learned", "skill:mabel.grafting+=0.1"),
                E(7, 10, "garden_beds", "water", null, "skill:mabel.gardening+=0.05"),
                E(10, 12, "garden_beds", "garden_work", null, "skill:mabel.gardening+=0.05"),
                E(12, 13, "garden_bench", "lunch"),
                E(13, 17, "garden_roses", "garden_work", null, "skill:mabel.grafting+=0.05"),
                E(17, 18, "shop_front", "chat", null,
                    "memory:otto:heard_grafting:Mabel says her rose grafts might finally take.",
                    "rel:mabel:otto:+1", "rel:otto:mabel:+1"),
                E(18, 21, "garden_bench", "study", null, "skill:mabel.grafting+=0.15"),
                E(21, 24, "mabel_home", "home_inside"),
            });
            Npcs.Add(mabel);

            // ---------------------------------------------------------------- Otto, the shopkeeper
            var otto = new NpcDefinition
            {
                id = "otto",
                displayName = "Otto",
                role = "Shopkeeper",
                homeLocation = "otto_home",
                jobLocation = "shop",
            };
            otto.schedule.AddRange(new[]
            {
                E(19, 20, "square_well", "chat", "day==2 & !flag:ash_delivered",
                    "memory:otto:saw_rowan_short:Rowan's out of wood. My old crates are doing nothing.", "rel:otto:rowan:+1"),
                E(19, 20, "smithy_front", "chat", "day==2 & flag:ash_delivered",
                    "memory:otto:saw_rowan_ash:Rowan's fitting a fine ash handle. Somebody found him good wood.", "rel:otto:rowan:+1"),
                E(7, 8, "shop_front", "sweep"),
                E(8, 17, "shop_counter", "shopkeep", null, "skill:otto.bookkeeping+=0.02"),
                E(17, 18, "shop_front", "chat"),
                E(18, 19, "square_noticeboard", "post_news"),
                E(19, 21, "square_bench2", "chat"),
                E(21, 24, "otto_home", "home_inside"),
            });
            Npcs.Add(otto);

            Goals.Add(new GoalDefinition
            {
                npcId = "rowan", id = "repair_hoe", description = "Repair Mabel's broken hoe", needTag = "wood",
                suppliedFlag = "ash_delivered", substituteFlag = "substitute_planned",
                questTitle = "Wood for the Hoe",
                questDescription = "Rowan has run out of seasoned wood and can't fit a new handle on Mabel's hoe. Bring him some good wood."
            });
            Goals.Add(new GoalDefinition { npcId = "rowan", id = "learn_repair", description = "Learn to repair tools while Master Bram is away" });
            Goals.Add(new GoalDefinition { npcId = "mabel", id = "graft_roses", description = "Graft a two-colour rose" });
            Goals.Add(new GoalDefinition { npcId = "mabel", id = "get_hoe_back", description = "Get her hoe mended" });
            Goals.Add(new GoalDefinition { npcId = "otto", id = "bridge_trade", description = "Get the city carts running again once the east bridge is fixed" });
        }

        static void BuildRules()
        {
            OvernightRules.Add(new OvernightRule("counter:smithy_wood<=0 & goal:rowan.repair_hoe==Active",
                "goal:rowan.repair_hoe=Blocked",
                "memory:rowan:out_of_wood:Used the last of the wood. I can't fit a handle without seasoned wood."));

            OvernightRules.Add(new OvernightRule("flag:ash_delivered & !flag:hoe_repaired",
                "flag:+hoe_repaired",
                "goal:rowan.repair_hoe=Completed",
                "goal:mabel.get_hoe_back=Completed",
                "skill:rowan.tool_repair+=0.5",
                "memory:rowan:hoe_done:Finished Mabel's hoe with the ash offcuts. Best handle I've made.",
                "news:rowan:Rowan has mended Mabel's hoe with seasoned ash from the square."));

            OvernightRules.Add(new OvernightRule("skill:mabel.grafting>=1 & !flag:grafting_learned",
                "flag:+grafting_learned",
                "counter:garden_roses=3",
                "goal:mabel.graft_roses=Completed",
                "memory:mabel:learned_grafting:My grafted roses took! Pink on white, on one stem.",
                "news:mabel:Mabel's grafted roses have bloomed: two colours on one bush."));

            MainQuests.Add(new MainQuestDefinition
            {
                id = "main_east_bridge",
                title = "Mend the East Bridge",
                summary = "The spring flood washed out the east bridge. Reopening it is a main quest in the full game.",
                visibleCondition = "flag:heard_bridge_news | flag:inspected_bridge"
            });
        }

        /// <summary>Fresh Day 1 state.</summary>
        public static WorldState CreateNewWorld()
        {
            var w = new WorldState { day = 1, minute = GameClock.DayStartMinute, coins = 0 };

            var rowan = new NpcState { id = "rowan" };
            rowan.AddSkill("tool_repair", 0.5f);
            rowan.AddSkill("smithing", 1f);
            rowan.AddRelationship("mabel", 10);
            rowan.AddRelationship("otto", 15);
            rowan.AddRelationship(PlayerId, 0);
            rowan.memories.Add(new MemoryEntry { day = 1, minute = 0, tag = "master_away", text = "Master Bram left for the city fair. The forge is mine for the week." });
            w.npcs.Add(rowan);

            var mabel = new NpcState { id = "mabel" };
            mabel.AddSkill("gardening", 3f);
            mabel.AddSkill("grafting", 0f);
            mabel.AddRelationship("rowan", 12);
            mabel.AddRelationship("otto", 20);
            mabel.AddRelationship(PlayerId, 0);
            mabel.memories.Add(new MemoryEntry { day = 1, minute = 0, tag = "hoe_broke", text = "My old hoe snapped at the neck. Rowan promised to mend it." });
            w.npcs.Add(mabel);

            var otto = new NpcState { id = "otto" };
            otto.AddSkill("bookkeeping", 2f);
            otto.AddSkill("gossip", 3f);
            otto.AddRelationship("rowan", 15);
            otto.AddRelationship("mabel", 20);
            otto.AddRelationship(PlayerId, 0);
            otto.memories.Add(new MemoryEntry { day = 1, minute = 0, tag = "bridge_out", text = "No carts from the city since the bridge washed out." });
            w.npcs.Add(otto);

            foreach (var g in Goals)
            {
                var npc = w.GetNpc(g.npcId);
                npc?.goals.Add(new GoalState { id = g.id, description = g.description, status = GoalStatus.Active, needTag = g.needTag });
            }

            w.SetCounter("smithy_wood", 8);
            w.SetCounter("smithy_slats", 0);
            w.SetCounter("otto_crates", 4);
            w.SetCounter("garden_roses", 0);
            w.Log("New game started.");
            return w;
        }

        // ------------------------------------------------------------------ lookups

        public static NpcDefinition GetNpc(string id)
        {
            foreach (var n in Npcs) if (n.id == id) return n;
            return null;
        }

        public static GoalDefinition GetGoal(string npcId, string goalId)
        {
            foreach (var g in Goals) if (g.npcId == npcId && g.id == goalId) return g;
            return null;
        }

        public static LocationDefinition GetLocation(string id)
        {
            foreach (var l in Locations) if (l.id == id) return l;
            return null;
        }

        public static ItemDefinition GetItem(string id)
        {
            foreach (var i in Items) if (i.id == id) return i;
            return null;
        }

        public static PickupDefinition GetPickup(string id)
        {
            foreach (var p in Pickups) if (p.id == id) return p;
            return null;
        }

        public static ItemDefinition FindItemWithTag(string tag)
        {
            foreach (var i in Items)
                foreach (var t in i.tags)
                    if (t == tag) return i;
            return null;
        }

        public static PickupDefinition FindPickupForItem(string itemId)
        {
            foreach (var p in Pickups) if (p.itemId == itemId) return p;
            return null;
        }

        public static bool IsNpc(string id) => GetNpc(id) != null;
        public static bool IsNpcOrPlayer(string id) => id == PlayerId || IsNpc(id);
        public static bool IsLocation(string id) => GetLocation(id) != null;
        public static bool IsItem(string id) => GetItem(id) != null;
        public static bool IsSkill(string id) => Skills.Contains(id);
        public static bool IsCounter(string id) => Counters.Contains(id);
        public static bool IsGoal(string npcId, string goalId) => GetGoal(npcId, goalId) != null;
        public static bool IsValidFlagKey(string key) => !string.IsNullOrEmpty(key) && FlagKeyPattern.IsMatch(key);

        public static string NpcName(string id)
        {
            if (id == PlayerId) return "you";
            var n = GetNpc(id);
            return n != null ? n.displayName : id;
        }

        public static string LocationName(string id)
        {
            var l = GetLocation(id);
            return l != null ? l.displayName : id;
        }

        public static string ItemName(string id)
        {
            var i = GetItem(id);
            return i != null ? i.displayName : id;
        }
    }
}
