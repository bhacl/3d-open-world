using UnityEngine;

namespace TownPrototype.EditorTools
{
    /// <summary>
    /// Builds 3 bright, fully furnished, enterable Q-chibi dollhouse interiors (Player Cottage, Otto's Shop, Cozy Inn)
    /// cleanly offset at z = -120 so third-person cameras get an unobstructed cutaway view of each cozy room,
    /// plus front-door entrance portals at each town building.
    /// </summary>
    public static class TownInteriors
    {
        public static readonly Vector3 PlayerCottageCenter = new Vector3(-24f, 0f, -120f);
        public static readonly Vector3 OttoShopCenter = new Vector3(14f, 0f, -120f);
        public static readonly Vector3 CozyInnCenter = new Vector3(52f, 0f, -120f);

        static Material C(string hex) => TownAssets.ColorMat(hex);

        public static void Build(Transform openWorldRoot)
        {
            var root = Kit.Group("EnterableInteriors", openWorldRoot).transform;

            // Exterior front-door entry triggers on the town buildings
            AddDoorPortal(root, "DoorPortal_PlayerCottage", "player_cottage", new Vector3(-24f, 0f, 6.0f), 1.9f);
            AddDoorPortal(root, "DoorPortal_OttoShop", "otto_shop", new Vector3(11.6f, 0f, 6.5f), 1.8f);
            AddDoorPortal(root, "DoorPortal_CozyInn", "cozy_inn", new Vector3(22.6f, 0f, -7.7f), 1.9f);

            // Furnished interiors
            BuildPlayerCottageInterior(root, PlayerCottageCenter);
            BuildOttoShopInterior(root, OttoShopCenter);
            BuildCozyInnInterior(root, CozyInnCenter);
        }

        static void AddDoorPortal(Transform parent, string name, string interiorId, Vector3 pos, float radius)
        {
            var go = Kit.Group(name, parent, pos);
            // Cute warm welcome mat outside the door so players immediately notice it is enterable!
            Kit.Box(go.transform, "WelcomeMat", C("#FF8A65"), new Vector3(0f, 0.025f, 0f), new Vector3(1.15f, 0.04f, 0.65f));
            Kit.Box(go.transform, "MatBorder", C("#FFF3D6"), new Vector3(0f, 0.028f, 0f), new Vector3(0.95f, 0.042f, 0.48f));
            var inter = go.AddComponent<Interactable>();
            inter.kind = InteractionKind.EnterInterior;
            inter.targetId = interiorId;
            inter.radius = radius;
        }

