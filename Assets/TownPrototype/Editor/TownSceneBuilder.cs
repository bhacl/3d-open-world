using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TownPrototype.EditorTools
{
    /// <summary>
    /// "Town Prototype > Generate Playable Scene".
    /// Safe to run repeatedly: it only ever writes Assets/TownPrototype/Scenes/TownPrototype.unity, only creates
    /// assets/prefabs that are missing, and only adds scene sections whose root object is missing.
    /// Delete a section root (e.g. "[Environment]") and run it again to rebuild just that section.
    /// </summary>
    public static class TownSceneBuilder
    {
        public const int GeneratorVersion = 6;

        internal static readonly string[] SectionOrder = { "Systems", "Lighting", "Environment", "Story", "Life", "OpenWorld", "Locations", "Residents", "Player", "Camera", "UI" };

        static readonly Vector3 PlayerSpawn = new Vector3(-0.6f, 0f, 1.4f);
        const float PlayerSpawnYaw = 45f;

        public static void Generate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Town Prototype", "Stop Play Mode before generating the scene.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var built = new List<string>();
            var kept = new List<string>();
            try
            {
                TownAssets.ClearCaches();
                EditorUtility.DisplayProgressBar("Town Prototype", "Creating materials, meshes and prefabs...", 0.1f);
                TownAssets.EnsureFolders();
                foreach (var id in TownAssets.CharacterIds) TownAssets.CharacterPrefab(id);
                foreach (var id in TownAssets.HeldPropIds) TownAssets.PropPrefab(id);
                foreach (var id in TownAssets.LeftPropIds) TownAssets.PropPrefab(id);
                foreach (var ui in UiPrefabs.All) UiPrefabs.Get(ui);

                EditorUtility.DisplayProgressBar("Town Prototype", "Opening the scene...", 0.3f);
                Scene scene;
                bool sceneExists = AssetDatabase.LoadAssetAtPath<SceneAsset>(TownAssets.ScenePath) != null;
                if (sceneExists)
                {
                    scene = EditorSceneManager.OpenScene(TownAssets.ScenePath, OpenSceneMode.Single);
                }
                else
                {
                    scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    ApplySceneRenderSettings();
                }

                for (int i = 0; i < SectionOrder.Length; i++)
                {
                    string key = SectionOrder[i];
                    EditorUtility.DisplayProgressBar("Town Prototype", $"Building {key}...", 0.35f + 0.6f * i / SectionOrder.Length);
                    if (FindSection(scene, key) != null) { kept.Add(key); continue; }
                    var root = BuildSection(key);
                    if (root == null) continue;
                    var marker = root.AddComponent<TownPrototypeGeneratedMarker>();
                    marker.sectionKey = key;
                    marker.generatorVersion = GeneratorVersion;
                    built.Add(key);
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, TownAssets.ScenePath);
                AddToBuildSettings(TownAssets.ScenePath);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            var report = new StringBuilder();
            report.AppendLine($"Scene: {TownAssets.ScenePath}");
            report.AppendLine(built.Count > 0 ? $"Built: {string.Join(", ", built)}" : "Nothing new to build.");
            if (kept.Count > 0) report.AppendLine($"Kept existing (not touched): {string.Join(", ", kept)}");
            report.AppendLine();
            report.AppendLine("Press Play. F1 shows the controls.");
            Debug.Log("[TownPrototype] " + report);
            EditorUtility.DisplayDialog("Town Prototype", report.ToString(), "OK");
        }

        internal static GameObject FindSection(Scene scene, string key)
        {
            foreach (var go in scene.GetRootGameObjects())
            {
                var m = go.GetComponent<TownPrototypeGeneratedMarker>();
                if (m != null && m.sectionKey == key) return go;
            }
            return null;
        }

        internal static GameObject BuildSection(string key)
        {
            GameObject root;
            switch (key)
            {
                case "Systems": root = BuildSystems(); break;
                case "Lighting": root = BuildLighting(); break;
                case "Environment": root = TownEnvironment.Build(); break;
                case "Story": root = TownStory.BuildStorySection(TownDatabase.CreateNewWorld()); break;
                case "Life": root = TownLife.Build(TownDatabase.CreateNewWorld()); break;
                case "OpenWorld": root = TownOpenWorld.Build(TownDatabase.CreateNewWorld()); break;
                case "Locations": root = BuildLocations(); break;
                case "Residents": root = BuildResidents(); break;
                case "Player": root = BuildPlayer(); break;
                case "Camera": root = BuildCamera(); break;
                case "UI": root = BuildUi(); break;
                default: return null;
            }
            Undo.RegisterCreatedObjectUndo(root, "Generate " + key);
            return root;
        }

        static void ApplySceneRenderSettings()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.58f, 0.56f, 0.53f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 130f;
            RenderSettings.fogColor = new Color(0.72f, 0.8f, 0.86f);
        }

        // ------------------------------------------------------------------ sections

        static GameObject BuildSystems()
        {
            var root = new GameObject("[Systems]");
            var gm = new GameObject("GameManager");
            gm.transform.SetParent(root.transform, false);
            gm.AddComponent<GameManager>();
            gm.AddComponent<DialogueController>();
            gm.AddComponent<ReviewCapture>();

            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                // The module picks up the Input System's default UI actions itself; GameManager assigns them at
                // runtime if they are missing, so nothing non-persistent is saved into the scene here.
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.transform.SetParent(root.transform, false);
            }
            return root;
        }

        static GameObject BuildLighting()
        {
            var root = new GameObject("[Lighting]");
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(root.transform, false);
            var sun = sunGo.AddComponent<Light>();
            sun.type = UnityEngine.LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.7f;
            sun.intensity = 1.1f;
            RenderSettings.sun = sun;

            var dayNight = root.AddComponent<DayNightLighting>();
            dayNight.sun = sun;
            dayNight.targetCamera = Camera.main;
            dayNight.Apply(GameClock.DayStartMinute);

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
            if (profile != null)
            {
                var volGo = new GameObject("Global Volume");
                volGo.transform.SetParent(root.transform, false);
                var volume = volGo.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.sharedProfile = profile;
            }
            return root;
        }

        internal sealed class AnchorSpec
        {
            public string id, area;
            public Vector3 position, facing, approach;
            public Vector3[] via;
            /// <summary>World position of the anchor's WorkTarget child (what work animations reach for), if any.</summary>
            public Vector3? workTarget;
            /// <summary>Generator version that last moved this anchor (the scene updater moves anchors from older versions).</summary>
            public int movedInVersion = 1;
            public AnchorSpec(string id, string area, Vector3 position, Vector3 facing, Vector3 approach, params Vector3[] via)
            {
                this.id = id; this.area = area; this.position = position; this.facing = facing; this.approach = approach; this.via = via;
            }

            public AnchorSpec Work(Vector3 target, int version = 2)
            {
                workTarget = target;
                movedInVersion = version;
                return this;
            }
        }

        static readonly Vector3 South = new Vector3(0f, 0f, -1f);
        static readonly Vector3 North = new Vector3(0f, 0f, 1f);
        static readonly Vector3 GateInside = new Vector3(-13f, 0f, -5.0f);
        static readonly Vector3 GateStreet = new Vector3(-13f, 0f, -2.4f);

        /// <summary>Where every TownDatabase location is in this scene. Residents face along "facing" on arrival.</summary>
        internal static readonly AnchorSpec[] Anchors =
        {
            new AnchorSpec("player_home", "player_home", new Vector3(-24f, 0f, 5.9f), North, new Vector3(-24f, 0f, 2.2f)),
            new AnchorSpec("rowan_home", "rowan_home", new Vector3(-13.5f, 0f, 6.0f), North, new Vector3(-13.5f, 0f, 2.2f)),
            new AnchorSpec("mabel_home", "mabel_home", new Vector3(-22.3f, 0f, -10f), new Vector3(-1f, 0f, 0f), new Vector3(-22.3f, 0f, -2.4f)),
            new AnchorSpec("otto_home", "otto_home", new Vector3(24.5f, 0f, 6.0f), North, new Vector3(24.5f, 0f, 2.2f)),
            new AnchorSpec("smithy", "smithy", new Vector3(2.6f, 0f, 3.9f), South, new Vector3(2.6f, 0f, 2.2f)),
            new AnchorSpec("smithy_front", "smithy", new Vector3(2.6f, 0f, 3.9f), South, new Vector3(2.6f, 0f, 2.2f)),
            // Work spots: the resident stands so the tool reaches the WorkTarget (see CharacterVisual).
            new AnchorSpec("smithy_anvil", "smithy", new Vector3(0.84f, 0f, 6.55f), South, new Vector3(0.84f, 0f, 2.2f))
                .Work(TownStory.AnvilPosition + new Vector3(0f, TownStory.AnvilFaceTop + 0.028f, 0f)),
            new AnchorSpec("smithy_bench", "smithy", new Vector3(-2.4f, 0f, 6.15f), South, new Vector3(-2.4f, 0f, 2.2f))
                .Work(new Vector3(-2.64f, TownStory.BenchSurface + 0.01f, 5.65f)),
            new AnchorSpec("smithy_woodpile", "smithy", new Vector3(-3.2f, 0f, 5.6f), new Vector3(-0.6f, 0f, 0.8f), new Vector3(-3.2f, 0f, 2.2f)),
            new AnchorSpec("shop", "shop", new Vector3(11.6f, 0f, 4.0f), South, new Vector3(11.6f, 0f, 2.2f)),
            new AnchorSpec("shop_front", "shop", new Vector3(11.6f, 0f, 4.0f), South, new Vector3(11.6f, 0f, 2.2f)),
            new AnchorSpec("shop_counter", "shop", new Vector3(14f, 0f, 6.55f), South, new Vector3(12.1f, 0f, 2.2f), new Vector3(12.1f, 0f, 6.6f))
                .Work(new Vector3(13.76f, TownStory.CounterSurface + 0.022f, 6.05f)),
            new AnchorSpec("garden", "garden", new Vector3(-16.5f, 0f, -6.7f), South, GateStreet, GateInside),
            new AnchorSpec("garden_beds", "garden", new Vector3(-16.5f, 0f, -6.7f), South, GateStreet, GateInside)
                .Work(new Vector3(-16.74f, 0.18f, -7.25f)),
            new AnchorSpec("garden_roses", "garden", new Vector3(-7.76f, 0f, -9.25f), South, GateStreet, GateInside)
                .Work(new Vector3(-8.0f, TownStory.GraftUnionY, -9.72f)),
            new AnchorSpec("garden_bench", "garden", new Vector3(-19.8f, 0f, -12.0f), South, GateStreet, GateInside),
            new AnchorSpec("garden_gate", "garden_gate", new Vector3(-13f, 0f, -3.5f), South, GateStreet),
            new AnchorSpec("square", "square", new Vector3(6f, 0f, -5.8f), South, new Vector3(6f, 0f, -2.4f)),
            new AnchorSpec("square_bench", "square", new Vector3(4.2f, 0f, -5.55f), South, new Vector3(4.2f, 0f, -2.4f)),
            new AnchorSpec("square_bench2", "square", new Vector3(16.5f, 0f, -5.55f), South, new Vector3(16.5f, 0f, -2.4f)),
            new AnchorSpec("square_well", "square", new Vector3(6f, 0f, -5.8f), South, new Vector3(6f, 0f, -2.4f)),
            new AnchorSpec("square_noticeboard", "square", new Vector3(9f, 0f, -3.6f), South, new Vector3(9f, 0f, -2.4f)),
            new AnchorSpec("square_stage", "square", new Vector3(15f, 0f, -8.6f), South, new Vector3(15f, 0f, -2.4f)),
            new AnchorSpec("east_bridge", "bridge", new Vector3(28.6f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(28.6f, 0f, 0f)),
            new AnchorSpec("hay_cart", "hay_cart", new Vector3(-7f, 0f, 7.3f), North, new Vector3(-7f, 0f, 2.2f)) { movedInVersion = 2 },

            // The family story (generator version 3): the market, the memorial garden, the inn, the west edge, Bram's door.
            new AnchorSpec("square_market", "square", new Vector3(11.8f, 0f, -7.6f), South, new Vector3(11.8f, 0f, -2.4f)),
            new AnchorSpec("memorial", "memorial", new Vector3(8.2f, 0f, -12.9f), South, new Vector3(7.4f, 0f, -2.4f), new Vector3(7.4f, 0f, -12.1f)),
            new AnchorSpec("inn_front", "inn_yard", new Vector3(23.6f, 0f, -7.3f), North, new Vector3(23.6f, 0f, -2.6f)),
            new AnchorSpec("inn_rooms", "inn_yard", new Vector3(22.6f, 0f, -7.55f), South, new Vector3(22.6f, 0f, -2.6f)),
            new AnchorSpec("inn_table", "inn_yard", new Vector3(21.0f, 0f, -5.6f), South, new Vector3(21.0f, 0f, -2.6f))
                .Work(TownLife.InnTable + new Vector3(0f, TownLife.InnTableTop + 0.03f, 0.15f), 3),
            new AnchorSpec("inn_counter", "inn_counter", new Vector3(26.3f, 0f, -7.75f), North, new Vector3(27.9f, 0f, -2.6f), new Vector3(27.9f, 0f, -7.75f))
                .Work(TownLife.InnCounter + new Vector3(0f, TownLife.InnCounterTop + 0.03f, -0.1f), 3),
            new AnchorSpec("inn_ladder", "inn_ladder", new Vector3(19.75f, 0f, -10.0f), new Vector3(1f, 0f, 0f), new Vector3(19.0f, 0f, -2.6f), new Vector3(19.0f, 0f, -10.0f))
                .Work(new Vector3(20.45f, 1.3f, -10.0f), 3),
            new AnchorSpec("inn_woodshed", "inn_woodshed", new Vector3(28.7f, 0f, -9.55f), South, new Vector3(27.9f, 0f, -2.6f), new Vector3(27.9f, 0f, -9.55f)),
            new AnchorSpec("wren_cabin", "wren_cabin", new Vector3(-30.9f, 0f, -1.2f), new Vector3(-1f, 0f, 0f), new Vector3(-29.0f, 0f, -1.2f)),
            new AnchorSpec("ranger_post", "ranger_post", new Vector3(-29.0f, 0f, -2.9f), new Vector3(-1f, 0f, 0f), new Vector3(-28.4f, 0f, -1.8f)),
            new AnchorSpec("west_woods", "west_woods", new Vector3(-29.6f, 0f, 10.4f), new Vector3(-1f, 0f, 0f), new Vector3(-30.2f, 0f, 2.4f), new Vector3(-30.2f, 0f, 9.6f)),
            new AnchorSpec("bram_home", "smithy", new Vector3(-2.6f, 0f, 8.0f), North, new Vector3(-0.9f, 0f, 2.2f), new Vector3(-0.9f, 0f, 7.7f)),
            // Expanded open-world & additional residents (generator version 4)
            new AnchorSpec("clara_home", "apothecary", new Vector3(-26.8f, 0f, -9.8f), South, new Vector3(-25.8f, 0f, -2.4f)),
            new AnchorSpec("clara_stall", "apothecary", new Vector3(-25.8f, 0f, -7.8f), South, new Vector3(-25.8f, 0f, -2.4f)),
            new AnchorSpec("theo_home", "carpentry", new Vector3(1.6f, 0f, -17.3f), South, new Vector3(2.8f, 0f, -2.4f), new Vector3(2.8f, 0f, -15.6f)),
            new AnchorSpec("theo_yard", "carpentry", new Vector3(1.6f, 0f, -15.1f), South, new Vector3(2.8f, 0f, -2.4f)),
            new AnchorSpec("west_wilds", "west_wilds", new Vector3(-46f, 0f, 0f), new Vector3(-1f, 0f, 0f), new Vector3(-32f, 0f, 0f)),
            new AnchorSpec("north_ridge", "north_ridge", new Vector3(-38f, 0f, 14f), South, new Vector3(-32f, 0f, 1.5f), new Vector3(-36f, 0f, 10f)),
            new AnchorSpec("east_valley", "east_valley", new Vector3(48f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(36f, 0f, 0f)),
            new AnchorSpec("east_ruins", "east_ruins", new Vector3(74f, 0f, 4f), new Vector3(1f, 0f, 0f), new Vector3(64f, 0f, 2f)),
        };

        /// <summary>Places where two residents can meet (they stand side by side).</summary>
        internal static readonly HashSet<string> SharedAnchors = new HashSet<string>
        {
            "shop", "shop_front", "square", "square_well", "square_bench", "square_bench2", "square_stage", "square_market", "square_noticeboard",
            "memorial", "smithy_front", "garden_gate", "garden_bench", "east_bridge", "inn_front", "inn_table", "inn_ladder", "ranger_post", "west_woods",
            "clara_stall", "theo_yard", "west_wilds", "north_ridge", "east_valley", "east_ruins",
        };

        static GameObject BuildLocations()
        {
            var root = new GameObject("[Locations]");
            foreach (var a in Anchors) CreateAnchor(a, root.transform);
            foreach (var loc in TownDatabase.Locations)
            {
                bool found = false;
                foreach (var a in Anchors) if (a.id == loc.id) found = true;
                if (!found) Debug.LogWarning($"[TownPrototype] Location '{loc.id}' has no anchor in the scene layout.");
            }
            return root;
        }

        /// <summary>Creates Loc_&lt;id&gt; with its Approach waypoints and WorkTarget.</summary>
        internal static LocationAnchor CreateAnchor(AnchorSpec a, Transform parent)
        {
            var go = new GameObject("Loc_" + a.id);
            go.transform.SetParent(parent, false);
            var anchor = go.AddComponent<LocationAnchor>();
            anchor.locationId = a.id;
            anchor.area = a.area;
            anchor.shared = SharedAnchors.Contains(a.id);
            PlaceAnchor(anchor, a);
            return anchor;
        }

        /// <summary>Moves an anchor (and rebuilds its Approach and WorkTarget children) to match the layout table.</summary>
        internal static void PlaceAnchor(LocationAnchor anchor, AnchorSpec a)
        {
            anchor.transform.SetPositionAndRotation(a.position, Quaternion.LookRotation(a.facing));
            var old = anchor.transform.Find("Approach");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var approach = new GameObject("Approach").transform;
            approach.SetParent(anchor.transform, false);
            approach.position = a.approach;
            for (int i = 0; i < a.via.Length; i++)
            {
                var via = new GameObject($"Via_{i + 1}").transform;
                via.SetParent(approach, false);
                via.position = a.via[i];
            }
            anchor.approach = approach;
            EnsureWorkTarget(anchor, a);
        }

        /// <summary>Creates or moves the anchor's WorkTarget child.</summary>
        internal static void EnsureWorkTarget(LocationAnchor anchor, AnchorSpec a)
        {
            var existing = anchor.transform.Find("WorkTarget");
            if (a.workTarget == null)
            {
                if (existing != null) Object.DestroyImmediate(existing.gameObject);
                anchor.workTarget = null;
                return;
            }
            var target = existing != null ? existing : new GameObject("WorkTarget").transform;
            target.SetParent(anchor.transform, false);
            target.SetPositionAndRotation(a.workTarget.Value, anchor.transform.rotation);
            anchor.workTarget = target;
        }

        internal static AnchorSpec AnchorFor(string id)
        {
            foreach (var a in Anchors) if (a.id == id) return a;
            return null;
        }

        static GameObject BuildResidents()
        {
            var root = new GameObject("[Residents]");
            var world = TownDatabase.CreateNewWorld();
            foreach (var pair in ResidentVisuals) CreateResident(root.transform, pair.Key, pair.Value, world);
            BuildResidentDirector(root.transform);
            return root;
        }

        /// <summary>Characters used by each resident (Prefabs/Characters).</summary>
        internal static readonly Dictionary<string, string> ResidentVisuals = new Dictionary<string, string>
        {
            { "rowan", "apprentice" }, { "mabel", "gardener" }, { "otto", "shopkeeper" },
            { "wren", "ranger" }, { "hugo", "innkeeper" }, { "bram", "smith" },
            { "clara", "youngadult" }, { "theo", "youngadult" },
        };

        /// <summary>Models (and sizes) for the people born in the game, by stage of life. See ResidentDirector.</summary>
        internal static readonly (string field, string visual, float scale)[] LifeStageTemplates =
        {
            ("child", "child", 0.74f), ("teen", "teen", 0.88f), ("adult", "youngadult", 1f),
        };

        /// <summary>One resident: talkable, walks its schedule, wears its character prefab, has hand props.</summary>
        internal static NpcAgent CreateResident(Transform parent, string npcId, string visualId, WorldState world)
        {
            var def = TownDatabase.GetNpc(npcId);
            var entry = def != null ? WorldSimulation.Resolve(def, world, world.minute) : null;
            var spot = entry != null ? AnchorFor(entry.location ?? def.homeLocation) : null;

            var npc = new GameObject("NPC_" + (def != null ? def.displayName : npcId));
            npc.transform.SetParent(parent, false);
            if (spot != null)
            {
                var right = Vector3.Cross(Vector3.up, spot.facing).normalized;
                float slot = SharedAnchors.Contains(spot.id) ? (npcId == "rowan" ? -0.65f : npcId == "mabel" ? 0.65f : 0f) : 0f;
                npc.transform.SetPositionAndRotation(spot.position + right * slot, Quaternion.LookRotation(spot.facing));
            }
            return SetUpResident(npc, npcId, visualId, entry != null ? entry.activity : null, 1f);
        }

        static NpcAgent SetUpResident(GameObject npc, string npcId, string visualId, string activity, float scale)
        {
            var interactable = npc.AddComponent<Interactable>();
            interactable.kind = InteractionKind.Talk;
            interactable.targetId = npcId;
            interactable.radius = 2.2f;
            var agent = npc.AddComponent<NpcAgent>();
            agent.npcId = npcId;
            var capsule = npc.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.7f * scale, 0f);
            capsule.height = 1.4f * scale;
            capsule.radius = 0.3f;

            var visual = Kit.Prefab(TownAssets.CharacterPrefab(visualId), npc.transform, "Visual", Vector3.zero, Vector3.zero);
            if (visual != null)
            {
                visual.transform.localScale = Vector3.one * scale;
                var profile = TownDatabase.GetProfile(npcId);
                if (visualId == "youngadult" && profile != null)
                {
                    var tint = visual.GetComponent<AppearanceTint>() ?? visual.AddComponent<AppearanceTint>();
                    tint.Apply(profile.hairColor, profile.outfitColor);
                }
            }
            agent.visualRoot = visual != null ? visual.transform : null;
            EnsureHeldProps(agent, activity);
            return agent;
        }

        /// <summary>
        /// "ResidentDirector" with one inactive template resident per stage of life (child, teenager, grown-up).
        /// People born in the game are copies of these, recoloured with AppearanceTint (see ResidentDirector).
        /// Replaces an existing director (its templates are generated).
        /// </summary>
        internal static ResidentDirector BuildResidentDirector(Transform residentsRoot)
        {
            var old = residentsRoot.Find("ResidentDirector");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("ResidentDirector");
            go.transform.SetParent(residentsRoot, false);
            var director = go.AddComponent<ResidentDirector>();
            foreach (var spec in LifeStageTemplates)
            {
                var template = new GameObject("Template_" + spec.field);
                template.transform.SetParent(go.transform, false);
                var agent = SetUpResident(template, string.Empty, spec.visual, null, spec.scale);
                template.GetComponent<Interactable>().targetId = string.Empty;
                if (agent.visualRoot != null) agent.visualRoot.gameObject.AddComponent<AppearanceTint>();
                template.SetActive(false);
                switch (spec.field)
                {
                    case "child": director.childTemplate = template; break;
                    case "teen": director.teenTemplate = template; break;
                    default: director.adultTemplate = template; break;
                }
            }
            return director;
        }

        /// <summary>
        /// Makes sure a resident has HeldProps (right hand) and HeldPropsL (left hand) with one instance of every prop
        /// prefab, named by prop id. Missing props are added; existing ones are kept (they update with their prefab).
        /// </summary>
        internal static void EnsureHeldProps(NpcAgent agent, string activity)
        {
            agent.heldPropsRoot = EnsurePropRoot(agent.transform, "HeldProps", TownAssets.HeldPropIds, ActivityCatalog.HeldPropFor(activity), agent.visualRoot, "Socket_HandR");
            agent.heldPropsRootL = EnsurePropRoot(agent.transform, "HeldPropsL", TownAssets.LeftPropIds, ActivityCatalog.LeftPropFor(activity), agent.visualRoot, "Socket_HandL");
        }

        static Transform EnsurePropRoot(Transform npc, string name, string[] ids, string shown, Transform visual, string socketName)
        {
            var root = npc.Find(name);
            if (root == null)
            {
                root = new GameObject(name).transform;
                root.SetParent(npc, false);
            }
            foreach (var propId in ids)
            {
                var prop = root.Find(propId);
                if (prop == null)
                {
                    var made = Kit.Prefab(TownAssets.PropPrefab(propId), root, propId, Vector3.zero, Vector3.zero);
                    if (made == null) continue;
                    prop = made.transform;
                }
                prop.gameObject.SetActive(propId == shown);
            }
            var socket = visual != null ? CharacterVisual.FindDeep(visual, socketName) : null;
            if (socket != null) root.SetPositionAndRotation(socket.position, socket.rotation);
            return root;
        }

        static GameObject BuildPlayer()
        {
            var player = new GameObject("Player");
            player.transform.SetPositionAndRotation(PlayerSpawn, Quaternion.Euler(0f, PlayerSpawnYaw, 0f));
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.4f;
            cc.radius = 0.28f;
            cc.center = new Vector3(0f, 0.72f, 0f);
            cc.stepOffset = 0.3f;
            cc.slopeLimit = 50f;
            player.AddComponent<PlayerController>();
            player.AddComponent<PlayerInteractor>();
            player.AddComponent<PlayerCombat>();
            Kit.Prefab(TownAssets.CharacterPrefab("player"), player.transform, "Visual", Vector3.zero, Vector3.zero);
            return player;
        }

        static GameObject BuildCamera()
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.69f, 0.82f, 0.91f);
            go.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var rig = go.AddComponent<GameCameraRig>();
            var player = Object.FindAnyObjectByType<PlayerController>();
            rig.target = player != null ? player.transform : null;
            cam.fieldOfView = rig.thirdPersonFieldOfView;
            Vector3 playerPos = player != null ? player.transform.position : PlayerSpawn;
            float playerYaw = player != null ? player.transform.eulerAngles.y : PlayerSpawnYaw;
            rig.ComputeThirdPersonPose(playerPos, playerYaw, out var pos, out var rot);
            go.transform.SetPositionAndRotation(pos, rot);

            var lighting = Object.FindAnyObjectByType<DayNightLighting>();
            if (lighting != null && lighting.targetCamera == null) lighting.targetCamera = cam;
            return go;
        }

        static GameObject BuildUi()
        {
            var root = new GameObject("[UI]");
            var canvasGo = new GameObject("HUD Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.layer = 5;
            canvasGo.transform.SetParent(root.transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            foreach (var name in UiPrefabs.All)
            {
                var prefab = UiPrefabs.Get(name);
                if (prefab != null) PrefabUtility.InstantiatePrefab(prefab, canvasGo.transform);
            }
            return root;
        }

        static void AddToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var s in scenes) if (s.path == path) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
