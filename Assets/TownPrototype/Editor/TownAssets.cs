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

        /// <summary>Bump when the generated character/prop look changes, so the scene updater rebuilds them.</summary>
        public const int VisualVersion = 2;

        static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();

        public static void ClearCaches()
        {
            MeshCache.Clear();
            MaterialCache.Clear();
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
            if (MeshCache.TryGetValue(name, out var cached) && cached != null) return cached;
            string path = $"{MeshesFolder}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = build();
                mesh.name = name;
                AssetDatabase.CreateAsset(mesh, path);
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

        public static Material Mat(string name, string hex, float smoothness = 0.12f, float metallic = 0f, string emissionHex = null, float emissionIntensity = 1f)
        {
            if (MaterialCache.TryGetValue(name, out var cached) && cached != null) return cached;
            string path = $"{MaterialsFolder}/M_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader) { name = "M_" + name };
                var color = Hex(hex);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
                if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
                if (!string.IsNullOrEmpty(emissionHex))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Hex(emissionHex) * emissionIntensity);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                mat.enableInstancing = true;
                AssetDatabase.CreateAsset(mat, path);
            }
            MaterialCache[name] = mat;
            return mat;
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
                    go.transform.localScale = V(part.scale, Vector3.one);
                    go.AddComponent<MeshFilter>().sharedMesh = Shape(part.shape);
                    go.AddComponent<MeshRenderer>().sharedMaterial = ColorMat(part.color);
                    // A part follows another part (e.g. an eye highlight follows the eye when it blinks) or a rig group.
                    if (!string.IsNullOrEmpty(part.parent) && made.TryGetValue(part.parent, out var owner)) go.transform.SetParent(owner, true);
                    else if (groups.TryGetValue(part.group ?? string.Empty, out var g)) go.transform.SetParent(g, true);
                    if (!made.ContainsKey(part.name)) made[part.name] = go.transform;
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

    /// <summary>The town's colour palette. Each entry is a generated material under Generated/Materials.</summary>
    public static class Pal
    {
        public static Material Wall => TownAssets.Mat("Wall_OffWhite", "#EFE6D2");
        public static Material Timber => TownAssets.Mat("Timber", "#5A3B26");
        public static Material Roof => TownAssets.Mat("Roof_BrickRed", "#A8432F");
        public static Material RoofDark => TownAssets.Mat("Roof_BrickRedDark", "#87331F");
        public static Material Brick => TownAssets.Mat("Brick", "#9C4A36");
        public static Material Stone => TownAssets.Mat("Stone", "#9A948A");
        public static Material StoneLight => TownAssets.Mat("Stone_Light", "#B9B2A6");
        public static Material CobbleA => TownAssets.Mat("Cobble_A", "#A69E91");
        public static Material CobbleB => TownAssets.Mat("Cobble_B", "#8F877B");
        public static Material CobbleC => TownAssets.Mat("Cobble_C", "#BBB2A2");
        public static Material RoadBase => TownAssets.Mat("Road_Base", "#7A7266");
        public static Material Dirt => TownAssets.Mat("Dirt_Path", "#A88E6C");
        public static Material Grass => TownAssets.Mat("Grass", "#8DB36B");
        public static Material GrassDark => TownAssets.Mat("Grass_Dark", "#77A05A");
        public static Material Soil => TownAssets.Mat("Soil", "#6B4A33");
        public static Material LeafA => TownAssets.Mat("Leaf_A", "#6E9E4B");
        public static Material LeafB => TownAssets.Mat("Leaf_B", "#5E8C40");
        public static Material LeafC => TownAssets.Mat("Leaf_C", "#86B25C");
        public static Material Hedge => TownAssets.Mat("Hedge", "#5F8A45");
        public static Material Bark => TownAssets.Mat("Bark", "#6A4A33");
        public static Material WoodLight => TownAssets.Mat("Wood_Light", "#C9A06B");
        public static Material WoodMid => TownAssets.Mat("Wood_Mid", "#8A6A45");
        public static Material WoodDark => TownAssets.Mat("Wood_Dark", "#5E4230");
        public static Material Fence => TownAssets.Mat("Wood_Fence", "#B48A5A");
        public static Material AshPale => TownAssets.Mat("Wood_AshPale", "#E6D2A6");
        public static Material Pine => TownAssets.Mat("Wood_CratePine", "#C79A5E");
        public static Material PineRed => TownAssets.Mat("Wood_CrateSlatPainted", "#B0644A");
        public static Material Straw => TownAssets.Mat("Straw", "#E2C374");
        public static Material Rope => TownAssets.Mat("Rope", "#A88B5A");
        public static Material MetalDark => TownAssets.Mat("Metal_Dark", "#45484D", 0.45f, 0.6f);
        public static Material MetalTool => TownAssets.Mat("Metal_Tool", "#7A8088", 0.5f, 0.6f);
        public static Material Coal => TownAssets.Mat("Coal_Glow", "#3A1A10", 0.1f, 0f, "#FF6A1A", 3f);
        public static Material Spark => TownAssets.Mat("Spark", "#FFD27A", 0.1f, 0f, "#FFC24A", 5f);
        public static Material WindowDark => TownAssets.Mat("Window_Dark", "#3E4A5A", 0.7f);
        public static Material WindowLit => TownAssets.Mat("Window_Lit", "#FFD9A0", 0.3f, 0f, "#FFB860", 2.2f);
        public static Material Water => TownAssets.Mat("Water", "#5DA2C8", 0.85f);
        public static Material Shutter => TownAssets.Mat("Shutter_Green", "#6E8C5A");
        public static Material DoorWood => TownAssets.Mat("Door_Wood", "#6B4A30");
        public static Material Cabbage => TownAssets.Mat("Veg_Cabbage", "#9CC764");
        public static Material Lettuce => TownAssets.Mat("Veg_Lettuce", "#B5D67A");
        public static Material CarrotTop => TownAssets.Mat("Veg_CarrotTop", "#5FA03C");
        public static Material Pumpkin => TownAssets.Mat("Veg_Pumpkin", "#E08A35");
        public static Material FlowerRed => TownAssets.Mat("Flower_Red", "#D9534A");
        public static Material FlowerYellow => TownAssets.Mat("Flower_Yellow", "#F2C94C");
        public static Material FlowerWhite => TownAssets.Mat("Flower_White", "#F6F2EA");
        public static Material FlowerPink => TownAssets.Mat("Flower_Pink", "#F09DBB");
        public static Material FlowerLilac => TownAssets.Mat("Flower_Lilac", "#B9A3D9");
        public static Material AwningRed => TownAssets.Mat("Awning_Red", "#B5473A");
        public static Material AwningCream => TownAssets.Mat("Awning_Cream", "#F1E6CC");
        public static Material Paper => TownAssets.Mat("Paper", "#F4EFE2");
        public static Material BookRed => TownAssets.Mat("Book_Red", "#8C3B3B");
        public static Material BookGreen => TownAssets.Mat("Book_Green", "#4E7A4A");
        public static Material Wool => TownAssets.Mat("Wool_Red", "#C24A4A");
        public static Material Cloth => TownAssets.Mat("Cloth_Damp", "#D9D2C2");
        public static Material RoseWilted => TownAssets.Mat("Rose_Wilted", "#A0745A");
        public static Material HotIron => TownAssets.Mat("Iron_Hot", "#5A2010", 0.3f, 0.2f, "#FF7A2A", 2.5f);
        public static Material Ink => TownAssets.Mat("Ink", "#2A2A3A");
        public static Material CanGreen => TownAssets.Mat("Can_Green", "#6F9A86", 0.4f, 0.3f);
        public static Material Banner => TownAssets.Mat("Banner_Blue", "#4F6FA8");
        public static Material Apple => TownAssets.Mat("Apple_Red", "#C8443A");
        public static Material Barrier => TownAssets.Mat("Barrier_Red", "#C0463A");
    }
}
