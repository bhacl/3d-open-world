using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TownPrototype.EditorTools
{
    /// <summary>
    /// "Town Prototype > Update Existing Town Scene".
    /// Brings a scene made by an earlier build up to date, in place, and is safe to run again and again:
    /// <list type="bullet">
    /// <item>rebuilds the generated character and prop prefabs from Editor/CharacterVisuals.json (asset GUIDs are kept,
    /// so every Visual and held-prop instance in the scene updates in place); prefabs you replaced with your own
    /// models are never touched;</item>
    /// <item>gives each resident the new hand-prop slots (HeldProps, HeldPropsL) without removing anything;</item>
    /// <item>rebuilds the generated work furniture (anvil, workbench, shop counter) and the [Story] section, moves the
    /// work spots that changed and adds work targets;</item>
    /// <item>adds the new HUD prefabs (UI_NameTags, UI_MorningReport) to your HUD canvas if they aren't there. Existing
    /// HUD objects, their layout and the UI prefabs themselves are left exactly as they are.</item>
    /// </list>
    /// </summary>
    public static class TownSceneUpdater
    {
        public static void UpdateScene() => UpdateSceneInternal(interactive: true);

        /// <summary>Non-interactive scene upgrade entry point (safe for automated tools / MCP).</summary>
        public static string UpdateSceneSilent() => UpdateSceneInternal(interactive: false);

        static string UpdateSceneInternal(bool interactive)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (interactive) EditorUtility.DisplayDialog("Town Prototype", "Stop Play Mode before updating the scene.", "OK");
                return "Stopped: Play Mode is active.";
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TownAssets.ScenePath) == null)
            {
                if (interactive && EditorUtility.DisplayDialog("Town Prototype", $"There is no scene at {TownAssets.ScenePath} yet. Generate it now?", "Generate", "Cancel"))
                    TownSceneBuilder.Generate();
                return "Scene not found.";
            }
            var active = SceneManager.GetActiveScene();
            if (active.path != TownAssets.ScenePath)
            {
                if (interactive && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "Cancelled.";
                EditorSceneManager.OpenScene(TownAssets.ScenePath, OpenSceneMode.Single);
            }
            var scene = SceneManager.GetActiveScene();

            var report = new StringBuilder();
            try
            {
                TownAssets.ClearCaches();
                TownAssets.EnsureFolders();

                if (interactive) EditorUtility.DisplayProgressBar("Town Prototype", "Rebuilding character and prop prefabs...", 0.1f);
                UpdateVisualPrefabs(report);

                if (interactive) EditorUtility.DisplayProgressBar("Town Prototype", "Updating the scene...", 0.5f);
                var day1 = TownDatabase.CreateNewWorld();
                UpdateSystems(scene, report);
                UpdateEnvironment(scene, day1, report);
                UpdateStory(scene, day1, report);
                UpdateLife(scene, day1, report);
                UpdateOpenWorld(scene, day1, report);
                UpdateLocations(scene, report);
                UpdateResidents(scene, day1, report);
                UpdatePlayer(scene, report);
                UpdateHud(scene, report);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                if (interactive) EditorUtility.ClearProgressBar();
            }

            report.AppendLine();
            report.AppendLine("Press Play! Home screen includes ZH/EN toggle and AI Settings; M summons mount, I opens bag.");
            string text = report.ToString();
            Debug.Log("[TownPrototype] Scene updated.\n" + text);
            if (interactive) EditorUtility.DisplayDialog("Town Prototype: scene updated", text, "OK");
            return text;
        }

        // ------------------------------------------------------------------ prefabs

        static void UpdateVisualPrefabs(StringBuilder report)
        {
            var rebuilt = new List<string>();
            var kept = new List<string>();
            foreach (var id in TownAssets.CharacterIds)
            {
                string path = TownAssets.CharacterPrefabPath(id);
                if (TownAssets.IsGeneratedOrMissing(path)) { TownAssets.CharacterPrefab(id, true); rebuilt.Add(System.IO.Path.GetFileNameWithoutExtension(path)); }
                else kept.Add(System.IO.Path.GetFileNameWithoutExtension(path));
            }
            var propIds = new HashSet<string>(TownAssets.HeldPropIds);
            propIds.UnionWith(TownAssets.LeftPropIds);
            int props = 0;
            foreach (var id in propIds)
            {
                string path = TownAssets.PropPrefabPath(id);
                if (TownAssets.IsGeneratedOrMissing(path)) { TownAssets.PropPrefab(id, true); props++; }
                else kept.Add(System.IO.Path.GetFileNameWithoutExtension(path));
            }
            foreach (var ui in UiPrefabs.AddedInV2) UiPrefabs.Get(ui); // only created if missing
            report.AppendLine($"Character prefabs rebuilt: {string.Join(", ", rebuilt)}");
            report.AppendLine($"Prop prefabs rebuilt: {props}");
            if (kept.Count > 0) report.AppendLine($"Kept (your own models): {string.Join(", ", kept)}");
        }

        // ------------------------------------------------------------------ scene sections

        static TownPrototypeGeneratedMarker Section(Scene scene, string key)
        {
            var root = TownSceneBuilder.FindSection(scene, key);
            return root != null ? root.GetComponent<TownPrototypeGeneratedMarker>() : null;
        }

        static TownPrototypeGeneratedMarker AddSection(string key)
        {
            var root = TownSceneBuilder.BuildSection(key);
            if (root == null) return null;
            var marker = root.AddComponent<TownPrototypeGeneratedMarker>();
            marker.sectionKey = key;
            marker.generatorVersion = TownSceneBuilder.GeneratorVersion;
            return marker;
        }

        static void UpdateSystems(Scene scene, StringBuilder report)
        {
            var systems = Section(scene, "Systems");
            if (systems == null) { AddSection("Systems"); report.AppendLine("[Systems] was missing: built."); return; }
            var gm = systems.GetComponentInChildren<GameManager>(true);
            if (gm != null && gm.GetComponent<ReviewCapture>() == null)
            {
                gm.gameObject.AddComponent<ReviewCapture>();
                report.AppendLine("[Systems] added ReviewCapture (F12).");
            }
            systems.generatorVersion = TownSceneBuilder.GeneratorVersion;
        }

        static void UpdateEnvironment(Scene scene, WorldState day1, StringBuilder report)
        {
            var env = Section(scene, "Environment");
            if (env == null) { AddSection("Environment"); report.AppendLine("[Environment] was missing: built."); return; }

            var smithy = CharacterVisual.FindDeep(env.transform, "Smithy");
            var anvil = smithy != null ? smithy.Find("Anvil") : null;
            if (anvil != null) TownStory.BuildAnvil(anvil, day1);
            var bench = smithy != null ? smithy.Find("Workbench") : null;
            if (bench != null) TownStory.BuildWorkbench(bench);
            var shop = CharacterVisual.FindDeep(env.transform, "Shop_GeneralGoods");
            var counter = shop != null ? shop.Find("Counter") : null;
            if (counter != null) TownStory.BuildCounter(counter);

            int from = env.generatorVersion;
            if (from < 2)
            {
                // One-off changes from the first build.
                if (smithy != null) TownStory.LowerBenchProps(smithy);
                var oldStems = CharacterVisual.FindDeep(env.transform, "GraftedStems_InProgress");
                if (oldStems != null) Object.DestroyImmediate(oldStems.gameObject);
                report.AppendLine("[Environment] anvil, workbench and counter resized for the residents; bench props lowered; old graft stems replaced by [Story].");
            }
            if (from < 3)
            {
                // The inn stands where two trees were.
                int removed = 0;
                foreach (var tree in env.GetComponentsInChildren<Transform>(true))
                {
                    if (tree == null || tree.name != "Tree") continue;
                    foreach (var p in TownLife.RemovedTrees)
                    {
                        var d = tree.position - p;
                        d.y = 0f;
                        if (d.magnitude < 0.6f) { Object.DestroyImmediate(tree.gameObject); removed++; break; }
                    }
                }
                report.AppendLine($"[Environment] {removed} trees cleared for the inn.");
            }
            if (from < 4)
            {
                // Open the town boundaries for open-world exploration (West Wilds & East Valley).
                var oldEdges = CharacterVisual.FindDeep(env.transform, "MapEdges");
                if (oldEdges != null) Object.DestroyImmediate(oldEdges.gameObject);

                // Open the center gap of the West Hedge (z ~ 0) for walking/riding into the West Wilds.
                foreach (var child in env.GetComponentsInChildren<Transform>(true))
                {
                    if (child != null && child.name == "WestHedge" && Mathf.Abs(child.position.z) < 1.5f)
                    {
                        Object.DestroyImmediate(child.gameObject);
                        break;
                    }
                }

                // Make the old EastBridge barrier/sign/inspect hide automatically when east_bridge_repaired is set.
                var eastBridge = CharacterVisual.FindDeep(env.transform, "EastBridge");
                if (eastBridge != null && eastBridge.Find("EastBridge_BrokenBarrier") == null)
                {
                    var vis = Kit.Visibility(eastBridge, "EastBridge_BrokenBarrier", "!flag:east_bridge_repaired", Vector3.zero);
                    var moveNames = new HashSet<string> { "FallenPlank", "BarrierPost", "BarrierBar", "ClosedSign", "ClosedSignMark", "InspectBridge" };
                    var toMove = new List<Transform>();
                    for (int i = 0; i < eastBridge.childCount; i++)
                    {
                        var ch = eastBridge.GetChild(i);
                        if (moveNames.Contains(ch.name)) toMove.Add(ch);
                    }
                    foreach (var ch in toMove)
                    {
                        if (ch.name == "InspectBridge") Object.DestroyImmediate(ch.gameObject);
                        else ch.SetParent(vis.transform, true);
                    }
                    Kit.ApplyInitial(vis, day1);
                }
                report.AppendLine("[Environment] opened West Hedge passage, removed tight MapEdges box, and converted East Bridge barrier to dynamic main-quest visibility.");
            }
            if (from >= 2) report.AppendLine("[Environment] anvil, workbench and counter rebuilt.");
            env.generatorVersion = TownSceneBuilder.GeneratorVersion;
        }

        static void UpdateOpenWorld(Scene scene, WorldState day1, StringBuilder report)
        {
            var openWorld = Section(scene, "OpenWorld");
            if (openWorld == null)
            {
                AddSection("OpenWorld");
                report.AppendLine("[OpenWorld] added: Cottage workbench, 6 farm plots, pony mount, Clara & Theo workshops, dynamic East Bridge deck, West Wilds & East Valley exploration zones with gathering nodes and monsters.");
                return;
            }
            TownStory.ClearChildren(openWorld.transform);
            var fresh = TownOpenWorld.Build(day1);
            while (fresh.transform.childCount > 0) fresh.transform.GetChild(0).SetParent(openWorld.transform, true);
            Object.DestroyImmediate(fresh);
            openWorld.generatorVersion = TownSceneBuilder.GeneratorVersion;
            report.AppendLine("[OpenWorld] rebuilt.");
        }

        static void UpdatePlayer(Scene scene, StringBuilder report)
        {
            var player = Object.FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (player != null && player.GetComponent<PlayerCombat>() == null)
            {
                player.gameObject.AddComponent<PlayerCombat>();
                EditorUtility.SetDirty(player.gameObject);
                report.AppendLine("[Player] added PlayerCombat.");
            }
        }

        static void UpdateLife(Scene scene, WorldState day1, StringBuilder report)
        {
            var life = Section(scene, "Life");
            if (life == null)
            {
                AddSection("Life");
                report.AppendLine("[Life] added: the Antler & Hearth inn, Wren's cabin and the west trail, market stalls, the memorial garden, and the props that change as lives move on.");
                return;
            }
            // Everything under [Life] is generated: replace its contents, keep the root.
            TownStory.ClearChildren(life.transform);
            var fresh = TownLife.Build(day1);
            while (fresh.transform.childCount > 0) fresh.transform.GetChild(0).SetParent(life.transform, true);
            Object.DestroyImmediate(fresh);
            life.generatorVersion = TownSceneBuilder.GeneratorVersion;
            report.AppendLine("[Life] rebuilt.");
        }

        static void UpdateStory(Scene scene, WorldState day1, StringBuilder report)
        {
            var story = Section(scene, "Story");
            if (story == null)
            {
                AddSection("Story");
                report.AppendLine("[Story] added (rose-bed stages, raffia on the hay cart, Otto's ledger, roses / wool sample on the counter).");
                return;
            }
            // Everything under [Story] is generated: replace its contents, keep the root.
            TownStory.ClearChildren(story.transform);
            var fresh = TownStory.BuildStorySection(day1);
            while (fresh.transform.childCount > 0) fresh.transform.GetChild(0).SetParent(story.transform, true);
            Object.DestroyImmediate(fresh);
            story.generatorVersion = TownSceneBuilder.GeneratorVersion;
            report.AppendLine("[Story] rebuilt.");
        }

        static void UpdateLocations(Scene scene, StringBuilder report)
        {
            var locations = Section(scene, "Locations");
            if (locations == null) { AddSection("Locations"); report.AppendLine("[Locations] was missing: built."); return; }
            var byId = new Dictionary<string, LocationAnchor>();
            foreach (var a in locations.GetComponentsInChildren<LocationAnchor>(true)) byId[a.locationId] = a;

            int added = 0, moved = 0, targets = 0;
            foreach (var spec in TownSceneBuilder.Anchors)
            {
                if (byId.TryGetValue(spec.id, out var existing))
                {
                    // More places are shared now that more people live in town.
                    existing.shared = TownSceneBuilder.SharedAnchors.Contains(spec.id);
                    EditorUtility.SetDirty(existing);
                }
                if (!byId.TryGetValue(spec.id, out var anchor))
                {
                    TownSceneBuilder.CreateAnchor(spec, locations.transform);
                    added++;
                }
                else if (spec.movedInVersion > locations.generatorVersion)
                {
                    TownSceneBuilder.PlaceAnchor(anchor, spec);
                    moved++;
                }
                else if (spec.workTarget != null && anchor.transform.Find("WorkTarget") == null)
                {
                    TownSceneBuilder.EnsureWorkTarget(anchor, spec);
                    targets++;
                }
            }
            locations.generatorVersion = TownSceneBuilder.GeneratorVersion;
            report.AppendLine($"[Locations] {added} added, {moved} work spots moved, {targets} work targets added (anchors you moved yourself are kept).");
        }

        static void UpdateResidents(Scene scene, WorldState day1, StringBuilder report)
        {
            var residents = Section(scene, "Residents");
            if (residents == null) { AddSection("Residents"); report.AppendLine("[Residents] was missing: built."); return; }

            var lines = new List<string>();
            foreach (var pair in TownSceneBuilder.ResidentVisuals)
            {
                NpcAgent agent = null;
                foreach (var a in residents.GetComponentsInChildren<NpcAgent>(true)) if (a.npcId == pair.Key) agent = a;
                if (agent == null)
                {
                    // New residents (Wren, Hugo, Master Bram).
                    TownSceneBuilder.CreateResident(residents.transform, pair.Key, pair.Value, day1);
                    lines.Add($"{TownDatabase.NpcName(pair.Key)}: added");
                    continue;
                }

                if (agent.visualRoot == null) agent.visualRoot = agent.transform.Find("Visual");
                string expected = TownAssets.CharacterPrefabPath(pair.Value);
                string status;
                if (agent.visualRoot == null)
                {
                    var made = Kit.Prefab(TownAssets.CharacterPrefab(pair.Value), agent.transform, "Visual", Vector3.zero, Vector3.zero);
                    agent.visualRoot = made != null ? made.transform : null;
                    status = "visual added";
                }
                else
                {
                    var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(agent.visualRoot.gameObject);
                    string sourcePath = source != null ? AssetDatabase.GetAssetPath(source) : null;
                    status = sourcePath == expected
                        ? (TownAssets.IsGeneratedOrMissing(expected) ? "visual updated in place" : "your model kept")
                        : "your model kept";
                }

                var def = TownDatabase.GetNpc(agent.npcId);
                var entry = def != null ? WorldSimulation.Resolve(def, day1, day1.minute) : null;
                TownSceneBuilder.EnsureHeldProps(agent, entry != null ? entry.activity : null);
                EditorUtility.SetDirty(agent);
                lines.Add($"{def?.displayName ?? pair.Key}: {status}, hand props checked");
            }
            TownSceneBuilder.BuildResidentDirector(residents.transform);
            lines.Add("ResidentDirector (child, teen and grown-up templates for people born in the game) rebuilt");
            residents.generatorVersion = TownSceneBuilder.GeneratorVersion;
            report.AppendLine("[Residents] " + string.Join("; ", lines));
        }

        static void UpdateHud(Scene scene, StringBuilder report)
        {
            var ui = Section(scene, "UI");
            if (ui == null) { AddSection("UI"); report.AppendLine("[UI] was missing: built."); return; }
            var canvas = ui.GetComponentInChildren<Canvas>(true);
            if (canvas == null) { report.AppendLine("[UI] no HUD canvas found: nothing added."); return; }

            var added = new List<string>();
            if (Object.FindAnyObjectByType<NameTagsView>(FindObjectsInactive.Include) == null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(UiPrefabs.Get(UiPrefabs.NameTags), canvas.transform);
                go.transform.SetAsFirstSibling(); // under every other HUD element
                added.Add(UiPrefabs.NameTags);
            }
            if (Object.FindAnyObjectByType<MorningReportView>(FindObjectsInactive.Include) == null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(UiPrefabs.Get(UiPrefabs.MorningReport), canvas.transform);
                var toast = Object.FindAnyObjectByType<ToastView>(FindObjectsInactive.Include);
                if (toast != null && toast.transform.parent == canvas.transform) go.transform.SetSiblingIndex(toast.transform.GetSiblingIndex());
                added.Add(UiPrefabs.MorningReport);
            }
            report.AppendLine(added.Count > 0 ? $"[UI] added {string.Join(", ", added)} to {canvas.name}; nothing else changed." : "[UI] unchanged.");
        }
    }
}
