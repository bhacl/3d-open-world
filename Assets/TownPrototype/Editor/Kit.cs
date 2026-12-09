using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TownPrototype.EditorTools
{
    /// <summary>Small helpers for placing low-poly pieces. All sizes in metres; positions are world space unless noted.</summary>
    public static class Kit
    {
        public static GameObject Group(string name, Transform parent, Vector3 position = default, float yaw = 0f)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        /// <summary>A mesh piece positioned in the parent's local space.</summary>
        public static GameObject Piece(Transform parent, string name, string shape, Material mat, Vector3 localPos, Vector3 size, Vector3 euler = default, bool solid = false)
        {
            var go = TownAssets.Part(parent, name, shape, mat, localPos, size, euler);
            if (solid) Solid(go);
            return go;
        }

        public static GameObject Box(Transform parent, string name, Material mat, Vector3 localPos, Vector3 size, Vector3 euler = default, bool solid = false)
            => Piece(parent, name, "box", mat, localPos, size, euler, solid);

        public static void Solid(GameObject go)
        {
            var col = go.GetComponent<BoxCollider>();
            if (col == null) col = go.AddComponent<BoxCollider>();
            col.center = Vector3.zero;
            col.size = Vector3.one;
        }

        /// <summary>Invisible collider (keeps the player out of props and off the map edge).</summary>
        public static GameObject Blocker(Transform parent, string name, Vector3 localPos, Vector3 size, float yaw = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var col = go.AddComponent<BoxCollider>();
            col.size = size;
            return go;
        }

        public static Light PointLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = UnityEngine.LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        public static WorldStateVisibility Visibility(Transform parent, string name, string condition, Vector3 position = default)
        {
            var go = Group(name, parent, position);
            var v = go.AddComponent<WorldStateVisibility>();
            v.condition = condition;
            return v;
        }

        /// <summary>Sets the editor-time state of a visibility group to match a fresh Day 1 world.</summary>
        public static void ApplyInitial(WorldStateVisibility v, WorldState day1)
        {
            v.Apply(Conditions.Evaluate(v.condition, day1));
        }

        public static GameObject Prefab(GameObject prefab, Transform parent, string name, Vector3 localPos, Vector3 euler)
        {
            var go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (go == null) return null;
            go.name = name;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            return go;
        }

        public static EveningLight Evening(GameObject host, List<Light> lights, List<Renderer> renderers)
        {
            var e = host.AddComponent<EveningLight>();
            e.lights = lights.ToArray();
            e.renderers = renderers.ToArray();
            e.litMaterial = Pal.WindowLit;
            e.darkMaterial = Pal.WindowDark;
            foreach (var l in lights) l.enabled = false;
            return e;
        }

        public static readonly Color WarmLight = new Color(1f, 0.76f, 0.48f);
    }
}
