using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace TownPrototype.Tests
{
    /// <summary>
    /// Verifies bilingual ZH/EN localization, AI provider parsing & validation, main quest bridge repair,
    /// shop/crafting/farming/gifting/gathering save-load persistence, and multi-family village simulation.
    /// </summary>
    public class OpenWorldAndLocalizationTests
    {
        [TearDown]
        public void RestoreEnglish()
        {
            GameLocalization.SetLanguage(GameLanguage.English, save: false);
        }

        static GameSession NewSession()
        {
            var s = GameSession.CreateDefault();
            s.StartNewGameAsync().GetAwaiter().GetResult();
            return s;
        }

        [Test]
        public void BilingualLocalization_SwitchesCalendarRolesItemsAndDialogueTemplates()
        {
            var s = NewSession();

            GameLocalization.SetLanguage(GameLanguage.English, save: false);
            Assert.AreEqual("Mon, Spring 12", GameCalendar.ShortLabel(1));
            Assert.AreEqual("Rowan", TownDatabase.NpcName("rowan"));
            Assert.AreEqual("Forest ranger", LifeSimulation.RoleOf(s.World, "wren"));

            GameLocalization.SetLanguage(GameLanguage.Chinese, save: false);
            StringAssert.Contains("春", GameCalendar.ShortLabel(1));
            Assert.AreEqual("罗文", TownDatabase.NpcName("rowan"));
            Assert.AreEqual("巡林员", LifeSimulation.RoleOf(s.World, "wren"));
            Assert.AreEqual("松木原木", TownDatabase.ItemName("timber"));

            var dlg = s.BeginDialogueAsync("rowan").GetAwaiter().GetResult();
            Assert.IsFalse(dlg.usedFallback, string.Join("; ", dlg.rejectedReasons));
            StringAssert.Contains("罗文", string.Join(" ", dlg.lines));
            StringAssert.Contains("梅布尔", string.Join(" ", dlg.lines));
        }

        [Test]
        public void ChineseDialogueTranslations_AllTokensAreValid()
        {
            DialogueTranslationSet.ClearCache();
            var errors = DialogueTranslationSet.LoadChinese().ValidateAll();
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void AiProvider_ParsesMarkdownJson_AndPassesValidator()
        {
            var s = NewSession();
            var w = s.World;
            string context = OpenAiCompatibleContentProvider.BuildWorldContext(w, "clara", "Hello!");
            StringAssert.Contains("clara", context);
            StringAssert.Contains("timber", context);

            string raw = "```json\n{\"topic\":\"smalltalk\",\"lines\":[\"Watch out for slimes near {loc:west_wilds}, bring {item:wild_herb} back!\"],\"effects\":[\"rel:clara:player:+2\"]}\n```";
            var parsed = OpenAiCompatibleContentProvider.ParseDialogueJson(raw, "clara");
            Assert.IsNotNull(parsed);
            Assert.AreEqual(1, parsed.lines.Count);

            var errors = new List<string>();
            var req = new DialogueRequest { npcId = "clara", snapshot = w.Clone() };
            Assert.IsTrue(s.Validator.ValidateDialogue(parsed, req, w, errors), string.Join("; ", errors));

            string badRaw = "{\"topic\":\"smalltalk\",\"lines\":[\"Go to {loc:mars_base}!\"]}";
            var badParsed = OpenAiCompatibleContentProvider.ParseDialogueJson(badRaw, "clara");
            Assert.IsFalse(s.Validator.ValidateDialogue(badParsed, req, w, new List<string>()));
        }

        [Test]
        public void MainQuest_MeetTownAndRepairEastBridge_UnlocksEastShopAndSurvivesSaveLoad()
        {
            var s = NewSession();
            var w = s.World;

            // Meet 3 villagers -> completes Stage 1 and rewards welcome coins + seeds
            s.BeginDialogueAsync("rowan").GetAwaiter().GetResult();
            s.BeginDialogueAsync("mabel").GetAwaiter().GetResult();
            s.BeginDialogueAsync("otto").GetAwaiter().GetResult();
            Assert.IsTrue(TownEconomy.TryAdvanceMeetTown(w, out _));
            Assert.IsTrue(w.HasFlag("main_met_town"));
            Assert.GreaterOrEqual(w.coins, 20);

            // Before bridge repair, Otto does not yet sell moonflower seeds
            Assert.IsFalse(TownEconomy.GetOffersFor("otto", w).Exists(o => o.itemId == "moonflower_seed"));

            // Gather West Wilds timber & slime gel, craft iron_nails & bridge_kit, repair East Bridge
            w.AddItem("timber", 4);
            w.AddItem("slime_gel", 2);
            Assert.IsTrue(TownEconomy.TryCraft(w, "craft_iron_nails_gel", out _));
            Assert.IsTrue(TownEconomy.TryCraft(w, "craft_bridge_kit", out _));
            Assert.IsTrue(TownEconomy.TryRepairEastBridge(w, out _));
            Assert.IsTrue(w.HasFlag("east_bridge_repaired"));
            Assert.IsTrue(TownEconomy.GetOffersFor("otto", w).Exists(o => o.itemId == "moonflower_seed"));

            // Verify Save/Load round-trip preserves repaired bridge
            string json = SaveSystem.Serialize(new SaveData { world = w });
            var loaded = SaveSystem.Deserialize(json);
            Assert.IsNotNull(loaded);
            Assert.IsTrue(loaded.world.HasFlag("east_bridge_repaired"));
        }

        [Test]
        public void ShopCraftingFarmingGiftingAndGathering_PersistAcrossSaveLoad()
        {
            var s = NewSession();
            var w = s.World;
            w.coins = 50;

            // Buy seeds & plant & water
            Assert.IsTrue(TownEconomy.TryBuy(w, "otto", "turnip_seed", out _));
            Assert.IsTrue(TownEconomy.TryPlant(w, "plot_1", "turnip_seed", out _));
            Assert.IsTrue(TownEconomy.TryWater(w, "plot_1", out _));
            Assert.IsFalse(TownEconomy.IsPlotReadyToHarvest(w, "plot_1"));

            // Gather today -> cooldown active today -> resets next morning
            Assert.IsTrue(w.CanGatherToday("gather_west_timber_1"));
            w.MarkGatheredToday("gather_west_timber_1");
            Assert.IsFalse(w.CanGatherToday("gather_west_timber_1"));

            // Sleep overnight -> crop matures & gather node refreshes
            s.SleepAsync().GetAwaiter().GetResult();
            Assert.IsTrue(TownEconomy.IsPlotReadyToHarvest(w, "plot_1"));
            Assert.IsTrue(w.CanGatherToday("gather_west_timber_1"));

            // Harvest & sell & gift
            Assert.IsTrue(TownEconomy.TryHarvest(w, "plot_1", out _));
            Assert.AreEqual(2, w.GetItemCount("turnip"));
            int coinsBefore = w.coins;
            Assert.IsTrue(TownEconomy.TrySell(w, "turnip", out _));
            Assert.Greater(w.coins, coinsBefore);

            int relBefore = w.GetNpc("clara").GetRelationship(TownDatabase.PlayerId);
            Assert.IsTrue(TownEconomy.TryGift(w, "clara", "turnip", out _));
            Assert.Greater(w.GetNpc("clara").GetRelationship(TownDatabase.PlayerId), relBefore);

            // Craft iron sword and confirm damage doubles
            w.AddItem("iron_ore", 2);
            w.AddItem("wood_plank", 1);
            w.AddItem("boar_hide", 1);
            Assert.IsTrue(TownEconomy.TryCraft(w, "craft_iron_sword", out _));
            Assert.AreEqual(36, TownEconomy.GetWeaponDamage(w));

            // Save/Load persistence check
            string json = SaveSystem.Serialize(new SaveData { world = w });
            var loaded = SaveSystem.Deserialize(json);
            Assert.IsNotNull(loaded);
            Assert.AreEqual("iron_sword", loaded.world.equippedWeaponId);
            Assert.AreEqual(w.coins, loaded.world.coins);
            Assert.AreEqual(w.farmPlots.Count, loaded.world.farmPlots.Count);
        }

        [Test]
        public void ExpandedCast_ClaraAndTheoExistAndLiveWithValidRoutines()
        {
            var s = NewSession();
            var w = s.World;
            Assert.IsNotNull(w.GetNpc("clara"));
            Assert.IsNotNull(w.GetNpc("theo"));
            Assert.AreEqual("Herbalist", LifeSimulation.RoleOf(w, "clara"));
            Assert.AreEqual("Woodworker", LifeSimulation.RoleOf(w, "theo"));

            var claraDlg = s.BeginDialogueAsync("clara").GetAwaiter().GetResult();
            var theoDlg = s.BeginDialogueAsync("theo").GetAwaiter().GetResult();
            Assert.IsFalse(claraDlg.usedFallback, string.Join("; ", claraDlg.rejectedReasons));
            Assert.IsFalse(theoDlg.usedFallback, string.Join("; ", theoDlg.rejectedReasons));
        }
    }
}
