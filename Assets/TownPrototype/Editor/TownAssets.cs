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

        public static readonly string[] HeldPropIds = { "hammer", "broom", "hoe", "watering_can", "book", "trowel", "paper" };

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
        [Serializable] public class PartSpec { public string name; public string group; public string shape; public string color; public float[] pos; public float[] rot; public float[] scale; }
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

        /// <summary>Returns Prefabs/Characters/Visual_*.prefab, building it if missing (or when overwrite is true).</summary>
        public static GameObject CharacterPrefab(string id, bool overwrite = false)
        {
            var spec = LoadSpec();
            CharacterSpec c = null;
            foreach (var s in spec.characters) if (s.id == id) c = s;
            if (c == null) throw new ArgumentException($"No character '{id}' in {CharacterSpecPath}");

            string path = $"{CharacterPrefabsFolder}/{c.prefab}.prefab";
            if (!overwrite)
            {
                var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (existing != null) return existing;
            }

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
                foreach (var part in c.parts)
                {
                    var go = new GameObject(part.name);
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = V(part.pos, Vector3.zero);
                    go.transform.localRotation = Quaternion.Euler(V(part.rot, Vector3.zero));
                    go.transform.localScale = V(part.scale, Vector3.one);
                    go.AddComponent<MeshFilter>().sharedMesh = Shape(part.shape);
                    go.AddComponent<MeshRenderer>().sharedMaterial = ColorMat(part.color);
                    if (groups.TryGetValue(part.group ?? string.Empty, out var g)) go.transform.SetParent(g, true);
                }
                var visual = root.AddComponent<CharacterVisual>();
                visual.AutoAssign();
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // ------------------------------------------------------------------ props

        /// <summary>Hand-held and display props (Prefabs/Props/Prop_*.prefab). Held props hang along -Y from the grip at the origin.</summary>
        public static GameObject PropPrefab(string id, bool overwrite = false)
        {
            string path = $"{PropPrefabsFolder}/Prop_{PascalCase(id)}.prefab";
            if (!overwrite)
            {
                var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (existing != null) return existing;
            }
            var root = new GameObject("Prop_" + PascalCase(id));
            try
            {
                var t = root.transform;
                switch (id)
                {
                    case "hammer":
                        Part(t, "Handle", "cylinder", Pal.WoodMid, new Vector3(0f, -0.16f, 0f), new Vector3(0.035f, 0.32f, 0.035f));
                        Part(t, "Head", "box", Pal.MetalDark, new Vector3(0f, -0.33f, 0f), new Vector3(0.065f, 0.065f, 0.17f));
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
                        break;
                    case "book":
                        Part(t, "Cover", "box", Pal.BookRed, new Vector3(0f, -0.06f, 0.06f), new Vector3(0.2f, 0.035f, 0.26f), new Vector3(-30f, 0f, 0f));
                        Part(t, "Pages", "box", Pal.Paper, new Vector3(0f, -0.045f, 0.065f), new Vector3(0.18f, 0.03f, 0.24f), new Vector3(-30f, 0f, 0f));
                        break;
                    case "trowel":
                        Part(t, "Handle", "cylinder", Pal.WoodMid, new Vector3(0f, -0.06f, 0f), new Vector3(0.035f, 0.12f, 0.035f));
                        Part(t, "Blade", "box", Pal.MetalTool, new Vector3(0f, -0.18f, 0.01f), new Vector3(0.07f, 0.12f, 0.012f));
                        break;
                    case "paper":
                        Part(t, "Sheet", "box", Pal.Paper, new Vector3(0f, -0.1f, 0.04f), new Vector3(0.2f, 0.26f, 0.01f), new Vector3(-20f, 0f, 0f));
                        break;
                    default:
                        Part(t, "Placeholder", "box", Pal.WoodMid, Vector3.zero, Vector3.one * 0.2f);
                        break;
                }
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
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
        public static Material CanGreen => TownAssets.Mat("Can_Green", "#6F9A86", 0.4f, 0.3f);
        public static Material Banner => TownAssets.Mat("Banner_Blue", "#4F6FA8");
        public static Material Apple => TownAssets.Mat("Apple_Red", "#C8443A");
        public static Material Barrier => TownAssets.Mat("Barrier_Red", "#C0463A");
    }
}