        static Transform BuildRoomShell(Transform parent, string name, string interiorId, Vector3 center, float w, float d, float h,
            Material floorMat, Material wallMat, Material rugMat, Material rugTrimMat)
        {
            var room = Kit.Group(name, parent, center).transform;

            // Solid walkable plank floor + cozy central rug
            Kit.Box(room, "Floor", floorMat, new Vector3(0f, -0.10f, 0f), new Vector3(w + 0.4f, 0.20f, d + 0.4f), default, true);
            Kit.Box(room, "RugOuter", rugTrimMat, new Vector3(0f, 0.015f, 0.1f), new Vector3(w * 0.56f, 0.03f, d * 0.52f));
            Kit.Box(room, "RugInner", rugMat, new Vector3(0f, 0.02f, 0.1f), new Vector3(w * 0.50f, 0.03f, d * 0.46f));

            // Three visible dollhouse walls (+Z back, -X left, +X right) + invisible front collider (-Z) so third-person camera never gets blocked!
            Kit.Box(room, "WallBack", wallMat, new Vector3(0f, h * 0.5f, d * 0.5f), new Vector3(w + 0.4f, h, 0.25f), default, true);
            Kit.Box(room, "WallLeft", wallMat, new Vector3(-w * 0.5f, h * 0.5f, 0f), new Vector3(0.25f, h, d + 0.2f), default, true);
            Kit.Box(room, "WallRight", wallMat, new Vector3(w * 0.5f, h * 0.5f, 0f), new Vector3(0.25f, h, d + 0.2f), default, true);
            Kit.Blocker(room, "FrontBoundary", new Vector3(0f, h * 0.5f, -d * 0.5f - 0.15f), new Vector3(w + 0.4f, h, 0.3f));

            // Warm wood wainscoting trim along the bottom & top of walls
            Kit.Box(room, "TrimBackBot", Pal.Timber, new Vector3(0f, 0.14f, d * 0.5f - 0.13f), new Vector3(w, 0.28f, 0.06f));
            Kit.Box(room, "TrimBackTop", Pal.Timber, new Vector3(0f, h - 0.12f, d * 0.5f - 0.13f), new Vector3(w, 0.16f, 0.08f));
            Kit.Box(room, "TrimLeftBot", Pal.Timber, new Vector3(-w * 0.5f + 0.13f, 0.14f, 0f), new Vector3(0.06f, 0.28f, d));
            Kit.Box(room, "TrimRightBot", Pal.Timber, new Vector3(w * 0.5f - 0.13f, 0.14f, 0f), new Vector3(0.06f, 0.28f, d));

            // Sunny back-wall cross-pane window
            Kit.Box(room, "WindowFrame", Pal.Timber, new Vector3(0f, 1.85f, d * 0.5f - 0.14f), new Vector3(1.55f, 1.15f, 0.06f));
            Kit.Box(room, "WindowSky", C("#7FD8FF"), new Vector3(0f, 1.85f, d * 0.5f - 0.17f), new Vector3(1.32f, 0.94f, 0.04f));
            Kit.Box(room, "WindowCrossV", Pal.Wall, new Vector3(0f, 1.85f, d * 0.5f - 0.19f), new Vector3(0.07f, 0.94f, 0.03f));
            Kit.Box(room, "WindowCrossH", Pal.Wall, new Vector3(0f, 1.85f, d * 0.5f - 0.19f), new Vector3(1.32f, 0.07f, 0.03f));

            // Warm cozy room lamp light
            Kit.PointLight(room, "RoomWarmLight", new Vector3(0f, 2.75f, 0f), new Color(1.0f, 0.94f, 0.82f), 2.4f, 14f);

            // Glowing Exit Doormat at front-center (-Z)
            var exit = Kit.Group("ExitMat_" + interiorId, room, new Vector3(0f, 0f, -d * 0.5f + 0.65f));
            Kit.Box(exit.transform, "MatOuter", C("#FF6B63"), new Vector3(0f, 0.025f, 0f), new Vector3(1.55f, 0.04f, 0.82f));
            Kit.Box(exit.transform, "MatInner", C("#FFF6E0"), new Vector3(0f, 0.03f, 0f), new Vector3(1.30f, 0.04f, 0.60f));
            var exitInter = exit.AddComponent<Interactable>();
            exitInter.kind = InteractionKind.ExitInterior;
            exitInter.targetId = interiorId;
            exitInter.radius = 1.45f;

            return room;
        }

