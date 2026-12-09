using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype.EditorTools
{
    /// <summary>
    /// The "[Life]" section: the places and props of the family story, shared by the generator (new scenes) and the
    /// scene updater (existing scenes). The Antler &amp; Hearth inn on the south side of the street, Wren's cabin over the
    /// west hedge, the trail post and the woods, Saturday market stalls, the memorial garden, and everything that shows
    /// how lives move on: the storm-damaged roof (and how it was mended), the wedding arch, Wren's bow over the inn door
    /// once she moves in, her cabin shut up, a pram on the terrace, Master Bram's hammer on the forge wall, the elders'
    /// chairs and hats, plaques in the memorial garden. Each piece is a WorldStateVisibility group driven by the world
    /// (see Conditions.cs), so it changes on its own as the days pass, in play and after fast-forwarding.
    /// Everything under [Life] is generated; the updater rebuilds it, so put your own props elsewhere.
    /// </summary>
    public static class TownLife
    {
        public static readonly Vector3 InnCenter = new Vector3(24.2f, 0f, -10.6f);
        public const float InnWidth = 7.2f, InnDepth = 5f, InnHeight = 3.2f;
        /// <summary>World z of the inn's front (street-side) wall.</summary>
        public static float InnFrontZ => InnCenter.z + InnDepth * 0.5f;
        public static readonly Vector3 InnDoor = new Vector3(22.6f, 0f, -8.1f);
        public static readonly Vector3 InnCounter = new Vector3(26.3f, 0f, -7.2f);
        public const float InnCounterTop = 0.7f;
        public static readonly Vector3 InnTable = new Vector3(21.0f, 0f, -6.4f);
        public const float InnTableTop = 0.62f;
        public static readonly Vector3 InnLadderFoot = new Vector3(20.3f, 0f, -10.0f);
        public static readonly Vector3 Woodshed = new Vector3(28.7f, 0f, -11.2f);
        public static readonly Vector3 WrenCabin = new Vector3(-36.5f, 0f, -2.0f);
        public static readonly Vector3 TrailPost = new Vector3(-29.4f, 0f, -3.7f);
        public static readonly Vector3 MemorialCenter = new Vector3(8.2f, 0f, -14.0f);
        public static readonly Vector3 ForgeWallHammer = new Vector3(1.3f, 2.05f, 8.42f);

        /// <summary>Trees from earlier builds that stood where the inn is; the scene updater removes them.</summary>
        public static readonly Vector3[] RemovedTrees = { new Vector3(27.5f, 0f, -12f), new Vector3(23.5f, 0f, -6.5f) };

        static readonly List<WorldStateVisibility> visibility = new List<WorldStateVisibility>();

        static Material C(string hex) => TownAssets.ColorMat(hex);

        public static GameObject Build(WorldState day1)
        {
            visibility.Clear();
            var root = new GameObject("[Life]");
            var t = root.transform;
            Inn(t);
            InnRoof(t);
            InnYard(t);
            InnWoodshed(t);
            WestEdge(t);
            Market(t);
            Wedding(t);
            Memorial(t);
            ElderTraces(t);
            Pickups(t);
            Apply(day1);
            return root;
        }

        // ------------------------------------------------------------------ the inn

        static void Inn(Transform root)
        {
            var inn = TownEnvironment.Cottage(root, "Inn_AntlerAndHearth", InnCenter, 180f, InnWidth, InnDepth, InnHeight,
                                              new[] { -2.1f }, 1.6f, true);
            // A second chimney and a lantern by the door make it read as the inn from the street.
            Kit.Box(inn, "KitchenChimney", Pal.Brick, new Vector3(-2.6f, InnHeight + 1.4f, 1.1f), new Vector3(0.5f, 2.2f, 0.5f));
            TownEnvironment.Lantern(root, "InnDoorLantern", new Vector3(21.6f, 0f, -7.75f), 2.3f, 1.4f, 5f);

            // Hanging sign: a board with a pair of antlers.
            var sign = Kit.Group("InnSign", root, new Vector3(23.6f, 0f, -7.6f)).transform;
            Kit.Box(sign, "Bracket", Pal.Timber, new Vector3(0f, 2.55f, -0.05f), new Vector3(0.08f, 0.08f, 0.9f));
            Kit.Box(sign, "Board", Pal.WoodLight, new Vector3(0f, 2.15f, 0.25f), new Vector3(0.05f, 0.55f, 0.75f));
            Kit.Box(sign, "BoardEdge", Pal.WoodDark, new Vector3(0f, 2.15f, 0.25f), new Vector3(0.04f, 0.6f, 0.8f));
            foreach (float side in new[] { -1f, 1f })
            {
                Kit.Piece(sign, "Antler", "cylinder", C("#E9DCC0"), new Vector3(0.035f, 2.2f, 0.25f + side * 0.14f), new Vector3(0.04f, 0.32f, 0.04f), new Vector3(side * 28f, 0f, 0f));
                Kit.Piece(sign, "AntlerTine", "cylinder", C("#E9DCC0"), new Vector3(0.035f, 2.3f, 0.25f + side * 0.08f), new Vector3(0.03f, 0.14f, 0.03f), new Vector3(-side * 35f, 0f, 0f));
            }
            Kit.Piece(sign, "Hearth", "sphere_low", C("#E07A3A"), new Vector3(0.035f, 2.0f, 0.25f), new Vector3(0.03f, 0.14f, 0.14f));

            // Outdoor serving counter under a striped awning (Hugo's spot).
            var counter = Kit.Group("ServingCounter", root, InnCounter).transform;
            Kit.Box(counter, "Counter", Pal.WoodMid, new Vector3(0f, InnCounterTop * 0.5f, 0f), new Vector3(1.8f, InnCounterTop, 0.5f), default, true);
            Kit.Box(counter, "CounterTop", Pal.WoodLight, new Vector3(0f, InnCounterTop + 0.02f, 0f), new Vector3(1.9f, 0.04f, 0.6f));
            foreach (float x in new[] { -0.9f, 0.9f })
                Kit.Box(counter, "AwningPost", Pal.Timber, new Vector3(x, 1.25f, -0.55f), new Vector3(0.08f, 2.5f, 0.08f));
            for (int i = 0; i < 6; i++)
                Kit.Box(counter, "AwningStripe", i % 2 == 0 ? Pal.AwningRed : Pal.AwningCream, new Vector3(-0.85f + i * 0.34f, 2.45f, -0.05f), new Vector3(0.34f, 0.04f, 1.2f), new Vector3(-14f, 0f, 0f));
            for (int i = 0; i < 3; i++)
                Kit.Piece(counter, "Pie", "cylinder12", C("#D9A15A"), new Vector3(-0.6f + i * 0.32f, InnCounterTop + 0.07f, 0.05f), new Vector3(0.24f, 0.06f, 0.24f));
            Kit.Piece(counter, "Tankard", "cylinder12", Pal.MetalTool, new Vector3(0.55f, InnCounterTop + 0.09f, 0.05f), new Vector3(0.1f, 0.14f, 0.1f));
            Kit.Piece(counter, "StewPot", "cylinder12", Pal.MetalDark, new Vector3(0.25f, InnCounterTop + 0.11f, -0.05f), new Vector3(0.26f, 0.18f, 0.26f));
        }

        /// <summary>
        /// The front roof slab of the inn, rebuilt as an empty pivot with the same angle as Cottage's roof, so damage
        /// and repairs sit flush on it. Day 5 morning: a hole and buckets. From noon (and for good): new cedar
        /// shingles if the player brought them, else Wren's mismatched planks.
        /// </summary>
        static void InnRoof(Transform root)
        {
            var group = Kit.Group("InnRoof_States", root, InnCenter, 180f).transform;
            float roofH = InnDepth * 0.42f;
            float angle = Mathf.Atan2(roofH, InnDepth * 0.5f);
            float length = (InnDepth * 0.5f + 0.4f) / Mathf.Cos(angle);
            var pivot = new GameObject("FrontSlabPivot").transform;
            pivot.SetParent(group, false);
            pivot.localPosition = new Vector3(0f, InnHeight + roofH, 0f);
            pivot.localRotation = Quaternion.Euler(-angle * Mathf.Rad2Deg, 0f, 0f);
            const float top = 0.17f;
            // Local x on the slab: the inn is turned round, so -1.3 is towards the street's east.
            var spot = new Vector3(-1.3f, top, -length * 0.52f);

            var hole = Visual(pivot, "Roof_StormHole", "flag:roof_leaking & hour<12");
            Kit.Box(hole, "Hole", C("#2A2522"), spot, new Vector3(1.4f, 0.02f, 1.0f));
            Kit.Box(hole, "Rafter", Pal.WoodDark, spot + new Vector3(0f, 0.01f, 0f), new Vector3(0.08f, 0.04f, 1.0f));
            for (int i = 0; i < 3; i++)
                Kit.Box(hole, "LooseShingle", Pal.Roof, spot + new Vector3(-0.8f + i * 0.7f, 0.04f, 0.55f - i * 0.1f), new Vector3(0.3f, 0.03f, 0.22f), new Vector3(0f, 20f * i - 15f, 8f));

            var fixedRoof = Visual(pivot, "Roof_NewCedarShingles", "flag:roof_fixed | flag:roof_leaking & flag:shingles_delivered & hour>=12");
            for (int r = 0; r < 4; r++)
                for (int i = 0; i < 6; i++)
                    Kit.Box(fixedRoof, "CedarShingle", C(i % 2 == 0 ? "#C98A5A" : "#B87A4C"), spot + new Vector3(-0.65f + i * 0.26f + (r % 2) * 0.13f, 0.02f, -0.4f + r * 0.27f), new Vector3(0.25f, 0.03f, 0.3f));

            var patched = Visual(pivot, "Roof_PatchedWithPlanks", "flag:roof_patched | flag:roof_leaking & !flag:shingles_delivered & hour>=12");
            var planks = new[] { Pal.Pine, Pal.WoodLight, Pal.PineRed };
            for (int i = 0; i < 3; i++)
                Kit.Box(patched, "SparePlank", planks[i], spot + new Vector3(0f, 0.025f + i * 0.005f, -0.35f + i * 0.35f), new Vector3(1.6f, 0.04f, 0.3f), new Vector3(0f, -6f + i * 5f, 0f));
            for (int i = 0; i < 6; i++)
                Kit.Piece(patched, "NailHead", "sphere_low", Pal.MetalDark, spot + new Vector3(-0.7f + (i % 2) * 1.4f, 0.06f, -0.35f + (i / 2) * 0.35f), Vector3.one * 0.04f);

            // Buckets under the drips and the ladder against the west gable, the morning after the storm.
            var storm = Visual(root, "Inn_StormMorning", "flag:roof_leaking");
            foreach (var p in new[] { new Vector3(24.6f, 0f, -7.8f), new Vector3(25.0f, 0f, -7.65f) })
            {
                Kit.Piece(storm, "Bucket", "cylinder12", Pal.WoodMid, p + new Vector3(0f, 0.16f, 0f), new Vector3(0.3f, 0.32f, 0.3f));
                Kit.Piece(storm, "BucketWater", "cylinder12", Pal.Water, p + new Vector3(0f, 0.3f, 0f), new Vector3(0.26f, 0.01f, 0.26f));
            }
            var ladder = Kit.Group("Ladder", storm, InnLadderFoot).transform;
            foreach (float z in new[] { -0.25f, 0.25f })
                Kit.Box(ladder, "Rail", Pal.WoodLight, new Vector3(0.18f, 1.65f, z), new Vector3(0.07f, 3.4f, 0.07f), new Vector3(0f, 0f, -8f));
            for (int i = 0; i < 9; i++)
                Kit.Box(ladder, "Rung", Pal.WoodMid, new Vector3(0.05f + i * 0.045f, 0.3f + i * 0.36f, 0f), new Vector3(0.05f, 0.05f, 0.5f));
            var stack = Visual(root, "Inn_ShinglesStackedByLadder", "flag:roof_leaking & flag:shingles_delivered & hour<12");
            for (int i = 0; i < 4; i++)
                Kit.Box(stack, "CedarShingles", C("#C98A5A"), new Vector3(19.4f, 0.05f + i * 0.06f, -11.7f), new Vector3(0.5f, 0.05f, 0.32f), new Vector3(0f, i * 7f, 0f));
        }

        static void InnYard(Transform root)
        {
            // Terrace table where the regulars eat (and where courting couples have supper).
            var table = Kit.Group("InnTerraceTable", root, InnTable).transform;
            Kit.Box(table, "Top", Pal.WoodLight, new Vector3(0f, InnTableTop, 0f), new Vector3(1.9f, 0.06f, 0.85f), default, true);
            foreach (float x in new[] { -0.8f, 0.8f })
                Kit.Box(table, "Leg", Pal.WoodDark, new Vector3(x, InnTableTop * 0.5f, 0f), new Vector3(0.08f, InnTableTop, 0.7f));
            Kit.Box(table, "Bench", Pal.WoodMid, new Vector3(0f, 0.32f, -0.7f), new Vector3(1.8f, 0.06f, 0.3f));
            Kit.Piece(table, "Candle", "cylinder12", Pal.Paper, new Vector3(0f, InnTableTop + 0.08f, 0f), new Vector3(0.05f, 0.12f, 0.05f));
            Kit.Piece(table, "Bowl", "dome", Pal.WoodMid, new Vector3(-0.45f, InnTableTop + 0.05f, 0.1f), new Vector3(0.22f, 0.1f, 0.22f));
            Kit.Piece(table, "Bowl", "dome", Pal.WoodMid, new Vector3(0.45f, InnTableTop + 0.05f, 0.1f), new Vector3(0.22f, 0.1f, 0.22f));

            // Courting: a jug of flowers on the table (Close to Engaged), a second candle once they're married.
            var courting = Visual(root, "InnTable_FlowersForTwo", "bond:hugo.wren>=Close & bond:hugo.wren<=Engaged");
            Kit.Piece(courting, "Jug", "cylinder12", Pal.CanGreen, InnTable + new Vector3(0.2f, InnTableTop + 0.08f, -0.1f), new Vector3(0.1f, 0.16f, 0.1f));
            Kit.Piece(courting, "Bloom", "sphere_low", Pal.FlowerYellow, InnTable + new Vector3(0.18f, InnTableTop + 0.22f, -0.1f), Vector3.one * 0.08f);
            Kit.Piece(courting, "Bloom", "sphere_low", Pal.FlowerLilac, InnTable + new Vector3(0.24f, InnTableTop + 0.2f, -0.08f), Vector3.one * 0.07f);

            // Wren lives at the inn: her bow over the door, her boots on the step.
            var wrensThings = Visual(root, "Inn_WrensBowAndBoots", "married:wren & lives:wren==inn_rooms");
            var bow = Kit.Group("Bow", wrensThings, new Vector3(InnDoor.x + 0.9f, 2.2f, InnFrontZ + 0.06f)).transform;
            Kit.Piece(bow, "Limb", "cylinder", Pal.WoodDark, new Vector3(0f, 0.22f, 0f), new Vector3(0.04f, 0.5f, 0.04f), new Vector3(0f, 0f, 14f));
            Kit.Piece(bow, "Limb", "cylinder", Pal.WoodDark, new Vector3(0f, -0.22f, 0f), new Vector3(0.04f, 0.5f, 0.04f), new Vector3(0f, 0f, -14f));
            Kit.Box(bow, "String", Pal.Rope, new Vector3(0.1f, 0f, 0f), new Vector3(0.01f, 0.9f, 0.01f));
            foreach (float x in new[] { -0.12f, 0.12f })
                Kit.Piece(wrensThings, "Boot", "cylinder12", C("#3E2C1E"), new Vector3(InnDoor.x - 0.7f + x, 0.16f, InnFrontZ + 0.3f), new Vector3(0.14f, 0.32f, 0.16f));

            // A child at the inn: a pram on the terrace and a little washing line.
            var baby = Visual(root, "Inn_PramAndWashing", "children:hugo>=1");
            var pram = Kit.Group("Pram", baby, new Vector3(20.0f, 0f, -7.3f), 20f).transform;
            Kit.Box(pram, "Basket", C("#7FA7C9"), new Vector3(0f, 0.55f, 0f), new Vector3(0.45f, 0.32f, 0.75f));
            Kit.Piece(pram, "Hood", "dome", C("#5E86A8"), new Vector3(0f, 0.72f, -0.2f), new Vector3(0.46f, 0.36f, 0.4f), new Vector3(-90f, 0f, 0f));
            Kit.Box(pram, "Handle", Pal.MetalDark, new Vector3(0f, 0.85f, 0.45f), new Vector3(0.4f, 0.04f, 0.04f));
            foreach (float x in new[] { -0.24f, 0.24f })
                foreach (float z in new[] { -0.28f, 0.28f })
                    Kit.Piece(pram, "Wheel", "cylinder12", Pal.MetalDark, new Vector3(x, 0.18f, z), new Vector3(0.3f, 0.03f, 0.3f), new Vector3(0f, 0f, 90f));
            // Wooden blocks and a little shirt drying on the pram handle.
            var blocks = new[] { C("#F2D4D8"), C("#CFE3F2"), C("#F4E3B0") };
            for (int i = 0; i < 3; i++)
                Kit.Box(baby, "ToyBlock", blocks[i], new Vector3(19.5f + i * 0.14f, 0.06f + (i == 2 ? 0.11f : 0f), -6.9f + (i == 2 ? 0.07f : i * 0.02f)), Vector3.one * 0.11f, new Vector3(0f, i * 25f, 0f));
            Kit.Box(baby, "LittleShirt", C("#CFE3F2"), new Vector3(20.15f, 0.78f, -6.88f), new Vector3(0.26f, 0.22f, 0.02f), new Vector3(0f, 20f, 0f));
        }

        static void InnWoodshed(Transform root)
        {
            var shed = Kit.Group("InnWoodshed", root, Woodshed).transform;
            Kit.Box(shed, "Floor", Pal.WoodDark, new Vector3(0f, 0.05f, 0f), new Vector3(1.3f, 0.1f, 1.7f), default, true);
            foreach (float x in new[] { -0.6f, 0.6f })
                foreach (float z in new[] { -0.8f, 0.8f })
                    Kit.Box(shed, "Post", Pal.Timber, new Vector3(x, 0.9f, z), new Vector3(0.08f, 1.8f, 0.08f));
            Kit.Box(shed, "Roof", Pal.Roof, new Vector3(0f, 1.85f, 0f), new Vector3(1.5f, 0.08f, 1.95f), new Vector3(8f, 0f, 0f));
            for (int i = 0; i < 10; i++)
                Kit.Piece(shed, "Log", "cylinder", i % 3 == 0 ? Pal.AshPale : Pal.WoodMid, new Vector3(-0.45f + (i % 5) * 0.22f, 0.22f + (i / 5) * 0.2f, -0.1f), new Vector3(0.18f, 1.1f, 0.18f), new Vector3(90f, 0f, 0f));
            Kit.Box(shed, "Step", Pal.StoneLight, new Vector3(0f, 0.06f, 1.05f), new Vector3(0.9f, 0.12f, 0.4f));
            Kit.Blocker(shed, "ShedCollider", new Vector3(0f, 0.9f, 0f), new Vector3(1.3f, 1.8f, 1.7f));
        }

        // ------------------------------------------------------------------ the west edge: trail post, Wren's cabin, the woods

        static void WestEdge(Transform root)
        {
            var post = Kit.Group("WestTrailPost", root, TrailPost).transform;
            Kit.Box(post, "Post", Pal.Timber, new Vector3(0f, 0.9f, 0f), new Vector3(0.12f, 1.8f, 0.12f), default, true);
            Kit.Box(post, "Arrow_WestTrail", Pal.WoodLight, new Vector3(-0.3f, 1.55f, 0f), new Vector3(0.7f, 0.18f, 0.04f));
            Kit.Piece(post, "ArrowTip", "prism", Pal.WoodLight, new Vector3(-0.72f, 1.55f, 0f), new Vector3(0.18f, 0.2f, 0.04f), new Vector3(0f, 0f, 90f));
            Kit.Box(post, "Arrow_Town", Pal.WoodLight, new Vector3(0.28f, 1.3f, 0f), new Vector3(0.62f, 0.16f, 0.04f));
            Kit.Piece(post, "RangerHorn", "cone", C("#E9DCC0"), new Vector3(0.1f, 1.1f, 0.08f), new Vector3(0.08f, 0.22f, 0.08f), new Vector3(0f, 0f, 70f));
            TownEnvironment.FlowerPatch(root, new Vector3(-30.6f, 0f, -5.6f), 1.5f, 1.0f);

            // A stile over the hedge where the trail leaves town.
            var stile = Kit.Group("HedgeStile", root, new Vector3(-30.6f, 0f, -1.2f)).transform;
            Kit.Box(stile, "Step", Pal.WoodMid, new Vector3(0f, 0.35f, 0f), new Vector3(0.35f, 0.08f, 0.9f));
            foreach (float z in new[] { -0.45f, 0.45f })
                Kit.Box(stile, "Post", Pal.Timber, new Vector3(-0.3f, 0.7f, z), new Vector3(0.1f, 1.4f, 0.1f));
            Kit.Box(stile, "Rail", Pal.WoodLight, new Vector3(-0.3f, 1.25f, 0f), new Vector3(0.08f, 0.08f, 1.0f));

            // Wren's cabin, just beyond the hedge.
            var cabin = TownEnvironment.Cottage(root, "Cabin_Wren", WrenCabin, -90f, 4.4f, 3.6f, 2.4f, new float[0], 0.8f, true, 0.5f);
            Kit.Box(cabin, "Window", Pal.WindowDark, new Vector3(-1.1f, 1.45f, -1.83f), new Vector3(0.7f, 0.6f, 0.04f));
            Kit.Box(cabin, "WindowFrame", Pal.Timber, new Vector3(-1.1f, 1.45f, -1.81f), new Vector3(0.82f, 0.72f, 0.03f));
            for (int i = 0; i < 4; i++)
                Kit.Box(cabin, "LogCourse", Pal.WoodMid, new Vector3(0f, 0.45f + i * 0.5f, -1.83f), new Vector3(4.4f, 0.06f, 0.03f));
            Kit.Piece(cabin, "AntlerRack", "cone", C("#E9DCC0"), new Vector3(0.8f, 2.25f, -1.86f), new Vector3(0.3f, 0.12f, 0.05f), new Vector3(0f, 0f, 180f));

            var smoke = Visual(root, "Cabin_ChimneySmoke", "!vacant:wren_cabin & !away:wren");
            for (int i = 0; i < 3; i++)
                Kit.Piece(smoke, "Smoke", "sphere_low", C("#C9CDD1"), WrenCabin + new Vector3(-0.65f + i * 0.2f, 5.0f + i * 0.45f, 1.23f), Vector3.one * (0.35f + i * 0.15f));
            var shut = Visual(root, "Cabin_ShutUp", "vacant:wren_cabin");
            Kit.Box(shut, "BoardOverWindow", Pal.Pine, new Vector3(WrenCabin.x + 1.9f, 1.45f, WrenCabin.z - 1.1f), new Vector3(0.05f, 0.14f, 0.95f), new Vector3(20f, 0f, 0f));
            Kit.Box(shut, "BoardOverWindow", Pal.PineRed, new Vector3(WrenCabin.x + 1.9f, 1.45f, WrenCabin.z - 1.1f), new Vector3(0.05f, 0.14f, 0.95f), new Vector3(-20f, 0f, 0f));
            var toLet = Kit.Group("ToLetSign", shut, new Vector3(-31.9f, 0f, -3.2f)).transform;
            Kit.Box(toLet, "Post", Pal.Timber, new Vector3(0f, 0.6f, 0f), new Vector3(0.08f, 1.2f, 0.08f));
            Kit.Box(toLet, "Notice", Pal.Paper, new Vector3(0.05f, 1.05f, 0f), new Vector3(0.03f, 0.35f, 0.45f));

            // The west woods: ferns and a log by the hedge where the ranger keeps watch.
            var woods = Kit.Group("WestWoodsEdge", root, new Vector3(-30.2f, 0f, 10.8f)).transform;
            TownEnvironment.PlantTree(woods, new Vector3(-30.9f, 0f, 12.2f), 0.85f, Pal.LeafB);
            TownEnvironment.Bush(root, new Vector3(-30.6f, 0f, 9.0f), 0.7f, Pal.LeafC);
            TownEnvironment.Bush(root, new Vector3(-29.7f, 0f, 12.9f), 0.6f, Pal.LeafA);
            Kit.Piece(woods, "Log", "cylinder", Pal.Bark, new Vector3(0.9f, 0.2f, 1.7f), new Vector3(0.4f, 1.4f, 0.4f), new Vector3(90f, 30f, 0f));
        }

        // ------------------------------------------------------------------ the square: market, wedding, memorial

        static void Market(Transform root)
        {
            var market = Visual(root, "SaturdayMarket", "weekday==Sat & hour>=8 & hour<15");
            Stall(market, new Vector3(10.6f, 0f, -8.9f), Pal.AwningRed, new[] { Pal.Apple, Pal.Cabbage, Pal.Pumpkin });
            Stall(market, new Vector3(13.0f, 0f, -9.0f), C("#5E86A8"), new[] { Pal.Wool, Pal.Paper, C("#D9A15A") });
        }

        static void Stall(Transform parent, Vector3 position, Material awning, Material[] goods)
        {
            var s = Kit.Group("MarketStall", parent, position).transform;
            Kit.Box(s, "Table", Pal.WoodLight, new Vector3(0f, 0.7f, 0f), new Vector3(1.6f, 0.06f, 0.7f));
            foreach (float x in new[] { -0.75f, 0.75f })
            {
                Kit.Box(s, "Leg", Pal.WoodDark, new Vector3(x, 0.35f, 0f), new Vector3(0.07f, 0.7f, 0.6f));
                Kit.Box(s, "AwningPost", Pal.Timber, new Vector3(x, 1.1f, -0.3f), new Vector3(0.07f, 2.2f, 0.07f));
            }
            Kit.Box(s, "Awning", awning, new Vector3(0f, 2.15f, 0.05f), new Vector3(1.8f, 0.04f, 1.0f), new Vector3(-16f, 0f, 0f));
            Kit.Box(s, "AwningTrim", Pal.AwningCream, new Vector3(0f, 2.02f, 0.53f), new Vector3(1.8f, 0.14f, 0.02f));
            for (int i = 0; i < 6; i++)
                Kit.Piece(s, "Goods", "sphere_low", goods[i % goods.Length], new Vector3(-0.55f + (i % 3) * 0.55f, 0.82f, -0.12f + (i / 3) * 0.24f), new Vector3(0.24f, 0.16f, 0.2f));
            Kit.Blocker(s, "StallCollider", new Vector3(0f, 0.5f, 0f), new Vector3(1.6f, 1f, 0.7f));
        }

        static void Wedding(Transform root)
        {
            // From the engagement to the Sunday wedding: an arch in front of the stage and bunting over the square.
            var prep = Visual(root, "Wedding_ArchAndBunting", "engaged:hugo");
            var arch = Kit.Group("WeddingArch", prep, new Vector3(15f, 0f, -9.3f)).transform;
            foreach (float x in new[] { -1.1f, 1.1f })
                Kit.Box(arch, "ArchPost", Pal.WoodLight, new Vector3(x, 1.1f, 0f), new Vector3(0.1f, 2.2f, 0.1f));
            Kit.Piece(arch, "ArchTop", "ring", Pal.WoodLight, new Vector3(0f, 2.2f, 0f), new Vector3(2.3f, 0.3f, 1.2f), new Vector3(90f, 0f, 0f));
            var colours = new[] { Pal.FlowerRed, Pal.FlowerYellow, Pal.FlowerPink, Pal.FlowerWhite, Pal.FlowerLilac };
            for (int i = 0; i < 18; i++)
            {
                float x = -1.5f + i * 0.18f;
                Kit.Box(prep, "Bunting", colours[i % colours.Length], new Vector3(9f + x * 3f, 3.0f - Mathf.Abs(x) * 0.2f, -4.6f), new Vector3(0.3f, 0.3f, 0.02f), new Vector3(0f, 0f, 45f));
            }

            // Whose flowers decorate it depends on whether the player picked wildflowers for Hugo.
            var wild = Visual(root, "WeddingArch_Wildflowers", "engaged:hugo & flag:flowers_delivered");
            var wildColours = new[] { C("#6E8FD1"), Pal.FlowerYellow, Pal.FlowerWhite, Pal.FlowerLilac };
            ArchFlowers(wild, wildColours);
            var garden = Visual(root, "WeddingArch_GardenFlowers", "engaged:hugo & flag:flowers_substitute & !flag:flowers_delivered");
            ArchFlowers(garden, new[] { Pal.FlowerPink, Pal.FlowerRed, Pal.FlowerWhite });
        }

        static void ArchFlowers(Transform parent, Material[] colours)
        {
            for (int i = 0; i < 14; i++)
            {
                float a = Mathf.PI * i / 13f;
                var p = new Vector3(15f + Mathf.Cos(a) * 1.15f, 2.2f + Mathf.Sin(a) * 0.65f, -9.3f);
                Kit.Piece(parent, "Flower", "sphere_low", colours[i % colours.Length], p, Vector3.one * 0.16f);
            }
            foreach (float x in new[] { -1.1f, 1.1f })
                for (int i = 0; i < 4; i++)
                    Kit.Piece(parent, "Flower", "sphere_low", colours[(i + 1) % colours.Length], new Vector3(15f + x, 0.5f + i * 0.4f, -9.22f), Vector3.one * 0.14f);
        }

        static void Memorial(Transform root)
        {
            var m = Kit.Group("MemorialGarden", root, MemorialCenter).transform;
            for (int i = 0; i < 9; i++)
            {
                float a = Mathf.PI * (0.1f + 0.8f * i / 8f);
                Kit.Piece(m, "LowHedge", "sphere_low", Pal.Hedge, new Vector3(Mathf.Cos(a) * 1.5f, 0.25f, -Mathf.Sin(a) * 0.9f), new Vector3(0.6f, 0.5f, 0.5f));
            }
            Kit.Box(m, "Flagstone", Pal.StoneLight, new Vector3(0f, 0.02f, 0.2f), new Vector3(2.4f, 0.04f, 1.3f));
            // One plaque for each of the old residents, set the morning after they pass, with a sign of their trade.
            Plaque(root, "Plaque_MasterBram", "mark:died_bram", MemorialCenter + new Vector3(-0.8f, 0f, -0.3f), "anvil");
            Plaque(root, "Plaque_Otto", "mark:died_otto", MemorialCenter + new Vector3(0f, 0f, -0.45f), "ledger");
            Plaque(root, "Plaque_Mabel", "mark:died_mabel", MemorialCenter + new Vector3(0.8f, 0f, -0.3f), "rose");
        }

        static void Plaque(Transform root, string name, string condition, Vector3 position, string emblem)
        {
            var p = Visual(root, name, condition);
            Kit.Box(p, "Stone", Pal.Stone, position + new Vector3(0f, 0.3f, 0f), new Vector3(0.5f, 0.6f, 0.14f), new Vector3(-6f, 0f, 0f));
            Kit.Box(p, "Face", Pal.StoneLight, position + new Vector3(0f, 0.34f, 0.075f), new Vector3(0.38f, 0.36f, 0.01f), new Vector3(-6f, 0f, 0f));
            var e = position + new Vector3(0f, 0.38f, 0.09f);
            switch (emblem)
            {
                case "anvil":
                    Kit.Box(p, "Emblem", Pal.MetalDark, e, new Vector3(0.18f, 0.05f, 0.02f));
                    Kit.Box(p, "Emblem", Pal.MetalDark, e + new Vector3(0f, -0.05f, 0f), new Vector3(0.06f, 0.06f, 0.02f));
                    break;
                case "ledger":
                    Kit.Box(p, "Emblem", Pal.BookRed, e, new Vector3(0.16f, 0.12f, 0.02f));
                    break;
                default:
                    Kit.Piece(p, "Emblem", "sphere_low", Pal.FlowerPink, e, new Vector3(0.1f, 0.1f, 0.03f));
                    break;
            }
            for (int i = 0; i < 3; i++)
                Kit.Piece(p, "Posy", "sphere_low", i == 1 ? Pal.FlowerWhite : Pal.FlowerYellow, position + new Vector3(-0.12f + i * 0.12f, 0.07f, 0.22f), Vector3.one * 0.1f);
        }

        // ------------------------------------------------------------------ what the elders leave behind

        static void ElderTraces(Transform root)
        {
            // Master Bram's hammer on the wall above the anvil, once he has handed the forge down.
            var hammer = Visual(root, "Forge_BramsHammerOnTheWall", "flag:bram_hammer_on_wall");
            foreach (float x in new[] { -0.25f, 0.25f })
                Kit.Piece(hammer, "Peg", "cylinder", Pal.WoodDark, ForgeWallHammer + new Vector3(x, -0.05f, 0.02f), new Vector3(0.03f, 0.08f, 0.03f), new Vector3(90f, 0f, 0f));
            var held = Kit.Prefab(TownAssets.PropPrefab("hammer"), hammer, "BramsHammer", Vector3.zero, new Vector3(0f, 0f, 90f));
            if (held != null) held.transform.position = ForgeWallHammer + new Vector3(0.25f, 0f, -0.02f);

            // Bram's stool by the forge where he sits and advises (his cap stays on it after he's gone).
            var stool = Visual(root, "Forge_BramsStool", "retired:bram | mark:died_bram");
            var stoolPos = new Vector3(4.3f, 0f, 4.7f);
            Kit.Piece(stool, "Seat", "cylinder12", Pal.WoodMid, stoolPos + new Vector3(0f, 0.42f, 0f), new Vector3(0.42f, 0.06f, 0.42f));
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f;
                Kit.Box(stool, "Leg", Pal.WoodDark, stoolPos + new Vector3(Mathf.Cos(a) * 0.13f, 0.2f, Mathf.Sin(a) * 0.13f), new Vector3(0.05f, 0.42f, 0.05f));
            }
            var cap = Visual(root, "Forge_BramsCapOnStool", "mark:died_bram");
            Kit.Piece(cap, "Cap", "dome", C("#4A4A52"), stoolPos + new Vector3(0f, 0.5f, 0f), new Vector3(0.28f, 0.12f, 0.28f));
            Kit.Box(cap, "Peak", C("#3A3A42"), stoolPos + new Vector3(0f, 0.46f, 0.14f), new Vector3(0.2f, 0.02f, 0.1f));

            // Otto's chair outside the shop when he's retired; his folded newspaper on it after he's gone.
            var chair = Visual(root, "Shop_OttosChair", "retired:otto | mark:died_otto");
            var chairPos = new Vector3(9.4f, 0f, 4.6f);
            Kit.Box(chair, "Seat", Pal.WoodMid, chairPos + new Vector3(0f, 0.42f, 0f), new Vector3(0.48f, 0.06f, 0.45f));
            Kit.Box(chair, "Back", Pal.WoodMid, chairPos + new Vector3(0f, 0.75f, 0.22f), new Vector3(0.48f, 0.6f, 0.05f));
            foreach (float x in new[] { -0.2f, 0.2f })
                foreach (float z in new[] { -0.18f, 0.18f })
                    Kit.Box(chair, "Leg", Pal.WoodDark, chairPos + new Vector3(x, 0.2f, z), new Vector3(0.05f, 0.42f, 0.05f));
            var paper = Visual(root, "Shop_OttosNewspaper", "mark:died_otto");
            Kit.Box(paper, "Newspaper", Pal.Paper, chairPos + new Vector3(0f, 0.47f, 0f), new Vector3(0.3f, 0.03f, 0.22f), new Vector3(0f, 15f, 0f));

            // Mabel's straw hat on the garden gate post once she has handed the garden on.
            var hat = Visual(root, "Garden_MabelsHatOnTheGate", "retired:mabel | mark:died_mabel");
            var hatPos = new Vector3(-12.2f, 1.02f, -4.2f);
            Kit.Piece(hat, "Brim", "cylinder12", Pal.Straw, hatPos, new Vector3(0.5f, 0.02f, 0.5f), new Vector3(0f, 0f, 8f));
            Kit.Piece(hat, "Crown", "dome", Pal.Straw, hatPos + new Vector3(0f, 0.07f, 0f), new Vector3(0.24f, 0.12f, 0.24f), new Vector3(0f, 0f, 8f));
            Kit.Piece(hat, "Flower", "sphere_low", Pal.FlowerPink, hatPos + new Vector3(0.1f, 0.09f, 0.08f), Vector3.one * 0.07f);
        }

        // ------------------------------------------------------------------ pickups that appear with life events

        static void Pickups(Transform root)
        {
            // The storm: Otto's spare cedar shingles behind the festival stage.
            var shingles = Pickup(root, "Shingles_Pickup", "pickup_shingles", new Vector3(13.9f, 0f, -13.4f), "flag:roof_leaking & !flag:shingles_taken");
            for (int i = 0; i < 5; i++)
                Kit.Box(shingles, "Shingles", C(i % 2 == 0 ? "#C98A5A" : "#B87A4C"), new Vector3(0f, 0.05f + i * 0.07f, 0f), new Vector3(0.6f, 0.06f, 0.36f), new Vector3(0f, i * 6f, 0f));
            Kit.Box(shingles, "Twine", Pal.Rope, new Vector3(0f, 0.2f, 0f), new Vector3(0.62f, 0.36f, 0.02f));

            // The wedding: wildflowers by the west trail post.
            var flowers = Pickup(root, "Wildflowers_Pickup", "pickup_wildflowers", TrailPost + new Vector3(0.6f, 0f, -0.9f), "goal:hugo.wedding_flowers==Blocked & !flag:wildflowers_taken");
            var wildColours = new[] { C("#6E8FD1"), Pal.FlowerYellow, Pal.FlowerWhite, Pal.FlowerLilac };
            for (int i = 0; i < 9; i++)
            {
                var p = new Vector3(-0.25f + (i % 3) * 0.22f, 0.3f + (i / 3) * 0.08f, -0.2f + (i / 3) * 0.2f);
                Kit.Piece(flowers, "Stem", "cylinder", Pal.LeafB, p + new Vector3(0f, -0.15f, 0f), new Vector3(0.02f, 0.3f, 0.02f));
                Kit.Piece(flowers, "Bloom", "sphere_low", wildColours[i % wildColours.Length], p, Vector3.one * 0.13f);
            }

            // The first baby: the crate Otto set aside, on the shop step.
            var crate = Pickup(root, "BabySupplies_Pickup", "pickup_baby_supplies", new Vector3(12.9f, 0f, 5.2f), "flag:baby_supplies_ready & !flag:baby_supplies_taken");
            Kit.Box(crate, "Crate", Pal.Pine, new Vector3(0f, 0.22f, 0f), new Vector3(0.6f, 0.44f, 0.45f));
            Kit.Box(crate, "Blanket", C("#CFE3F2"), new Vector3(0f, 0.46f, 0f), new Vector3(0.5f, 0.06f, 0.36f));
            Kit.Piece(crate, "Rattle", "sphere_low", C("#F2D4D8"), new Vector3(0.15f, 0.53f, -0.05f), Vector3.one * 0.1f);
            Kit.Box(crate, "Ribbon", Pal.FlowerRed, new Vector3(0f, 0.3f, -0.23f), new Vector3(0.62f, 0.05f, 0.01f));

            // Bram's retirement: his old hammer, left by the inn woodshed after he mended the door.
            var hammer = Pickup(root, "BramsHammer_Pickup", "pickup_bram_hammer", Woodshed + new Vector3(-0.2f, 0f, 1.05f), "flag:bram_hammer_lost & !flag:bram_hammer_taken");
            var prop = Kit.Prefab(TownAssets.PropPrefab("hammer"), hammer, "OldHammer", Vector3.zero, new Vector3(0f, 30f, 90f));
            if (prop != null) prop.transform.position = Woodshed + new Vector3(-0.2f, 0.16f, 1.05f);
        }

        static Transform Pickup(Transform root, string name, string pickupId, Vector3 position, string condition)
        {
            var go = Kit.Group(name, root, position);
            var i = go.AddComponent<Interactable>();
            i.kind = InteractionKind.Pickup;
            i.targetId = pickupId;
            i.radius = 1.8f;
            return Visual(go.transform, "Visible", condition);
        }

        // ------------------------------------------------------------------ helpers

        static Transform Visual(Transform parent, string name, string condition)
        {
            var v = Kit.Visibility(parent, name, condition, parent.position);
            v.transform.rotation = parent.rotation;
            visibility.Add(v);
            return v.transform;
        }

        static void Apply(WorldState day1)
        {
            if (day1 == null) day1 = TownDatabase.CreateNewWorld();
            foreach (var v in visibility) if (v != null) Kit.ApplyInitial(v, day1);
            visibility.Clear();
        }
    }
}
