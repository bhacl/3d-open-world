using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype.EditorTools
{
    /// <summary>
    /// Builds the street: cottages, the blacksmith's workshop, Otto's shop, Mabel's garden, the town square
    /// and the broken east bridge. Street runs along X (z = -3..3); north-side buildings face the camera.
    /// </summary>
    public static class TownEnvironment
    {
        static WorldState day1;
        static readonly List<WorldStateVisibility> visibilityGroups = new List<WorldStateVisibility>();

        public static GameObject Build()
        {
            day1 = TownDatabase.CreateNewWorld();
            visibilityGroups.Clear();

            var root = new GameObject("[Environment]");
            var t = root.transform;
            Ground(t);
            Street(t);
            PlayerCottage(t);
            RowanCottage(t);
            Smithy(t);
            Shop(t);
            OttoHouse(t);
            MabelGarden(t);
            TownSquare(t);
            EastBridge(t);
            Greenery(t);
            StorybookDecor(t);
            Backdrop(t);
            StreetLamps(t);
            Boundaries(t);

            foreach (var v in visibilityGroups) Kit.ApplyInitial(v, day1);
            return root;
        }

        static WorldStateVisibility Vis(Transform parent, string name, string condition, Vector3 position)
        {
            var v = Kit.Visibility(parent, name, condition, position);
            visibilityGroups.Add(v);
            return v;
        }

        // ------------------------------------------------------------------ ground & street

        static void Ground(Transform root)
        {
            var g = Kit.Group("Ground", root).transform;
            // Large enough that a low 3D camera never sees the edge (fog covers the far distance).
            Kit.Box(g, "Ground_Main", Pal.Grass, new Vector3(-59.5f, -0.1f, 0f), new Vector3(181f, 0.2f, 300f), default, true);
            Kit.Box(g, "Ground_EastBank", Pal.Grass, new Vector3(92.6f, -0.1f, 0f), new Vector3(114.8f, 0.2f, 300f), default, true);
            // Darker meadow patches for variety.
            Kit.Box(g, "Meadow_North", Pal.GrassDark, new Vector3(-2f, 0.003f, 14.5f), new Vector3(66f, 0.01f, 4f));
            Kit.Box(g, "Meadow_South", Pal.GrassDark, new Vector3(-2f, 0.003f, -18.5f), new Vector3(66f, 0.01f, 4f));
            // Fields beyond the west hedge.
            for (int i = 0; i < 6; i++)
                Kit.Box(g, "FieldRow", i % 2 == 0 ? Pal.Soil : Pal.GrassDark, new Vector3(-38f, 0.04f, -12f + i * 4.6f), new Vector3(10f, 0.08f, 2.6f));
        }

        static void Street(Transform root)
        {
            var s = Kit.Group("Street", root).transform;
            Kit.Box(s, "Street_Base", Pal.RoadBase, new Vector3(-0.5f, 0.005f, 0f), new Vector3(63f, 0.02f, 6.6f));
            Kit.Box(s, "Square_Base", Pal.RoadBase, new Vector3(10.5f, 0.005f, -9.4f), new Vector3(17.5f, 0.02f, 12.4f));
            Cobbles(s, "Cobbles_Street", -31.5f, 30f, -3.15f, 3.15f, 1201);
            Cobbles(s, "Cobbles_Square", 1.9f, 19.1f, -15.4f, -3.3f, 1202);

            // Dirt paths from front doors to the street.
            Kit.Box(s, "Path_PlayerCottage", Pal.Dirt, new Vector3(-24f, 0.012f, 4.9f), new Vector3(1.3f, 0.02f, 3.4f));
            Kit.Box(s, "Path_RowanCottage", Pal.Dirt, new Vector3(-13.5f, 0.012f, 4.9f), new Vector3(1.2f, 0.02f, 3.4f));
            Kit.Box(s, "Path_OttoHouse", Pal.Dirt, new Vector3(24.5f, 0.012f, 4.9f), new Vector3(1.2f, 0.02f, 3.4f));
            Kit.Box(s, "Path_MabelSide", Pal.Dirt, new Vector3(-22.4f, 0.012f, -6.7f), new Vector3(1.1f, 0.02f, 7f));
            Kit.Box(s, "Path_GardenGate", Pal.Dirt, new Vector3(-13f, 0.012f, -5.8f), new Vector3(1.2f, 0.02f, 4.4f));
            Kit.Box(s, "Paving_ShopFront", Pal.StoneLight, new Vector3(14f, 0.012f, 5.1f), new Vector3(8.6f, 0.02f, 3.8f));
        }

        static void Cobbles(Transform parent, string name, float xMin, float xMax, float zMin, float zMax, int seed)
        {
            var rng = new System.Random(seed);
            var builders = new[] { new FlatMeshBuilder(), new FlatMeshBuilder(), new FlatMeshBuilder() };
            const float spacing = 0.42f;
            for (float x = xMin + spacing * 0.5f; x < xMax; x += spacing)
            {
                for (float z = zMin + spacing * 0.5f; z < zMax; z += spacing)
                {
                    float jx = (float)(rng.NextDouble() - 0.5) * 0.12f;
                    float jz = (float)(rng.NextDouble() - 0.5) * 0.12f;
                    float r = 0.15f + (float)rng.NextDouble() * 0.04f;
                    float h = 0.03f + (float)rng.NextDouble() * 0.03f;
                    float rot = (float)rng.NextDouble() * 60f;
                    builders[rng.Next(3)].AddStone(new Vector3(x + jx, 0.012f, z + jz), r, h, rot, 7);
                }
            }
            var mats = new[] { Pal.CobbleA, Pal.CobbleB, Pal.CobbleC };
            for (int k = 0; k < 3; k++)
            {
                int index = k;
                var mesh = TownAssets.GetOrCreateMesh($"{name}_{index}", () => builders[index].ToMesh($"{name}_{index}"));
                var go = new GameObject($"{name}_{index}");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mats[index];
            }
        }

        // ------------------------------------------------------------------ buildings

        /// <summary>Half-timbered cottage with colorful storybook roof. Local front faces -Z; yaw turns it.</summary>
        internal static Transform Cottage(Transform parent, string name, Vector3 center, float yaw, float w, float d, float h,
            float[] windowXs, float doorX, bool chimney, float roofScale = 0.42f, Material roofMat = null, Material roofDarkMat = null, Material wallMat = null)
        {
            var rMat = roofMat ?? Pal.Roof;
            var rDark = roofDarkMat ?? Pal.RoofDark;
            var wMat = wallMat ?? Pal.Wall;
            var root = Kit.Group(name, parent, center, yaw).transform;
            float front = -d * 0.5f;

            Kit.Box(root, "Plinth", Pal.StoneLight, new Vector3(0f, 0.18f, 0f), new Vector3(w + 0.18f, 0.36f, d + 0.18f));
            Kit.Box(root, "Walls", wMat, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), default, true);

            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Kit.Box(root, "CornerPost", Pal.Timber, new Vector3(sx * w * 0.5f, h * 0.5f, sz * d * 0.5f), new Vector3(0.2f, h + 0.02f, 0.2f));
            foreach (float sz in new[] { -1f, 1f })
            {
                Kit.Box(root, "MidBeam", Pal.Timber, new Vector3(0f, h * 0.5f, sz * (d * 0.5f + 0.02f)), new Vector3(w + 0.04f, 0.14f, 0.06f));
                Kit.Box(root, "TopBeam", Pal.Timber, new Vector3(0f, h - 0.07f, sz * (d * 0.5f + 0.02f)), new Vector3(w + 0.04f, 0.14f, 0.06f));
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                Kit.Box(root, "SideBeam", Pal.Timber, new Vector3(sx * (w * 0.5f + 0.02f), h * 0.5f, 0f), new Vector3(0.06f, 0.14f, d + 0.04f));
                Kit.Box(root, "Brace", Pal.Timber, new Vector3(sx * (w * 0.5f - 0.5f), h * 0.75f, front - 0.035f), new Vector3(0.1f, h * 0.55f, 0.05f), new Vector3(0f, 0f, sx * 35f));
            }

            float roofH = d * roofScale;
            Kit.Piece(root, "Gable", "prism", wMat, new Vector3(0f, h + roofH * 0.5f, 0f), new Vector3(w, roofH, d));
            RoofSlabs(root, w, d, h, roofH, 0.38f, 0.42f, rMat, rDark);
            Kit.Box(root, "Ridge", rDark, new Vector3(0f, h + roofH + 0.07f, 0f), new Vector3(w + 0.86f, 0.15f, 0.26f));
            if (chimney)
            {
                var chimPos = new Vector3(w * 0.28f, h + roofH * 0.75f, d * 0.18f);
                Kit.Box(root, "Chimney", Pal.Brick, chimPos, new Vector3(0.55f, roofH * 1.1f, 0.55f));
                Kit.Box(root, "ChimneyRim", Pal.StoneLight, chimPos + new Vector3(0f, roofH * 0.56f, 0f), new Vector3(0.66f, 0.12f, 0.66f));
                Kit.Piece(root, "ChimneyPuffA", "sphere", Pal.CloudWhite, chimPos + new Vector3(0.05f, roofH * 0.92f, 0f), new Vector3(0.36f, 0.30f, 0.36f));
                Kit.Piece(root, "ChimneyPuffB", "sphere", Pal.CloudWhite, chimPos + new Vector3(0.24f, roofH * 1.24f, 0.1f), new Vector3(0.46f, 0.36f, 0.46f));
            }

            Kit.Box(root, "DoorFrame", Pal.Timber, new Vector3(doorX, 1.02f, front - 0.02f), new Vector3(1.2f, 2.1f, 0.05f));
            Kit.Box(root, "Door", Pal.DoorWood, new Vector3(doorX, 0.98f, front - 0.05f), new Vector3(1.0f, 1.95f, 0.06f));
            Kit.Piece(root, "DoorKnob", "sphere", Pal.Straw, new Vector3(doorX + 0.34f, 0.96f, front - 0.10f), Vector3.one * 0.10f);
            Kit.Box(root, "DoorStep", Pal.StoneLight, new Vector3(doorX, 0.08f, front - 0.45f), new Vector3(1.3f, 0.16f, 0.7f));

            var lights = new List<Light>();
            var panes = new List<Renderer>();
            var flowerMats = new[] { Pal.FlowerRed, Pal.FlowerYellow, Pal.FlowerPink, Pal.FlowerSky, Pal.FlowerWhite };
            int f = 0;
            foreach (float x in windowXs)
            {
                Kit.Box(root, "WindowFrame", Pal.Timber, new Vector3(x, 1.65f, front - 0.03f), new Vector3(1.0f, 0.95f, 0.05f));
                var pane = Kit.Box(root, "WindowPane", Pal.WindowDark, new Vector3(x, 1.65f, front - 0.06f), new Vector3(0.78f, 0.72f, 0.04f));
                panes.Add(pane.GetComponent<Renderer>());
                Kit.Box(root, "WindowCrossV", Pal.Wall, new Vector3(x, 1.65f, front - 0.085f), new Vector3(0.05f, 0.72f, 0.02f));
                Kit.Box(root, "WindowCrossH", Pal.Wall, new Vector3(x, 1.65f, front - 0.085f), new Vector3(0.78f, 0.05f, 0.02f));
                Kit.Box(root, "ShutterL", Pal.Shutter, new Vector3(x - 0.62f, 1.65f, front - 0.05f), new Vector3(0.26f, 0.9f, 0.04f));
                Kit.Box(root, "ShutterR", Pal.Shutter, new Vector3(x + 0.62f, 1.65f, front - 0.05f), new Vector3(0.26f, 0.9f, 0.04f));
                Kit.Box(root, "FlowerBox", Pal.WoodMid, new Vector3(x, 1.12f, front - 0.17f), new Vector3(0.98f, 0.18f, 0.25f));
                for (int i = 0; i < 4; i++)
                    Kit.Piece(root, "Flower", "sphere", flowerMats[(f++) % flowerMats.Length], new Vector3(x - 0.33f + i * 0.22f, 1.28f, front - 0.17f), new Vector3(0.20f, 0.18f, 0.20f));
                lights.Add(Kit.PointLight(root, "WindowLight", new Vector3(x, 1.5f, front - 0.7f), Kit.WarmLight, 1.4f, 4f));
            }
            if (lights.Count > 0) Kit.Evening(root.gameObject, lights, panes);
            return root;
        }

        static void RoofSlabs(Transform root, float w, float d, float h, float roofH, float overhangX, float overhangZ, Material roofMat, Material roofDarkMat)
        {
            float halfRun = d * 0.5f + overhangZ;
            float angle = Mathf.Atan2(roofH, d * 0.5f);
            float length = halfRun / Mathf.Cos(angle);
            const float thickness = 0.16f;
            foreach (float side in new[] { -1f, 1f })
            {
                var pivot = new GameObject(side < 0f ? "RoofFront" : "RoofBack").transform;
                pivot.SetParent(root, false);
                pivot.localPosition = new Vector3(0f, h + roofH, 0f);
                pivot.localRotation = Quaternion.Euler(side * angle * Mathf.Rad2Deg, 0f, 0f);
                Kit.Box(pivot, "Slab", roofMat, new Vector3(0f, thickness * 0.5f, side * length * 0.5f), new Vector3(w + overhangX * 2f, thickness, length));
                for (int i = 1; i < 4; i++)
                    Kit.Box(pivot, "TileCourse", roofDarkMat, new Vector3(0f, thickness + 0.01f, side * length * i / 4f), new Vector3(w + overhangX * 2f, 0.03f, 0.06f));
            }
        }

        static void PlayerCottage(Transform root)
        {
            Cottage(root, "Cottage_Player", new Vector3(-24f, 0f, 9f), 0f, 7f, 5f, 3f, new[] { -2.1f, 2.1f }, 0f, true, 0.44f, Pal.RoofSky, Pal.RoofSkyDark, Pal.Wall);
            var door = Kit.Group("SleepAtHome", root, new Vector3(-24f, 0f, 5.8f));
            var i = door.AddComponent<Interactable>();
            i.kind = InteractionKind.Sleep;
            i.promptText = "Sleep until morning  <size=22>(your cottage)</size>";
            i.radius = 1.8f;
            var yard = Kit.Group("PlayerYard", root).transform;
            Bush(yard, new Vector3(-26.6f, 0f, 5.9f), 0.9f, Pal.LeafA);
            Bush(yard, new Vector3(-21.4f, 0f, 5.9f), 0.8f, Pal.LeafC);
            FlowerPatch(yard, new Vector3(-26.4f, 0f, 4.6f), 1.6f, 0.8f);
        }

        static void RowanCottage(Transform root)
        {
            Cottage(root, "Cottage_Rowan", new Vector3(-13.5f, 0f, 9f), 0f, 6f, 5f, 2.9f, new[] { -1.8f, 1.8f }, 0f, true, 0.42f, Pal.Roof, Pal.RoofDark, Pal.WallPeach);
            Bush(root, new Vector3(-16.2f, 0f, 6.0f), 0.8f, Pal.LeafB);
        }

        static void OttoHouse(Transform root)
        {
            Cottage(root, "House_Otto", new Vector3(24.5f, 0f, 9f), 0f, 6f, 5f, 2.9f, new[] { -1.8f, 1.8f }, 0f, true, 0.42f, Pal.RoofMint, Pal.RoofMintDark, Pal.Wall);
            FlowerPatch(root, new Vector3(22f, 0f, 5.2f), 1.4f, 0.7f);
        }

        // ------------------------------------------------------------------ the smithy

        static void Smithy(Transform root)
        {
            var s = Kit.Group("Smithy", root).transform;
            Cottage(s, "Workshop", new Vector3(0f, 0f, 10.5f), 0f, 9f, 4f, 3.2f, new[] { 1.4f }, -2.6f, false, 0.45f);

            // Open-fronted work yard under a canopy, so the camera can see inside.
            Kit.Box(s, "YardFloor", Pal.Dirt, new Vector3(0f, 0.014f, 6.45f), new Vector3(9.4f, 0.02f, 4.2f));
            var canopyParts = new List<Renderer>();
            foreach (float x in new[] { -4.4f, 4.4f })
            {
                Kit.Box(s, "CanopyPost", Pal.Timber, new Vector3(x, 1.6f, 4.75f), new Vector3(0.22f, 3.2f, 0.22f), default, true);
                canopyParts.Add(Kit.Box(s, "CanopyBrace", Pal.Timber, new Vector3(x - Mathf.Sign(x) * 0.35f, 2.85f, 4.75f), new Vector3(0.1f, 0.8f, 0.1f), new Vector3(0f, 0f, Mathf.Sign(x) * -45f)).GetComponent<Renderer>());
            }
            canopyParts.Add(Kit.Box(s, "CanopyBeam", Pal.Timber, new Vector3(0f, 3.16f, 4.75f), new Vector3(9.2f, 0.2f, 0.22f)).GetComponent<Renderer>());
            canopyParts.Add(Kit.Box(s, "CanopyRoof", Pal.Roof, new Vector3(0f, 3.5f, 6.45f), new Vector3(9.8f, 0.14f, 4.4f), new Vector3(-5.6f, 0f, 0f)).GetComponent<Renderer>());
            canopyParts.Add(Kit.Box(s, "CanopyEdge", Pal.RoofDark, new Vector3(0f, 3.3f, 4.28f), new Vector3(9.8f, 0.1f, 0.1f)).GetComponent<Renderer>());
            var canopyFader = Kit.Group("CanopyCutaway", s, new Vector3(0f, 0f, 6.4f)).AddComponent<RoofFader>();
            canopyFader.renderers = canopyParts.ToArray();
            canopyFader.radius = 7.5f;

            // Forge with a glowing coal bed (always flickers).
            var forge = Kit.Group("Forge", s, new Vector3(3.1f, 0f, 7.5f)).transform;
            Kit.Box(forge, "Hearth", Pal.Brick, new Vector3(0f, 0.5f, 0f), new Vector3(1.7f, 1.0f, 1.3f), default, true);
            Kit.Box(forge, "Coals", Pal.Coal, new Vector3(0f, 1.03f, 0f), new Vector3(1.3f, 0.06f, 0.9f));
            Kit.Box(forge, "Hood", Pal.Brick, new Vector3(0f, 2.25f, 0.3f), new Vector3(1.5f, 0.5f, 1.0f));
            Kit.Box(forge, "Chimney", Pal.Brick, new Vector3(0f, 4.2f, 0.5f), new Vector3(0.6f, 3.4f, 0.6f));
            Kit.Box(forge, "Bellows", Pal.WoodDark, new Vector3(1.1f, 0.6f, 0.1f), new Vector3(0.5f, 0.22f, 0.6f), new Vector3(0f, 0f, 12f));
            var forgeLight = Kit.PointLight(forge, "ForgeLight", new Vector3(0f, 1.5f, -0.35f), new Color(1f, 0.55f, 0.25f), 2.5f, 5.5f);
            var forgeFx = forge.gameObject.AddComponent<ActivityEffect>();
            forgeFx.flickerLight = forgeLight;
            forgeFx.baseIntensity = 2.5f;
            forgeFx.flickerAmount = 0.5f;

            // Anvil on a stump (sized so Rowan's hammer lands on it), with sparks at every strike.
            TownStory.BuildAnvil(Kit.Group("Anvil", s, TownStory.AnvilPosition).transform, day1);

            // Workbench with a vise.
            TownStory.BuildWorkbench(Kit.Group("Workbench", s, TownStory.BenchPosition).transform);

            // --- Quest props: what's on the bench tells the hoe's story.
            var waiting = Vis(s, "Bench_HoeHeadWaitingForHandle", "!flag:ash_delivered & !flag:smithy_has_slats & !flag:hoe_repaired", new Vector3(-2.9f, 0f, 5.4f));
            Kit.Box(waiting.transform, "HoeBlade", Pal.MetalTool, new Vector3(0f, 0.965f, 0f), new Vector3(0.22f, 0.025f, 0.14f));
            Kit.Box(waiting.transform, "HoeNeck", Pal.MetalDark, new Vector3(0.14f, 0.97f, 0.02f), new Vector3(0.12f, 0.03f, 0.035f));
            Kit.Box(waiting.transform, "SnappedHandle", Pal.WoodMid, new Vector3(0.45f, 0.975f, 0.05f), new Vector3(0.45f, 0.04f, 0.04f), new Vector3(0f, 12f, 0f));

            var fitting = Vis(s, "Bench_HoeWithNewAshHandle", "flag:ash_delivered & !flag:hoe_repaired", new Vector3(-3.4f, 0.97f, 5.35f));
            Kit.Prefab(TownAssets.PropPrefab("hoe"), fitting.transform, "Hoe_AshHandle", Vector3.zero, new Vector3(0f, 0f, 90f));
            Kit.Box(fitting.transform, "Shavings", Pal.AshPale, new Vector3(0.5f, -0.01f, 0.25f), new Vector3(0.4f, 0.02f, 0.25f));

            var substitute = Vis(s, "Bench_SubstituteSlatHandle", "flag:smithy_has_slats", new Vector3(-2.6f, 0.97f, 5.4f));
            for (int i = 0; i < 3; i++)
                Kit.Box(substitute.transform, "GluedSlat", Pal.PineRed, new Vector3(0.1f, 0.02f + i * 0.035f, 0f), new Vector3(1.0f, 0.03f, 0.07f), new Vector3(0f, 8f, 0f));
            Kit.Box(substitute.transform, "ClampA", Pal.MetalDark, new Vector3(-0.2f, 0.06f, 0f), new Vector3(0.05f, 0.16f, 0.12f));
            Kit.Box(substitute.transform, "ClampB", Pal.MetalDark, new Vector3(0.35f, 0.06f, 0.02f), new Vector3(0.05f, 0.16f, 0.12f));
            Kit.Piece(substitute.transform, "GluePot", "cylinder12", Pal.WoodMid, new Vector3(-0.75f, 0.07f, 0.2f), new Vector3(0.14f, 0.14f, 0.14f));
            Kit.Box(substitute.transform, "HoeHeadInVise", Pal.MetalTool, new Vector3(1.0f, 0.17f, -0.25f), new Vector3(0.025f, 0.14f, 0.22f));

            var slatPile = Vis(s, "Floor_CrateSlatPile", "counter:smithy_slats>=1", new Vector3(-1.0f, 0f, 6.2f));
            for (int i = 0; i < 5; i++)
                Kit.Box(slatPile.transform, "Slat", i % 2 == 0 ? Pal.PineRed : Pal.Pine, new Vector3((i % 3) * 0.08f, 0.03f + i * 0.04f, (i % 2) * 0.05f), new Vector3(0.9f, 0.035f, 0.1f), new Vector3(0f, i * 9f, 0f));
            Kit.Box(slatPile.transform, "BrokenCrateSide", Pal.Pine, new Vector3(0.6f, 0.25f, 0.35f), new Vector3(0.6f, 0.5f, 0.04f), new Vector3(0f, 30f, 8f));

            var finished = Vis(s, "Bench_FinishedRepairNote", "flag:hoe_repaired", new Vector3(-2.2f, 0.96f, 5.35f));
            Kit.Box(finished.transform, "Note", Pal.Paper, Vector3.zero, new Vector3(0.24f, 0.01f, 0.3f), new Vector3(0f, -10f, 0f));
            Kit.Box(finished.transform, "Ribbon", Pal.Roof, new Vector3(0.02f, 0.01f, 0f), new Vector3(0.06f, 0.012f, 0.32f), new Vector3(0f, -10f, 0f));
            Kit.Box(finished.transform, "AshOffcutLeft", Pal.AshPale, new Vector3(-0.5f, 0.02f, 0.05f), new Vector3(0.35f, 0.04f, 0.08f));
            // The bench is lower than in the first build; move the props above onto it.
            TownStory.LowerBenchProps(s);

            // Woodpile: logs disappear as practice uses the stock; pale ash appears if the player brought some.
            var pile = Kit.Group("Woodpile", s, new Vector3(-4.0f, 0f, 6.8f)).transform;
            Kit.Box(pile, "RackBase", Pal.WoodDark, new Vector3(0f, 0.05f, 0f), new Vector3(0.95f, 0.1f, 1.6f));
            foreach (float x in new[] { -0.45f, 0.45f })
                foreach (float z in new[] { -0.75f, 0.75f })
                    Kit.Box(pile, "RackPost", Pal.WoodDark, new Vector3(x, 0.5f, z), new Vector3(0.08f, 0.9f, 0.08f));
            Kit.Blocker(pile, "PileCollider", new Vector3(0f, 0.5f, 0f), new Vector3(1f, 1f, 1.7f));
            var logSpots = new[] { new Vector3(-0.26f, 0.24f, 0f), new Vector3(0f, 0.24f, 0f), new Vector3(0.26f, 0.24f, 0f), new Vector3(-0.13f, 0.46f, 0f) };
            var logThresholds = new[] { 1, 3, 5, 7 };
            for (int i = 0; i < 4; i++)
            {
                var log = Vis(pile, $"Log_{i + 1}", $"counter:smithy_wood>={logThresholds[i]}", pile.position + logSpots[i]);
                Kit.Piece(log.transform, "Log", "cylinder", Pal.WoodMid, Vector3.zero, new Vector3(0.25f, 1.4f, 0.25f), new Vector3(90f, 0f, 0f));
            }
            var ash = Vis(pile, "AshOffcuts_Delivered", "flag:ash_delivered", pile.position);
            for (int i = 0; i < 3; i++)
                Kit.Piece(ash.transform, "AshLog", "cylinder", Pal.AshPale, logSpots[i], new Vector3(0.2f, 1.1f, 0.2f), new Vector3(90f, 0f, 0f));
            Kit.Box(ash.transform, "AshPlank", Pal.AshPale, new Vector3(0f, 0.42f, 0f), new Vector3(0.5f, 0.05f, 1.2f));

            // Tool rack on the workshop wall, quench barrel, hanging sign.
            var rack = Kit.Group("ToolRack", s, new Vector3(-0.6f, 0f, 8.44f)).transform;
            Kit.Box(rack, "Board", Pal.WoodDark, new Vector3(0f, 1.8f, 0f), new Vector3(1.6f, 0.9f, 0.06f));
            for (int i = 0; i < 4; i++)
            {
                float x = -0.55f + i * 0.37f;
                Kit.Box(rack, "ToolHandle", Pal.WoodMid, new Vector3(x, 1.75f, -0.06f), new Vector3(0.04f, 0.55f, 0.04f));
                Kit.Box(rack, "ToolHead", Pal.MetalDark, new Vector3(x, 2.05f, -0.06f), new Vector3(i % 2 == 0 ? 0.16f : 0.06f, 0.07f, 0.06f));
            }
            var barrel = Kit.Group("QuenchBarrel", s, new Vector3(1.9f, 0f, 4.9f)).transform;
            Kit.Piece(barrel, "Barrel", "cylinder12", Pal.WoodDark, new Vector3(0f, 0.35f, 0f), new Vector3(0.6f, 0.7f, 0.6f), default, true);
            Kit.Piece(barrel, "Water", "cylinder12", Pal.Water, new Vector3(0f, 0.71f, 0f), new Vector3(0.52f, 0.015f, 0.52f));
            foreach (float y in new[] { 0.18f, 0.55f })
                Kit.Piece(barrel, "Band", "cylinder12", Pal.MetalDark, new Vector3(0f, y, 0f), new Vector3(0.62f, 0.04f, 0.62f));
            var sign = Kit.Group("SmithySign", s, new Vector3(-4.9f, 0f, 3.9f)).transform;
            Kit.Box(sign, "Post", Pal.Timber, new Vector3(0f, 1.3f, 0f), new Vector3(0.15f, 2.6f, 0.15f), default, true);
            Kit.Box(sign, "Arm", Pal.Timber, new Vector3(0.45f, 2.5f, 0f), new Vector3(0.9f, 0.1f, 0.1f));
            Kit.Box(sign, "Board", Pal.WoodLight, new Vector3(0.55f, 2.12f, 0f), new Vector3(0.8f, 0.5f, 0.06f));
            Kit.Box(sign, "AnvilIconTop", Pal.MetalDark, new Vector3(0.55f, 2.17f, -0.04f), new Vector3(0.38f, 0.1f, 0.03f));
            Kit.Box(sign, "AnvilIconBase", Pal.MetalDark, new Vector3(0.55f, 2.06f, -0.04f), new Vector3(0.16f, 0.13f, 0.03f));
        }

        // ------------------------------------------------------------------ Otto's shop

        static void Shop(Transform root)
        {
            var s = Kit.Group("Shop_GeneralGoods", root).transform;
            Cottage(s, "ShopBuilding", new Vector3(14f, 0f, 9.5f), 0f, 8f, 5f, 3.2f, new[] { -2.6f, 2.6f }, 0f, true, 0.42f, Pal.RoofHoney, Pal.RoofHoneyDark, Pal.WallPeach);

            // Striped awning (cut away while the player is close, so Otto stays visible behind the counter).
            var awning = new List<Renderer>();
            for (int i = 0; i < 8; i++)
                awning.Add(Kit.Box(s, "AwningStripe", i % 2 == 0 ? Pal.AwningRed : Pal.AwningCream, new Vector3(10.5f + i, 2.85f, 6.15f), new Vector3(1.0f, 0.07f, 1.75f), new Vector3(-14f, 0f, 0f)).GetComponent<Renderer>());
            for (int i = 0; i < 16; i++)
                awning.Add(Kit.Box(s, "AwningValance", i % 2 == 0 ? Pal.AwningRed : Pal.AwningCream, new Vector3(10.25f + i * 0.5f, 2.52f, 5.3f), new Vector3(0.5f, 0.18f, 0.04f)).GetComponent<Renderer>());
            foreach (float x in new[] { 10.1f, 17.9f })
                Kit.Box(s, "AwningPost", Pal.Timber, new Vector3(x, 1.3f, 5.35f), new Vector3(0.12f, 2.6f, 0.12f), default, true);
            var awningFader = Kit.Group("AwningCutaway", s, new Vector3(14f, 0f, 6.2f)).AddComponent<RoofFader>();
            awningFader.renderers = awning.ToArray();
            awningFader.radius = 6.5f;

            // Market counter in front of the shop, Otto stands behind it (his ledger is in [Story]).
            TownStory.BuildCounter(Kit.Group("Counter", s, TownStory.CounterPosition).transform);

            // Old crates. Otto gives three of them to Rowan if nobody brings wood.
            var crateSpots = new[] { new Vector3(17.25f, 0.3f, 5.5f), new Vector3(17.9f, 0.3f, 5.5f), new Vector3(17.55f, 0.3f, 6.15f), new Vector3(17.55f, 0.9f, 5.55f) };
            for (int i = 0; i < 4; i++)
            {
                var crate = Vis(s, $"OldCrate_{i + 1}", $"counter:otto_crates>={i + 1}", crateSpots[i]);
                Kit.Box(crate.transform, "Crate", Pal.Pine, Vector3.zero, new Vector3(0.6f, 0.6f, 0.6f), new Vector3(0f, i * 7f, 0f), true);
                Kit.Box(crate.transform, "SlatLine", Pal.PineRed, new Vector3(0f, 0.12f, -0.305f), new Vector3(0.6f, 0.06f, 0.02f), new Vector3(0f, i * 7f, 0f));
                Kit.Box(crate.transform, "SlatLine", Pal.PineRed, new Vector3(0f, -0.12f, -0.305f), new Vector3(0.6f, 0.06f, 0.02f), new Vector3(0f, i * 7f, 0f));
            }
            Kit.Piece(s, "Barrel", "cylinder12", Pal.WoodDark, new Vector3(10.6f, 0.45f, 6.1f), new Vector3(0.65f, 0.9f, 0.65f), default, true);
            Kit.Piece(s, "Sack", "sphere_low", Pal.Straw, new Vector3(11.3f, 0.28f, 6.4f), new Vector3(0.5f, 0.55f, 0.45f));
            Kit.Piece(s, "Sack", "sphere_low", Pal.Straw, new Vector3(11.7f, 0.24f, 6.55f), new Vector3(0.45f, 0.48f, 0.42f));
            Kit.Box(s, "ShopSign", Pal.WoodLight, new Vector3(14f, 3.05f, 6.93f), new Vector3(2.4f, 0.5f, 0.06f));
            Kit.Box(s, "ShopSignIcon", Pal.Apple, new Vector3(14f, 3.05f, 6.89f), new Vector3(0.3f, 0.3f, 0.03f));
        }

        // ------------------------------------------------------------------ Mabel's garden

        static void MabelGarden(Transform root)
        {
            var g = Kit.Group("MabelGarden", root).transform;
            Cottage(root, "Cottage_Mabel", new Vector3(-25.8f, 0f, -10f), -90f, 6f, 5f, 2.9f, new[] { -1.7f, 1.7f }, 0f, true, 0.44f, Pal.RoofBerry, Pal.RoofBerryDark, Pal.WallPeach);

            // Fence with a gate gap at x = -13.
            Fence(g, new Vector3(-21.5f, 0f, -4.2f), new Vector3(-13.8f, 0f, -4.2f));
            Fence(g, new Vector3(-12.2f, 0f, -4.2f), new Vector3(-5.5f, 0f, -4.2f));
            Fence(g, new Vector3(-5.5f, 0f, -4.2f), new Vector3(-5.5f, 0f, -13.8f));
            Fence(g, new Vector3(-5.5f, 0f, -13.8f), new Vector3(-21.5f, 0f, -13.8f));
            Fence(g, new Vector3(-21.5f, 0f, -13.8f), new Vector3(-21.5f, 0f, -4.2f));
            Kit.Box(g, "GateLeaf", Pal.Fence, new Vector3(-12.45f, 0.5f, -4.75f), new Vector3(0.06f, 0.8f, 1.2f), new Vector3(0f, 20f, 0f));

            // Vegetable beds.
            var rowZ = new[] { -6.0f, -7.4f, -8.8f, -10.2f };
            for (int r = 0; r < rowZ.Length; r++)
            {
                Kit.Box(g, "SoilRow", Pal.Soil, new Vector3(-17.75f, 0.09f, rowZ[r]), new Vector3(5.5f, 0.18f, 0.9f));
                for (float x = -20.2f; x < -15.2f; x += r == 3 ? 1.2f : 0.6f)
                {
                    var p = new Vector3(x, 0.18f, rowZ[r]);
                    switch (r)
                    {
                        case 0: Kit.Piece(g, "Cabbage", "sphere_low", Pal.Cabbage, p + Vector3.up * 0.14f, new Vector3(0.4f, 0.32f, 0.4f)); break;
                        case 1: Kit.Piece(g, "Lettuce", "sphere_low", Pal.Lettuce, p + Vector3.up * 0.1f, new Vector3(0.34f, 0.22f, 0.34f)); break;
                        case 2:
                            Kit.Piece(g, "CarrotTop", "cone", Pal.CarrotTop, p + new Vector3(-0.06f, 0.15f, 0f), new Vector3(0.1f, 0.3f, 0.1f));
                            Kit.Piece(g, "CarrotTop", "cone", Pal.CarrotTop, p + new Vector3(0.06f, 0.13f, 0.05f), new Vector3(0.1f, 0.26f, 0.1f));
                            break;
                        default:
                            Kit.Piece(g, "Pumpkin", "sphere_low", Pal.Pumpkin, p + Vector3.up * 0.15f, new Vector3(0.45f, 0.32f, 0.45f));
                            Kit.Piece(g, "PumpkinLeaf", "sphere_low", Pal.LeafA, p + new Vector3(0.35f, 0.06f, 0.1f), new Vector3(0.4f, 0.1f, 0.35f));
                            break;
                    }
                }
            }

            // Rose bed: established red roses, plus the grafts. Bare grafted stems until Mabel learns grafting.
            Kit.Box(g, "RoseBed", Pal.Soil, new Vector3(-8f, 0.1f, -10.0f), new Vector3(4.2f, 0.2f, 1.2f));
            RoseBush(g, new Vector3(-9.7f, 0.2f, -10f), Pal.FlowerRed, Pal.FlowerRed);
            RoseBush(g, new Vector3(-6.3f, 0.2f, -10f), Pal.FlowerRed, Pal.FlowerRed);
            // The graft stems for each day are in the [Story] section (TownStory.RoseBed).
            var grafts = new[] { -8.9f, -8.0f, -7.1f };
            for (int i = 0; i < grafts.Length; i++)
            {
                var bloom = Vis(g, $"GraftedRose_{i + 1}", $"counter:garden_roses>={i + 1}", Vector3.zero);
                RoseBush(bloom.transform, new Vector3(grafts[i], 0.2f, -10f), Pal.FlowerPink, Pal.FlowerWhite);
            }

            // Flowers along the fence.
            for (float x = -21f; x < -6f; x += 0.5f)
            {
                if (x > -14.2f && x < -11.8f) continue;
                var mat = (Mathf.RoundToInt(x * 2f) % 3 + 3) % 3 == 0 ? Pal.FlowerYellow : (Mathf.RoundToInt(x * 2f) % 2 == 0 ? Pal.FlowerLilac : Pal.FlowerWhite);
                Kit.Piece(g, "BorderFlower", "sphere_low", mat, new Vector3(x, 0.22f, -4.65f), new Vector3(0.2f, 0.18f, 0.2f));
                Kit.Piece(g, "BorderLeaf", "sphere_low", Pal.LeafC, new Vector3(x + 0.1f, 0.1f, -4.75f), new Vector3(0.22f, 0.14f, 0.2f));
            }

            // Reading bench and lamp (Mabel studies grafting here in the evening).
            Bench(g, "GardenBench", new Vector3(-19.8f, 0f, -11.6f));
            Lantern(g, "GardenLamp", new Vector3(-18.6f, 0f, -11.5f), 2.2f, 1.6f, 4.5f);

            // The repaired hoe leaning on the fence in the evening (helped path).
            var fenceHoe = Vis(g, "Hoe_LeaningOnFence", "flag:hoe_with_mabel & hour>=17", new Vector3(-15.2f, 1.25f, -4.5f));
            Kit.Prefab(TownAssets.PropPrefab("hoe"), fenceHoe.transform, "Hoe_Repaired", Vector3.zero, new Vector3(-12f, 0f, 0f));

            // Water butt and a wheelbarrow.
            Kit.Piece(g, "WaterButt", "cylinder12", Pal.WoodDark, new Vector3(-20.8f, 0.45f, -5.2f), new Vector3(0.7f, 0.9f, 0.7f), default, true);
            Kit.Box(g, "Wheelbarrow", Pal.WoodMid, new Vector3(-6.5f, 0.35f, -12.8f), new Vector3(0.6f, 0.3f, 0.9f), new Vector3(0f, 25f, 0f));
        }

        static void RoseBush(Transform parent, Vector3 basePos, Material a, Material b)
        {
            Kit.Piece(parent, "RoseLeaves", "sphere_low", Pal.LeafB, basePos + new Vector3(0f, 0.32f, 0f), new Vector3(0.75f, 0.62f, 0.7f));
            var offsets = new[] { new Vector3(-0.22f, 0.5f, -0.2f), new Vector3(0.2f, 0.55f, -0.18f), new Vector3(0f, 0.66f, -0.05f), new Vector3(-0.15f, 0.42f, -0.3f), new Vector3(0.25f, 0.38f, -0.28f), new Vector3(0.05f, 0.6f, 0.2f) };
            for (int i = 0; i < offsets.Length; i++)
                Kit.Piece(parent, "Rose", "sphere_low", i % 2 == 0 ? a : b, basePos + offsets[i], Vector3.one * 0.15f);
        }

        static void Fence(Transform parent, Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            float length = dir.magnitude;
            int posts = Mathf.Max(1, Mathf.CeilToInt(length / 1.2f));
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            for (int i = 0; i <= posts; i++)
            {
                var p = Vector3.Lerp(from, to, i / (float)posts);
                Kit.Box(parent, "FencePost", Pal.Fence, p + new Vector3(0f, 0.45f, 0f), new Vector3(0.1f, 0.9f, 0.1f));
            }
            var mid = (from + to) * 0.5f;
            Kit.Box(parent, "FenceRail", Pal.Fence, mid + new Vector3(0f, 0.68f, 0f), new Vector3(0.05f, 0.08f, length), new Vector3(0f, yaw, 0f));
            Kit.Box(parent, "FenceRail", Pal.Fence, mid + new Vector3(0f, 0.35f, 0f), new Vector3(0.05f, 0.08f, length), new Vector3(0f, yaw, 0f));
            Kit.Blocker(parent, "FenceCollider", mid + new Vector3(0f, 0.5f, 0f), new Vector3(0.15f, 1f, length), yaw);
        }

        // ------------------------------------------------------------------ town square

        static void TownSquare(Transform root)
        {
            var sq = Kit.Group("TownSquare", root).transform;

            var oak = Kit.Group("OldOak", sq, new Vector3(10.5f, 0f, -13.2f)).transform;
            Kit.Piece(oak, "Trunk", "cylinder", Pal.Bark, new Vector3(0f, 1.6f, 0f), new Vector3(1.0f, 3.2f, 1.0f), default, true);
            Kit.Piece(oak, "Root", "cone", Pal.Bark, new Vector3(0f, 0.3f, 0f), new Vector3(1.6f, 0.6f, 1.6f));
            Kit.Piece(oak, "Canopy", "sphere_low", Pal.LeafA, new Vector3(0f, 5.0f, 0f), new Vector3(5.2f, 3.6f, 5.0f));
            Kit.Piece(oak, "Canopy", "sphere_low", Pal.LeafB, new Vector3(-1.7f, 4.6f, 0.8f), new Vector3(3.6f, 2.8f, 3.4f));
            Kit.Piece(oak, "Canopy", "sphere_low", Pal.LeafC, new Vector3(1.7f, 4.8f, -0.4f), new Vector3(3.4f, 2.6f, 3.6f));

            var well = Kit.Group("Well", sq, new Vector3(6f, 0f, -7f)).transform;
            Kit.Piece(well, "Ring", "cylinder12", Pal.Stone, new Vector3(0f, 0.4f, 0f), new Vector3(1.7f, 0.8f, 1.7f), default, true);
            Kit.Piece(well, "Water", "cylinder12", Pal.Water, new Vector3(0f, 0.81f, 0f), new Vector3(1.3f, 0.015f, 1.3f));
            foreach (float x in new[] { -0.75f, 0.75f })
                Kit.Box(well, "Post", Pal.Timber, new Vector3(x, 1.6f, 0f), new Vector3(0.12f, 1.6f, 0.12f));
            Kit.Piece(well, "Roof", "prism", Pal.Roof, new Vector3(0f, 2.7f, 0f), new Vector3(1.9f, 0.6f, 1.5f));
            Kit.Piece(well, "Crank", "cylinder", Pal.WoodMid, new Vector3(0f, 1.9f, 0f), new Vector3(0.1f, 1.5f, 0.1f), new Vector3(0f, 0f, 90f));
            Kit.Piece(well, "Bucket", "cylinder12", Pal.WoodMid, new Vector3(0.3f, 1.2f, 0f), new Vector3(0.25f, 0.25f, 0.25f));

            Bench(sq, "Bench_West", new Vector3(4.2f, 0f, -5.15f));
            Bench(sq, "Bench_East", new Vector3(16.5f, 0f, -5.15f));

            // Notice board: local news.
            var board = Kit.Group("NoticeBoard", sq, new Vector3(9f, 0f, -4.4f)).transform;
            foreach (float x in new[] { -0.85f, 0.85f })
                Kit.Box(board, "Post", Pal.Timber, new Vector3(x, 0.95f, 0f), new Vector3(0.12f, 1.9f, 0.12f));
            Kit.Box(board, "Board", Pal.WoodLight, new Vector3(0f, 1.35f, 0f), new Vector3(1.8f, 1.1f, 0.08f));
            Kit.Box(board, "Cap", Pal.Roof, new Vector3(0f, 2.0f, 0f), new Vector3(2.0f, 0.08f, 0.45f));
            for (int i = 0; i < 4; i++)
            {
                var p = new Vector3(-0.55f + i * 0.37f, 1.35f + (i % 2) * 0.12f, 0f);
                Kit.Box(board, "Notice", Pal.Paper, p + new Vector3(0f, 0f, 0.05f), new Vector3(0.3f, 0.42f, 0.01f), new Vector3(0f, 0f, (i - 1.5f) * 4f));
                Kit.Box(board, "Notice", Pal.Paper, p + new Vector3(0f, 0f, -0.05f), new Vector3(0.3f, 0.42f, 0.01f), new Vector3(0f, 0f, (i - 1.5f) * -4f));
            }
            Kit.Blocker(board, "BoardCollider", new Vector3(0f, 1f, 0f), new Vector3(2f, 2f, 0.3f));
            var boardUse = Kit.Group("ReadNoticeBoard", sq, new Vector3(9f, 0f, -3.7f)).AddComponent<Interactable>();
            boardUse.kind = InteractionKind.NoticeBoard;
            boardUse.title = "Notice Board";
            boardUse.radius = 2.0f;

            // Festival stage (future main-quest hook), with the ash offcuts stored behind it.
            var stage = Kit.Group("FestivalStage", sq, new Vector3(15f, 0f, -11f)).transform;
            Kit.Box(stage, "Platform", Pal.WoodLight, new Vector3(0f, 0.3f, 0f), new Vector3(5f, 0.6f, 3f), default, true);
            Kit.Box(stage, "Skirt", Pal.Banner, new Vector3(0f, 0.3f, 1.51f), new Vector3(5f, 0.5f, 0.02f));
            Kit.Box(stage, "Steps", Pal.WoodMid, new Vector3(0f, 0.15f, 1.8f), new Vector3(1.0f, 0.3f, 0.6f));
            foreach (float x in new[] { -2.4f, 2.4f })
                Kit.Box(stage, "BackPost", Pal.Timber, new Vector3(x, 1.7f, -1.4f), new Vector3(0.15f, 2.8f, 0.15f));
            Kit.Box(stage, "BackBeam", Pal.Timber, new Vector3(0f, 3.05f, -1.4f), new Vector3(5f, 0.15f, 0.15f));
            Kit.Box(stage, "Banner", Pal.Banner, new Vector3(0f, 2.6f, -1.4f), new Vector3(4.4f, 0.6f, 0.05f));
            var buntingMats = new[] { Pal.FlowerRed, Pal.FlowerYellow, Pal.AwningCream, Pal.FlowerLilac };
            for (int i = 0; i < 10; i++)
                Kit.Piece(stage, "Bunting", "cone", buntingMats[i % 4], new Vector3(-2.25f + i * 0.5f, 2.85f, -1.35f), new Vector3(0.22f, 0.26f, 0.04f), new Vector3(180f, 0f, 0f));

            var stash = Kit.Group("BehindStageStorage", sq, new Vector3(15.6f, 0f, -13.4f)).transform;
            Kit.Box(stash, "OldCrate", Pal.Pine, new Vector3(-1.4f, 0.3f, -0.2f), new Vector3(0.6f, 0.6f, 0.6f), new Vector3(0f, 12f, 0f), true);
            Kit.Piece(stash, "Barrel", "cylinder12", Pal.WoodDark, new Vector3(1.3f, 0.4f, 0f), new Vector3(0.6f, 0.8f, 0.6f), default, true);
            var pickupRoot = Kit.Group("AshOffcuts_Pickup", stash, new Vector3(15.6f, 0f, -13.4f));
            var pickup = pickupRoot.AddComponent<Interactable>();
            pickup.kind = InteractionKind.Pickup;
            pickup.targetId = "pickup_ash_offcuts";
            pickup.radius = 1.9f;
            var pile = Vis(pickupRoot.transform, "Visible", "!flag:ash_taken", new Vector3(15.6f, 0f, -13.4f));
            for (int i = 0; i < 4; i++)
                Kit.Piece(pile.transform, "AshOffcut", "cylinder", Pal.AshPale, new Vector3(0f, 0.1f + (i / 3) * 0.17f, -0.2f + (i % 3) * 0.19f + (i / 3) * 0.1f), new Vector3(0.18f, 0.8f, 0.18f), new Vector3(0f, 0f, 90f));
            Kit.Box(pile.transform, "AshPlank", Pal.AshPale, new Vector3(0.1f, 0.33f, 0f), new Vector3(0.9f, 0.05f, 0.2f), new Vector3(0f, 15f, 0f));

            Lantern(sq, "SquareLantern_NW", new Vector3(2.6f, 0f, -3.9f), 2.6f, 1.8f, 6f);
            Lantern(sq, "SquareLantern_NE", new Vector3(19f, 0f, -3.9f), 2.6f, 1.8f, 6f);
            Lantern(sq, "SquareLantern_SW", new Vector3(2.6f, 0f, -15f), 2.6f, 1.8f, 6f);
            Lantern(sq, "SquareLantern_SE", new Vector3(19f, 0f, -15f), 2.6f, 1.8f, 6f);
            Planter(sq, new Vector3(3.2f, 0f, -9.8f));
            Planter(sq, new Vector3(18.4f, 0f, -9.8f));
        }

        internal static GameObject Bench(Transform parent, string name, Vector3 position)
        {
            var b = Kit.Group(name, parent, position);
            var t = b.transform;
            Kit.Box(t, "Seat", Pal.WoodMid, new Vector3(0f, 0.45f, 0f), new Vector3(1.6f, 0.08f, 0.45f));
            Kit.Box(t, "Back", Pal.WoodMid, new Vector3(0f, 0.78f, 0.22f), new Vector3(1.6f, 0.4f, 0.06f));
            foreach (float x in new[] { -0.7f, 0.7f })
                foreach (float z in new[] { -0.17f, 0.17f })
                    Kit.Box(t, "Leg", Pal.WoodDark, new Vector3(x, 0.22f, z), new Vector3(0.08f, 0.44f, 0.08f));
            Kit.Blocker(t, "BenchCollider", new Vector3(0f, 0.45f, 0.05f), new Vector3(1.6f, 0.9f, 0.55f));
            return b;
        }

        internal static GameObject Lantern(Transform parent, string name, Vector3 position, float height, float intensity, float range)
        {
            var go = Kit.Group(name, parent, position);
            var t = go.transform;
            Kit.Box(t, "Post", Pal.Timber, new Vector3(0f, height * 0.5f, 0f), new Vector3(0.14f, height, 0.14f), default, true);
            Kit.Box(t, "Arm", Pal.Timber, new Vector3(0.2f, height - 0.1f, 0f), new Vector3(0.45f, 0.08f, 0.08f));
            var glass = Kit.Box(t, "LanternGlass", Pal.WindowDark, new Vector3(0.38f, height - 0.38f, 0f), new Vector3(0.26f, 0.32f, 0.26f));
            Kit.Box(t, "LanternCap", Pal.MetalDark, new Vector3(0.38f, height - 0.18f, 0f), new Vector3(0.32f, 0.08f, 0.32f));
            var light = Kit.PointLight(t, "LanternLight", new Vector3(0.38f, height - 0.45f, 0f), Kit.WarmLight, intensity, range);
            Kit.Evening(go, new List<Light> { light }, new List<Renderer> { glass.GetComponent<Renderer>() });
            return go;
        }

        static void Planter(Transform parent, Vector3 position)
        {
            var p = Kit.Group("Planter", parent, position).transform;
            Kit.Box(p, "Box", Pal.Stone, new Vector3(0f, 0.2f, 0f), new Vector3(1.2f, 0.4f, 0.6f), default, true);
            FlowerPatch(p, new Vector3(-0.45f, 0.4f, -0.2f), 0.9f, 0.4f, true);
        }

        // ------------------------------------------------------------------ east bridge (main quest hook)

        static void EastBridge(Transform root)
        {
            var b = Kit.Group("EastBridge", root).transform;
            Kit.Box(b, "StreamBed", Pal.Soil, new Vector3(33.1f, -0.6f, 0f), new Vector3(4.2f, 0.2f, 300f));
            Kit.Box(b, "StreamWater", Pal.Water, new Vector3(33.1f, -0.3f, 0f), new Vector3(4.2f, 0.06f, 300f));
            for (int i = 0; i < 14; i++)
            {
                float z = -26f + i * 4f;
                Kit.Piece(b, "BankStone", "sphere_low", Pal.Stone, new Vector3(31.1f + (i % 2) * 0.1f, -0.05f, z), new Vector3(0.6f, 0.35f, 0.8f));
                Kit.Piece(b, "BankStone", "sphere_low", Pal.Stone, new Vector3(35.1f - (i % 2) * 0.1f, -0.05f, z + 2f), new Vector3(0.6f, 0.35f, 0.8f));
            }
            Kit.Box(b, "AbutmentWest", Pal.Stone, new Vector3(30.6f, -0.1f, 0f), new Vector3(1.2f, 1.0f, 3.4f));
            Kit.Box(b, "AbutmentEast", Pal.Stone, new Vector3(35.6f, -0.1f, 0f), new Vector3(1.2f, 1.0f, 3.4f));
            Kit.Box(b, "DeckWest", Pal.WoodMid, new Vector3(31.6f, 0.06f, 0f), new Vector3(1.6f, 0.12f, 3.0f));
            Kit.Box(b, "DeckEast", Pal.WoodMid, new Vector3(34.6f, 0.06f, 0f), new Vector3(1.4f, 0.12f, 3.0f));
            // Barrier, fallen planks and sign disappear once the East Bridge is repaired.
            var broken = Vis(b, "EastBridge_BrokenBarrier", "!flag:east_bridge_repaired", Vector3.zero);
            Kit.Box(broken.transform, "FallenPlank", Pal.WoodMid, new Vector3(33.0f, -0.22f, 0.6f), new Vector3(1.4f, 0.1f, 0.3f), new Vector3(0f, 20f, 25f));
            Kit.Box(broken.transform, "FallenPlank", Pal.WoodMid, new Vector3(33.3f, -0.25f, -0.7f), new Vector3(1.2f, 0.1f, 0.3f), new Vector3(0f, -35f, -18f));
            foreach (float z in new[] { -2.6f, 2.6f })
                Kit.Box(broken.transform, "BarrierPost", Pal.Timber, new Vector3(29.6f, 0.55f, z), new Vector3(0.15f, 1.1f, 0.15f));
            for (int i = 0; i < 6; i++)
                Kit.Box(broken.transform, "BarrierBar", i % 2 == 0 ? Pal.Barrier : Pal.AwningCream, new Vector3(29.6f, 0.95f, -2.25f + i * 0.9f), new Vector3(0.14f, 0.18f, 0.9f));
            Kit.Box(broken.transform, "ClosedSign", Pal.WoodLight, new Vector3(29.5f, 1.45f, 1.7f), new Vector3(0.06f, 0.6f, 0.9f));
            Kit.Box(broken.transform, "ClosedSignMark", Pal.Barrier, new Vector3(29.46f, 1.45f, 1.7f), new Vector3(0.02f, 0.12f, 0.6f), new Vector3(45f, 0f, 0f));
        }

        // ------------------------------------------------------------------ trees, hedges, lamps, edges

        static void Greenery(Transform root)
        {
            var g = Kit.Group("Greenery", root).transform;
            var trees = new[]
            {
                new Vector3(-28f, 0f, 14f), new Vector3(-18.5f, 0f, 14.5f), new Vector3(-7.5f, 0f, 14.2f), new Vector3(6f, 0f, 14.6f),
                new Vector3(19.5f, 0f, 14.3f), new Vector3(28.5f, 0f, 14f), new Vector3(-26f, 0f, -18f), new Vector3(-12f, 0f, -17.6f),
                new Vector3(-1.5f, 0f, -17.8f), new Vector3(23f, 0f, -17.5f), new Vector3(-2f, 0f, -8.5f),
                new Vector3(0.2f, 0f, -12.5f), new Vector3(-3.2f, 0f, -14.2f), new Vector3(-29.5f, 0f, 5.2f),
                // (27.5, -12) and (23.5, -6.5) made way for the inn; see TownLife.RemovedTrees.
            };
            var leaves = new[] { Pal.LeafA, Pal.BlossomA, Pal.LeafC, Pal.LeafB, Pal.BlossomB };
            for (int i = 0; i < trees.Length; i++) PlantTree(g, trees[i], 0.95f + (i % 3) * 0.16f, leaves[i % leaves.Length]);

            for (int i = 0; i < 7; i++)
            {
                if (i == 3) continue; // open trail passage out into the West Wilds
                Kit.Box(g, "WestHedge", Pal.Hedge, new Vector3(-31.4f, 0.6f, -15f + i * 5f), new Vector3(1.0f, 1.2f, 4.8f), new Vector3(0f, (i % 2) * 2f, 0f));
            }
            foreach (var p in new[] { new Vector3(-8.2f, 0f, 5.6f), new Vector3(-5.6f, 0f, 6.3f), new Vector3(8.5f, 0f, 6.0f), new Vector3(19.6f, 0f, 6.2f), new Vector3(28.2f, 0f, 6.0f) })
                Bush(g, p, 0.8f, Pal.LeafA);
            Kit.Box(g, "HayCart", Pal.WoodMid, new Vector3(-7f, 0.55f, 9.5f), new Vector3(1.4f, 0.5f, 2.2f), default, true);
            Kit.Piece(g, "Hay", "sphere_low", Pal.Straw, new Vector3(-7f, 1.0f, 9.5f), new Vector3(1.3f, 0.7f, 2.0f));
            foreach (float z in new[] { 8.6f, 10.4f })
                Kit.Piece(g, "CartWheel", "cylinder12", Pal.WoodDark, new Vector3(-7.75f, 0.4f, z), new Vector3(0.8f, 0.08f, 0.8f), new Vector3(0f, 0f, 90f));
        }

        /// <summary>Rolling hills and woods around the town, seen from the 3D camera.</summary>
        static void Backdrop(Transform root)
        {
            var b = Kit.Group("Backdrop", root).transform;
            var rng = new System.Random(77);
            var hillMats = new[] { Pal.GrassDark, Pal.Hedge, Pal.LeafC, Pal.Grass };
            for (int i = 0; i < 30; i++)
            {
                float a = (i + (float)rng.NextDouble() * 0.6f) / 30f * Mathf.PI * 2f;
                float r = 78f + (float)rng.NextDouble() * 34f;
                float w = 30f + (float)rng.NextDouble() * 28f;
                float h = 6f + (float)rng.NextDouble() * 9f;
                var p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r * 0.85f);
                Kit.Piece(b, "Hill", "sphere_low", hillMats[i % hillMats.Length], p, new Vector3(w, h * 2f, w * 0.8f), new Vector3(0f, (float)rng.NextDouble() * 180f, 0f));
            }
            var leaves = new[] { Pal.LeafA, Pal.LeafB, Pal.LeafC };
            int planted = 0;
            for (int tries = 0; planted < 70 && tries < 400; tries++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 38f + (float)rng.NextDouble() * 34f;
                var p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r * 0.8f);
                if (p.x > 29f && p.x < 37f) continue; // keep the stream clear
                PlantTree(b, p, 1.1f + (float)rng.NextDouble() * 0.7f, leaves[planted % 3]);
                planted++;
            }
            for (int i = 0; i < 8; i++)
                Kit.Box(b, "FarField", i % 2 == 0 ? Pal.Soil : Pal.GrassDark, new Vector3(-48f, 0.04f, -24f + i * 6.5f), new Vector3(14f, 0.08f, 3.6f));
        }

        /// <summary>Fluffy stylized sky clouds, festive street bunting banners and bright flower edges.</summary>
        static void StorybookDecor(Transform root)
        {
            var d = Kit.Group("StorybookDecor", root).transform;

            // Fluffy drifting stylized clouds high overhead
            var cloudSpots = new[]
            {
                new Vector3(-36f, 26f, 34f), new Vector3(-8f, 30f, 44f), new Vector3(24f, 27f, 38f),
                new Vector3(54f, 29f, 26f), new Vector3(-48f, 25f, -22f), new Vector3(8f, 32f, -38f),
                new Vector3(42f, 26f, -30f), new Vector3(-22f, 28f, -44f),
            };
            for (int i = 0; i < cloudSpots.Length; i++)
            {
                var c = Kit.Group("Cloud_" + i, d, cloudSpots[i]).transform;
                float s = 1.1f + (i % 3) * 0.35f;
                Kit.Piece(c, "PuffMid", "sphere", Pal.CloudWhite, Vector3.zero, new Vector3(5.8f, 2.6f, 3.6f) * s);
                Kit.Piece(c, "PuffL", "sphere", Pal.CloudWhite, new Vector3(-2.6f, -0.35f, 0.3f) * s, new Vector3(3.8f, 2.0f, 3.0f) * s);
                Kit.Piece(c, "PuffR", "sphere", Pal.CloudWhite, new Vector3(2.8f, -0.25f, -0.2f) * s, new Vector3(4.0f, 2.1f, 3.0f) * s);
                Kit.Piece(c, "PuffTop", "sphere", Pal.CloudWhite, new Vector3(0.4f, 1.1f, 0.1f) * s, new Vector3(3.4f, 2.0f, 2.6f) * s);
            }

            // Festive colorful bunting garland along the sunny town lane (high above head clearance)
            var pennantMats = new[] { Pal.FlowerRed, Pal.FlowerYellow, Pal.FlowerSky, Pal.FlowerPink, Pal.LeafA, Pal.FlowerLilac };
            var spans = new[] { (-18f, -6.5f), (-6.5f, 7.5f), (7.5f, 20.5f) };
            int pIdx = 0;
            foreach (var (x0, x1) in spans)
            {
                int count = 11;
                for (int i = 0; i <= count; i++)
                {
                    float t = (float)i / count;
                    float x = Mathf.Lerp(x0, x1, t);
                    float sag = Mathf.Sin(t * Mathf.PI) * 0.55f;
                    float y = 3.65f - sag;
                    if (i < count)
                        Kit.Piece(d, "StreetPennant", "cone", pennantMats[pIdx++ % pennantMats.Length],
                            new Vector3(x + 0.5f, y - 0.14f, 3.45f), new Vector3(0.28f, 0.34f, 0.06f), new Vector3(180f, 0f, 0f));
                }
            }

            // Bright cheerful wildflower clusters along the sunny street curbs
            FlowerPatch(d, new Vector3(-19.5f, 0f, 3.55f), 2.4f, 0.45f);
            FlowerPatch(d, new Vector3(-9.8f, 0f, 3.55f), 2.2f, 0.45f);
            FlowerPatch(d, new Vector3(6.0f, 0f, 3.55f), 2.0f, 0.45f);
            FlowerPatch(d, new Vector3(19.0f, 0f, 3.55f), 2.4f, 0.45f);
        }

        internal static void PlantTree(Transform parent, Vector3 position, float size, Material leaf)
        {
            var t = Kit.Group("Tree", parent, position).transform;
            Kit.Piece(t, "Trunk", "cylinder", Pal.Bark, new Vector3(0f, 0.9f * size, 0f), new Vector3(0.42f * size, 1.85f * size, 0.42f * size), default, true);
            Kit.Piece(t, "LeavesMain", "sphere", leaf, new Vector3(0f, 2.55f * size, 0f), new Vector3(2.45f, 2.05f, 2.45f) * size);
            Kit.Piece(t, "LeavesSideA", "sphere", leaf, new Vector3(0.65f * size, 3.25f * size, 0.28f * size), new Vector3(1.65f, 1.45f, 1.65f) * size);
            Kit.Piece(t, "LeavesSideB", "sphere", leaf, new Vector3(-0.62f * size, 2.95f * size, -0.35f * size), new Vector3(1.55f, 1.35f, 1.55f) * size);
            Kit.Piece(t, "LeavesCrown", "sphere", leaf == Pal.BlossomA ? Pal.BlossomB : Pal.LeafC,
                new Vector3(0.08f * size, 3.65f * size, -0.05f * size), new Vector3(1.30f, 1.05f, 1.30f) * size);
        }

        internal static void Bush(Transform parent, Vector3 position, float size, Material leaf)
        {
            var b = Kit.Group("Bush", parent, position).transform;
            Kit.Piece(b, "PuffA", "sphere", leaf, new Vector3(0f, 0.36f * size, 0f), new Vector3(1.15f, 0.85f, 1.05f) * size);
            Kit.Piece(b, "PuffB", "sphere", Pal.LeafC, new Vector3(0.32f * size, 0.45f * size, 0.16f * size), new Vector3(0.62f, 0.52f, 0.62f) * size);
            Kit.Piece(b, "BerryA", "sphere", Pal.FlowerPink, new Vector3(-0.28f * size, 0.56f * size, -0.25f * size), Vector3.one * 0.16f * size);
            Kit.Piece(b, "BerryB", "sphere", Pal.FlowerYellow, new Vector3(0.24f * size, 0.62f * size, -0.18f * size), Vector3.one * 0.15f * size);
        }

        internal static void FlowerPatch(Transform parent, Vector3 corner, float width, float depth, bool local = false)
        {
            var mats = new[] { Pal.FlowerRed, Pal.FlowerYellow, Pal.FlowerWhite, Pal.FlowerPink, Pal.FlowerLilac, Pal.FlowerSky };
            int n = 0;
            for (float x = 0f; x <= width; x += 0.34f)
                for (float z = 0f; z <= depth; z += 0.34f)
                {
                    var p = corner + new Vector3(x, 0.16f, z);
                    var go = Kit.Piece(parent, "Flower", "sphere", mats[n++ % mats.Length], p, new Vector3(0.22f, 0.18f, 0.22f));
                    if (!local) go.transform.position = p;
                }
        }

        static void StreetLamps(Transform root)
        {
            var l = Kit.Group("StreetLamps", root).transform;
            foreach (float x in new[] { -18f, -6.5f, 7.5f, 20.5f })
                Lantern(l, "StreetLamp", new Vector3(x, 0f, 3.6f), 2.8f, 1.6f, 6.5f);
        }

        static void Boundaries(Transform root)
        {
            // Open-world boundaries and conditional East Bridge gate live in TownOpenWorld ([OpenWorld]).
        }
    }
}