        static void BuildPlayerCottageInterior(Transform parent, Vector3 center)
        {
            var room = BuildRoomShell(parent, "Interior_PlayerCottage", "player_cottage", center, 8.2f, 6.4f, 3.2f,
                C("#E6BE8A"), C("#FFF6E6"), C("#74C7F5"), C("#FFE38E"));

            // Cozy Bed on the left -> Sleep until morning!
            var bed = Kit.Group("CozyBed", room, new Vector3(-2.5f, 0f, 1.4f));
            Kit.Box(bed.transform, "Frame", Pal.WoodMid, new Vector3(0f, 0.25f, 0f), new Vector3(1.75f, 0.42f, 2.25f), default, true);
            Kit.Box(bed.transform, "Headboard", Pal.Timber, new Vector3(0f, 0.72f, 1.05f), new Vector3(1.82f, 0.95f, 0.14f));
            Kit.Box(bed.transform, "Mattress", C("#FFFDF7"), new Vector3(0f, 0.52f, 0f), new Vector3(1.62f, 0.20f, 2.08f));
            Kit.Box(bed.transform, "Quilt", C("#FF7570"), new Vector3(0f, 0.58f, -0.25f), new Vector3(1.66f, 0.20f, 1.48f));
            Kit.Piece(bed.transform, "PillowL", "sphere", C("#FFF4D4"), new Vector3(-0.38f, 0.68f, 0.70f), new Vector3(0.58f, 0.20f, 0.36f));
            Kit.Piece(bed.transform, "PillowR", "sphere", C("#FFF4D4"), new Vector3(0.38f, 0.68f, 0.70f), new Vector3(0.58f, 0.20f, 0.36f));
            var sleepInter = bed.AddComponent<Interactable>();
            sleepInter.kind = InteractionKind.Sleep;
            sleepInter.radius = 2.15f;

            // Cozy Indoor Crafting Desk on the right -> Craft!
            var desk = Kit.Group("IndoorWorkbench", room, new Vector3(2.6f, 0f, 1.2f));
            Kit.Box(desk.transform, "Top", Pal.WoodLight, new Vector3(0f, 0.80f, 0f), new Vector3(1.65f, 0.12f, 0.95f), default, true);
            foreach (float x in new[] { -0.72f, 0.72f })
                foreach (float z in new[] { -0.38f, 0.38f })
                    Kit.Box(desk.transform, "Leg", Pal.Timber, new Vector3(x, 0.38f, z), new Vector3(0.11f, 0.76f, 0.11f));
            Kit.Box(desk.transform, "Blueprint", C("#7FD8FF"), new Vector3(-0.22f, 0.88f, 0f), new Vector3(0.56f, 0.02f, 0.42f));
            Kit.Piece(desk.transform, "ToolCup", "cylinder", C("#FFD447"), new Vector3(0.45f, 0.96f, 0.18f), new Vector3(0.16f, 0.22f, 0.16f));
            var craftInter = desk.AddComponent<Interactable>();
            craftInter.kind = InteractionKind.Craft;
            craftInter.radius = 2.15f;

            // Bookshelf + colorful storybook spines along back-right wall
            var shelf = Kit.Group("Bookshelf", room, new Vector3(2.4f, 0f, 2.75f)).transform;
            Kit.Box(shelf, "Body", Pal.WoodMid, new Vector3(0f, 1.05f, 0f), new Vector3(1.6f, 2.1f, 0.46f), default, true);
            var bookColors = new[] { C("#FF6B6B"), C("#4ECDC4"), C("#FFD166"), C("#72B5F7"), C("#B388FF") };
            for (int row = 0; row < 3; row++)
            {
                for (int b = 0; b < 6; b++)
                    Kit.Box(shelf, "Book", bookColors[(row * 3 + b) % bookColors.Length], new Vector3(-0.55f + b * 0.22f, 0.52f + row * 0.56f, -0.14f), new Vector3(0.15f, 0.34f, 0.24f));
            }

            // Cute flower round table in center-left
            var table = Kit.Group("TeaTable", room, new Vector3(-0.3f, 0f, 0.8f)).transform;
            Kit.Piece(table, "TableTop", "cylinder12", Pal.WoodLight, new Vector3(0f, 0.62f, 0f), new Vector3(1.1f, 0.08f, 1.1f), default, true);
            Kit.Piece(table, "TableLeg", "cylinder", Pal.Timber, new Vector3(0f, 0.30f, 0f), new Vector3(0.18f, 0.60f, 0.18f));
            Kit.Piece(table, "Vase", "sphere", C("#72C8FF"), new Vector3(0f, 0.78f, 0f), new Vector3(0.22f, 0.26f, 0.22f));
            Kit.Piece(table, "FlowerA", "sphere", Pal.FlowerPink, new Vector3(-0.08f, 0.96f, 0.04f), Vector3.one * 0.14f);
            Kit.Piece(table, "FlowerB", "sphere", Pal.FlowerYellow, new Vector3(0.08f, 0.98f, -0.04f), Vector3.one * 0.14f);
        }

        static void BuildOttoShopInterior(Transform parent, Vector3 center)
        {
            var room = BuildRoomShell(parent, "Interior_OttoShop", "otto_shop", center, 8.6f, 6.4f, 3.2f,
                C("#F0DEC0"), C("#FFF2DF"), C("#FFB84D"), C("#FFF4D2"));

            // Main Shop Counter -> Opens Otto's Shop!
            var counter = Kit.Group("StoreCounter_Otto", room, new Vector3(0f, 0f, 1.45f));
            Kit.Box(counter.transform, "CounterBase", Pal.WoodMid, new Vector3(0f, 0.48f, 0f), new Vector3(3.4f, 0.96f, 0.85f), default, true);
            Kit.Box(counter.transform, "CounterTop", Pal.WoodLight, new Vector3(0f, 0.98f, 0f), new Vector3(3.55f, 0.08f, 0.95f));
            Kit.Box(counter.transform, "CashRegister", C("#FFD447"), new Vector3(-0.9f, 1.18f, 0f), new Vector3(0.46f, 0.34f, 0.38f));
            Kit.Box(counter.transform, "Ledger", Pal.Paper, new Vector3(0.35f, 1.04f, 0f), new Vector3(0.50f, 0.04f, 0.36f));
            var shopInter = counter.AddComponent<Interactable>();
            shopInter.kind = InteractionKind.ShopCounter;
            shopInter.targetId = "otto";
            shopInter.radius = 2.4f;

            // Left & Right stocked colorful goods shelves
            var goodsColors = new[] { C("#FF6B6B"), C("#52D681"), C("#FFD166"), C("#60A5FA"), C("#FF8FB1") };
            foreach (float sx in new[] { -3.4f, 3.4f })
            {
                var rack = Kit.Group("GoodsShelf_" + (sx < 0 ? "L" : "R"), room, new Vector3(sx, 0f, 0.4f)).transform;
                Kit.Box(rack, "Frame", Pal.WoodMid, new Vector3(0f, 1.0f, 0f), new Vector3(0.70f, 2.0f, 3.2f), default, true);
                for (int row = 0; row < 3; row++)
                {
                    for (int k = 0; k < 5; k++)
                    {
                        float xOff = sx < 0 ? 0.25f : -0.25f;
                        Kit.Piece(rack, "Item", k % 2 == 0 ? "sphere" : "box", goodsColors[(row * 2 + k) % goodsColors.Length],
                            new Vector3(xOff, 0.48f + row * 0.56f, -1.1f + k * 0.55f), new Vector3(0.28f, 0.28f, 0.28f));
                    }
                }
            }
        }

