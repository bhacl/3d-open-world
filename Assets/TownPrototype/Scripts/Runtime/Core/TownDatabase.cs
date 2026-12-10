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
        /// <summary>Effects applied by the simulation for every full hour spent on this entry (skills, resources, memories, diary).</summary>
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
        /// <summary>Role at the start of the game. LifeSimulation.RoleOf gives the current one (Rowan becomes the smith).</summary>
        public string role;
        public string homeLocation;
        public string jobLocation;
        /// <summary>Handcrafted story schedule. Used up to and including this day; afterwards Routines take over.</summary>
        public int handcraftedUntilDay = GameClock.PrototypeDays;
        public List<ScheduleEntry> schedule = new List<ScheduleEntry>();
        /// <summary>Born during the game (registered from WorldState.residents).</summary>
        public bool dynamic;
    }

    /// <summary>Who a static resident is at the start: age, life expectancy, temperament, household and work.</summary>
    public sealed class LifeProfile
    {
        public string npcId;
        public int ageAtStart;
        /// <summary>Days into the life-year at Day 1 (spreads birthdays out).</summary>
        public int birthdayOffset;
        public int lifespan;
        public float openness;
        public bool wantsChildren;
        public int maxChildren;
        public string[] interests;
        public string hairColor;
        public string outfitColor;
        public string home;
        public string business;
        public string apprenticeAt;
        public int awayUntilDay;
        /// <summary>Takes lunch at the inn (Wren, Bram).</summary>
        public bool lunchAtInn;
        /// <summary>Takes supper at the inn (Wren, Otto).</summary>
        public bool supperAtInn;
    }

    /// <summary>A household's home. Its id is the location the residents sleep at (home_inside).</summary>
    public sealed class HomeDefinition
    {
        public string id;
        public string displayName;
        public int capacity;
        /// <summary>Living quarters that belong to a business (the rooms above the inn).</summary>
        public string businessId;
        public HomeDefinition(string id, string displayName, int capacity, string businessId = null)
        { this.id = id; this.displayName = displayName; this.capacity = capacity; this.businessId = businessId; }
    }

    /// <summary>A trade that can be learned and passed on. workLocation is where the owner works (it has a WorkTarget).</summary>
    public sealed class BusinessDefinition
    {
        public string id;
        public string displayName;
        public string skill;
        public string workLocation;
        public string frontLocation;
        public string workActivity;
        /// <summary>Where and how an apprentice works while the owner is there.</summary>
        public string apprenticeLocation;
        public string apprenticeActivity;
        public string ownerTitle;
        public string apprenticeTitle;
        /// <summary>Passed to an apprentice or heir. The ranger's post isn't: the town appoints a new ranger.</summary>
        public bool inheritable = true;
    }

    public sealed class GoalDefinition
    {
        public string npcId;
        public string id;
        public string description;
        public string needTag;
        /// <summary>Flag set when the player supplies what the goal needs (used by generated quests).</summary>
        public string suppliedFlag;
        /// <summary>Flag set when the resident falls back on a substitute instead.</summary>
        public string substituteFlag;
        public string questTitle;
        public string questDescription;
        /// <summary>Starts Dormant: a life event wakes it up (LifeSimulation).</summary>
        public bool dormant;
        /// <summary>Extra days the player has to help (0 = until tonight).</summary>
        public int deadlineDays;
    }

    public sealed class LocationDefinition
    {
        public string id;
        public string displayName;
        /// <summary>People in the same area at the same hour spend time together (LifeSimulation.OnHour).</summary>
        public string area;
        public LocationDefinition(string id, string displayName, string area = null) { this.id = id; this.displayName = displayName; this.area = area ?? id; }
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
        /// <summary>Only there while this holds (empty = always).</summary>
        public string availableWhen;
    }

    /// <summary>
    /// What a resident falls back on when nobody brings what they need: a neighbour's spare material,
    /// or (selfSubstitute) something of their own. Texts may use {giver} {helper} {item} {need}.
    /// </summary>
    public sealed class SubstituteSource
    {
        public string needTag;
        public string ownerNpcId;
        public string counterKey;
        public string itemId;
        public int minRelationship;
        public bool selfSubstitute;
        public string giverMemory;
        public string helperMemory;
        public string news;
        public string diary;
        public string questNote;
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
        public static readonly List<LifeProfile> Profiles = new List<LifeProfile>();
        public static readonly List<HomeDefinition> Homes = new List<HomeDefinition>();
        public static readonly List<BusinessDefinition> Businesses = new List<BusinessDefinition>();

        /// <summary>Flags only the game's own rules may set. Suggestions (AI or templates) can never set these.</summary>
        public static readonly HashSet<string> GameOwnedFlags = new HashSet<string>
        {
            "hoe_repaired", "hoe_with_mabel", "grafting_learned", "smithy_has_slats", "ash_taken",
            "grafts_partial", "roses_gifted", "raffia_taken",
            "roof_leaking", "roof_fixed", "roof_patched", "bram_hammer_lost", "bram_hammer_on_wall",
            "shingles_taken", "wildflowers_taken", "baby_supplies_taken", "bram_hammer_taken", "baby_supplies_ready",
            "main_met_town", "east_bridge_repaired", "explored_east_valley",
            "herb_shortage_active", "herb_shortage_helped", "herb_shortage_self_solved", "ridge_herbs_taken", "wedding_guests_notified"
        };

        static readonly Regex FlagKeyPattern = new Regex("^[a-z0-9_]{2,40}$");

        static TownDatabase()
        {
            BuildLocations();
            BuildItems();
            BuildNpcs();
            BuildRules();
            BuildLife();
        }

        static ScheduleEntry E(int from, int to, string location, string activity, string condition = null, params string[] effects)
            => new ScheduleEntry(from, to, location, activity, condition, effects);

        static void BuildLocations()
        {
            void L(string id, string name, string area = null) => Locations.Add(new LocationDefinition(id, name, area));
            L("player_home", "your cottage");
            L("rowan_home", "Rowan's cottage");
            L("mabel_home", "Mabel's cottage");
            L("otto_home", "Otto's house");
            L("smithy", "the smithy", "smithy");
            L("smithy_front", "the smithy yard", "smithy");
            L("smithy_anvil", "the anvil", "smithy");
            L("smithy_bench", "the smithy workbench", "smithy");
            L("smithy_woodpile", "the smithy woodpile", "smithy");
            L("shop", "Otto's General Goods", "shop");
            L("shop_front", "the shop front", "shop");
            L("shop_counter", "the shop counter", "shop");
            L("garden", "Mabel's garden", "garden");
            L("garden_beds", "the vegetable beds", "garden");
            L("garden_roses", "the rose bed", "garden");
            L("garden_gate", "the garden gate", "garden");
            L("garden_bench", "the garden bench", "garden");
            L("square", "the town square", "square");
            L("square_bench", "the square benches", "square");
            L("square_bench2", "the bench under the lanterns", "lantern_bench");
            L("square_well", "the well", "square");
            L("square_noticeboard", "the notice board", "square");
            L("square_stage", "the festival stage", "square");
            L("square_market", "the market stalls", "square");
            L("memorial", "the memorial garden", "square");
            L("east_bridge", "the east bridge", "bridge");
            L("hay_cart", "the hay cart by Rowan's cottage");
            // The inn, the ranger and the old smith (the family story).
            L("inn_front", "the Antler & Hearth", "inn");
            L("inn_counter", "the inn's serving hatch", "inn");
            L("inn_table", "the inn tables", "inn");
            L("inn_ladder", "the inn roof", "inn");
            L("inn_woodshed", "the inn woodshed", "inn");
            L("inn_rooms", "the rooms above the inn");
            L("wren_cabin", "Wren's cabin by the west woods");
            L("ranger_post", "the west trail", "west_trail");
            L("west_woods", "the west woods", "west_woods");
            L("bram_home", "Master Bram's house");
            // Expanded town & open-world regions.
            L("clara_home", "Clara's herb cottage");
            L("clara_stall", "the herb drying rack", "apothecary");
            L("theo_home", "Theo's woodshop");
            L("theo_yard", "the woodshop yard", "carpentry");
            L("west_wilds", "the West Wilds", "west_wilds");
            L("north_ridge", "the sunlit northwest ridge", "north_ridge");
            L("east_valley", "East Valley", "east_valley");
            L("east_ruins", "the Ancient Stones", "east_ruins");
        }

        static void BuildItems()
        {
            Items.Add(new ItemDefinition("ash_wood", "seasoned ash offcuts", "wood"));
            Items.Add(new ItemDefinition("crate_slats", "old crate slats", "substitute_wood"));
            Items.Add(new ItemDefinition("hoe", "Mabel's hoe", "tool"));
            Items.Add(new ItemDefinition("raffia", "raffia twine", "binding"));
            Items.Add(new ItemDefinition("wool", "knitting wool", "substitute_binding"));
            Items.Add(new ItemDefinition("shingles", "cedar shingles", "shingles"));
            Items.Add(new ItemDefinition("spare_planks", "spare planks", "substitute_shingles"));
            Items.Add(new ItemDefinition("wildflowers", "wildflowers", "flowers"));
            Items.Add(new ItemDefinition("garden_flowers", "garden flowers", "substitute_flowers"));
            Items.Add(new ItemDefinition("baby_supplies", "a crate of baby things", "baby_things"));
            Items.Add(new ItemDefinition("shop_stock", "nappies and a rattle from the shop", "substitute_baby_things"));
            Items.Add(new ItemDefinition("bram_hammer", "Master Bram's old hammer", "keepsake"));
            Items.Add(new ItemDefinition("ridge_herbs", "sunlit ridge herbs", "ridge_herb"));
            Items.Add(new ItemDefinition("garden_mint", "dried garden mint", "substitute_ridge_herb"));
            // Gathering & monster drops
            Items.Add(new ItemDefinition("timber", "pine timber", "material", "gather"));
            Items.Add(new ItemDefinition("iron_ore", "iron ore", "material", "gather"));
            Items.Add(new ItemDefinition("wild_herb", "wild herb", "material", "herb", "gather"));
            Items.Add(new ItemDefinition("forest_berry", "forest berries", "food", "gather"));
            Items.Add(new ItemDefinition("slime_gel", "slime gel", "material", "monster_drop"));
            Items.Add(new ItemDefinition("boar_hide", "boar hide", "material", "monster_drop"));
            Items.Add(new ItemDefinition("stone_core", "ancient stone core", "material", "monster_drop"));
            // Farming seeds & crops
            Items.Add(new ItemDefinition("turnip_seed", "turnip seeds", "seed"));
            Items.Add(new ItemDefinition("berry_seed", "strawberry seeds", "seed"));
            Items.Add(new ItemDefinition("moonflower_seed", "moonflower seeds", "seed"));
            Items.Add(new ItemDefinition("turnip", "fresh turnip", "crop", "food"));
            Items.Add(new ItemDefinition("strawberry", "sweet strawberry", "crop", "food", "gift"));
            Items.Add(new ItemDefinition("moonflower", "moonflower", "crop", "gift"));
            // Food, potions, crafted materials & weapons
            Items.Add(new ItemDefinition("hearty_stew", "hearty stew", "food"));
            Items.Add(new ItemDefinition("apple_pie", "Hugo's apple pie", "food", "gift"));
            Items.Add(new ItemDefinition("healing_salve", "herbal salve", "potion"));
            Items.Add(new ItemDefinition("berry_tea", "warm berry tea", "food", "gift"));
            Items.Add(new ItemDefinition("wood_plank", "crafted planks", "crafted", "material"));
            Items.Add(new ItemDefinition("iron_nails", "forged iron nails", "crafted", "material"));
            Items.Add(new ItemDefinition("bridge_kit", "bridge repair kit", "crafted", "main_quest"));
            Items.Add(new ItemDefinition("flower_bouquet", "handmade bouquet", "crafted", "gift"));
            Items.Add(new ItemDefinition("wood_sword", "wooden practice sword", "weapon"));
            Items.Add(new ItemDefinition("iron_sword", "forged iron sword", "weapon"));

            Pickups.Add(new PickupDefinition
            {
                id = "pickup_ash_offcuts",
                itemId = "ash_wood",
                locationId = "square_stage",
                takenFlag = "ash_taken",
                promptText = "Pick up seasoned ash offcuts"
            });
            Pickups.Add(new PickupDefinition
            {
                id = "pickup_shingles",
                itemId = "shingles",
                locationId = "square_stage",
                takenFlag = "shingles_taken",
                promptText = "Take the bundle of cedar shingles",
                availableWhen = "flag:roof_leaking"
            });
            Pickups.Add(new PickupDefinition
            {
                id = "pickup_wildflowers",
                itemId = "wildflowers",
                locationId = "ranger_post",
                takenFlag = "wildflowers_taken",
                promptText = "Pick an armful of wildflowers",
                availableWhen = "goal:hugo.wedding_flowers==Blocked"
            });
            Pickups.Add(new PickupDefinition
            {
                id = "pickup_baby_supplies",
                itemId = "baby_supplies",
                locationId = "shop_front",
                takenFlag = "baby_supplies_taken",
                promptText = "Pick up the crate of baby things Otto set aside",
                availableWhen = "flag:baby_supplies_ready"
            });
            Pickups.Add(new PickupDefinition
            {
                id = "pickup_bram_hammer",
                itemId = "bram_hammer",
                locationId = "inn_woodshed",
                takenFlag = "bram_hammer_taken",
                promptText = "Pick up the old hammer by the woodshed",
                availableWhen = "flag:bram_hammer_lost"
            });
            Pickups.Add(new PickupDefinition
            {
                id = "pickup_raffia",
                itemId = "raffia",
                locationId = "hay_cart",
                takenFlag = "raffia_taken",
                promptText = "Take the bundle of raffia twine"
            });
            Pickups.Add(new PickupDefinition
            {
                id = "pickup_ridge_herbs",
                itemId = "ridge_herbs",
                locationId = "north_ridge",
                takenFlag = "ridge_herbs_taken",
                promptText = "Gather sunlit ridge herbs",
                availableWhen = "flag:herb_shortage_active"
            });

            // Rowan: Otto's old crates.
            SubstituteSources.Add(new SubstituteSource
            {
                needTag = "wood",
                ownerNpcId = "otto",
                counterKey = "otto_crates",
                itemId = "crate_slats",
                minRelationship = 10,
                giverMemory = "{helper} is letting me have his {item}. Not {need}, but it will have to do.",
                helperMemory = "Promised {giver} my {item}.",
                news = "{helper} is giving {giver} his {item}. The work goes on, slowly.",
                diary = "Agreed to use {helper}'s {item} instead of {need}.",
                questNote = "{giver} made do with {helper}'s {item}. The work goes on, more slowly."
            });

            // Mabel: her own knitting wool. It stretches when damp, so most grafts will slip.
            SubstituteSources.Add(new SubstituteSource
            {
                needTag = "binding",
                ownerNpcId = "mabel",
                counterKey = "mabel_wool",
                itemId = "wool",
                selfSubstitute = true,
                giverMemory = "Bound the grafts with {item} last night. It stretches when it's damp, but it'll have to do.",
                news = "{giver} has bound her rose grafts with {item}. Not ideal, she says.",
                diary = "Bound her grafts with {item} instead of {need}.",
                questNote = "{giver} bound her grafts with {item} instead. Wool stretches when it's damp."
            });

            // Wren's spare planks: how the inn roof gets patched if nobody brings shingles (and how she and Hugo get talking).
            SubstituteSources.Add(new SubstituteSource
            {
                needTag = "shingles",
                ownerNpcId = "wren",
                counterKey = "wren_planks",
                itemId = "spare_planks",
                minRelationship = 10,
                giverMemory = "{helper} brought her {item} and helped me patch the roof. Not {need}, but it's dry inside.",
                helperMemory = "Helped {giver} patch the inn roof with my {item}.",
                news = "{helper} and {giver} patched the inn roof together with {helper}'s {item}.",
                diary = "Patched the roof with {helper}'s {item}.",
                questNote = "{helper} brought her {item} and helped {giver} patch the roof. It's dry, if not pretty."
            });
            SubstituteSources.Add(new SubstituteSource
            {
                needTag = "flowers",
                ownerNpcId = "mabel",
                counterKey = "mabel_flowers",
                itemId = "garden_flowers",
                minRelationship = 10,
                giverMemory = "{helper} cut {item} for the wedding. Lovely, if a little tidy.",
                helperMemory = "Cut {item} for {giver}'s wedding.",
                news = "{helper} is giving {item} for the wedding.",
                diary = "Arranged {helper}'s {item} for the wedding.",
                questNote = "{helper} gave {item} for the wedding instead."
            });
            SubstituteSources.Add(new SubstituteSource
            {
                needTag = "baby_things",
                ownerNpcId = "otto",
                counterKey = "otto_stock",
                itemId = "shop_stock",
                minRelationship = 10,
                giverMemory = "{helper} sent round {item}. Bless the old goat.",
                helperMemory = "Sent {giver} {item} for the baby.",
                news = "{helper} has sent {item} to the inn for the new baby.",
                diary = "Got {item} from {helper}.",
                questNote = "{helper} sent {item} round himself."
            });
            SubstituteSources.Add(new SubstituteSource
            {
                needTag = "ridge_herb",
                ownerNpcId = "mabel",
                counterKey = "mabel_flowers",
                itemId = "garden_mint",
                minRelationship = 10,
                giverMemory = "{helper} shared {item} so my herb stall could stay open through the shortage.",
                helperMemory = "Shared {item} with {giver} during the herb shortage.",
                news = "{giver} blended a substitute herbal tea using {helper}'s {item}.",
                diary = "Used {helper}'s {item} to tide the herb stall over.",
                questNote = "{giver} brewed a substitute herbal blend using {helper}'s {item}."
            });

            foreach (var c in new[] { "smithy_wood", "smithy_slats", "otto_crates", "garden_roses", "mabel_twine", "mabel_wool",
                                      "wren_planks", "mabel_flowers", "otto_stock" }) Counters.Add(c);
            foreach (var s in new[] { "tool_repair", "smithing", "gardening", "grafting", "bookkeeping", "gossip",
                                      "cooking", "tracking", "letters", "herbalism", "woodcraft" }) Skills.Add(s);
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
                E(7, 11, "smithy_front", "show_hoe", "day==3 & flag:hoe_repaired", "diary:rowan:Showed off the repaired hoe outside the smithy."),
                E(11, 12, "garden_gate", "deliver_hoe", "day==3 & flag:hoe_repaired & !flag:hoe_with_mabel",
                    "flag:+hoe_with_mabel", "rel:mabel:rowan:+5",
                    "memory:mabel:got_hoe_back:Rowan brought my hoe back with a beautiful ash handle.",
                    "memory:rowan:delivered_hoe:Delivered Mabel's hoe. She said 'about time', which is high praise.",
                    "news:mabel:Mabel has her hoe back, good as new.",
                    "diary:rowan:Delivered the mended hoe to Mabel."),
                E(11, 12, "garden_gate", "chat", "day==3 & flag:hoe_repaired"),
                E(12, 13, "square_bench", "lunch", "day==3 & flag:hoe_repaired"),
                E(13, 18, "smithy_anvil", "practice_repair", "day==3 & flag:hoe_repaired", "skill:rowan.tool_repair+=0.25"),
                E(18, 21, "square_well", "chat", "day==3 & flag:hoe_repaired"),

                // Day 3, nobody brought wood: Otto's crate slats, slow and delayed.
                E(7, 8, "shop_front", "collect_slats", "day==3 & flag:substitute_planned & !flag:smithy_has_slats",
                    "counter:otto_crates-=3", "counter:smithy_slats+=3", "flag:+smithy_has_slats",
                    "memory:rowan:carried_slats:Carried Otto's crate slats to the smithy.",
                    "diary:rowan:Carried Otto's old crate slats to the smithy."),
                E(7, 21, "smithy_bench", "work_bench", "day==3 & flag:substitute_planned", "skill:rowan.tool_repair+=0.15",
                    "diary:rowan:Glued crate slats into a makeshift handle. Slow going."),

                // Day 2, the player brought ash: fits the handle for the rest of the day.
                E(7, 21, "smithy_anvil", "fit_handle", "day==2 & flag:ash_delivered", "skill:rowan.tool_repair+=0.3",
                    "diary:rowan:Fitted a seasoned ash handle to Mabel's hoe."),

                // Day 2, out of wood.
                E(7, 9, "smithy_woodpile", "idle_worried", "day==2"),
                E(9, 12, "smithy_bench", "work_bench", "day==2", "skill:rowan.tool_repair+=0.1", "diary:rowan:Out of wood, so he filed the hoe head instead."),
                E(12, 13, "square_bench", "lunch", "day==2"),
                E(13, 17, "smithy_bench", "work_bench", "day==2", "skill:rowan.tool_repair+=0.1"),
                E(17, 19, "smithy_front", "idle_worried", "day==2"),
                E(19, 21, "square_well", "chat", "day==2"),

                // Default (Day 1): practice burns through the wood stock.
                E(7, 8, "smithy_front", "sweep"),
                E(8, 12, "smithy_anvil", "practice_repair", "counter:smithy_wood>=1", "counter:smithy_wood-=1", "skill:rowan.tool_repair+=0.25",
                    "routine:rowan:Practised tool repair at the anvil."),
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
                // Day 3, the raffia-bound grafts took: tends the roses, takes the first blooms to Otto.
                E(7, 9, "garden_roses", "tend_roses", "day==3 & flag:grafting_learned", "routine:mabel:Admired her first grafted roses."),
                E(9, 10, "shop_front", "deliver_roses", "day==3 & flag:grafting_learned & !flag:roses_gifted",
                    "flag:+roses_gifted", "rel:otto:mabel:+3", "rel:mabel:otto:+2",
                    "memory:otto:got_roses:Mabel brought me her grafted roses, pink on white. They're on my counter.",
                    "news:otto:Pink-and-white grafted roses on Otto's counter, courtesy of Mabel.",
                    "diary:mabel:Took the first grafted roses to Otto's counter."),
                E(9, 10, "shop_front", "chat", "day==3 & flag:grafting_learned"),

                // Day 3, the wool-bound grafts mostly slipped: redoes them and asks Otto to order twine.
                E(7, 12, "garden_roses", "regraft", "day==3 & flag:grafts_partial", "skill:mabel.grafting+=0.1",
                    "diary:mabel:Re-cut two failed grafts and bound them with wool again."),
                E(17, 18, "shop_front", "order_twine", "day==3 & flag:grafts_partial",
                    "memory:otto:twine_order:Mabel asked me to order grafting twine from the city. Not while the bridge is out.",
                    "news:otto:Wanted: grafting twine. Ask at Otto's (once the city carts run again).",
                    "diary:otto:Wrote 'grafting twine' in the order book, for when the bridge reopens."),

                // Afternoons with the repaired hoe (Wood for the Hoe).
                E(12, 17, "garden_beds", "garden_work_hoe", "flag:hoe_with_mabel", "skill:mabel.gardening+=0.1"),
                E(13, 17, "garden_roses", "regraft", "day==3 & flag:grafts_partial", "skill:mabel.grafting+=0.1"),
                E(13, 17, "garden_roses", "tend_roses", "day==3 & flag:grafting_learned", "skill:mabel.grafting+=0.05"),

                // Day 2, raffia delivered: binds her grafts for the rest of the working day.
                E(7, 18, "garden_roses", "graft", "day==2 & flag:twine_delivered", "skill:mabel.grafting+=0.15",
                    "diary:mabel:Bound her rose grafts with fresh raffia."),

                // Day 2, out of twine: worries over the cuts, asks Otto, gets on with the vegetables.
                E(7, 9, "garden_roses", "idle_worried", "day==2"),
                E(9, 10, "shop_front", "ask_otto", "day==2",
                    "memory:otto:mabel_asked_twine:Mabel asked for grafting twine. I'm clean out until the carts run.",
                    "rel:mabel:otto:+1",
                    "diary:mabel:Asked Otto for grafting twine. He had none.",
                    "diary:otto:Had no grafting twine for Mabel. Nothing comes until the bridge reopens."),
                E(10, 13, "garden_beds", "garden_work", "day==2", "skill:mabel.gardening+=0.05"),
                E(13, 17, "garden_beds", "water", "day==2", "skill:mabel.gardening+=0.05"),

                // Default (Day 1): practice cuts use up the raffia; evenings with the grafting book.
                E(7, 10, "garden_beds", "water", null, "skill:mabel.gardening+=0.05"),
                E(10, 12, "garden_beds", "garden_work", null, "skill:mabel.gardening+=0.05"),
                E(12, 13, "garden_bench", "lunch"),
                E(13, 17, "garden_roses", "graft_practice", "counter:mabel_twine>=1",
                    "counter:mabel_twine-=1", "skill:mabel.grafting+=0.1", "routine:mabel:Practised grafting cuts on the rose bed."),
                E(13, 17, "garden_roses", "tend_roses"),
                E(17, 18, "shop_front", "chat", null,
                    "memory:otto:heard_grafting:Mabel says her rose grafts might finally take.",
                    "rel:mabel:otto:+1", "rel:otto:mabel:+1"),
                E(18, 21, "garden_bench", "study", null, "skill:mabel.grafting+=0.15", "routine:mabel:Studied her grafting book by lamplight."),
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
                    "memory:otto:saw_rowan_short:Rowan's out of wood. My old crates are doing nothing.", "rel:otto:rowan:+1",
                    "diary:otto:Checked on Rowan at the well. The lad's out of wood."),
                E(19, 20, "smithy_front", "chat", "day==2 & flag:ash_delivered",
                    "memory:otto:saw_rowan_ash:Rowan's fitting a fine ash handle. Somebody found him good wood.", "rel:otto:rowan:+1",
                    "diary:otto:Watched Rowan fit a fine ash handle at the smithy."),
                // Steps out to meet Mabel when she comes by.
                E(9, 10, "shop_front", "chat", "day==2"),
                E(9, 10, "shop_front", "chat", "day==3 & flag:grafting_learned"),
                E(7, 8, "shop_front", "sweep"),
                E(8, 17, "shop_counter", "ledger", null, "skill:otto.bookkeeping+=0.02", "routine:otto:Kept the shop ledger."),
                E(17, 18, "shop_front", "chat"),
                E(18, 19, "square_noticeboard", "post_news", null, "routine:otto:Pinned the day's news to the notice board."),
                E(19, 21, "square_bench2", "chat"),
                E(21, 24, "otto_home", "home_inside"),
            });
            Npcs.Add(otto);

            // ---------------------------------------------------------------- The family story: these three live by
            // their routines from Day 1 (Routines.cs); what happens to them comes from LifeSimulation.
            Npcs.Add(new NpcDefinition
            {
                id = "wren", displayName = "Wren", role = "Forest ranger",
                homeLocation = "wren_cabin", jobLocation = "ranger_post", handcraftedUntilDay = 0,
            });
            Npcs.Add(new NpcDefinition
            {
                id = "hugo", displayName = "Hugo", role = "Innkeeper",
                homeLocation = "inn_rooms", jobLocation = "inn_counter", handcraftedUntilDay = 0,
            });
            Npcs.Add(new NpcDefinition
            {
                id = "bram", displayName = "Master Bram", role = "Blacksmith",
                homeLocation = "bram_home", jobLocation = "smithy_anvil", handcraftedUntilDay = 0,
            });
            // Additional young single residents so the town can organically grow multiple families.
            Npcs.Add(new NpcDefinition
            {
                id = "clara", displayName = "Clara", role = "Herbalist",
                homeLocation = "clara_home", jobLocation = "clara_stall", handcraftedUntilDay = 0,
            });
            Npcs.Add(new NpcDefinition
            {
                id = "theo", displayName = "Theo", role = "Woodworker",
                homeLocation = "theo_home", jobLocation = "theo_yard", handcraftedUntilDay = 0,
            });

            Goals.Add(new GoalDefinition
            {
                npcId = "rowan", id = "repair_hoe", description = "Repair Mabel's broken hoe", needTag = "wood",
                suppliedFlag = "ash_delivered", substituteFlag = "substitute_planned",
                questTitle = "Wood for the Hoe",
                questDescription = "Rowan has run out of seasoned wood and can't fit a new handle on Mabel's hoe. Bring him some good wood."
            });
            Goals.Add(new GoalDefinition { npcId = "rowan", id = "learn_repair", description = "Learn to repair tools while Master Bram is away" });
            Goals.Add(new GoalDefinition
            {
                npcId = "mabel", id = "graft_roses", description = "Graft a two-colour rose", needTag = "binding",
                suppliedFlag = "twine_delivered", substituteFlag = "twine_substitute",
                questTitle = "Twine for the Grafts",
                questDescription = "Mabel used her last raffia on practice cuts. Her real rose grafts must be bound today or they'll dry out. Find her some binding twine."
            });
            Goals.Add(new GoalDefinition { npcId = "mabel", id = "get_hoe_back", description = "Get her hoe mended" });
            Goals.Add(new GoalDefinition { npcId = "otto", id = "bridge_trade", description = "Get the city carts running again once the east bridge is fixed" });

            // Life goals: dormant until something happens in town (LifeSimulation wakes them up and the local rules
            // turn the blocked goal into a request, exactly like Rowan's wood).
            Goals.Add(new GoalDefinition
            {
                npcId = "hugo", id = "fix_roof", description = "Fix the inn roof after the storm", needTag = "shingles", dormant = true,
                suppliedFlag = "shingles_delivered", substituteFlag = "roof_planks", deadlineDays = 0,
                questTitle = "Shingles for the Inn",
                questDescription = "Last night's storm tore a hole in the inn roof and rain is coming through into the rooms. Hugo needs cedar shingles to mend it properly."
            });
            Goals.Add(new GoalDefinition
            {
                npcId = "hugo", id = "wedding_flowers", description = "Find flowers for the wedding", needTag = "flowers", dormant = true,
                suppliedFlag = "flowers_delivered", substituteFlag = "flowers_substitute", deadlineDays = 3,
                questTitle = "Flowers for the Wedding",
                questDescription = "Hugo wants wildflowers for the wedding, the kind Wren walks past on the west trail every morning."
            });
            Goals.Add(new GoalDefinition
            {
                npcId = "hugo", id = "baby_supplies", description = "Get things for the new baby", needTag = "baby_things", dormant = true,
                suppliedFlag = "baby_supplies_delivered", substituteFlag = "baby_supplies_substitute", deadlineDays = 1,
                questTitle = "Things for the Baby",
                questDescription = "The baby has arrived and the inn is short of everything. Otto has set a crate of baby things aside at the shop; Hugo can't leave the counter."
            });
            Goals.Add(new GoalDefinition
            {
                npcId = "bram", id = "hand_down_hammer", description = "Hand his old hammer down to Rowan", needTag = "keepsake", dormant = true,
                suppliedFlag = "hammer_delivered", deadlineDays = 1,
                questTitle = "The Old Smith's Hammer",
                questDescription = "Master Bram is retiring and wants to hand his favourite hammer down to Rowan, but he left it somewhere after mending the inn's door. He thinks it was by the woodshed."
            });
            Goals.Add(new GoalDefinition
            {
                npcId = "clara", id = "restock_herbs", description = "Restock herbs during the Western Wilds shortage", needTag = "ridge_herb", dormant = true,
                suppliedFlag = "ridge_herbs_delivered", substituteFlag = "herbs_substitute", deadlineDays = 2,
                questTitle = "Wild Herbs from the Ridge",
                questDescription = "A cold snap cut herb yields in the West Wilds. Gather sunlit ridge herbs from the northwest slope and bring them to Clara."
            });
        }

        static void BuildRules()
        {
            // ---- Wood for the Hoe
            OvernightRules.Add(new OvernightRule("counter:smithy_wood<=0 & goal:rowan.repair_hoe==Active",
                "goal:rowan.repair_hoe=Blocked",
                "memory:rowan:out_of_wood:Used the last of the wood. I can't fit a handle without seasoned wood.",
                "diary:rowan:Used the last of the smithy's wood on practice.",
                "news:otto:The smithy's woodpile is empty. Rowan's repairs are stuck."));

            OvernightRules.Add(new OvernightRule("flag:ash_delivered & !flag:hoe_repaired",
                "flag:+hoe_repaired",
                "goal:rowan.repair_hoe=Completed",
                "goal:mabel.get_hoe_back=Completed",
                "skill:rowan.tool_repair+=0.5",
                "memory:rowan:hoe_done:Finished Mabel's hoe with the ash offcuts. Best handle I've made.",
                "news:rowan:Rowan has mended Mabel's hoe with seasoned ash from the square.",
                "diary:rowan:Finished Mabel's hoe with the seasoned ash. Best handle yet."));

            // ---- Twine for the Grafts
            OvernightRules.Add(new OvernightRule("counter:mabel_twine<=0 & goal:mabel.graft_roses==Active",
                "goal:mabel.graft_roses=Blocked",
                "memory:mabel:out_of_twine:Used my last raffia on practice cuts. The real grafts need binding tomorrow.",
                "diary:mabel:Used the last of her raffia on practice grafts.",
                "news:mabel:Mabel is out of grafting twine, and her rose grafts must be bound today."));

            OvernightRules.Add(new OvernightRule("flag:twine_delivered & skill:mabel.grafting>=1 & !flag:grafting_learned",
                "flag:+grafting_learned",
                "counter:garden_roses=3",
                "goal:mabel.graft_roses=Completed",
                "memory:mabel:learned_grafting:My raffia-bound grafts took! Pink on white, on one stem.",
                "news:mabel:Mabel's grafted roses have bloomed: pink on white, on one stem.",
                "diary:mabel:Her raffia-bound grafts took overnight. All three bloomed."));

            OvernightRules.Add(new OvernightRule("flag:twine_substitute & !flag:grafting_learned & !flag:grafts_partial",
                "flag:+grafts_partial",
                "counter:garden_roses=1",
                "goal:mabel.graft_roses=InProgress",
                "memory:mabel:partial_grafts:Only one wool-bound graft took. The wool slipped on the others.",
                "news:mabel:Only one of Mabel's wool-bound rose grafts took. She's starting the others again.",
                "diary:mabel:Only one of her wool-bound grafts took; two slipped."));

            MainQuests.Add(new MainQuestDefinition
            {
                id = "main_meet_town",
                title = "Welcome to Town",
                summary = "Walk along the street and greet at least 3 residents to learn how the village works.",
                visibleCondition = "!flag:main_met_town"
            });
            MainQuests.Add(new MainQuestDefinition
            {
                id = "main_east_bridge",
                title = "Mend the East Bridge",
                summary = "Gather timber in the West Wilds, craft a Bridge Repair Kit at your cottage workbench, and repair the broken East Bridge to open the valley beyond.",
                visibleCondition = "flag:heard_bridge_news | flag:inspected_bridge | flag:main_met_town"
            });
            MainQuests.Add(new MainQuestDefinition
            {
                id = "main_explore_east",
                title = "Explore East Valley",
                summary = "The East Bridge is open! Ride your mount (M) across to mine iron ore, explore the Ancient Stones, and battle tougher wild creatures.",
                visibleCondition = "flag:east_bridge_repaired"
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

            // The family story: Wren the ranger, Hugo the innkeeper and Master Bram (away at the fair until Day 5).
            var wren = new NpcState { id = "wren" };
            wren.AddSkill("tracking", 4f);
            wren.AddSkill("cooking", 1f);
            wren.AddRelationship("hugo", 12);
            wren.AddRelationship("otto", 18);
            wren.AddRelationship("mabel", 22);
            wren.AddRelationship("rowan", 12);
            wren.AddRelationship("bram", 8);
            wren.AddRelationship(PlayerId, 0);
            wren.memories.Add(new MemoryEntry { day = 1, minute = 0, tag = "inn_regular", text = "Hugo keeps a bowl of stew back for me when I come in off the trail." });
            w.npcs.Add(wren);

            var hugo = new NpcState { id = "hugo" };
            hugo.AddSkill("cooking", 4f);
            hugo.AddSkill("bookkeeping", 1f);
            hugo.AddRelationship("wren", 15);
            hugo.AddRelationship("otto", 35);
            hugo.AddRelationship("mabel", 18);
            hugo.AddRelationship("rowan", 15);
            hugo.AddRelationship("bram", 20);
            hugo.AddRelationship(PlayerId, 0);
            hugo.memories.Add(new MemoryEntry { day = 1, minute = 0, tag = "quiet_ranger", text = "The ranger eats here twice a day and says about six words. I'd like to hear more of them." });
            w.npcs.Add(hugo);

            var bram = new NpcState { id = "bram" };
            bram.AddSkill("smithing", 9f);
            bram.AddSkill("tool_repair", 8f);
            bram.AddRelationship("rowan", 40);
            bram.AddRelationship("otto", 30);
            bram.AddRelationship("mabel", 25);
            bram.AddRelationship("hugo", 20);
            bram.AddRelationship(PlayerId, 0);
            bram.memories.Add(new MemoryEntry { day = 1, minute = 0, tag = "at_fair", text = "Off to the city fair. Rowan can mind the forge for a week." });
            w.npcs.Add(bram);

            var clara = new NpcState { id = "clara" };
            clara.AddSkill("herbalism", 3f);
            clara.AddSkill("gardening", 1.5f);
            clara.AddRelationship("mabel", 15);
            clara.AddRelationship("otto", 14);
            clara.AddRelationship("wren", 14);
            clara.AddRelationship("theo", 10);
            clara.AddRelationship("rowan", 10);
            clara.AddRelationship(PlayerId, 0);
            clara.memories.Add(new MemoryEntry { day = 1, minute = 0, tag = "herb_rack", text = "Set up my herb drying rack near the west hedge. The wild herbs are thriving this spring." });
            w.npcs.Add(clara);

            var theo = new NpcState { id = "theo" };
            theo.AddSkill("woodcraft", 3f);
            theo.AddSkill("smithing", 1f);
            theo.AddRelationship("rowan", 15);
            theo.AddRelationship("otto", 22);
            theo.AddRelationship("clara", 10);
            theo.AddRelationship("hugo", 12);
            theo.AddRelationship(PlayerId, 0);
            theo.memories.Add(new MemoryEntry { day = 1, minute = 0, tag = "woodshop", text = "Hoping the east bridge gets fixed soon so we can haul timber from the valley." });
            w.npcs.Add(theo);

            // Everyone already knows Hugo (they buy his pies) and Bram.
            rowan.AddRelationship("hugo", 15);
            rowan.AddRelationship("bram", 45);
            rowan.AddRelationship("wren", 10);
            mabel.AddRelationship("hugo", 18);
            mabel.AddRelationship("wren", 20);
            mabel.AddRelationship("bram", 25);
            mabel.AddRelationship("clara", 15);
            otto.AddRelationship("hugo", 32);
            otto.AddRelationship("wren", 15);
            otto.AddRelationship("bram", 30);

            foreach (var g in Goals)
            {
                var npc = w.GetNpc(g.npcId);
                npc?.goals.Add(new GoalState
                {
                    id = g.id, description = g.description, needTag = g.needTag,
                    status = g.dormant ? GoalStatus.Dormant : GoalStatus.Active,
                    deadlineDays = g.deadlineDays,
                });
            }

            w.SetCounter("smithy_wood", 8);
            w.SetCounter("smithy_slats", 0);
            w.SetCounter("otto_crates", 4);
            w.SetCounter("garden_roses", 0);
            w.SetCounter("mabel_twine", 4);
            w.SetCounter("mabel_wool", 2);
            w.SetCounter("wren_planks", 6);
            w.SetCounter("mabel_flowers", 8);
            w.SetCounter("otto_stock", 5);
            LifeSimulation.InitializeNewWorld(w);
            WorldDao.EnsureInitialized(w);
            w.Log("New game started.");
            return w;
        }

        // ------------------------------------------------------------------ life data

        static void BuildLife()
        {
            LifeProfile P(string id, int age, int offset, int lifespan, float openness, bool kids, int maxKids, string home, string business,
                          string hair, string outfit, params string[] interests)
            {
                var p = new LifeProfile
                {
                    npcId = id, ageAtStart = age, birthdayOffset = offset, lifespan = lifespan, openness = openness,
                    wantsChildren = kids, maxChildren = maxKids, home = home, business = business,
                    hairColor = hair, outfitColor = outfit, interests = interests,
                };
                Profiles.Add(p);
                return p;
            }
            P("rowan", 19, 12, 86, 0.5f, true, 2, "rowan_home", null, "#9A4E2A", "#2C3E66", "metalwork", "fishing").apprenticeAt = "forge";
            P("mabel", 62, 5, 91, 0.1f, false, 0, "mabel_home", "garden", "#A8988A", "#D3938A", "gardening", "books", "tea");
            P("otto", 66, 18, 88, 0.05f, false, 0, "otto_home", "shop", "#B8B3AB", "#A63D2C", "trade", "gossip", "tea", "books").supperAtInn = true;
            var wrenProfile = P("wren", 27, 20, 87, 0.6f, true, 2, "wren_cabin", "ranger", "#3B2A22", "#5E7A3A", "forest", "cooking", "stargazing");
            wrenProfile.lunchAtInn = true;
            wrenProfile.supperAtInn = true;
            P("hugo", 30, 9, 85, 0.8f, true, 2, "inn_rooms", "inn", "#6B4226", "#C77D3A", "cooking", "music", "forest");
            var bramProfile = P("bram", 69, 3, 84, 0f, false, 0, "bram_home", "forge", "#D8D4CC", "#3B4A5C", "metalwork", "fishing", "stories");
            bramProfile.awayUntilDay = 5;
            bramProfile.lunchAtInn = true;
            P("clara", 22, 14, 88, 0.55f, true, 2, "clara_home", "apothecary", "#A35224", "#34D399", "herbs", "woodcraft", "fishing");
            P("theo", 25, 22, 86, 0.52f, true, 2, "theo_home", "carpentry", "#D48035", "#60A5FA", "woodcraft", "herbs", "music");

            Homes.Add(new HomeDefinition("player_home", "your cottage", 1));
            Homes.Add(new HomeDefinition("rowan_home", "Rowan's cottage", 3));
            Homes.Add(new HomeDefinition("mabel_home", "Mabel's cottage", 3));
            Homes.Add(new HomeDefinition("otto_home", "Otto's house", 3));
            Homes.Add(new HomeDefinition("bram_home", "Master Bram's house", 2));
            Homes.Add(new HomeDefinition("inn_rooms", "the rooms above the inn", 6, "inn"));
            Homes.Add(new HomeDefinition("wren_cabin", "Wren's cabin", 2));
            Homes.Add(new HomeDefinition("clara_home", "Clara's herb cottage", 4, "apothecary"));
            Homes.Add(new HomeDefinition("theo_home", "Theo's woodshop", 4, "carpentry"));

            Businesses.Add(new BusinessDefinition
            {
                id = "forge", displayName = "the forge", skill = "smithing", workLocation = "smithy_anvil", frontLocation = "smithy_front",
                workActivity = "practice_repair", apprenticeLocation = "smithy_bench", apprenticeActivity = "work_bench",
                ownerTitle = "Blacksmith", apprenticeTitle = "Blacksmith's apprentice"
            });
            Businesses.Add(new BusinessDefinition
            {
                id = "shop", displayName = "the general store", skill = "bookkeeping", workLocation = "shop_counter", frontLocation = "shop_front",
                workActivity = "ledger", apprenticeLocation = "shop_front", apprenticeActivity = "stock_shelves",
                ownerTitle = "Shopkeeper", apprenticeTitle = "Shop apprentice"
            });
            Businesses.Add(new BusinessDefinition
            {
                id = "inn", displayName = "the Antler & Hearth", skill = "cooking", workLocation = "inn_counter", frontLocation = "inn_front",
                workActivity = "serve", apprenticeLocation = "inn_table", apprenticeActivity = "wait_tables",
                ownerTitle = "Innkeeper", apprenticeTitle = "Kitchen apprentice"
            });
            Businesses.Add(new BusinessDefinition
            {
                id = "garden", displayName = "the market garden", skill = "gardening", workLocation = "garden_beds", frontLocation = "garden_gate",
                workActivity = "garden_work", apprenticeLocation = "garden_roses", apprenticeActivity = "tend_roses",
                ownerTitle = "Gardener", apprenticeTitle = "Gardener's apprentice"
            });
            Businesses.Add(new BusinessDefinition
            {
                id = "ranger", displayName = "the ranger's post", skill = "tracking", workLocation = "ranger_post", frontLocation = "ranger_post",
                workActivity = "patrol", apprenticeLocation = "west_woods", apprenticeActivity = "patrol",
                ownerTitle = "Forest ranger", apprenticeTitle = "Ranger's apprentice", inheritable = false
            });
            Businesses.Add(new BusinessDefinition
            {
                id = "apothecary", displayName = "the herb shop", skill = "herbalism", workLocation = "clara_stall", frontLocation = "clara_stall",
                workActivity = "dry_herbs", apprenticeLocation = "clara_stall", apprenticeActivity = "dry_herbs",
                ownerTitle = "Herbalist", apprenticeTitle = "Herbalist's apprentice"
            });
            Businesses.Add(new BusinessDefinition
            {
                id = "carpentry", displayName = "the woodshop", skill = "woodcraft", workLocation = "theo_yard", frontLocation = "theo_yard",
                workActivity = "carve_wood", apprenticeLocation = "theo_yard", apprenticeActivity = "carve_wood",
                ownerTitle = "Woodworker", apprenticeTitle = "Woodworker's apprentice"
            });
        }

        public static LifeProfile GetProfile(string npcId)
        {
            foreach (var p in Profiles) if (p.npcId == npcId) return p;
            return null;
        }

        public static HomeDefinition GetHomeDefinition(string id)
        {
            foreach (var h in Homes) if (h.id == id) return h;
            return null;
        }

        public static BusinessDefinition GetBusinessDefinition(string id)
        {
            foreach (var b in Businesses) if (b.id == id) return b;
            return null;
        }

        public static bool IsHome(string id) => GetHomeDefinition(id) != null;
        public static bool IsBusiness(string id) => GetBusinessDefinition(id) != null;

        /// <summary>
        /// People born during the game are saved in WorldState.residents. This makes them known to conditions, effects,
        /// text tokens and schedules (call after creating or loading a world, and after a birth).
        /// </summary>
        public static void SyncResidents(WorldState w)
        {
            Npcs.RemoveAll(n => n.dynamic);
            if (w == null) return;
            foreach (var r in w.residents)
            {
                Npcs.Add(new NpcDefinition
                {
                    id = r.id, displayName = r.displayName, role = r.role, dynamic = true, handcraftedUntilDay = 0,
                    homeLocation = w.GetNpc(r.id)?.homeId ?? "inn_rooms",
                });
            }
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
            if (id == PlayerId) return GameLocalization.NpcName(PlayerId, "you");
            var n = GetNpc(id);
            return n != null ? GameLocalization.NpcName(n.id, n.displayName) : GameLocalization.NpcName(id, id);
        }

        public static string LocationName(string id)
        {
            var l = GetLocation(id);
            return l != null ? GameLocalization.LocationName(l.id, l.displayName) : id;
        }

        public static string ItemName(string id)
        {
            var i = GetItem(id);
            return i != null ? GameLocalization.ItemName(i.id, i.displayName) : id;
        }
    }
}
