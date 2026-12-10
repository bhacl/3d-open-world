using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype.EditorTools
{
    /// <summary>
    /// The "[OpenWorld]" generated scene section:
    ///  - Player homestead (workbench, 6 farm plots, pony mount hitching post & mount)
    ///  - Additional villagers' cottages & workshops (Clara's herb cottage, Theo's woodshop)
    ///  - Dynamic East Bridge repair deck + conditional stream barrier (opens East Valley when repaired)
    ///  - West Wilds exploration area (trails, pine trees, gatherable timber/herbs/berries, Forest Slimes)
    ///  - East Valley & Ancient Stones (iron ore veins, timber, Wild Boars, Ancient Stone Golems)
    ///  - Expanded outer open-world map bounds (-88..+92, -42..+42)
    /// Rebuilt cleanly in place by TownSceneUpdater without touching user edits elsewhere.
    /// </summary>
    public static class TownOpenWorld
    {
        static readonly List<WorldStateVisibility> VisibilityGroups = new List<WorldStateVisibility>();

        static Material C(string hex) => TownAssets.ColorMat(hex);

        public static GameObject Build(WorldState day1)
        {
            VisibilityGroups.Clear();
            var root = new GameObject("[OpenWorld]");
            var t = root.transform;

            PlayerHomestead(t);
            ExpandedTownWorkshops(t);
            DynamicEastBridge(t);
            WestWilds(t);
            EastValleyAndRuins(t);
            TownInteriors.Build(t);
            OuterWorldBounds(t);

            foreach (var v in VisibilityGroups) Kit.ApplyInitial(v, day1);
            return root;
        }

        static WorldStateVisibility Vis(Transform parent, string name, string condition, Vector3 pos)
        {
            var v = Kit.Visibility(parent, name, condition, pos);
            VisibilityGroups.Add(v);
            return v;
        }

        // ------------------------------------------------------------------ player homestead

        static void PlayerHomestead(Transform root)
        {
            var hs = Kit.Group("PlayerHomestead", root).transform;

            // Crafting workbench right beside the player's cottage
            var bench = Kit.Group("CottageWorkbench", hs, new Vector3(-20.2f, 0f, 6.2f)).transform;
            Kit.Box(bench, "TableTop", Pal.WoodLight, new Vector3(0f, 0.82f, 0f), new Vector3(1.55f, 0.1f, 0.78f), default, true);
            foreach (float x in new[] { -0.66f, 0.66f })
                foreach (float z in new[] { -0.3f, 0.3f })
                    Kit.Box(bench, "Leg", Pal.WoodDark, new Vector3(x, 0.4f, z), new Vector3(0.1f, 0.8f, 0.1f));
            Kit.Box(bench, "TimberBoard", Pal.AshPale, new Vector3(-0.22f, 0.90f, 0.04f), new Vector3(0.7f, 0.05f, 0.24f), new Vector3(0f, 8f, 0f));
            Kit.Box(bench, "ToolBox", Pal.Brick, new Vector3(0.45f, 0.96f, -0.05f), new Vector3(0.32f, 0.18f, 0.22f));
            var craftInt = bench.gameObject.AddComponent<Interactable>();
            craftInt.kind = InteractionKind.Craft;
            craftInt.radius = 2.6f;

            // 6 interactive farm plots (2x3) west of player cottage
            var farmRoot = Kit.Group("CottageFarm", hs).transform;
            Kit.Box(farmRoot, "FarmBorder", Pal.WoodDark, new Vector3(-28.3f, 0.04f, 6.4f), new Vector3(4.1f, 0.08f, 5.8f));
            int idx = 1;
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 2; col++)
                {
                    Vector3 pos = new Vector3(-29.15f + col * 1.7f, 0f, 4.6f + row * 1.8f);
                    BuildFarmPlot(farmRoot, $"plot_{idx++}", pos);
                }
            }

            // Hitching post & Q-style pony mount right beside the cottage path
            var post = Kit.Group("HitchingPost", hs, new Vector3(-20.2f, 0f, 4.1f)).transform;
            Kit.Box(post, "PostL", Pal.Timber, new Vector3(-0.6f, 0.52f, 0f), new Vector3(0.1f, 1.04f, 0.1f), default, true);
            Kit.Box(post, "PostR", Pal.Timber, new Vector3(0.6f, 0.52f, 0f), new Vector3(0.1f, 1.04f, 0.1f), default, true);
            Kit.Box(post, "Rail", Pal.WoodMid, new Vector3(0f, 0.9f, 0f), new Vector3(1.4f, 0.08f, 0.08f));

            var pony = Kit.Group("PlayerMount_Pony", hs, new Vector3(-21.6f, 0f, 4.3f), 145f);
            pony.AddComponent<MountController>();
        }

        static void BuildFarmPlot(Transform parent, string plotId, Vector3 pos)
        {
            var go = Kit.Group("FarmPlot_" + plotId, parent, pos);
            var t = go.transform;

            var soilGo = Kit.Box(t, "SoilBed", Pal.Soil, new Vector3(0f, 0.09f, 0f), new Vector3(1.35f, 0.12f, 1.35f));
            var soilRend = soilGo.GetComponent<Renderer>();

            var sprout = Kit.Group("Sprout", t, pos);
            for (int i = -1; i <= 1; i++)
                Kit.Piece(sprout.transform, "Leaf", "sphere_low", Pal.LeafA, new Vector3(i * 0.32f, 0.22f, (i % 2) * 0.18f), new Vector3(0.24f, 0.20f, 0.24f));
            sprout.SetActive(false);

            var mature = Kit.Group("MatureCrop", t, pos);
            for (int i = -1; i <= 1; i++)
            {
                Kit.Piece(mature.transform, "Bush", "sphere_low", Pal.LeafB, new Vector3(i * 0.34f, 0.30f, (i % 2) * 0.2f), new Vector3(0.38f, 0.32f, 0.38f));
                Kit.Piece(mature.transform, "Fruit", "sphere_low", i == 0 ? Pal.FlowerYellow : Pal.FlowerPink, new Vector3(i * 0.34f, 0.46f, (i % 2) * 0.2f), Vector3.one * 0.20f);
            }
            mature.SetActive(false);

            var plot = go.AddComponent<FarmPlot>();
            plot.plotId = plotId;
            plot.soilRenderer = soilRend;
            plot.sproutVisual = sprout;
            plot.matureVisual = mature;

            var interactable = go.AddComponent<Interactable>();
            interactable.kind = InteractionKind.FarmPlot;
            interactable.targetId = plotId;
            interactable.radius = 1.95f;
        }

        // ------------------------------------------------------------------ new villagers' homes

        static void ExpandedTownWorkshops(Transform root)
        {
            var g = Kit.Group("ExpandedTownWorkshops", root).transform;

            // Clara's herb cottage (southwest edge, facing north) + herb drying rack
            TownEnvironment.Cottage(g, "Cottage_Clara", new Vector3(-26.8f, 0f, -12.6f), 180f, 5.2f, 4.4f, 2.7f, new[] { -1.4f, 1.4f }, 0f, true, 0.44f, Pal.RoofMint, Pal.RoofMintDark, Pal.Wall);
            var rack = Kit.Group("Clara_HerbRack", g, new Vector3(-25.8f, 0f, -8.8f)).transform;
            Kit.Box(rack, "Table", Pal.WoodLight, new Vector3(0f, 0.45f, 0f), new Vector3(1.7f, 0.72f, 0.7f), default, true);
            foreach (float x in new[] { -0.75f, 0.75f })
                Kit.Box(rack, "Post", Pal.Timber, new Vector3(x, 1.15f, 0f), new Vector3(0.08f, 1.4f, 0.08f));
            Kit.Box(rack, "TopBar", Pal.Timber, new Vector3(0f, 1.82f, 0f), new Vector3(1.6f, 0.07f, 0.07f));
            for (int i = 0; i < 4; i++)
                Kit.Piece(rack, "HerbBundle", "cone", i % 2 == 0 ? Pal.LeafA : Pal.FlowerLilac, new Vector3(-0.48f + i * 0.32f, 1.56f, 0f), new Vector3(0.18f, 0.36f, 0.18f), new Vector3(180f, 0f, 0f));

            // Theo's woodshop (south of the town square, facing north) + timber yard
            TownEnvironment.Cottage(g, "Woodshop_Theo", new Vector3(1.6f, 0f, -20.2f), 180f, 6.0f, 4.6f, 2.8f, new[] { -1.6f, 1.6f }, 0f, true, 0.42f, Pal.RoofSky, Pal.RoofSkyDark, Pal.WallPeach);
            var yard = Kit.Group("Theo_WoodYard", g, new Vector3(1.6f, 0f, -16.2f)).transform;
            Kit.Box(yard, "Sawhorse", Pal.WoodMid, new Vector3(0f, 0.42f, 0f), new Vector3(1.4f, 0.72f, 0.6f), default, true);
            for (int i = 0; i < 3; i++)
                Kit.Piece(yard, "Log", "cylinder", Pal.Bark, new Vector3(-1.3f, 0.16f + i * 0.22f, 0f), new Vector3(0.24f, 1.2f, 0.24f), new Vector3(0f, 0f, 90f));
        }

        // ------------------------------------------------------------------ dynamic east bridge (main quest)

        static void DynamicEastBridge(Transform root)
        {
            var br = Kit.Group("DynamicEastBridge", root).transform;

            // Active ONLY while broken: interactive BridgeRepair trigger + stream blocker preventing crossing early
            var brokenGate = Vis(br, "EastBridge_BrokenGate", "!flag:east_bridge_repaired", Vector3.zero);
            Kit.Blocker(brokenGate.transform, "StreamBlocker_Broken", new Vector3(30.4f, 1.5f, 0f), new Vector3(1.2f, 4f, 88f));
            var repairTrigger = Kit.Group("RepairBridgeTrigger", brokenGate.transform, new Vector3(29.0f, 0f, 0f));
            var interact = repairTrigger.AddComponent<Interactable>();
            interact.kind = InteractionKind.BridgeRepair;
            interact.targetId = "east_bridge";
            interact.radius = 3.2f;

            // Active ONLY when repaired: sturdy wooden deck covering the gap + timber railings + lanterns + east road
            var repaired = Vis(br, "EastBridge_RepairedDeck", "flag:east_bridge_repaired", Vector3.zero);
            // Solid bridge floor collider spanning west abutment to east bank
            Kit.Box(repaired.transform, "RepairedDeck", Pal.WoodLight, new Vector3(33.1f, 0.08f, 0f), new Vector3(6.8f, 0.22f, 3.6f), default, true);
            for (int i = 0; i < 10; i++)
                Kit.Box(repaired.transform, "DeckPlank", i % 2 == 0 ? Pal.AshPale : Pal.WoodMid, new Vector3(30.3f + i * 0.62f, 0.20f, 0f), new Vector3(0.52f, 0.04f, 3.4f));
            foreach (float z in new[] { -1.65f, 1.65f })
            {
                Kit.Box(repaired.transform, "BridgeRailTop", Pal.Timber, new Vector3(33.1f, 0.92f, z), new Vector3(6.6f, 0.12f, 0.12f), default, true);
                foreach (float x in new[] { 30.2f, 32.1f, 34.1f, 36.0f })
                    Kit.Box(repaired.transform, "BridgePost", Pal.Timber, new Vector3(x, 0.52f, z), new Vector3(0.14f, 0.96f, 0.14f));
            }
            TownEnvironment.Lantern(repaired.transform, "BridgeLanternEast", new Vector3(36.2f, 0f, 2.1f), 2.6f, 1.5f, 6f);
            // Stream blockers north and south of bridge so player crosses via the bridge
            Kit.Blocker(repaired.transform, "StreamBlocker_North", new Vector3(33.1f, 1.5f, 23f), new Vector3(3.8f, 4f, 42f));
            Kit.Blocker(repaired.transform, "StreamBlocker_South", new Vector3(33.1f, 1.5f, -23f), new Vector3(3.8f, 4f, 42f));
        }

        // ------------------------------------------------------------------ west wilds (always open)

        static void WestWilds(Transform root)
        {
            var west = Kit.Group("WestWilds", root).transform;

            // Dirt trail winding from west edge (-31, 0) deep into the West Wilds (-78)
            Kit.Box(west, "WestTrail_1", Pal.Dirt, new Vector3(-42f, 0.01f, 0f), new Vector3(22f, 0.02f, 3.4f));
            Kit.Box(west, "WestTrail_2", Pal.Dirt, new Vector3(-58f, 0.01f, 3.5f), new Vector3(18f, 0.02f, 3.2f), new Vector3(0f, -15f, 0f));
            Kit.Box(west, "WestTrail_3", Pal.Dirt, new Vector3(-70f, 0.01f, -5.5f), new Vector3(16f, 0.02f, 3.0f), new Vector3(0f, 35f, 0f));

            // Wooden forest archway at the west opening
            var arch = Kit.Group("WestWildsGate", west, new Vector3(-31.4f, 0f, 0f)).transform;
            Kit.Box(arch, "PostN", Pal.Timber, new Vector3(0f, 1.5f, 2.2f), new Vector3(0.22f, 3.0f, 0.22f), default, true);
            Kit.Box(arch, "PostS", Pal.Timber, new Vector3(0f, 1.5f, -2.2f), new Vector3(0.22f, 3.0f, 0.22f), default, true);
            Kit.Box(arch, "ArchBeam", Pal.Timber, new Vector3(0f, 2.95f, 0f), new Vector3(0.24f, 0.24f, 4.8f));

            // Sunlit Northwest Ridge path & Event Line 1 alternate herb pickup (active during Herb Shortage)
            Kit.Box(west, "NorthRidgePath", Pal.Dirt, new Vector3(-37.5f, 0.01f, 7.5f), new Vector3(2.4f, 0.02f, 13.5f), new Vector3(0f, -10f, 0f));
            var ridgeSign = Kit.Group("NorthRidgeSign", west, new Vector3(-35.2f, 0f, 2.4f)).transform;
            Kit.Box(ridgeSign, "SignPost", Pal.Timber, new Vector3(0f, 0.65f, 0f), new Vector3(0.12f, 1.3f, 0.12f), default, true);
            Kit.Box(ridgeSign, "SignBoard", Pal.WoodLight, new Vector3(0f, 1.08f, 0.12f), new Vector3(0.75f, 0.26f, 0.08f), new Vector3(0f, -35f, 0f));

            Vector3 ridgePos = new Vector3(-38f, 0f, 14f);
            var ridgeMound = Kit.Group("NorthRidgeSlope", west, ridgePos).transform;
            Kit.Piece(ridgeMound, "SunlitRockA", "sphere_low", Pal.StoneLight, new Vector3(-1.2f, 0.35f, 0.9f), new Vector3(1.5f, 0.8f, 1.2f));
            Kit.Piece(ridgeMound, "SunlitRockB", "sphere_low", Pal.Stone, new Vector3(1.1f, 0.25f, 1.1f), new Vector3(1.1f, 0.55f, 0.9f));

            var ridgePickup = Vis(west, "Pickup_RidgeHerbs", "flag:herb_shortage_active & !flag:ridge_herbs_taken", ridgePos);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                float r = 0.35f + (i % 2) * 0.2f;
                Kit.Piece(ridgePickup.transform, "RidgeLeaf_" + i, "cone", Pal.LeafA, new Vector3(Mathf.Cos(a) * r, 0.30f, Mathf.Sin(a) * r), new Vector3(0.28f, 0.54f, 0.28f));
                Kit.Piece(ridgePickup.transform, "RidgeBloom_" + i, "sphere_low", C("#F5D042"), new Vector3(Mathf.Cos(a) * r, 0.58f, Mathf.Sin(a) * r), Vector3.one * 0.16f);
            }
            var ridgeInteract = ridgePickup.gameObject.AddComponent<Interactable>();
            ridgeInteract.kind = InteractionKind.Pickup;
            ridgeInteract.targetId = "pickup_ridge_herbs";
            ridgeInteract.radius = 2.8f;

            // Scenic pines & rocks
            var pineSpots = new[]
            {
                new Vector3(-44f, 0f, 8f), new Vector3(-52f, 0f, -9f), new Vector3(-60f, 0f, 14f),
                new Vector3(-68f, 0f, -14f), new Vector3(-76f, 0f, 6f), new Vector3(-48f, 0f, -18f),
                new Vector3(-64f, 0f, 2f), new Vector3(-79f, 0f, -10f), new Vector3(-55f, 0f, 20f),
            };
            var leafMats = new[] { Pal.LeafA, Pal.LeafB, Pal.LeafC };
            for (int i = 0; i < pineSpots.Length; i++)
                TownEnvironment.PlantTree(west, pineSpots[i], 1.05f + (i % 3) * 0.2f, leafMats[i % 3]);

            // Gatherable timber, herbs & berries (4 clearly placed timber piles along the West Wilds trail so main quest never feels sparse)
            BuildGatherNode(west, "gather_west_timber_1", "timber", 2, new Vector3(-42f, 0f, 5.2f), GatherVisualKind.Timber);
            BuildGatherNode(west, "gather_west_timber_2", "timber", 2, new Vector3(-48.5f, 0f, -3.2f), GatherVisualKind.Timber);
            BuildGatherNode(west, "gather_west_timber_3", "timber", 2, new Vector3(-57f, 0f, -5.8f), GatherVisualKind.Timber);
            BuildGatherNode(west, "gather_west_timber_4", "timber", 2, new Vector3(-72f, 0f, 9.2f), GatherVisualKind.Timber);
            BuildGatherNode(west, "gather_west_herb_1", "wild_herb", 2, new Vector3(-47f, 0f, -4.5f), GatherVisualKind.Herb);
            BuildGatherNode(west, "gather_west_herb_2", "wild_herb", 2, new Vector3(-66f, 0f, 11.4f), GatherVisualKind.Herb);
            BuildGatherNode(west, "gather_west_berry_1", "forest_berry", 2, new Vector3(-50f, 0f, 10.5f), GatherVisualKind.Berry);
            BuildGatherNode(west, "gather_west_berry_2", "forest_berry", 2, new Vector3(-69f, 0f, -9.2f), GatherVisualKind.Berry);

            // Forest Slimes
            SpawnMonster(west, "Slime_West_1", MonsterArchetype.ForestSlime, new Vector3(-46f, 0f, 2.5f));
            SpawnMonster(west, "Slime_West_2", MonsterArchetype.ForestSlime, new Vector3(-58f, 0f, -11.0f));
            SpawnMonster(west, "Slime_West_3", MonsterArchetype.ForestSlime, new Vector3(-64f, 0f, 8.5f));
            SpawnMonster(west, "Slime_West_4", MonsterArchetype.ForestSlime, new Vector3(-74f, 0f, -3.5f));
        }

        // ------------------------------------------------------------------ east valley & ancient ruins (unlocked by main quest)

        static void EastValleyAndRuins(Transform root)
        {
            var east = Kit.Group("EastValley", root).transform;

            // East valley road leading from bridge (x=36) to the Ancient Stones (x=74)
            Kit.Box(east, "EastRoad_1", Pal.RoadBase, new Vector3(49f, 0.01f, 0f), new Vector3(26f, 0.02f, 3.6f));
            Kit.Box(east, "EastRoad_2", Pal.Dirt, new Vector3(66f, 0.01f, 2.5f), new Vector3(16f, 0.02f, 3.2f), new Vector3(0f, -16f, 0f));

            // Ancient Standing Stones circle (landmark!)
            var ruins = Kit.Group("AncientStones", east, new Vector3(75f, 0f, 4f)).transform;
            Kit.Piece(ruins, "Plaza", "cylinder12", Pal.StoneLight, new Vector3(0f, 0.06f, 0f), new Vector3(11f, 0.12f, 11f));
            for (int i = 0; i < 6; i++)
            {
                float ang = i * Mathf.PI * 2f / 6f;
                Vector3 p = new Vector3(Mathf.Cos(ang) * 4.8f, 0f, Mathf.Sin(ang) * 4.8f);
                var monolith = Kit.Box(ruins, $"Monolith_{i + 1}", Pal.Stone, p + new Vector3(0f, 1.7f, 0f), new Vector3(0.95f, 3.4f, 0.65f), new Vector3(0f, -ang * Mathf.Rad2Deg, (i % 2 == 0 ? 4f : -3f)), true);
                Kit.Piece(monolith.transform, "RuneGlow", "sphere_low", C("#F2B84B"), new Vector3(0f, 0.1f, 0.35f), new Vector3(0.24f, 0.35f, 0.08f));
            }
            Kit.Box(ruins, "CenterAltar", Pal.Stone, new Vector3(0f, 0.55f, 0f), new Vector3(1.6f, 1.1f, 1.6f), default, true);
            Kit.Piece(ruins, "AltarCrystal", "cone", C("#65C8E8"), new Vector3(0f, 1.45f, 0f), new Vector3(0.55f, 0.9f, 0.55f));

            // Valley trees
            var trees = new[]
            {
                new Vector3(44f, 0f, 11f), new Vector3(53f, 0f, -12f), new Vector3(62f, 0f, 14f),
                new Vector3(68f, 0f, -15f), new Vector3(82f, 0f, -8f), new Vector3(84f, 0f, 15f),
            };
            var leaves = new[] { Pal.LeafA, Pal.LeafB, Pal.LeafC };
            for (int i = 0; i < trees.Length; i++)
                TownEnvironment.PlantTree(east, trees[i], 1.15f + (i % 2) * 0.25f, leaves[i % 3]);

            // Iron ore veins, timber & herbs
            BuildGatherNode(east, "gather_east_ore_1", "iron_ore", 2, new Vector3(46f, 0f, 7.5f), GatherVisualKind.Ore);
            BuildGatherNode(east, "gather_east_ore_2", "iron_ore", 2, new Vector3(60f, 0f, -9.5f), GatherVisualKind.Ore);
            BuildGatherNode(east, "gather_east_ore_3", "iron_ore", 3, new Vector3(79f, 0f, 11.2f), GatherVisualKind.Ore);
            BuildGatherNode(east, "gather_east_timber_1", "timber", 3, new Vector3(48f, 0f, -7.8f), GatherVisualKind.Timber);
            BuildGatherNode(east, "gather_east_herb_1", "wild_herb", 3, new Vector3(64f, 0f, 8.8f), GatherVisualKind.Herb);

            // Wild Boars & Ancient Stone Golems
            SpawnMonster(east, "Boar_East_1", MonsterArchetype.WildBoar, new Vector3(48f, 0f, -3.5f));
            SpawnMonster(east, "Boar_East_2", MonsterArchetype.WildBoar, new Vector3(58f, 0f, 7.5f));
            SpawnMonster(east, "Boar_East_3", MonsterArchetype.WildBoar, new Vector3(64f, 0f, -12.5f));
            SpawnMonster(east, "Golem_Ruins_1", MonsterArchetype.StoneGolem, new Vector3(73f, 0f, -2.5f));
            SpawnMonster(east, "Golem_Ruins_2", MonsterArchetype.StoneGolem, new Vector3(79f, 0f, 6.5f));
        }

        // ------------------------------------------------------------------ helpers

        enum GatherVisualKind { Timber, Ore, Herb, Berry }

        static void BuildGatherNode(Transform parent, string nodeId, string itemId, int yieldCount, Vector3 pos, GatherVisualKind kind)
        {
            var go = Kit.Group("Gather_" + nodeId, parent, pos);
            var t = go.transform;

            // Permanent base stump/rock so player sees where it regrows
            if (kind == GatherVisualKind.Timber)
                Kit.Piece(t, "BaseStump", "cylinder", Pal.Bark, new Vector3(0f, 0.16f, 0f), new Vector3(0.5f, 0.32f, 0.5f));
            else if (kind == GatherVisualKind.Ore)
                Kit.Piece(t, "BaseRock", "sphere_low", Pal.Stone, new Vector3(0f, 0.25f, 0f), new Vector3(1.1f, 0.6f, 1.0f));

            var ready = Kit.Group("ReadyVisual", t, pos).transform;
            switch (kind)
            {
                case GatherVisualKind.Timber:
                    for (int i = 0; i < 3; i++)
                        Kit.Piece(ready, "PineLog", "cylinder", Pal.WoodMid, new Vector3(-0.22f + i * 0.22f, 0.38f + (i == 1 ? 0.18f : 0f), 0f), new Vector3(0.24f, 1.35f, 0.24f), new Vector3(90f, 12f * i, 0f));
                    break;
                case GatherVisualKind.Ore:
                    Kit.Piece(ready, "OreBoulder", "sphere_low", Pal.MetalDark, new Vector3(0f, 0.45f, 0f), new Vector3(0.95f, 0.8f, 0.95f));
                    Kit.Box(ready, "IronCrystalA", C("#C5D0DC"), new Vector3(0.25f, 0.72f, 0.15f), new Vector3(0.24f, 0.36f, 0.24f), new Vector3(18f, 25f, -15f));
                    Kit.Box(ready, "IronCrystalB", C("#C5D0DC"), new Vector3(-0.24f, 0.66f, -0.1f), new Vector3(0.22f, 0.32f, 0.22f), new Vector3(-16f, 10f, 20f));
                    break;
                case GatherVisualKind.Herb:
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI * 0.5f;
                        Kit.Piece(ready, "HerbLeaf", "cone", Pal.LeafA, new Vector3(Mathf.Cos(a) * 0.22f, 0.28f, Mathf.Sin(a) * 0.22f), new Vector3(0.26f, 0.48f, 0.26f));
                        Kit.Piece(ready, "HerbBloom", "sphere_low", Pal.FlowerLilac, new Vector3(Mathf.Cos(a) * 0.22f, 0.52f, Mathf.Sin(a) * 0.22f), Vector3.one * 0.14f);
                    }
                    break;
                case GatherVisualKind.Berry:
                    Kit.Piece(ready, "Bush", "sphere_low", Pal.LeafB, new Vector3(0f, 0.42f, 0f), new Vector3(1.1f, 0.82f, 1.0f));
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * Mathf.PI * 2f / 5f;
                        Kit.Piece(ready, "Berry", "sphere_low", Pal.FlowerRed, new Vector3(Mathf.Cos(a) * 0.42f, 0.52f + (i % 2) * 0.14f, Mathf.Sin(a) * 0.42f), Vector3.one * 0.14f);
                    }
                    break;
            }

            var node = go.AddComponent<GatherNode>();
            node.nodeId = nodeId;
            node.itemId = itemId;
            node.yieldCount = yieldCount;
            node.readyVisual = ready.gameObject;

            var interact = go.AddComponent<Interactable>();
            interact.kind = InteractionKind.Gather;
            interact.targetId = nodeId;
            interact.radius = 2.4f;
        }

        static void SpawnMonster(Transform parent, string name, MonsterArchetype kind, Vector3 pos)
        {
            var go = Kit.Group(name, parent, pos);
            var m = go.AddComponent<WildMonster>();
            m.archetype = kind;
        }

        static void OuterWorldBounds(Transform root)
        {
            var b = Kit.Group("OuterOpenWorldBounds", root).transform;
            Kit.Blocker(b, "Outer_West", new Vector3(-86f, 2f, 0f), new Vector3(1f, 5f, 88f));
            Kit.Blocker(b, "Outer_East", new Vector3(90f, 2f, 0f), new Vector3(1f, 5f, 88f));
            Kit.Blocker(b, "Outer_North", new Vector3(2f, 2f, 40f), new Vector3(180f, 5f, 1f));
            Kit.Blocker(b, "Outer_South", new Vector3(2f, 2f, -40f), new Vector3(180f, 5f, 1f));
        }
    }
}
