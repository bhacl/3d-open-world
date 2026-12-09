using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Shows its target objects only while a world condition holds, e.g. "counter:smithy_wood>=3" for a log,
    /// "flag:grafting_learned" for the new roses. Put it on an always-active parent; targets are usually children.
    /// </summary>
    public class WorldStateVisibility : MonoBehaviour
    {
        static readonly List<WorldStateVisibility> All = new List<WorldStateVisibility>();
        static readonly List<WorldStateVisibility> Scratch = new List<WorldStateVisibility>();

        [Tooltip("Condition expression (see Conditions.cs). Empty = always visible.")]
        public string condition;
        [Tooltip("Objects to show/hide. If empty, all direct children are used.")]
        public GameObject[] targets = new GameObject[0];

        void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
            var gm = GameManager.Instance;
            if (gm != null && gm.Session != null) Refresh(gm.Session.World);
        }

        void OnDisable() => All.Remove(this);

        public void Refresh(WorldState w)
        {
            if (w == null) return;
            Apply(Conditions.Evaluate(condition, w));
        }

        public void Apply(bool visible)
        {
            if (targets != null && targets.Length > 0)
            {
                foreach (var t in targets)
                    if (t != null && t.activeSelf != visible) t.SetActive(visible);
                return;
            }
            for (int i = 0; i < transform.childCount; i++)
            {
                var c = transform.GetChild(i).gameObject;
                if (c.activeSelf != visible) c.SetActive(visible);
            }
        }

        public static void RefreshAll(WorldState w)
        {
            Scratch.Clear();
            Scratch.AddRange(All);
            foreach (var v in Scratch) if (v != null) v.Refresh(w);
        }
    }
}
