using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TownPrototype.EditorTools
{
    /// <summary>The "Town Prototype" menu in the Unity menu bar.</summary>
    public static class TownPrototypeMenu
    {
        const string Menu = "Town Prototype/";

        [MenuItem(Menu + "Generate Playable Scene", false, 0)]
        static void Generate() => TownSceneBuilder.Generate();

        [MenuItem(Menu + "Update Existing Town Scene", false, 1)]
        static void UpdateScene() => TownSceneUpdater.UpdateScene();

        [MenuItem(Menu + "Open Playable Scene", false, 2)]
        static void OpenScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TownAssets.ScenePath) == null)
            {
                EditorUtility.DisplayDialog("Town Prototype", "The scene doesn't exist yet. Run Town Prototype > Generate Playable Scene first.", "OK");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(TownAssets.ScenePath, OpenSceneMode.Single);
        }

        [MenuItem(Menu + "Capture Apprentice Sample (Gameplay Camera)", false, 20)]
        static void CaptureSample() => SampleShot.CaptureApprenticeSample();

        [MenuItem(Menu + "Validate Dialogue Templates", false, 40)]
        static void ValidateTemplates()
        {
            var errors = DialogueTemplateSet.LoadFromResources().ValidateAll();
            if (errors.Count == 0)
            {
                Debug.Log("[TownPrototype] All dialogue templates are valid.");
                EditorUtility.DisplayDialog("Town Prototype", "All dialogue templates are valid.", "OK");
                return;
            }
            foreach (var e in errors) Debug.LogError("[TownPrototype] " + e);
            EditorUtility.DisplayDialog("Town Prototype", $"{errors.Count} problem(s) found. See the Console.", "OK");
        }

        [MenuItem(Menu + "Life Simulation Report (two years, no scene)", false, 41)]
        static void LifeReport()
        {
            const int days = 760;
            var session = GameSession.CreateDefault();
            var lines = new List<string>();
            try
            {
                session.StartNewGameAsync().GetAwaiter().GetResult();
                for (int done = 0; done < days; done += 20)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("Town Prototype", $"Living through Day {session.World.day}...", (float)done / days)) break;
                    session.FastForwardDays(System.Math.Min(20, days - done));
                }
                var w = session.World;
                lines.Add($"Life simulation report: Day 1 to Day {w.day} ({GameCalendar.LongLabel(w.day)}), seed {w.seed}.");
                lines.Add(string.Empty);
                lines.Add("WHO'S WHO");
                foreach (var l in QuestLogFormatter.BuildTownBook(w, 0)) lines.Add("  " + StripTags(l));
                lines.Add(string.Empty);
                lines.Add("MILESTONES");
                foreach (var l in LifeSimulation.Chronicle(w, 1, true)) lines.Add("  " + StripTags(l));
                lines.Add(string.Empty);
                lines.Add("REQUESTS THE TOWN RAISED");
                foreach (var q in w.quests) lines.Add($"  Day {q.createdDay}: {StripTags(TextTokens.Render(q.title, w))} -> {q.state} {q.outcome}");
                if (session.RejectionLog.Count > 0)
                {
                    lines.Add(string.Empty);
                    lines.Add("REJECTED SUGGESTIONS");
                    foreach (var r in session.RejectionLog) lines.Add("  " + r);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                // The report world's children were registered as residents; put the registry back to a fresh world.
                TownDatabase.CreateNewWorld();
            }
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "TownPrototype_LifeReport.txt"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllLines(path, lines);
            Debug.Log("[TownPrototype] " + string.Join("\n", lines));
            if (EditorUtility.DisplayDialog("Town Prototype", $"Simulated {days} days without a scene. The report (who's who, every milestone, every request) is in the Console and at\n{path}", "Show file", "OK"))
                EditorUtility.RevealInFinder(path);
        }

        static string StripTags(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? string.Empty, "<.*?>", string.Empty);

        [MenuItem(Menu + "Rebuild UI Prefabs (overwrites layout edits)", false, 60)]
        static void RebuildUi()
        {
            if (!EditorUtility.DisplayDialog("Rebuild UI prefabs?",
                    "This replaces the prefabs in " + TownAssets.UiPrefabsFolder + " with fresh defaults. Any position, font size or spacing changes you made to them will be lost.",
                    "Rebuild", "Cancel")) return;
            TownAssets.EnsureFolders();
            foreach (var ui in UiPrefabs.All) UiPrefabs.Get(ui, true);
            AssetDatabase.SaveAssets();
        }

        [MenuItem(Menu + "Rebuild Character and Prop Prefabs", false, 61)]
        static void RebuildVisuals()
        {
            if (!EditorUtility.DisplayDialog("Rebuild visual prefabs?",
                    "This rebuilds the generated Visual_* and Prop_* prefabs from Editor/CharacterVisuals.json and TownAssets.cs. Instances in your scenes update in place. Prefabs you've replaced with your own models are skipped.",
                    "Rebuild", "Cancel")) return;
            TownAssets.ClearCaches();
            TownAssets.EnsureFolders();
            foreach (var id in TownAssets.CharacterIds) TownAssets.CharacterPrefab(id, true);
            foreach (var id in TownAssets.HeldPropIds) TownAssets.PropPrefab(id, true);
            foreach (var id in TownAssets.LeftPropIds) TownAssets.PropPrefab(id, true);
            AssetDatabase.SaveAssets();
        }

        [MenuItem(Menu + "Save Files/Reveal Save Folder", false, 80)]
        static void RevealSaves()
        {
            string dir = Path.GetDirectoryName(SaveSystem.SlotPath(1));
            Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(dir);
        }

        [MenuItem(Menu + "Save Files/Delete Save Slot 1", false, 81)]
        static void DeleteSave()
        {
            string path = SaveSystem.SlotPath(1);
            if (!File.Exists(path)) { EditorUtility.DisplayDialog("Town Prototype", "There is no save in slot 1.", "OK"); return; }
            if (EditorUtility.DisplayDialog("Delete save?", path, "Delete", "Cancel")) File.Delete(path);
        }
    }

    /// <summary>Renders the blacksmith's apprentice outside the workshop through the real gameplay camera rig.</summary>
    public static class SampleShot
    {
        public static void CaptureApprenticeSample()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Town Prototype", "Stop Play Mode first.", "OK");
                return;
            }
            if (SceneManager.GetActiveScene().path != TownAssets.ScenePath)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TownAssets.ScenePath) == null)
                {
                    EditorUtility.DisplayDialog("Town Prototype", "Run Town Prototype > Generate Playable Scene first.", "OK");
                    return;
                }
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(TownAssets.ScenePath, OpenSceneMode.Single);
            }

            var rig = Object.FindAnyObjectByType<GameCameraRig>();
            var cam = rig != null ? rig.GetComponent<Camera>() : null;
            if (cam == null)
            {
                EditorUtility.DisplayDialog("Town Prototype", "No GameCameraRig camera in the scene.", "OK");
                return;
            }

            LocationAnchor front = null;
            foreach (var a in Object.FindObjectsByType<LocationAnchor>(FindObjectsSortMode.None))
                if (a.locationId == "smithy_front") front = a;
            NpcAgent rowan = null;
            foreach (var n in Object.FindObjectsByType<NpcAgent>(FindObjectsSortMode.None))
                if (n.npcId == "rowan") rowan = n;
            var player = Object.FindAnyObjectByType<PlayerController>();
            if (front == null || rowan == null || player == null)
            {
                EditorUtility.DisplayDialog("Town Prototype", "Couldn't find Rowan, the player or the smithy_front location in the scene.", "OK");
                return;
            }

            var camPos = cam.transform.position;
            var camRot = cam.transform.rotation;
            float fov = cam.fieldOfView;
            var rowanPos = rowan.transform.position;
            var rowanRot = rowan.transform.rotation;
            var playerRot = player.transform.rotation;
            string folder = TownAssets.SamplesFolder;
            TownAssets.EnsureFolder(folder);
            var cutaway = new List<Renderer>();
            try
            {
                rowan.transform.SetPositionAndRotation(front.transform.position, front.transform.rotation);
                var lighting = Object.FindAnyObjectByType<DayNightLighting>();
                if (lighting != null) lighting.Apply(GameClock.DayStartMinute);

                // 3D view: exactly where the game starts, the player looking at Rowan outside the workshop.
                Vector3 toRowan = front.transform.position - player.transform.position;
                toRowan.y = 0f;
                float yawToRowan = Quaternion.LookRotation(toRowan).eulerAngles.y;
                player.transform.rotation = Quaternion.Euler(0f, yawToRowan, 0f);
                rig.ComputeThirdPersonPose(player.transform.position, yawToRowan, out var tpPos, out var tpRot);
                Render(cam, tpPos, tpRot, rig.thirdPersonFieldOfView, $"{folder}/ApprenticeSample_3DView.png");

                // Top-down view (V in game), with the canopy cut away as RoofFader does in play mode.
                foreach (var fader in Object.FindObjectsByType<RoofFader>(FindObjectsSortMode.None))
                {
                    Vector3 d = fader.transform.position - front.transform.position;
                    d.y = 0f;
                    if (d.magnitude > fader.radius) continue;
                    foreach (var r in fader.renderers)
                        if (r != null && r.shadowCastingMode == ShadowCastingMode.On) { r.shadowCastingMode = ShadowCastingMode.ShadowsOnly; cutaway.Add(r); }
                }
                GameCameraRig.ComputePose(front.transform.position + rig.focusOffset, 0f, rig.pitch, rig.distance, out var tdPos, out var tdRot);
                Render(cam, tdPos, tdRot, rig.fieldOfView, $"{folder}/ApprenticeSample_TopDown.png");
            }
            finally
            {
                cam.transform.SetPositionAndRotation(camPos, camRot);
                cam.fieldOfView = fov;
                rowan.transform.SetPositionAndRotation(rowanPos, rowanRot);
                player.transform.rotation = playerRot;
                foreach (var r in cutaway) r.shadowCastingMode = ShadowCastingMode.On;
            }
            AssetDatabase.Refresh();
            var asset = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/ApprenticeSample_3DView.png");
            if (asset != null) EditorGUIUtility.PingObject(asset);
            EditorUtility.DisplayDialog("Town Prototype", $"Saved two 1920x1080 frames from the gameplay camera (3D view and top-down) to {folder}.", "OK");
        }

        static void Render(Camera cam, Vector3 position, Quaternion rotation, float fieldOfView, string assetPath)
        {
            const int width = 1920, height = 1080;
            cam.transform.SetPositionAndRotation(position, rotation);
            cam.fieldOfView = fieldOfView;

            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previousTarget = cam.targetTexture;
            var previousActive = RenderTexture.active;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(tex);
            }
        }
    }
}
