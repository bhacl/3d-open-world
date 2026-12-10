using System;
using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    public enum ItemCategory { Quest, Material, Seed, Crop, Food, Crafted, Weapon }

    public sealed class ItemEconomyInfo
    {
        public string itemId;
        public ItemCategory category;
        public int buyPrice;
        public int sellPrice;
        public int healHp;
        public float healStamina;
        public int giftBonus;
        public int weaponDamage;
        public bool sellable = true;
    }

    public sealed class ShopOffer
    {
        public string vendorId;
        public string itemId;
        public int price;
        public string unlockCondition;
    }

    public sealed class RecipeIngredient
    {
        public string itemId;
        public int count;
        public RecipeIngredient(string itemId, int count) { this.itemId = itemId; this.count = count; }
    }

    public sealed class CraftingRecipe
    {
        public string id;
        public string outputItemId;
        public int outputCount = 1;
        public RecipeIngredient[] ingredients;
        public string descEn;
        public string descZh;
    }

    public sealed class CropDefinition
    {
        public string seedItemId;
        public string cropItemId;
        public int growDays;
        public int yieldCount;
    }

    /// <summary>
    /// Pure C# rules for shops, crafting, farming, gifting, consumables and the main quest (Meet Town -> Mend East Bridge).
    /// All state mutations stay inside WorldState so everything is deterministic and survives Save/Load.
    /// </summary>
    public static class TownEconomy
    {
        public static readonly Dictionary<string, ItemEconomyInfo> Info = new Dictionary<string, ItemEconomyInfo>();
        public static readonly List<ShopOffer> ShopOffers = new List<ShopOffer>();
        public static readonly List<CraftingRecipe> Recipes = new List<CraftingRecipe>();
        public static readonly List<CropDefinition> Crops = new List<CropDefinition>();

        static TownEconomy()
        {
            BuildItems();
            BuildShops();
            BuildRecipes();
            BuildCrops();
        }

        static void Add(string id, ItemCategory cat, int buy, int sell, int hp = 0, float sta = 0f, int gift = 4, int dmg = 0, bool sellable = true)
        {
            Info[id] = new ItemEconomyInfo
            {
                itemId = id, category = cat, buyPrice = buy, sellPrice = sell,
                healHp = hp, healStamina = sta, giftBonus = gift, weaponDamage = dmg, sellable = sellable,
            };
        }

        static void BuildItems()
        {
            // Story / quest items (not sellable so player can't soft-lock quests)
            foreach (var qid in new[] { "ash_wood", "crate_slats", "hoe", "raffia", "wool", "shingles", "spare_planks", "wildflowers", "garden_flowers", "baby_supplies", "shop_stock", "bram_hammer", "ridge_herbs", "garden_mint" })
                Add(qid, ItemCategory.Quest, 0, 0, gift: 0, sellable: false);

            // Gathering & monster drops
            Add("timber", ItemCategory.Material, 9, 5, gift: 2);
            Add("iron_ore", ItemCategory.Material, 18, 12, gift: 4);
            Add("wild_herb", ItemCategory.Material, 8, 5, hp: 10, sta: 10f, gift: 5);
            Add("forest_berry", ItemCategory.Food, 6, 4, hp: 15, sta: 20f, gift: 5);
            Add("slime_gel", ItemCategory.Material, 14, 9, gift: 2);
            Add("boar_hide", ItemCategory.Material, 22, 15, gift: 3);
            Add("stone_core", ItemCategory.Material, 36, 26, gift: 6);

            // Seeds & crops
            Add("turnip_seed", ItemCategory.Seed, 8, 4, gift: 2);
            Add("berry_seed", ItemCategory.Seed, 14, 7, gift: 3);
            Add("moonflower_seed", ItemCategory.Seed, 28, 14, gift: 5);
            Add("turnip", ItemCategory.Crop, 16, 12, hp: 18, sta: 20f, gift: 6);
            Add("strawberry", ItemCategory.Crop, 26, 20, hp: 25, sta: 30f, gift: 10);
            Add("moonflower", ItemCategory.Crop, 68, 55, hp: 20, sta: 40f, gift: 16);

            // Food, potions, crafted & weapons
            Add("hearty_stew", ItemCategory.Food, 15, 9, hp: 45, sta: 40f, gift: 9);
            Add("apple_pie", ItemCategory.Food, 18, 11, hp: 35, sta: 50f, gift: 12);
            Add("healing_salve", ItemCategory.Food, 22, 14, hp: 65, sta: 25f, gift: 8);
            Add("berry_tea", ItemCategory.Food, 12, 8, hp: 22, sta: 55f, gift: 10);
            Add("wood_plank", ItemCategory.Crafted, 12, 7, gift: 2);
            Add("iron_nails", ItemCategory.Crafted, 16, 10, gift: 3);
            Add("bridge_kit", ItemCategory.Quest, 0, 0, gift: 0, sellable: false);
            Add("flower_bouquet", ItemCategory.Crafted, 28, 18, gift: 15);
            Add("wood_sword", ItemCategory.Weapon, 20, 10, gift: 0, dmg: 18, sellable: false);
            Add("iron_sword", ItemCategory.Weapon, 80, 45, gift: 0, dmg: 36, sellable: false);
        }

        static void BuildShops()
        {
            void Offer(string vendor, string item, int price, string cond = null) =>
                ShopOffers.Add(new ShopOffer { vendorId = vendor, itemId = item, price = price, unlockCondition = cond });

            // Otto's General Goods
            Offer("otto", "turnip_seed", 8);
            Offer("otto", "berry_seed", 14);
            Offer("otto", "iron_nails", 16);
            Offer("otto", "wood_plank", 12);
            Offer("otto", "moonflower_seed", 28, "flag:east_bridge_repaired");
            Offer("otto", "iron_sword", 80, "flag:east_bridge_repaired");

            // Hugo's Antler & Hearth Inn
            Offer("hugo", "hearty_stew", 15);
            Offer("hugo", "apple_pie", 18);
            Offer("hugo", "berry_tea", 12);

            // Mabel's Market Garden
            Offer("mabel", "turnip_seed", 7);
            Offer("mabel", "berry_seed", 12);
            Offer("mabel", "flower_bouquet", 26);

            // Clara's Apothecary
            Offer("clara", "wild_herb", 8);
            Offer("clara", "healing_salve", 22);
            Offer("clara", "berry_tea", 12);

            // Theo's Woodshop
            Offer("theo", "timber", 9);
            Offer("theo", "wood_plank", 12);
        }

        static void BuildRecipes()
        {
            Recipes.Add(new CraftingRecipe
            {
                id = "craft_bridge_kit",
                outputItemId = "bridge_kit",
                outputCount = 1,
                ingredients = new[] { new RecipeIngredient("timber", 3), new RecipeIngredient("iron_nails", 1) },
                descEn = "Heavy planks and forged fasteners for mending the East Bridge (Main Quest).",
                descZh = "修复东桥所需的厚实木梁与铁件（主线关键道具）。",
            });
            Recipes.Add(new CraftingRecipe
            {
                id = "craft_wood_plank",
                outputItemId = "wood_plank",
                outputCount = 2,
                ingredients = new[] { new RecipeIngredient("timber", 1) },
                descEn = "Saw pine timber into smooth building planks.",
                descZh = "将松木原木加工成规整的木板。",
            });
            Recipes.Add(new CraftingRecipe
            {
                id = "craft_iron_nails_ore",
                outputItemId = "iron_nails",
                outputCount = 2,
                ingredients = new[] { new RecipeIngredient("iron_ore", 1) },
                descEn = "Forge sturdy iron nails from raw iron ore.",
                descZh = "用铁矿石锻造结实的铁钉。",
            });
            Recipes.Add(new CraftingRecipe
            {
                id = "craft_iron_nails_gel",
                outputItemId = "iron_nails",
                outputCount = 1,
                ingredients = new[] { new RecipeIngredient("slime_gel", 2), new RecipeIngredient("timber", 1) },
                descEn = "Bind hardened resin pegs using West Wilds slime gel and timber (bridge-ready!).",
                descZh = "用西林史莱姆凝胶与松木压制高强度榫钉（修桥同样适用！）。",
            });
            Recipes.Add(new CraftingRecipe
            {
                id = "craft_healing_salve",
                outputItemId = "healing_salve",
                outputCount = 1,
                ingredients = new[] { new RecipeIngredient("wild_herb", 2), new RecipeIngredient("forest_berry", 1) },
                descEn = "Restores 65 HP and 25 Stamina in the wilds.",
                descZh = "野外应急良药，恢复 65 生命与 25 体力。",
            });
            Recipes.Add(new CraftingRecipe
            {
                id = "craft_berry_tea",
                outputItemId = "berry_tea",
                outputCount = 1,
                ingredients = new[] { new RecipeIngredient("forest_berry", 2) },
                descEn = "Warm countryside tea (+22 HP, +55 Stamina, nice gift).",
                descZh = "暖身浆果茶（恢复生命与大量体力，也是不错的礼物）。",
            });
            Recipes.Add(new CraftingRecipe
            {
                id = "craft_bouquet",
                outputItemId = "flower_bouquet",
                outputCount = 1,
                ingredients = new[] { new RecipeIngredient("wild_herb", 2), new RecipeIngredient("strawberry", 1) },
                descEn = "A fragrant village bouquet (+15 villager relationship as a gift).",
                descZh = "香气扑鼻的手工花束（送给村民大幅提升好感度）。",
            });
            Recipes.Add(new CraftingRecipe
            {
                id = "craft_iron_sword",
                outputItemId = "iron_sword",
                outputCount = 1,
                ingredients = new[] { new RecipeIngredient("iron_ore", 2), new RecipeIngredient("wood_plank", 1), new RecipeIngredient("boar_hide", 1) },
                descEn = "Double attack damage (36 DMG) for East Valley monsters.",
                descZh = "攻击力翻倍（36 伤害），适合挑战东岸翠谷的强敌。",
            });
        }

        static void BuildCrops()
        {
            Crops.Add(new CropDefinition { seedItemId = "turnip_seed", cropItemId = "turnip", growDays = 1, yieldCount = 2 });
            Crops.Add(new CropDefinition { seedItemId = "berry_seed", cropItemId = "strawberry", growDays = 2, yieldCount = 2 });
            Crops.Add(new CropDefinition { seedItemId = "moonflower_seed", cropItemId = "moonflower", growDays = 2, yieldCount = 1 });
        }

        // ------------------------------------------------------------------ lookups

        public static ItemEconomyInfo GetInfo(string itemId) =>
            !string.IsNullOrEmpty(itemId) && Info.TryGetValue(itemId, out var info) ? info : null;

        public static bool IsVendor(string npcId)
        {
            foreach (var o in ShopOffers) if (o.vendorId == npcId) return true;
            return false;
        }

        public static List<ShopOffer> GetOffersFor(string vendorId, WorldState w)
        {
            var list = new List<ShopOffer>();
            foreach (var o in ShopOffers)
            {
                if (o.vendorId != vendorId) continue;
                if (!string.IsNullOrEmpty(o.unlockCondition) && !Conditions.Evaluate(o.unlockCondition, w)) continue;
                list.Add(o);
            }
            return list;
        }

        public static CropDefinition GetCropBySeed(string seedItemId)
        {
            foreach (var c in Crops) if (c.seedItemId == seedItemId) return c;
            return null;
        }

        public static int GetWeaponDamage(WorldState w)
        {
            if (w == null) return 18;
            if (w.equippedWeaponId == "iron_sword" || w.HasItem("iron_sword")) return 36;
            return 18;
        }

        public static bool CanCraft(WorldState w, CraftingRecipe r)
        {
            if (w == null || r == null || r.ingredients == null) return false;
            foreach (var ing in r.ingredients)
                if (!w.HasItem(ing.itemId, ing.count)) return false;
            return true;
        }

        // ------------------------------------------------------------------ actions

        public static bool TryBuy(WorldState w, string vendorId, string itemId, out string message)
        {
            ShopOffer found = null;
            foreach (var o in GetOffersFor(vendorId, w))
                if (o.itemId == itemId) { found = o; break; }
            if (found == null)
            {
                message = GameLocalization.T("Item not sold here.", "这里不出售该物品。");
                return false;
            }
            if (w.coins < found.price)
            {
                message = GameLocalization.T("Not enough coins.", "金币不足。");
                return false;
            }
            w.coins -= found.price;
            w.AddItem(itemId, 1);
            if (itemId == "iron_sword") w.equippedWeaponId = "iron_sword";
            w.Log($"Bought {itemId} from {vendorId} for {found.price} coins.");
            message = GameLocalization.IsChinese
                ? $"购买了 {TownDatabase.ItemName(itemId)}（-{found.price} 金币）"
                : $"Bought {TownDatabase.ItemName(itemId)} (-{found.price} coins)";
            return true;
        }

        public static bool TrySell(WorldState w, string itemId, out string message)
        {
            var info = GetInfo(itemId);
            if (info == null || !info.sellable || info.sellPrice <= 0)
            {
                message = GameLocalization.T("That item cannot be sold.", "该物品无法出售。");
                return false;
            }
            if (!w.RemoveItem(itemId, 1))
            {
                message = GameLocalization.T("You don't have any left.", "背包里没有该物品了。");
                return false;
            }
            w.coins += info.sellPrice;
            w.Log($"Sold {itemId} for {info.sellPrice} coins.");
            message = GameLocalization.IsChinese
                ? $"售出 {TownDatabase.ItemName(itemId)}（+{info.sellPrice} 金币）"
                : $"Sold {TownDatabase.ItemName(itemId)} (+{info.sellPrice} coins)";
            return true;
        }

        public static bool TryCraft(WorldState w, string recipeId, out string message)
        {
            CraftingRecipe r = null;
            foreach (var item in Recipes) if (item.id == recipeId) { r = item; break; }
            if (r == null)
            {
                message = GameLocalization.T("Unknown recipe.", "未知配方。");
                return false;
            }
            if (!CanCraft(w, r))
            {
                message = GameLocalization.T("Missing required materials.", "所需材料不足。");
                return false;
            }
            foreach (var ing in r.ingredients) w.RemoveItem(ing.itemId, ing.count);
            w.AddItem(r.outputItemId, r.outputCount);
            if (r.outputItemId == "iron_sword") w.equippedWeaponId = "iron_sword";
            w.Log($"Crafted {r.outputItemId} x{r.outputCount}.");
            message = GameLocalization.IsChinese
                ? $"制作成功：{TownDatabase.ItemName(r.outputItemId)} ×{r.outputCount}"
                : $"Crafted {TownDatabase.ItemName(r.outputItemId)} x{r.outputCount}";
            return true;
        }

        public static bool TryConsumeOrEquip(WorldState w, string itemId, out string message)
        {
            var info = GetInfo(itemId);
            if (info == null)
            {
                message = GameLocalization.T("Cannot use this item.", "无法使用该物品。");
                return false;
            }
            if (info.category == ItemCategory.Weapon)
            {
                if (itemId != "wood_sword" && !w.HasItem(itemId))
                {
                    message = GameLocalization.T("Weapon not in bag.", "背包中没有该武器。");
                    return false;
                }
                w.equippedWeaponId = itemId;
                message = GameLocalization.IsChinese
                    ? $"已装备：{TownDatabase.ItemName(itemId)}（攻击 {info.weaponDamage}）"
                    : $"Equipped {TownDatabase.ItemName(itemId)} ({info.weaponDamage} DMG)";
                return true;
            }
            if (info.healHp <= 0 && info.healStamina <= 0f)
            {
                message = GameLocalization.T("Use at workbench, shop, or give as a gift.", "可用于制作、售卖或送给村民。");
                return false;
            }
            if (!w.RemoveItem(itemId, 1))
            {
                message = GameLocalization.T("Not in bag.", "背包中没有该物品。");
                return false;
            }
            w.playerHp = Mathf.Min(w.playerMaxHp, w.playerHp + info.healHp);
            w.playerStamina = Mathf.Min(w.playerMaxStamina, w.playerStamina + info.healStamina);
            message = GameLocalization.IsChinese
                ? $"使用了 {TownDatabase.ItemName(itemId)}（生命 +{info.healHp}，体力 +{Mathf.RoundToInt(info.healStamina)}）"
                : $"Used {TownDatabase.ItemName(itemId)} (+{info.healHp} HP, +{Mathf.RoundToInt(info.healStamina)} Stamina)";
            return true;
        }

        public static bool TryGift(WorldState w, string npcId, string itemId, out string message)
        {
            var npc = w.GetNpc(npcId);
            var info = GetInfo(itemId);
            if (npc == null || npc.deceased || info == null || info.giftBonus <= 0)
            {
                message = GameLocalization.T("Cannot gift this item right now.", "目前无法赠送该物品。");
                return false;
            }
            if (!w.RemoveItem(itemId, 1))
            {
                message = GameLocalization.T("You don't have that item.", "你没有该物品。");
                return false;
            }
            npc.AddRelationship(TownDatabase.PlayerId, info.giftBonus);
            npc.memories.Add(new MemoryEntry
            {
                day = w.day,
                minute = w.minute,
                tag = $"gift_{w.day}_{itemId}",
                text = $"The neighbour brought me {TownDatabase.ItemName(itemId)}. Very thoughtful!"
            });
            w.AddDiary(npcId, $"Received {TownDatabase.ItemName(itemId)} as a gift from the neighbour.");
            w.Log($"Gifted {itemId} to {npcId} (+{info.giftBonus} rel).");
            message = GameLocalization.IsChinese
                ? $"赠送 {TownDatabase.ItemName(itemId)} 给{TownDatabase.NpcName(npcId)}（好感 +{info.giftBonus}）"
                : $"Gifted {TownDatabase.ItemName(itemId)} to {TownDatabase.NpcName(npcId)} (+{info.giftBonus} affinity)";
            return true;
        }

        // ------------------------------------------------------------------ farming

        public static bool TryPlant(WorldState w, string plotId, string seedItemId, out string message)
        {
            var crop = GetCropBySeed(seedItemId);
            if (crop == null)
            {
                message = GameLocalization.T("Not a plantable seed.", "这不是可种植的种子。");
                return false;
            }
            var plot = w.GetFarmPlot(plotId, create: true);
            if (!string.IsNullOrEmpty(plot.seedItemId))
            {
                message = GameLocalization.T("Something is already growing here.", "这块地已经种上作物了。");
                return false;
            }
            if (!w.RemoveItem(seedItemId, 1))
            {
                message = GameLocalization.T("You have no seeds of this kind.", "背包里没有这种种子。");
                return false;
            }
            plot.seedItemId = seedItemId;
            plot.plantedDay = w.day;
            plot.growthDays = 0;
            plot.wateredToday = false;
            message = GameLocalization.IsChinese
                ? $"已播下 {TownDatabase.ItemName(seedItemId)}，记得再按 E 浇水！"
                : $"Planted {TownDatabase.ItemName(seedItemId)}. Press E again to water!";
            return true;
        }

        public static bool TryWater(WorldState w, string plotId, out string message)
        {
            var plot = w.GetFarmPlot(plotId);
            if (plot == null || string.IsNullOrEmpty(plot.seedItemId))
            {
                message = GameLocalization.T("Nothing planted here yet.", "这里还没有播种。");
                return false;
            }
            if (plot.wateredToday)
            {
                message = GameLocalization.T("Already watered today.", "今天已经浇过水了。");
                return false;
            }
            plot.wateredToday = true;
            message = GameLocalization.T("Watered the plot! It will grow overnight.", "已浇水！明天清晨作物就会长大。");
            return true;
        }

        public static bool IsPlotReadyToHarvest(WorldState w, string plotId)
        {
            var plot = w?.GetFarmPlot(plotId);
            if (plot == null || string.IsNullOrEmpty(plot.seedItemId)) return false;
            var crop = GetCropBySeed(plot.seedItemId);
            return crop != null && plot.growthDays >= crop.growDays;
        }

        public static bool TryHarvest(WorldState w, string plotId, out string message)
        {
            var plot = w.GetFarmPlot(plotId);
            if (plot == null || string.IsNullOrEmpty(plot.seedItemId))
            {
                message = GameLocalization.T("Nothing to harvest.", "没有可收获的作物。");
                return false;
            }
            var crop = GetCropBySeed(plot.seedItemId);
            if (crop == null || plot.growthDays < crop.growDays)
            {
                message = GameLocalization.T("Still growing. Water daily and check back tomorrow.", "还在生长中，记得每天浇水。");
                return false;
            }
            w.AddItem(crop.cropItemId, crop.yieldCount);
            plot.seedItemId = string.Empty;
            plot.growthDays = 0;
            plot.wateredToday = false;
            w.Log($"Harvested {crop.cropItemId} x{crop.yieldCount} from {plotId}.");
            message = GameLocalization.IsChinese
                ? $"收获了 {TownDatabase.ItemName(crop.cropItemId)} ×{crop.yieldCount}！"
                : $"Harvested {TownDatabase.ItemName(crop.cropItemId)} x{crop.yieldCount}!";
            return true;
        }

        public static string FirstOwnedSeed(WorldState w)
        {
            if (w == null) return null;
            foreach (var c in Crops)
                if (w.HasItem(c.seedItemId)) return c.seedItemId;
            return null;
        }

        // ------------------------------------------------------------------ main quest

        public static bool TryAdvanceMeetTown(WorldState w, out string toast)
        {
            toast = null;
            if (w == null || w.HasFlag("main_met_town")) return false;
            if (QuestLogFormatter.CountMetVillagers(w) < 3) return false;
            w.SetFlag("main_met_town");
            w.SetFlag("heard_bridge_news");
            w.coins += 20;
            w.AddItem("turnip_seed", 2);
            w.Log("Main quest completed: Welcome to Town.");
            toast = GameLocalization.T(
                "Main Quest Complete: Welcome to Town! (+20 coins, Turnip Seeds x2) Next: Mend the East Bridge!",
                "主线完成：认识小镇村民！（+20 金币，芜菁种子×2）下一步：修复东桥！");
            return true;
        }

        public static bool TryRepairEastBridge(WorldState w, out string message)
        {
            if (w == null) { message = string.Empty; return false; }
            if (w.HasFlag("east_bridge_repaired"))
            {
                message = GameLocalization.T("The East Bridge is already repaired!", "东桥已经修好了！");
                return false;
            }
            if (!w.HasItem("bridge_kit"))
            {
                message = GameLocalization.T(
                    "Need a Bridge Repair Kit (craft at your cottage workbench with Timber x3 + Iron Nails x1).",
                    "需要【桥梁修缮组件】（在小屋门前工作台用松木原木×3 + 锻造铁钉×1制作）。");
                return false;
            }
            w.RemoveItem("bridge_kit", 1);
            w.SetFlag("east_bridge_repaired");
            w.SetFlag("main_met_town");
            w.coins += 50;
            w.news.Add(new NewsEntry
            {
                day = w.day,
                sourceNpcId = "otto",
                text = "The East Bridge is mended! City carts and explorers can cross into East Valley again."
            });
            w.lifeEvents.Add(new LifeEvent
            {
                day = w.day,
                kind = "bridge",
                text = "The East Bridge was repaired, opening the road to East Valley.",
                milestone = true,
            });
            w.Log("Main quest completed: East Bridge repaired!");
            message = GameLocalization.T(
                "East Bridge repaired! (+50 coins) East Valley & Ancient Stones are now unlocked!",
                "东桥修复竣工！（+50 金币）东岸翠谷与古石阵现已正式解锁！");
            return true;
        }
    }
}
