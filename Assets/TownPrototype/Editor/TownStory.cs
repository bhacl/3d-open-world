using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype.EditorTools
{
    /// <summary>
    /// Second-iteration scene content, shared by the generator (new scenes) and the scene updater (existing scenes):
    /// work furniture sized to the residents (anvil, workbench, shop counter) and the "[Story]" section, which shows
    /// how Mabel's grafting story and the Wood for the Hoe quest change the street from day to day.
    /// Everything under [Story] is generated; the updater rebuilds it, so put your own props elsewhere.
    /// </summary>
    public static class TownStory
    {
        // Heights are sized to residents about three heads tall (shoulders at ~0.73 m), so tools reach the work.
        public const float AnvilFaceTop = 0.505f;
        public const float BenchSurface = 0.66f;
        public const float CounterSurface = 0.64f;
        /// <summary>The first build's bench surface; the bench props are lowered by the difference.</summary>
        public const float BenchSurfaceV1 = 0.95f;

        public static readonly Vector3 AnvilPosition = new Vector3(0.6f, 0f, 6.0f);
        public static readonly Vector3 BenchPosition = new Vector3(-2.4f, 0f, 5.4f);
        public static readonly Vector3 CounterPosition = new Vector3(14f, 0f, 5.85f);
        /// <summary>The rose bed's graft stems (front row of the bed).</summary>
        public static readonly float[] GraftX = { -8.9f, -8.0f, -7.1f };
        public const float GraftZ = -9.75f;
        public const float GraftUnionY = 0.6f;
        public static readonly Vector3 HayCartRaffia = new Vector3(-7f, 0f, 8.1f);

        public static readonly string[] BenchPropNames =
        {
            "Bench_HoeHeadWaitingForHandle", "Bench_HoeWithNewAshHandle", "Bench_SubstituteSlatHandle", "Bench_FinishedRepairNote"
        };

        static readonly List<WorldStateVisibility> visibility = new List<WorldStateVisibility>();

        // ------------------------------------------------------------------ furniture

        /// <summary>Rebuilds the children of the "Anvil" group: lower anvil, hot workpiece, sparks that fly from the hammer.</summary>
        public static void BuildAnvil(Transform anvil, WorldState day1)
        {
            ClearChildren(anvil);
            anvil.position = AnvilPosition;
            anvil.rotation = Quaternion.identity;
            Kit.Piece(anvil, "Stump", "cylinder12", Pal.WoodDark, new Vector3(0f, 0.13f, 0f), new Vector3(0.5f, 0.26f, 0.5f), default, true);
            Kit.Piece(anvil, "StumpRing", "cylinder12", Pal.Bark, new Vector3(0f, 0.262f, 0f), new Vector3(0.46f, 0.006f, 0.46f));
            Kit.Box(anvil, "Foot", Pal.MetalDark, new Vector3(0f, 0.285f, 0f), new Vector3(0.34f, 0.05f, 0.24f));
            Kit.Box(anvil, "Waist", Pal.MetalDark, new Vector3(0f, 0.37f, 0f), new Vector3(0.2f, 0.12f, 0.15f));
            Kit.Box(anvil, "Body", Pal.MetalDark, new Vector3(0f, 0.46f, 0f), new Vector3(0.6f, 0.08f, 0.24f));
            Kit.Box(anvil, "FacePlate", Pal.MetalTool, new Vector3(0.02f, AnvilFaceTop - 0.004f, 0f), new Vector3(0.56f, 0.01f, 0.22f));
            Kit.Piece(anvil, "Horn", "cone", Pal.MetalDark, new Vector3(-0.42f, 0.465f, 0f), new Vector3(0.15f, 0.26f, 0.15f), new Vector3(0f, 0f, 90f));
            Kit.Box(anvil, "Heel", Pal.MetalDark, new Vector3(0.34f, 0.47f, 0f), new Vector3(0.1f, 0.05f, 0.2f));
            Kit.Blocker(anvil, "AnvilCollider", new Vector3(0f, 0.3f, 0f), new Vector3(0.6f, 0.6f, 0.5f));

            // The piece Rowan (or Master Bram) is working: glows while they're at the anvil. The hammer lands on its left end.
            var hot = Vis(anvil, "HotWorkpiece", "doing:rowan.practice_repair | doing:rowan.fit_handle | doing:bram.practice_repair", AnvilPosition);
            Kit.Box(hot.transform, "Bar", Pal.HotIron, new Vector3(0.1f, AnvilFaceTop + 0.0125f, 0f), new Vector3(0.26f, 0.025f, 0.05f));
            Kit.Box(hot.transform, "BarTip", Pal.Coal, new Vector3(-0.02f, AnvilFaceTop + 0.0125f, 0f), new Vector3(0.04f, 0.027f, 0.055f));

            var sparks = Kit.Group("Sparks", anvil, AnvilPosition + new Vector3(0f, AnvilFaceTop + 0.03f, 0f));
            for (int i = 0; i < 9; i++)
                Kit.Piece(sparks.transform, "Spark", "sphere_low", Pal.Spark, Vector3.zero, Vector3.one * (i % 3 == 0 ? 0.035f : 0.025f));
            var light = Kit.PointLight(anvil, "SparkLight", new Vector3(0f, 0.75f, 0.1f), new Color(1f, 0.7f, 0.35f), 0.9f, 2.5f);
            light.enabled = false;

            var fx = anvil.GetComponent<ActivityEffect>();
            if (fx == null) fx = anvil.gameObject.AddComponent<ActivityEffect>();
            fx.npcId = "rowan,bram";
            fx.activities = "practice_repair,fit_handle";
            fx.effectRoot = sparks;
            fx.flickerLight = light;
            fx.baseIntensity = 0.9f;
            fx.flickerAmount = 0.3f;
            fx.pulseLightBoost = 2.2f;
            fx.sparkJitter = 0.22f;
            fx.burstUp = 1.7f;
            fx.gravity = 7f;
            fx.burstLifetime = 0.35f;
            fx.followContact = true;
            Apply(day1);
        }

        /// <summary>Rebuilds the children of the "Workbench" group at a height Rowan can work at.</summary>
        public static void BuildWorkbench(Transform bench)
        {
            ClearChildren(bench);
            bench.position = BenchPosition;
            bench.rotation = Quaternion.identity;
            float top = BenchSurface - 0.04f;
            Kit.Box(bench, "Top", Pal.WoodLight, new Vector3(0f, top, 0f), new Vector3(2.2f, 0.08f, 0.8f));
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -0.3f, 0.3f })
                    Kit.Box(bench, "Leg", Pal.WoodDark, new Vector3(x, (top - 0.04f) * 0.5f, z), new Vector3(0.1f, top - 0.04f, 0.1f));
            Kit.Box(bench, "Shelf", Pal.WoodMid, new Vector3(0f, 0.16f, 0f), new Vector3(2.0f, 0.05f, 0.6f));
            Kit.Box(bench, "Vise", Pal.MetalTool, new Vector3(0.85f, BenchSurface + 0.08f, -0.25f), new Vector3(0.22f, 0.16f, 0.18f));
            Kit.Box(bench, "ToolTray", Pal.WoodDark, new Vector3(-0.7f, BenchSurface + 0.02f, -0.28f), new Vector3(0.5f, 0.04f, 0.16f));
            Kit.Blocker(bench, "BenchCollider", new Vector3(0f, 0.4f, 0f), new Vector3(2.2f, 0.8f, 0.8f));
        }

        /// <summary>Moves the hoe-story props that sit on the bench down onto the lower bench top.</summary>
        public static void LowerBenchProps(Transform smithy)
        {
            float drop = BenchSurface - BenchSurfaceV1;
            foreach (var name in BenchPropNames)
            {
                var t = CharacterVisual.FindDeep(smithy, name);
                if (t != null) t.position += new Vector3(0f, drop, 0f);
            }
        }

        /// <summary>Rebuilds the children of the shop "Counter" group at a height Otto can write at.</summary>
        public static void BuildCounter(Transform counter)
        {
            ClearChildren(counter);
            counter.position = CounterPosition;
            counter.rotation = Quaternion.identity;
            float top = CounterSurface;
            Kit.Box(counter, "Body", Pal.WoodMid, new Vector3(0f, (top - 0.06f) * 0.5f, 0f), new Vector3(2.6f, top - 0.06f, 0.7f), default, true);
            Kit.Box(counter, "Top", Pal.WoodLight, new Vector3(0f, top - 0.03f, 0f), new Vector3(2.8f, 0.06f, 0.8f));
            Kit.Box(counter, "FrontPanel", Pal.WoodDark, new Vector3(0f, (top - 0.06f) * 0.5f, -0.352f), new Vector3(2.4f, top - 0.2f, 0.02f));
            Kit.Box(counter, "Basket", Pal.Straw, new Vector3(-0.85f, top + 0.08f, -0.1f), new Vector3(0.5f, 0.16f, 0.36f));
            for (int i = 0; i < 6; i++)
                Kit.Piece(counter, "Apple", "sphere_low", Pal.Apple, new Vector3(-1.0f + (i % 3) * 0.14f, top + 0.19f, -0.18f + (i / 3) * 0.14f), Vector3.one * 0.12f);
            for (int i = 0; i < 3; i++)
                Kit.Piece(counter, "Jar", "cylinder12", i == 1 ? Pal.FlowerYellow : Pal.Water, new Vector3(0.25f + i * 0.2f, top + 0.1f, -0.2f), new Vector3(0.14f, 0.2f, 0.14f));
            Kit.Box(counter, "ClothRoll", Pal.Banner, new Vector3(1.05f, top + 0.06f, -0.1f), new Vector3(0.5f, 0.12f, 0.12f));
            Kit.Box(counter, "Scales", Pal.MetalTool, new Vector3(0.95f, top + 0.03f, 0.22f), new Vector3(0.22f, 0.06f, 0.16f));
        }

        // ------------------------------------------------------------------ [Story]

        /// <summary>
        /// The "[Story]" section: how the street shows Mabel's grafting story and the hoe quest.
        /// Day 1 practice cuttings and the grafting book; Day 2 cut grafts waiting under a damp cloth, then bound with
        /// raffia (helped) ; Day 3 blooming grafts and roses on Otto's counter (helped) or slipped wool-bound grafts and a
        /// wool sample left at the shop (not helped). Also the raffia on the hay cart, which the player can take.
        /// </summary>
        public static GameObject BuildStorySection(WorldState day1)
        {
            visibility.Clear();
            var root = new GameObject("[Story]");
            var t = root.transform;
            RoseBed(t);
            GardenBench(t);
            BuildHayCartRaffia(t);
            ShopCounter(t);
            Apply(day1);
            return root;
        }

        static void RoseBed(Transform root)
        {
            var bed = Kit.Group("Mabel_RoseGrafts", root).transform;

            // Day 1: bare rootstock stems, the scions not yet grafted.
            var day1 = Vis(bed, "Day1_RootstockStems", "day==1", Vector3.zero);
            foreach (float x in GraftX) Stem(day1.transform, x, 0.55f, false);

            // Day 2, before binding: fresh cuts wrapped in a damp cloth.
            var waiting = Vis(bed, "Day2_CutsWaitingForBinding", "day==2 & !flag:twine_delivered", Vector3.zero);
            foreach (float x in GraftX)
            {
                Stem(waiting.transform, x, 0.68f, true);
                Kit.Piece(waiting.transform, "DampCloth", "sphere_low", Pal.Cloth, new Vector3(x, GraftUnionY, GraftZ), new Vector3(0.1f, 0.09f, 0.1f));
            }

            // Bound with raffia (helped): neat straw-coloured wraps, buds swelling.
            var raffia = Vis(bed, "Grafts_BoundWithRaffia", "flag:twine_delivered & !flag:grafting_learned", Vector3.zero);
            foreach (float x in GraftX)
            {
                Stem(raffia.transform, x, 0.72f, true);
                Kit.Piece(raffia.transform, "RaffiaWrap", "cylinder", Pal.Straw, new Vector3(x, GraftUnionY, GraftZ), new Vector3(0.06f, 0.08f, 0.06f));
                Kit.Piece(raffia.transform, "Bud", "sphere_low", Pal.LeafC, new Vector3(x, 0.76f, GraftZ), Vector3.one * 0.08f);
            }
            // After the grafts take, the raffia stays on the stems under the new blooms.
            var took = Vis(bed, "Grafts_RaffiaUnderBlooms", "flag:grafting_learned", Vector3.zero);
            foreach (float x in GraftX)
                Kit.Piece(took.transform, "RaffiaWrap", "cylinder", Pal.Straw, new Vector3(x, 0.42f, GraftZ), new Vector3(0.06f, 0.07f, 0.06f));

            // Day 3, not helped: one graft took (GraftedRose_1 blooms), two slipped: drooping scions, sagging wool,
            // and Mabel's fresh re-cuts bound with the last of her wool.
            var slipped = Vis(bed, "Grafts_SlippedWool", "flag:grafts_partial", Vector3.zero);
            Kit.Piece(slipped.transform, "WoolWrap", "cylinder", Pal.Wool, new Vector3(GraftX[0], 0.42f, GraftZ), new Vector3(0.06f, 0.06f, 0.06f));
            for (int i = 1; i < GraftX.Length; i++)
            {
                float x = GraftX[i];
                Stem(slipped.transform, x, 0.5f, false);
                Kit.Piece(slipped.transform, "SlippedScion", "cylinder", Pal.RoseWilted, new Vector3(x + 0.08f, 0.52f, GraftZ), new Vector3(0.03f, 0.22f, 0.03f), new Vector3(0f, 0f, -55f));
                Kit.Piece(slipped.transform, "DeadBud", "sphere_low", Pal.RoseWilted, new Vector3(x + 0.17f, 0.46f, GraftZ), Vector3.one * 0.06f);
                Kit.Piece(slipped.transform, "SaggingWool", "cylinder", Pal.Wool, new Vector3(x, 0.46f, GraftZ), new Vector3(0.075f, 0.05f, 0.075f), new Vector3(0f, 0f, 18f));
                Kit.Piece(slipped.transform, "FreshRecut", "cylinder", Pal.LeafB, new Vector3(x - 0.06f, 0.62f, GraftZ + 0.02f), new Vector3(0.028f, 0.18f, 0.028f), new Vector3(0f, 0f, 8f));
                Kit.Piece(slipped.transform, "NewWoolWrap", "cylinder", Pal.Wool, new Vector3(x - 0.06f, 0.56f, GraftZ + 0.02f), new Vector3(0.06f, 0.05f, 0.06f));
            }

            // A trug of practice cuttings beside the bed (Days 1-2).
            var trug = Vis(bed, "PracticeCuttings_Trug", "day<=2", new Vector3(-10.35f, 0f, -9.15f));
            Kit.Box(trug.transform, "Trug", Pal.WoodLight, new Vector3(0f, 0.08f, 0f), new Vector3(0.5f, 0.12f, 0.28f));
            Kit.Box(trug.transform, "Handle", Pal.WoodMid, new Vector3(0f, 0.22f, 0f), new Vector3(0.03f, 0.18f, 0.03f));
            for (int i = 0; i < 6; i++)
                Kit.Piece(trug.transform, "Cutting", "cylinder", Pal.LeafB, new Vector3(-0.16f + i * 0.065f, 0.16f, 0.02f * (i % 2)), new Vector3(0.02f, 0.26f, 0.02f), new Vector3(70f + i * 4f, 0f, 90f));
        }

        static void Stem(Transform parent, float x, float height, bool withScion)
        {
            Kit.Piece(parent, "Rootstock", "cylinder", Pal.WoodMid, new Vector3(x, 0.2f + (GraftUnionY - 0.2f) * 0.5f, GraftZ), new Vector3(0.035f, GraftUnionY - 0.2f, 0.035f));
            if (withScion)
                Kit.Piece(parent, "Scion", "cylinder", Pal.LeafB, new Vector3(x, GraftUnionY + (height - GraftUnionY) * 0.5f, GraftZ), new Vector3(0.028f, height - GraftUnionY, 0.028f));
        }

        static void GardenBench(Transform root)
        {
            // The grafting book waits on the bench whenever Mabel isn't reading it.
            var book = Vis(root, "Mabel_GraftingBookOnBench", "!doing:mabel.study", new Vector3(-19.4f, 0.47f, -11.6f));
            Kit.Box(book.transform, "Cover", Pal.BookGreen, Vector3.zero, new Vector3(0.22f, 0.04f, 0.28f), new Vector3(0f, 18f, 0f));
            Kit.Box(book.transform, "Pages", Pal.Paper, new Vector3(0f, 0.004f, 0f), new Vector3(0.2f, 0.036f, 0.26f), new Vector3(0f, 18f, 0f));
            Kit.Piece(book.transform, "CoverRose", "sphere_low", Pal.FlowerPink, new Vector3(0f, 0.022f, 0f), new Vector3(0.07f, 0.012f, 0.07f), new Vector3(0f, 18f, 0f));
        }

        static void BuildHayCartRaffia(Transform root)
        {
            // Pickup: the spare raffia bundle hanging off the back of the hay cart (Otto's clue on Day 2).
            var pickupRoot = Kit.Group("Raffia_Pickup", root, HayCartRaffia);
            var pickup = pickupRoot.AddComponent<Interactable>();
            pickup.kind = InteractionKind.Pickup;
            pickup.targetId = "pickup_raffia";
            pickup.radius = 1.8f;
            var bundle = Vis(pickupRoot.transform, "Visible", "!flag:raffia_taken", HayCartRaffia);
            Kit.Piece(bundle.transform, "Hook", "cylinder", Pal.MetalDark, new Vector3(0f, 0.86f, 0.2f), new Vector3(0.03f, 0.12f, 0.03f));
            Kit.Piece(bundle.transform, "Bundle", "cylinder", Pal.Straw, new Vector3(0f, 0.66f, 0.2f), new Vector3(0.13f, 0.34f, 0.13f));
            Kit.Piece(bundle.transform, "Tie", "cylinder", Pal.Rope, new Vector3(0f, 0.76f, 0.2f), new Vector3(0.14f, 0.04f, 0.14f));
            Kit.Box(bundle.transform, "LooseEnd", Pal.Straw, new Vector3(0.05f, 0.47f, 0.18f), new Vector3(0.03f, 0.14f, 0.01f), new Vector3(0f, 0f, 12f));
        }

        static void ShopCounter(Transform root)
        {
            float top = CounterSurface;
            // Otto's ledger, open on his side of the counter (his work target).
            var ledger = Kit.Group("Otto_Ledger", root, new Vector3(13.76f, top, 6.05f)).transform;
            Kit.Box(ledger, "LeftPage", Pal.Paper, new Vector3(-0.08f, 0.01f, 0f), new Vector3(0.16f, 0.02f, 0.24f), new Vector3(0f, 0f, 3f));
            Kit.Box(ledger, "RightPage", Pal.Paper, new Vector3(0.08f, 0.01f, 0f), new Vector3(0.16f, 0.02f, 0.24f), new Vector3(0f, 0f, -3f));
            Kit.Box(ledger, "Cover", Pal.BookRed, new Vector3(0f, 0.002f, 0f), new Vector3(0.34f, 0.006f, 0.26f));
            for (int i = 0; i < 5; i++)
                Kit.Box(ledger, "InkLine", Pal.Ink, new Vector3(0.08f, 0.021f, -0.08f + i * 0.04f), new Vector3(0.12f, 0.002f, 0.006f));
            Kit.Piece(ledger, "InkPot", "cylinder12", Pal.Ink, new Vector3(0.24f, 0.03f, 0.06f), new Vector3(0.06f, 0.06f, 0.06f));

            // Helped: Mabel's first grafted roses in a jug on the counter (from Day 3, 09:00).
            var vase = Vis(root, "Otto_GraftedRosesVase", "flag:roses_gifted", new Vector3(14.55f, top, 5.75f));
            Kit.Piece(vase.transform, "Jug", "cylinder12", Pal.CanGreen, new Vector3(0f, 0.09f, 0f), new Vector3(0.14f, 0.18f, 0.14f));
            var blooms = new[] { new Vector3(-0.05f, 0.27f, 0f), new Vector3(0.05f, 0.29f, 0.02f), new Vector3(0f, 0.33f, -0.03f), new Vector3(0.02f, 0.25f, 0.06f), new Vector3(-0.03f, 0.31f, 0.05f) };
            for (int i = 0; i < blooms.Length; i++)
                Kit.Piece(vase.transform, "Bloom", "sphere_low", i % 2 == 0 ? Pal.FlowerPink : Pal.FlowerWhite, blooms[i], Vector3.one * 0.09f);
            Kit.Piece(vase.transform, "Leaves", "sphere_low", Pal.LeafB, new Vector3(0f, 0.22f, 0f), new Vector3(0.16f, 0.08f, 0.14f));

            // Not helped: the wool sample Mabel left with her twine order (from Day 3, 17:00).
            var order = Vis(root, "Otto_TwineOrderWithWoolSample", "flag:grafts_partial & hour>=17", new Vector3(14.45f, top, 5.95f));
            Kit.Piece(order.transform, "WoolBall", "sphere", Pal.Wool, new Vector3(0f, 0.045f, 0f), Vector3.one * 0.09f);
            Kit.Box(order.transform, "OrderSlip", Pal.Paper, new Vector3(0.14f, 0.003f, 0.02f), new Vector3(0.12f, 0.004f, 0.16f), new Vector3(0f, -12f, 0f));
        }

        // ------------------------------------------------------------------ helpers

        static WorldStateVisibility Vis(Transform parent, string name, string condition, Vector3 position)
        {
            var v = Kit.Visibility(parent, name, condition, position);
            visibility.Add(v);
            return v;
        }

        static void Apply(WorldState day1)
        {
            if (day1 == null) day1 = TownDatabase.CreateNewWorld();
            foreach (var v in visibility) if (v != null) Kit.ApplyInitial(v, day1);
            visibility.Clear();
        }

        public static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Object.DestroyImmediate(t.GetChild(i).gameObject);
        }
    }
}
