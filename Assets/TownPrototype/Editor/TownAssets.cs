using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TownPrototype.EditorTools
{
    /// <summary>Paths, generated meshes/materials, and the replaceable visual prefabs (characters and props).</summary>
    public static class TownAssets
    {
        public const string Root = "Assets/TownPrototype";
        public const string GeneratedFolder = Root + "/Generated";
        public const string MaterialsFolder = GeneratedFolder + "/Materials";
        public const string MeshesFolder = GeneratedFolder + "/Meshes";
        public const string PrefabsFolder = Root + "/Prefabs";
        public const string UiPrefabsFolder = PrefabsFolder + "/UI";
        public const string CharacterPrefabsFolder = PrefabsFolder + "/Characters";
        public const string PropPrefabsFolder = PrefabsFolder + "/Props";
        public const string ScenesFolder = Root + "/Scenes";
        public const string ScenePath = ScenesFolder + "/TownPrototype.unity";
        public const string SamplesFolder = Root + "/Samples";
        public const string CharacterSpecPath = Root + "/Editor/CharacterVisuals.json";

        /// <summary>Right-hand props (children of each resident's HeldProps). Names match ActivityCatalog.HeldPropFor.</summary>
        public static readonly string[] HeldPropIds = { "hammer", "broom", "hoe", "watering_can", "book", "trowel", "paper", "file", "shears", "quill", "roses", "wool" };
        /// <summary>Left-hand props (children of HeldPropsL). Names match ActivityCatalog.LeftPropFor.</summary>
        public static readonly string[] LeftPropIds = { "tongs", "raffia", "wool" };
        public static readonly string[] CharacterIds = { "apprentice", "gardener", "shopkeeper", "player", "ranger", "innkeeper", "smith", "child", "teen", "youngadult" };

        /// <summary>Bump when the generated character/prop/material art style changes, so the scene updater rebuilds them in place.</summary>
        public const int VisualVersion = 4;

        static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();
        static bool forceRefreshArt;

        public static void ClearCaches()
        {
            MeshCache.Clear();
            MaterialCache.Clear();
        }

        /// <summary>
        /// Rebuilds all generated unit meshes (smooth rounded chibi geometry) and updates all palette materials
        /// in-place (preserving GUIDs!) to use the vibrant ChibiToon shader and storybook colors.
        /// </summary>
        public static void RebuildAllStylizedArt()
        {
            ClearCaches();
            forceRefreshArt = true;
            try
            {
                foreach (var shape in new[] { "box", "sphere", "sphere_low", "cylinder", "cylinder12", "cylinder6", "cone", "prism", "ring", "dome" })
                    Shape(shape);
                Pal.TouchAll();
                // Upgrade any existing character/runtime M_Char_* materials to ChibiToon in place
                var toon = Shader.Find("TownPrototype/ChibiToon");
                if (toon != null)
                {
                    foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { MaterialsFolder }))
                    {
                        string path = AssetDatabase.GUIDToAssetPath(guid);
                        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (mat == null || mat.shader == toon) continue;
                        Color col = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : (mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white);
                        float sm = mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness") : 0.18f;
                        float met = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
                        bool hasEm = mat.IsKeywordEnabled("_EMISSION") && mat.HasProperty("_EmissionColor");
                        Color em = hasEm ? mat.GetColor("_EmissionColor") : Color.black;
                        mat.shader = toon;
                        ApplyMaterialProps(mat, col, sm, met, hasEm ? em : (Color?)null);
                        EditorUtility.SetDirty(mat);
                    }
                }
            }
            finally
            {
                forceRefreshArt = false;
            }
            AssetDatabase.SaveAssets();
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static void EnsureFolders()
        {
            EnsureFolder(MaterialsFolder);
            EnsureFolder(MeshesFolder);
            EnsureFolder(UiPrefabsFolder);
            EnsureFolder(CharacterPrefabsFolder);
            EnsureFolder(PropPrefabsFolder);
            EnsureFolder(ScenesFolder);
        }

        // ------------------------------------------------------------------ meshes

        public static Mesh Shape(string shape)
        {
            switch (shape)
            {
                case "box": return GetMesh("LP_Box", LowPolyMesh.Box);
                case "sphere": return GetMesh("LP_Sphere", () => LowPolyMesh.Sphere(2, "LP_Sphere"));
                case "sphere_low": return GetMesh("LP_SphereLow", () => LowPolyMesh.Sphere(1, "LP_SphereLow"));
                case "cylinder": return GetMesh("LP_Cylinder8", () => LowPolyMesh.Cylinder(8, "LP_Cylinder8"));
                case "cylinder12": return GetMesh("LP_Cylinder12", () => LowPolyMesh.Cylinder(12, "LP_Cylinder12"));
                case "cylinder6": return GetMesh("LP_Cylinder6", () => LowPolyMesh.Cylinder(6, "LP_Cylinder6"));
                case "cone": return GetMesh("LP_Cone8", () => LowPolyMesh.Cone(8, "LP_Cone8"));
                case "prism": return GetMesh("LP_Prism", LowPolyMesh.Prism);
                case "ring": return GetMesh("LP_Ring", () => LowPolyMesh.Torus(16, 6, "LP_Ring"));
                case "dome": return GetMesh("LP_Dome", () => LowPolyMesh.Dome(12, 3, "LP_Dome"));
                default:
                    Debug.LogWarning($"[TownPrototype] Unknown shape '{shape}', using box.");
                    return GetMesh("LP_Box", LowPolyMesh.Box);
            }
        }

        public static Mesh GetMesh(string name, Func<Mesh> build)
        {
            if (!forceRefreshArt && MeshCache.TryGetValue(name, out var cached) && cached != null) return cached;
            string path = $"{MeshesFolder}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = build();
                mesh.name = name;
                AssetDatabase.CreateAsset(mesh, path);
            }
            else if (forceRefreshArt)
            {
                var fresh = build();
                mesh.Clear();
                mesh.indexFormat = fresh.indexFormat;
                mesh.vertices = fresh.vertices;
                mesh.normals = fresh.normals;
                mesh.triangles = fresh.triangles;
                mesh.RecalculateBounds();
                UnityEngine.Object.DestroyImmediate(fresh);
                EditorUtility.SetDirty(mesh);
            }
            MeshCache[name] = mesh;
            return mesh;
        }

        /// <summary>Saves a one-off generated mesh (e.g. cobblestones), replacing nothing that already exists.</summary>
        public static Mesh GetOrCreateMesh(string name, Func<Mesh> build) => GetMesh(name, build);

        // ------------------------------------------------------------------ materials

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        }

        public static Material Mat(string name, string hex, float smoothness = 0.22f, float metallic = 0f, string emissionHex = null, float emissionIntensity = 1f)
        {
            if (!forceRefreshArt && MaterialCache.TryGetValue(name, out var cached) && cached != null) return cached;
            string path = $"{MaterialsFolder}/M_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("TownPrototype/ChibiToon") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var color = Hex(hex);
            Color? emColor = !string.IsNullOrEmpty(emissionHex) ? Hex(emissionHex) * emissionIntensity : (Color?)null;

            if (mat == null)
            {
                mat = new Material(shader) { name = "M_" + name };
                ApplyMaterialProps(mat, color, smoothness, metallic, emColor);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (forceRefreshArt)
            {
                if (shader != null && mat.shader != shader) mat.shader = shader;
                ApplyMaterialProps(mat, color, smoothness, metallic, emColor);
                EditorUtility.SetDirty(mat);
            }
            MaterialCache[name] = mat;
            return mat;
        }

        static void ApplyMaterialProps(Material mat, Color color, float smoothness, float metallic, Color? emission)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_ShadowTint")) mat.SetColor("_ShadowTint", new Color(0.75f, 0.72f, 0.90f, 1f));
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(1.0f, 0.98f, 0.90f, 1f));
            if (mat.HasProperty("_RimStrength")) mat.SetFloat("_RimStrength", smoothness > 0.5f ? 0.38f : 0.26f);
            if (mat.HasProperty("_CelSoftness")) mat.SetFloat("_CelSoftness", 0.24f);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            }
            mat.enableInstancing = true;
        }

        public static Material ColorMat(string hex) => Mat("Char_" + hex.TrimStart('#').ToUpperInvariant(), hex);

        // ------------------------------------------------------------------ character visuals (from CharacterVisuals.json)

        [Serializable] public class RigSpec { public string name; public string parent; public float[] pos; }
        [Serializable] public class PartSpec { public string name; public string group; public string parent; public string shape; public string color; public float[] pos; public float[] rot; public float[] scale; }
        [Serializable] public class CharacterSpec { public string id; public string prefab; public PartSpec[] parts; }
        [Serializable] public class CharacterSpecFile { public string note; public RigSpec[] rig; public CharacterSpec[] characters; }

        static CharacterSpecFile LoadSpec()
        {
            string full = Path.Combine(Directory.GetCurrentDirectory(), CharacterSpecPath);
            if (!File.Exists(full)) throw new FileNotFoundException("Character spec not found", full);
            return JsonUtility.FromJson<CharacterSpecFile>(File.ReadAllText(full));
        }

        static Vector3 V(float[] a, Vector3 fallback)
        {
            if (a == null || a.Length < 3) return fallback;
            return new Vector3(a[0], a[1], a[2]);
        }

        public static string CharacterPrefabPath(string id)
        {
            foreach (var s in LoadSpec().characters) if (s.id == id) return $"{CharacterPrefabsFolder}/{s.prefab}.prefab";
            throw new ArgumentException($"No character '{id}' in {CharacterSpecPath}");
        }

        public static string PropPrefabPath(string id) => $"{PropPrefabsFolder}/Prop_{PascalCase(id)}.prefab";

        /// <summary>
        /// True if the prefab at path is missing, or was built by these tools and may be rebuilt:
        /// it carries a GeneratedVisual marker, or (prefabs from the first build, which had no marker) every renderer
        /// uses only generated meshes and materials. Anything you made or imported yourself returns false.
        /// </summary>
        public static bool IsGeneratedOrMissing(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return true;
            if (prefab.GetComponent<GeneratedVisual>() != null) return true;
            var renderers = prefab.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return false;
            foreach (var r in renderers)
            {
                if (!(r is MeshRenderer)) return false;
                var filter = r.GetComponent<MeshFilter>();
                string meshPath = filter != null && filter.sharedMesh != null ? AssetDatabase.GetAssetPath(filter.sharedMesh) : null;
                if (meshPath == null || !meshPath.StartsWith(MeshesFolder)) return false;
                foreach (var m in r.sharedMaterials)
                    if (m == null || !AssetDatabase.GetAssetPath(m).StartsWith(MaterialsFolder)) return false;
            }
            return true;
        }

        /// <summary>Version of a generated prefab (0 for the first build, -1 if it isn't generated or doesn't exist).</summary>
        public static int GeneratedVersion(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return -1;
            var marker = prefab.GetComponent<GeneratedVisual>();
            if (marker != null) return marker.version;
            return IsGeneratedOrMissing(path) ? 0 : -1;
        }

        /// <summary>
        /// Returns Prefabs/Characters/Visual_*.prefab, building it if missing. With overwrite it is rebuilt from the
        /// JSON, but only if it is still a generated prefab (see IsGeneratedOrMissing); your own models are kept.
        /// Rebuilding keeps the asset's GUID, so every instance in your scenes updates in place.
        /// </summary>
        public static GameObject CharacterPrefab(string id, bool overwrite = false)
        {
            var spec = LoadSpec();
            CharacterSpec c = null;
            foreach (var s in spec.characters) if (s.id == id) c = s;
            if (c == null) throw new ArgumentException($"No character '{id}' in {CharacterSpecPath}");

            string path = $"{CharacterPrefabsFolder}/{c.prefab}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && (!overwrite || !IsGeneratedOrMissing(path))) return existing;

            var root = new GameObject(c.prefab);
            try
            {
                var groups = new Dictionary<string, Transform>();
                foreach (var r in spec.rig)
                {
                    var go = new GameObject(r.name);
                    Transform parent = root.transform;
                    if (!string.IsNullOrEmpty(r.parent) && groups.TryGetValue(r.parent, out var p)) parent = p;
                    go.transform.SetParent(parent, false);
                    go.transform.position = V(r.pos, Vector3.zero);
                    groups[r.name] = go.transform;
                }
                var made = new Dictionary<string, Transform>();
                foreach (var part in c.parts)
                {
                    var go = new GameObject(part.name);
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = V(part.pos, Vector3.zero);
                    go.transform.localRotation = Quaternion.Euler(V(part.rot, Vector3.zero));
                    var partScale = V(part.scale, Vector3.one);
                    string colHex = RemapChibiColor(c.id, part.name, part.color);

                    // Cute Q-chibi facial polish: bigger sparkling anime eyes, bright rosy cheeks, cute small nose
                    if (part.name == "EyeL" || part.name == "EyeR")
                    {
                        partScale = new Vector3(Mathf.Max(partScale.x * 1.24f, 0.078f), Mathf.Max(partScale.y * 1.24f, 0.105f), partScale.z * 1.1f);
                        colHex = "#241928";
                    }
                    else if (part.name == "EyeShineL" || part.name == "EyeShineR")
                    {
                        partScale *= 1.32f;
                        colHex = "#FFFFFF";
                    }
                    else if (part.name == "CheekL" || part.name == "CheekR")
                    {
                        partScale *= 1.22f;
                        colHex = "#FF8FA6";
                    }
                    else if (part.name == "Mouth")
                    {
                        partScale = new Vector3(partScale.x * 0.78f, partScale.y * 0.90f, partScale.z);
                        colHex = "#E86E82";
                    }

                    go.transform.localScale = partScale;
                    go.AddComponent<MeshFilter>().sharedMesh = Shape(part.shape);
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = (part.name == "EyeL" || part.name == "EyeR" || part.name == "EyeShineL" || part.name == "EyeShineR")
                        ? Mat("CharEye_" + colHex.TrimStart('#').ToUpperInvariant(), colHex, 0.85f, 0f, part.name.StartsWith("EyeShine") ? "#FFFFFF" : null, 0.55f)
                        : ColorMat(colHex);

                    if (!string.IsNullOrEmpty(part.parent) && made.TryGetValue(part.parent, out var owner)) go.transform.SetParent(owner, true);
                    else if (groups.TryGetValue(part.group ?? string.Empty, out var g)) go.transform.SetParent(g, true);
                    if (!made.ContainsKey(part.name)) made[part.name] = go.transform;

                    // Add a secondary cute anime twinkle sparkle inside each eye
                    if (part.name == "EyeL" || part.name == "EyeR")
                    {
                        float sign = part.name == "EyeL" ? -1f : 1f;
                        var subShine = new GameObject(part.name + "_Twinkle");
                        subShine.transform.SetParent(go.transform, false);
                        subShine.transform.localPosition = new Vector3(sign * -0.22f, -0.24f, 0.48f);
                        subShine.transform.localScale = new Vector3(0.24f, 0.24f, 0.24f);
                        subShine.AddComponent<MeshFilter>().sharedMesh = Shape("sphere");
                        subShine.AddComponent<MeshRenderer>().sharedMaterial = Mat("CharEye_FFFFFF", "#FFFFFF", 0.9f, 0f, "#FFFFFF", 0.65f);
                    }
                }

                // True Chibi 2.2-head proportions: plump adorable big head + signature cute accessories!
                if (groups.TryGetValue("Rig_Head", out var headGroup))
                {
                    headGroup.localScale = new Vector3(1.18f, 1.15f, 1.16f);
                    headGroup.localPosition += new Vector3(0f, -0.045f, 0f);
                    AddChibiAccessories(c.id, headGroup);
                }
                var visual = root.AddComponent<CharacterVisual>();
                visual.AutoAssign();
                var marker = root.AddComponent<GeneratedVisual>();
                marker.visualId = id;
                marker.version = VisualVersion;
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // ------------------------------------------------------------------ props

        /// <summary>
        /// Hand-held and display props (Prefabs/Props/Prop_*.prefab). The grip is at the origin; tools held like a
        /// hammer point forward (+Z), hanging things hang along -Y. A child named "Contact" marks the point that
        /// touches the work (hammer face, shear tips, quill nib); a child named "Snip" is the moving shear blade.
        /// With overwrite, only generated prefabs are rebuilt (see IsGeneratedOrMissing).
        /// </summary>
        public static GameObject PropPrefab(string id, bool overwrite = false)
        {
            string path = PropPrefabPath(id);
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && (!overwrite || !IsGeneratedOrMissing(path))) return existing;

            var root = new GameObject("Prop_" + PascalCase(id));
            try
            {
                var t = root.transform;
                switch (id)
                {
                    case "hammer":
                        // Handle forward from the fist; head tilted so its face lands flat on the anvil at the strike.
                        Part(t, "Handle", "cylinder", Pal.WoodMid, new Vector3(0f, -0.005f, 0.14f), new Vector3(0.034f, 0.36f, 0.034f), new Vector3(90f, 0f, 0f));
                        Part(t, "Head", "box", Pal.MetalDark, new Vector3(0f, -0.021f, 0.319f), new Vector3(0.06f, 0.15f, 0.065f), new Vector3(31f, 0f, 0f));
                        Part(t, "Face", "box", Pal.MetalTool, new Vector3(0f, -0.08f, 0.283f), new Vector3(0.064f, 0.012f, 0.068f), new Vector3(31f, 0f, 0f));
                        Marker(t, "Contact", new Vector3(0f, -0.085f, 0.28f));
                        break;
                    case "tongs":
                        foreach (float x in new[] { -0.012f, 0.012f })
                            Part(t, "Rein", "box", Pal.MetalDark, new Vector3(x, -0.02f, 0.17f), new Vector3(0.014f, 0.014f, 0.4f), new Vector3(6f, 0f, 0f));
                        Part(t, "Rivet", "sphere_low", Pal.MetalTool, new Vector3(0f, -0.04f, 0.33f), Vector3.one * 0.03f);
                        Part(t, "JawTop", "box", Pal.MetalDark, new Vector3(0f, -0.035f, 0.39f), new Vector3(0.03f, 0.012f, 0.07f));
                        Part(t, "JawBottom", "box", Pal.MetalDark, new Vector3(0f, -0.06f, 0.39f), new Vector3(0.03f, 0.012f, 0.07f));
                        Marker(t, "Contact", new Vector3(0f, -0.05f, 0.41f));
                        break;
                    case "file":
                        Part(t, "Handle", "cylinder", Pal.WoodMid, new Vector3(0f, 0f, -0.02f), new Vector3(0.035f, 0.1f, 0.035f), new Vector3(90f, 0f, 0f));
                        Part(t, "Blade", "box", Pal.MetalTool, new Vector3(0f, 0f, 0.13f), new Vector3(0.028f, 0.012f, 0.2f));
                        Marker(t, "Contact", new Vector3(0f, -0.01f, 0.22f));
                        break;
                    case "broom":
                        Part(t, "Handle", "cylinder", Pal.WoodLight, new Vector3(0f, -0.5f, 0f), new Vector3(0.035f, 1.0f, 0.035f));
                        Part(t, "Bristles", "box", Pal.Straw, new Vector3(0f, -1.08f, 0f), new Vector3(0.24f, 0.2f, 0.08f));
                        Part(t, "Binding", "box", Pal.Rope, new Vector3(0f, -0.97f, 0f), new Vector3(0.2f, 0.04f, 0.07f));
                        break;
                    case "hoe":
                        Part(t, "Handle_Ash", "cylinder", Pal.AshPale, new Vector3(0f, -0.55f, 0f), new Vector3(0.045f, 1.1f, 0.045f));
                        Part(t, "Neck", "box", Pal.MetalDark, new Vector3(0f, -1.1f, 0.05f), new Vector3(0.035f, 0.035f, 0.11f));
                        Part(t, "Blade", "box", Pal.MetalTool, new Vector3(0f, -1.16f, 0.1f), new Vector3(0.22f, 0.13f, 0.025f));
                        break;
                    case "watering_can":
                        Part(t, "Handle", "box", Pal.MetalTool, new Vector3(0f, -0.04f, 0f), new Vector3(0.03f, 0.08f, 0.14f));
                        Part(t, "Body", "cylinder12", Pal.CanGreen, new Vector3(0f, -0.2f, 0f), new Vector3(0.2f, 0.22f, 0.2f));
                        Part(t, "Spout", "cylinder", Pal.CanGreen, new Vector3(0f, -0.16f, 0.17f), new Vector3(0.035f, 0.24f, 0.035f), new Vector3(55f, 0f, 0f));
                        Part(t, "Rose", "cylinder", Pal.MetalTool, new Vector3(0f, -0.07f, 0.27f), new Vector3(0.06f, 0.03f, 0.06f), new Vector3(55f, 0f, 0f));
                        break;
                    case "book":
                        // "The Art of Grafting": green cover with a rose on it.
                        Part(t, "Cover", "box", Pal.BookGreen, new Vector3(0f, -0.06f, 0.06f), new Vector3(0.2f, 0.035f, 0.26f), new Vector3(-30f, 0f, 0f));
                        Part(t, "Pages", "box", Pal.Paper, new Vector3(0f, -0.045f, 0.065f), new Vector3(0.18f, 0.03f, 0.24f), new Vector3(-30f, 0f, 0f));
                        Part(t, "CoverRose", "sphere_low", Pal.FlowerPink, new Vector3(0f, -0.085f, 0.075f), new Vector3(0.06f, 0.015f, 0.06f), new Vector3(-30f, 0f, 0f));
                        break;
                    case "trowel":
                        Part(t, "Handle", "cylinder", Pal.WoodMid, new Vector3(0f, -0.06f, 0f), new Vector3(0.035f, 0.12f, 0.035f));
                        Part(t, "Ferrule", "cylinder", Pal.MetalDark, new Vector3(0f, -0.125f, 0f), new Vector3(0.03f, 0.02f, 0.03f));
                        Part(t, "Blade", "box", Pal.MetalTool, new Vector3(0f, -0.19f, 0.01f), new Vector3(0.075f, 0.12f, 0.012f));
                        Marker(t, "Contact", new Vector3(0f, -0.245f, 0.012f));
                        break;
                    case "shears":
                        // Red handles in the fist, blades forward; "Snip" opens and closes.
                        Part(t, "HandleA", "box", Pal.Barrier, new Vector3(-0.012f, 0f, 0.0f), new Vector3(0.018f, 0.022f, 0.11f), new Vector3(0f, -8f, 0f));
                        Part(t, "HandleB", "box", Pal.Barrier, new Vector3(0.012f, 0f, 0.0f), new Vector3(0.018f, 0.022f, 0.11f), new Vector3(0f, 8f, 0f));
                        Part(t, "Pivot", "cylinder", Pal.MetalDark, new Vector3(0f, 0f, 0.07f), new Vector3(0.026f, 0.03f, 0.026f));
                        Part(t, "BladeFixed", "box", Pal.MetalTool, new Vector3(0f, -0.004f, 0.135f), new Vector3(0.012f, 0.016f, 0.13f));
                        var snip = Marker(t, "Snip", new Vector3(0f, 0f, 0.07f));
                        Part(snip, "BladeMoving", "box", Pal.MetalTool, new Vector3(0f, 0.004f, 0.065f), new Vector3(0.012f, 0.016f, 0.13f));
                        Marker(t, "Contact", new Vector3(0f, 0f, 0.19f));
                        break;
                    case "quill":
                        // Held like a pen: nib down and forward, feather up and back.
                        Part(t, "Shaft", "cylinder", Pal.Paper, new Vector3(0f, 0.015f, -0.01f), new Vector3(0.012f, 0.2f, 0.012f), new Vector3(-38f, 0f, 0f));
                        Part(t, "Feather", "box", Pal.Paper, new Vector3(0f, 0.08f, -0.06f), new Vector3(0.006f, 0.16f, 0.045f), new Vector3(-38f, 0f, 0f));
                        Part(t, "Nib", "cone", Pal.MetalDark, new Vector3(0f, -0.055f, 0.045f), new Vector3(0.014f, 0.03f, 0.014f), new Vector3(142f, 0f, 0f));
                        Marker(t, "Contact", new Vector3(0f, -0.07f, 0.056f));
                        break;
                    case "paper":
                        Part(t, "Sheet", "box", Pal.Paper, new Vector3(0f, -0.1f, 0.04f), new Vector3(0.2f, 0.26f, 0.01f), new Vector3(-20f, 0f, 0f));
                        break;
                    case "roses":
                        // Mabel's first grafted blooms, pink on white, tied with raffia.
                        Part(t, "Stems", "cylinder", Pal.LeafB, new Vector3(0f, -0.02f, 0.02f), new Vector3(0.05f, 0.26f, 0.05f), new Vector3(-20f, 0f, 0f));
                        Part(t, "Tie", "cylinder", Pal.Straw, new Vector3(0f, -0.04f, 0.015f), new Vector3(0.065f, 0.03f, 0.065f), new Vector3(-20f, 0f, 0f));
                        var bloomSpots = new[] { new Vector3(-0.04f, 0.12f, 0.08f), new Vector3(0.04f, 0.13f, 0.07f), new Vector3(0f, 0.16f, 0.06f), new Vector3(0f, 0.1f, 0.11f) };
                        for (int i = 0; i < bloomSpots.Length; i++)
                            Part(t, "Bloom", "sphere_low", i % 2 == 0 ? Pal.FlowerPink : Pal.FlowerWhite, bloomSpots[i], Vector3.one * 0.075f);
                        Part(t, "Leaf", "sphere_low", Pal.LeafA, new Vector3(0.05f, 0.06f, 0.05f), new Vector3(0.06f, 0.02f, 0.05f));
                        break;
                    case "wool":
                        // A ball of red knitting wool with a loose end.
                        Part(t, "Ball", "sphere", Pal.Wool, new Vector3(0f, -0.04f, 0.04f), Vector3.one * 0.09f);
                        Part(t, "Strand", "box", Pal.Wool, new Vector3(0.02f, -0.1f, 0.05f), new Vector3(0.008f, 0.12f, 0.008f), new Vector3(0f, 0f, 15f));
                        break;
                    case "raffia":
                        // A bundle of pale raffia twine.
                        Part(t, "Bundle", "cylinder", Pal.Straw, new Vector3(0f, -0.03f, 0.05f), new Vector3(0.05f, 0.16f, 0.05f), new Vector3(70f, 0f, 0f));
                        Part(t, "Binding", "cylinder", Pal.Rope, new Vector3(0f, -0.03f, 0.05f), new Vector3(0.056f, 0.02f, 0.056f), new Vector3(70f, 0f, 0f));
                        Part(t, "LooseEnds", "box", Pal.Straw, new Vector3(0f, -0.07f, 0.12f), new Vector3(0.04f, 0.01f, 0.06f), new Vector3(30f, 0f, 0f));
                        break;
                    default:
                        Part(t, "Placeholder", "box", Pal.WoodMid, Vector3.zero, Vector3.one * 0.2f);
                        break;
                }
                var marker = root.AddComponent<GeneratedVisual>();
                marker.visualId = "prop_" + id;
                marker.version = VisualVersion;
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static Transform Marker(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        static string RemapChibiColor(string charId, string partName, string originalHex)
        {
            // Brighten muted earthy tones into vibrant, cheerful Chibi storybook palettes per character
            string n = partName ?? string.Empty;
            if (charId == "player")
            {
                if (n.Contains("Tunic") || n.Contains("Sleeve") || n.Contains("Forearm")) return "#FFD147";
                if (n.Contains("Scarf")) return "#FF5E63";
                if (n.Contains("Leg")) return "#3D7EA6";
                if (n.Contains("Hair") || n.Contains("Fringe")) return "#6B4229";
                if (n.Contains("Satchel")) return "#47C1A8";
            }
            else if (charId == "apprentice")
            {
                if (n.Contains("NavyShirt") || n.Contains("Sleeve")) return "#3F82F6";
                if (n.Contains("Cuff") || n.Contains("Collar")) return "#60A5FA";
                if (n.Contains("Apron_Bib") || n.Contains("Apron_Skirt")) return "#C97538";
                if (n.Contains("Hair") || n.Contains("Fringe") || n.Contains("Sideburn")) return "#F97316";
            }
            else if (charId == "gardener")
            {
                if (n.Contains("Blouse") || n.Contains("Sleeve")) return "#FF87AB";
                if (n.Contains("Apron")) return "#7BE8B4";
                if (n.Contains("Skirt")) return "#A67C62";
                if (n.Contains("StrawHat_Brim") || n.Contains("StrawHat_Crown")) return "#FFE066";
                if (n.Contains("StrawHat_Band")) return "#4BD48E";
                if (n.Contains("HatFlower")) return "#FF66A3";
            }
            else if (charId == "shopkeeper")
            {
                if (n.Contains("Vest_BrickRed") || n.Contains("Vest_Point")) return "#EF4F45";
                if (n.Contains("BowTie")) return "#18B87A";
                if (n.Contains("Glasses_Frame") || n.Contains("Glasses_Bridge") || n.Contains("Glasses_Temple")) return "#D99B26";
                if (n.Contains("Shirt") || n.Contains("Sleeve") || n.Contains("Forearm")) return "#FFFBF0";
            }
            else if (charId == "ranger")
            {
                if (n.Contains("Cloak") || n.Contains("Hood")) return "#2BC46B";
                if (n.Contains("Feather")) return "#FF5E63";
                if (n.Contains("Jerkin")) return "#996038";
                if (n.Contains("TanShirt") || n.Contains("Sleeve")) return "#FCE8BE";
            }
            else if (charId == "innkeeper")
            {
                if (n.Contains("Waistcoat")) return "#F97D3C";
                if (n.Contains("Neckerchief")) return "#38BDF8";
                if (n.Contains("Towel") && !n.Contains("Stripe")) return "#FF5E63";
                if (n.Contains("Apron")) return "#FFFFFF";
            }
            else if (charId == "smith")
            {
                if (n.Contains("GreyShirt") || n.Contains("Sleeve")) return "#5C8AE6";
                if (n.Contains("Apron")) return "#855232";
            }
            else if (charId == "child")
            {
                if (n.Contains("Smock") && !n.Contains("Collar") && !n.Contains("Pocket")) return "#60A5FA";
                if (n.Contains("Sleeve") || n.Contains("Forearm")) return "#60A5FA";
            }
            else if (charId == "teen")
            {
                if (n.Contains("Shirt") || n.Contains("Sleeve")) return "#34D399";
            }
            else if (charId == "youngadult")
            {
                if (n.Contains("Shirt") || n.Contains("Sleeve")) return "#60A5FA";
                if (n.Contains("Vest") && !n.Contains("Opening")) return "#FFF5E0";
            }

            // Brighten skin tones slightly for rosy warm storybook skin
            if (originalHex == "#F2C6A0" || originalHex == "#F0C29E" || originalHex == "#EDBF98" || originalHex == "#E9B48E" || originalHex == "#E8B892" || originalHex == "#E6B48C" || originalHex == "#E2AE88")
                return "#FFE0C4";
            return originalHex;
        }

        static void AddChibiAccessories(string charId, Transform headGroup)
        {
            if (charId == "player")
            {
                // Cute sky-teal adventurer beret sitting cleanly over hair crown + teal band + crown knob + golden pin!
                Part(headGroup, "ChibiBeret", "dome", ColorMat("#38B2AC"), new Vector3(0f, 0.468f, -0.01f), new Vector3(0.62f, 0.24f, 0.60f), new Vector3(-5f, 0f, 7f));
                Part(headGroup, "BeretBand", "cylinder12", ColorMat("#2A938E"), new Vector3(0f, 0.435f, -0.01f), new Vector3(0.55f, 0.042f, 0.53f), new Vector3(-5f, 0f, 7f));
                Part(headGroup, "BeretStem", "sphere", ColorMat("#2A938E"), new Vector3(-0.02f, 0.59f, -0.02f), new Vector3(0.075f, 0.055f, 0.075f));
                Part(headGroup, "BeretPin", "sphere", ColorMat("#FFD447"), new Vector3(0.15f, 0.495f, 0.22f), new Vector3(0.088f, 0.088f, 0.045f));
            }
            else if (charId == "apprentice")
            {
                // Cute white-and-coral smith headband
                Part(headGroup, "Headband", "cylinder12", ColorMat("#FF5E5B"), new Vector3(0f, 0.37f, -0.01f), new Vector3(0.53f, 0.055f, 0.51f));
            }
            else if (charId == "innkeeper")
            {
                // Fluffy white chibi baker/chef cap
                Part(headGroup, "ChefCapBase", "cylinder12", ColorMat("#FFFFFF"), new Vector3(0f, 0.43f, -0.02f), new Vector3(0.42f, 0.10f, 0.42f), new Vector3(-8f, 0f, 0f));
                Part(headGroup, "ChefCapPuff", "sphere", ColorMat("#FFFFFF"), new Vector3(0f, 0.52f, -0.04f), new Vector3(0.48f, 0.22f, 0.46f));
            }
            else if (charId == "child")
            {
                // Cute coral hair ribbons on pigtails
                Part(headGroup, "RibbonL", "sphere", ColorMat("#FF6B8B"), new Vector3(-0.24f, 0.33f, -0.06f), new Vector3(0.09f, 0.07f, 0.07f));
                Part(headGroup, "RibbonR", "sphere", ColorMat("#FF6B8B"), new Vector3(0.24f, 0.33f, -0.06f), new Vector3(0.09f, 0.07f, 0.07f));
            }
            else if (charId == "youngadult")
            {
                // Cute tiny meadow flower hair clip
                Part(headGroup, "HairClipFlower", "sphere", ColorMat("#FFE047"), new Vector3(0.18f, 0.36f, 0.14f), new Vector3(0.085f, 0.085f, 0.05f));
                Part(headGroup, "HairClipLeaf", "sphere", ColorMat("#4BD464"), new Vector3(0.22f, 0.33f, 0.13f), new Vector3(0.06f, 0.04f, 0.04f));
            }
        }

        public static GameObject Part(Transform parent, string name, string shape, Material mat, Vector3 localPos, Vector3 localScale, Vector3 euler = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = Shape(shape);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static string PascalCase(string id)
        {
            var parts = id.Split('_');
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].Length > 0) parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
            return string.Join(string.Empty, parts);
        }
    }

    /// <summary>Vibrant cute Chibi storybook colour palette. Each entry is a ChibiToon material under Generated/Materials.</summary>
    public static class Pal
    {
        public static Material Wall => TownAssets.Mat("Wall_OffWhite", "#FFF9EE", 0.16f);
        public static Material WallPeach => TownAssets.Mat("Wall_PeachCream", "#FFF0DF", 0.16f);
        public static Material Timber => TownAssets.Mat("Timber", "#834F2D", 0.22f);
        public static Material Roof => TownAssets.Mat("Roof_BrickRed", "#F05D4E", 0.25f);
        public static Material RoofDark => TownAssets.Mat("Roof_BrickRedDark", "#D44235", 0.22f);
        public static Material RoofSky => TownAssets.Mat("Roof_SkyBlue", "#4FA7F2", 0.28f);
        public static Material RoofSkyDark => TownAssets.Mat("Roof_SkyBlueDark", "#3589D4", 0.24f);
        public static Material RoofHoney => TownAssets.Mat("Roof_HoneyGold", "#F6B438", 0.28f);
        public static Material RoofHoneyDark => TownAssets.Mat("Roof_HoneyGoldDark", "#DB951E", 0.24f);
        public static Material RoofMint => TownAssets.Mat("Roof_MintGreen", "#43C78C", 0.26f);
        public static Material RoofMintDark => TownAssets.Mat("Roof_MintGreenDark", "#2EA872", 0.22f);
        public static Material RoofBerry => TownAssets.Mat("Roof_BerryPink", "#EE72A8", 0.26f);
        public static Material RoofBerryDark => TownAssets.Mat("Roof_BerryPinkDark", "#D1538B", 0.22f);
        public static Material Brick => TownAssets.Mat("Brick", "#DC6850", 0.2f);
        public static Material Stone => TownAssets.Mat("Stone", "#B8B2A8", 0.2f);
        public static Material StoneLight => TownAssets.Mat("Stone_Light", "#E2DCD2", 0.22f);
        public static Material CobbleA => TownAssets.Mat("Cobble_A", "#F2E2C6", 0.18f);
        public static Material CobbleB => TownAssets.Mat("Cobble_B", "#E2CCA8", 0.18f);
        public static Material CobbleC => TownAssets.Mat("Cobble_C", "#FFF3DC", 0.20f);
        public static Material RoadBase => TownAssets.Mat("Road_Base", "#D4BC96", 0.14f);
        public static Material Dirt => TownAssets.Mat("Dirt_Path", "#DFBA88", 0.14f);
        public static Material Grass => TownAssets.Mat("Grass", "#6ED957", 0.16f);
        public static Material GrassDark => TownAssets.Mat("Grass_Dark", "#52C24A", 0.16f);
        public static Material Soil => TownAssets.Mat("Soil", "#8F5F3D", 0.15f);
        public static Material LeafA => TownAssets.Mat("Leaf_A", "#4ED666", 0.22f);
        public static Material LeafB => TownAssets.Mat("Leaf_B", "#31BA54", 0.22f);
        public static Material LeafC => TownAssets.Mat("Leaf_C", "#88EA58", 0.24f);
        public static Material BlossomA => TownAssets.Mat("Blossom_Pink", "#FF9BC5", 0.28f);
        public static Material BlossomB => TownAssets.Mat("Blossom_Light", "#FFC2DC", 0.28f);
        public static Material CloudWhite => TownAssets.Mat("Cloud_White", "#FFFFFF", 0.1f, 0f, "#FFFDF8", 0.22f);
        public static Material Hedge => TownAssets.Mat("Hedge", "#3EC45C", 0.22f);
        public static Material Bark => TownAssets.Mat("Bark", "#8A5B3A", 0.18f);
        public static Material WoodLight => TownAssets.Mat("Wood_Light", "#E5BC7E", 0.22f);
        public static Material WoodMid => TownAssets.Mat("Wood_Mid", "#B57E4C", 0.22f);
        public static Material WoodDark => TownAssets.Mat("Wood_Dark", "#7A5033", 0.20f);
        public static Material Fence => TownAssets.Mat("Wood_Fence", "#F6ECDA", 0.20f);
        public static Material AshPale => TownAssets.Mat("Wood_AshPale", "#F5E4BE", 0.22f);
        public static Material Pine => TownAssets.Mat("Wood_CratePine", "#E3B26A", 0.22f);
        public static Material PineRed => TownAssets.Mat("Wood_CrateSlatPainted", "#E07558", 0.22f);
        public static Material Straw => TownAssets.Mat("Straw", "#FFD866", 0.20f);
        public static Material Rope => TownAssets.Mat("Rope", "#CCA668", 0.18f);
        public static Material MetalDark => TownAssets.Mat("Metal_Dark", "#4E5766", 0.55f, 0.5f);
        public static Material MetalTool => TownAssets.Mat("Metal_Tool", "#9AA8BA", 0.65f, 0.55f);
        public static Material Coal => TownAssets.Mat("Coal_Glow", "#4A1C0E", 0.2f, 0f, "#FF7B24", 3.0f);
        public static Material Spark => TownAssets.Mat("Spark", "#FFE17D", 0.2f, 0f, "#FFC94A", 4.5f);
        public static Material WindowDark => TownAssets.Mat("Window_Dark", "#67B7E8", 0.85f);
        public static Material WindowLit => TownAssets.Mat("Window_Lit", "#FFE596", 0.35f, 0f, "#FFC458", 2.0f);
        public static Material Water => TownAssets.Mat("Water", "#3ECBF5", 0.90f);
        public static Material Shutter => TownAssets.Mat("Shutter_Green", "#42BFA0", 0.24f);
        public static Material DoorWood => TownAssets.Mat("Door_Wood", "#B86B38", 0.24f);
        public static Material Cabbage => TownAssets.Mat("Veg_Cabbage", "#8EE65C", 0.28f);
        public static Material Lettuce => TownAssets.Mat("Veg_Lettuce", "#B2F26B", 0.28f);
        public static Material CarrotTop => TownAssets.Mat("Veg_CarrotTop", "#47C74B", 0.25f);
        public static Material Pumpkin => TownAssets.Mat("Veg_Pumpkin", "#FF9333", 0.35f);
        public static Material FlowerRed => TownAssets.Mat("Flower_Red", "#FF5C72", 0.32f);
        public static Material FlowerYellow => TownAssets.Mat("Flower_Yellow", "#FFE047", 0.32f);
        public static Material FlowerWhite => TownAssets.Mat("Flower_White", "#FFFFFF", 0.30f);
        public static Material FlowerPink => TownAssets.Mat("Flower_Pink", "#FF86BE", 0.32f);
        public static Material FlowerLilac => TownAssets.Mat("Flower_Lilac", "#BE8CFF", 0.32f);
        public static Material FlowerSky => TownAssets.Mat("Flower_Sky", "#5EC8FF", 0.32f);
        public static Material AwningRed => TownAssets.Mat("Awning_Red", "#F25A4E", 0.24f);
        public static Material AwningCream => TownAssets.Mat("Awning_Cream", "#FFF7E5", 0.20f);
        public static Material Paper => TownAssets.Mat("Paper", "#FFFBF0", 0.16f);
        public static Material BookRed => TownAssets.Mat("Book_Red", "#E04F54", 0.28f);
        public static Material BookGreen => TownAssets.Mat("Book_Green", "#3DBE78", 0.28f);
        public static Material Wool => TownAssets.Mat("Wool_Red", "#F25568", 0.22f);
        public static Material Cloth => TownAssets.Mat("Cloth_Damp", "#F2EBD9", 0.18f);
        public static Material RoseWilted => TownAssets.Mat("Rose_Wilted", "#B58468", 0.18f);
        public static Material HotIron => TownAssets.Mat("Iron_Hot", "#6A2210", 0.35f, 0.2f, "#FF8533", 2.5f);
        public static Material Ink => TownAssets.Mat("Ink", "#2C2E45", 0.3f);
        public static Material CanGreen => TownAssets.Mat("Can_Green", "#4EC7A8", 0.5f, 0.25f);
        public static Material Banner => TownAssets.Mat("Banner_Blue", "#4F93F0", 0.24f);
        public static Material Apple => TownAssets.Mat("Apple_Red", "#FF4A57", 0.45f);
        public static Material Barrier => TownAssets.Mat("Barrier_Red", "#F25244", 0.25f);

        public static void TouchAll()
        {
            _ = new[]
            {
                Wall, WallPeach, Timber, Roof, RoofDark, RoofSky, RoofSkyDark, RoofHoney, RoofHoneyDark,
                RoofMint, RoofMintDark, RoofBerry, RoofBerryDark, Brick, Stone, StoneLight,
                CobbleA, CobbleB, CobbleC, RoadBase, Dirt, Grass, GrassDark, Soil,
                LeafA, LeafB, LeafC, BlossomA, BlossomB, CloudWhite, Hedge, Bark,
                WoodLight, WoodMid, WoodDark, Fence, AshPale, Pine, PineRed, Straw, Rope,
                MetalDark, MetalTool, Coal, Spark, WindowDark, WindowLit, Water, Shutter, DoorWood,
                Cabbage, Lettuce, CarrotTop, Pumpkin, FlowerRed, FlowerYellow, FlowerWhite, FlowerPink,
                FlowerLilac, FlowerSky, AwningRed, AwningCream, Paper, BookRed, BookGreen, Wool, Cloth,
                RoseWilted, HotIron, Ink, CanGreen, Banner, Apple, Barrier
            };
        }
    }
}