        static void BuildCozyInnInterior(Transform parent, Vector3 center)
        {
            var room = BuildRoomShell(parent, "Interior_CozyInn", "cozy_inn", center, 9.0f, 6.4f, 3.2f,
                C("#D29B68"), C("#FFF4E4"), C("#F26C60"), C("#FFE3A3"));

            // Inn Bakery & Meal Counter on the right -> Opens Hugo's Inn Shop!
            var bar = Kit.Group("InnCounter_Hugo", room, new Vector3(2.4f, 0f, 1.3f));
            Kit.Box(bar.transform, "Base", Pal.WoodDark, new Vector3(0f, 0.48f, 0f), new Vector3(2.8f, 0.96f, 0.85f), default, true);
            Kit.Box(bar.transform, "Top", Pal.WoodLight, new Vector3(0f, 0.98f, 0f), new Vector3(2.95f, 0.08f, 0.95f));
            Kit.Piece(bar.transform, "PiePlate", "cylinder12", C("#FFFDF7"), new Vector3(-0.6f, 1.05f, 0f), new Vector3(0.46f, 0.05f, 0.46f));
            Kit.Piece(bar.transform, "ApplePie", "dome", C("#E89B42"), new Vector3(-0.6f, 1.12f, 0f), new Vector3(0.38f, 0.16f, 0.38f));
            Kit.Piece(bar.transform, "StewPot", "sphere", C("#4A3C36"), new Vector3(0.55f, 1.14f, 0f), new Vector3(0.42f, 0.32f, 0.42f));
            var innInter = bar.AddComponent<Interactable>();
            innInter.kind = InteractionKind.ShopCounter;
            innInter.targetId = "hugo";
            innInter.radius = 2.4f;

            // Brick Fireplace on back-left
            var hearth = Kit.Group("InnFireplace", room, new Vector3(-2.6f, 0f, 2.65f)).transform;
            Kit.Box(hearth, "Body", Pal.Brick, new Vector3(0f, 1.25f, 0f), new Vector3(1.8f, 2.5f, 0.72f), default, true);
            Kit.Box(hearth, "Firebox", C("#2D1D17"), new Vector3(0f, 0.48f, -0.32f), new Vector3(0.95f, 0.72f, 0.16f));
            Kit.Piece(hearth, "Flame", "sphere", C("#FF8A2B"), new Vector3(0f, 0.42f, -0.36f), new Vector3(0.46f, 0.42f, 0.24f));
            Kit.PointLight(hearth, "HearthGlow", new Vector3(0f, 0.8f, -0.8f), new Color(1.0f, 0.62f, 0.28f), 2.0f, 7f);

            // Cozy Dining Table on front-left
            var table = Kit.Group("DiningTable", room, new Vector3(-2.2f, 0f, -0.2f)).transform;
            Kit.Box(table, "Top", Pal.WoodLight, new Vector3(0f, 0.72f, 0f), new Vector3(1.55f, 0.10f, 1.15f), default, true);
            Kit.Box(table, "Pedestal", Pal.Timber, new Vector3(0f, 0.35f, 0f), new Vector3(0.30f, 0.70f, 0.30f));
            foreach (float sx in new[] { -1.05f, 1.05f })
            {
                Kit.Box(table, "ChairSeat", Pal.WoodMid, new Vector3(sx, 0.42f, 0f), new Vector3(0.48f, 0.08f, 0.48f));
                Kit.Box(table, "ChairBack", Pal.WoodMid, new Vector3(sx + Mathf.Sign(sx) * 0.20f, 0.74f, 0f), new Vector3(0.08f, 0.62f, 0.48f));
            }
            Kit.Piece(table, "MugA", "cylinder", C("#FF6B63"), new Vector3(-0.32f, 0.86f, 0.12f), new Vector3(0.14f, 0.18f, 0.14f));
            Kit.Piece(table, "MugB", "cylinder", C("#52C7F2"), new Vector3(0.32f, 0.86f, -0.10f), new Vector3(0.14f, 0.18f, 0.14f));
        }
    }
}
