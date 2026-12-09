using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// A named place residents go to. The id must match a location id in TownDatabase.
    /// Residents face along the anchor's forward (blue) axis when they arrive.
    /// "Approach" is a point on the street used for walking between areas; its children are extra
    /// waypoints between the street and the anchor (e.g. a garden gate).
    /// </summary>
    public class LocationAnchor : MonoBehaviour
    {
        static readonly Dictionary<string, LocationAnchor> ById = new Dictionary<string, LocationAnchor>();

        public string locationId;
        [Tooltip("Anchors in the same area walk to each other directly instead of via the street.")]
        public string area;
        public Transform approach;
        [Tooltip("Several residents may be here at once; each stands in their own slot beside the anchor.")]
        public bool shared;
        [Tooltip("What work animations reach for here (anvil face, rose stem, ledger page). Defaults to a child named WorkTarget.")]
        public Transform workTarget;

        public Transform WorkTarget
        {
            get
            {
                if (workTarget == null) workTarget = transform.Find("WorkTarget");
                return workTarget;
            }
        }

        void OnEnable()
        {
            if (!string.IsNullOrEmpty(locationId)) ById[locationId] = this;
        }

        void OnDisable()
        {
            if (!string.IsNullOrEmpty(locationId) && ById.TryGetValue(locationId, out var a) && a == this) ById.Remove(locationId);
        }

        /// <summary>Street point, then the approach's children in order (e.g. through a garden gate).</summary>
        public void AppendApproachIn(List<Vector3> path)
        {
            if (approach == null) return;
            path.Add(approach.position);
            for (int i = 0; i < approach.childCount; i++) path.Add(approach.GetChild(i).position);
        }

        /// <summary>The same waypoints in reverse, for leaving this place.</summary>
        public void AppendApproachOut(List<Vector3> path)
        {
            if (approach == null) return;
            for (int i = approach.childCount - 1; i >= 0; i--) path.Add(approach.GetChild(i).position);
            path.Add(approach.position);
        }

        public static LocationAnchor Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return ById.TryGetValue(id, out var a) && a != null ? a : null;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.8f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.05f, 0.3f);
            Gizmos.DrawLine(transform.position + Vector3.up * 0.1f, transform.position + Vector3.up * 0.1f + transform.forward * 0.6f);
            if (WorkTarget != null)
            {
                Gizmos.color = new Color(1f, 0.25f, 0.25f, 0.9f);
                Gizmos.DrawWireSphere(WorkTarget.position, 0.04f);
                Gizmos.DrawLine(transform.position + Vector3.up * 0.1f, WorkTarget.position);
            }
            if (approach != null)
            {
                Gizmos.color = new Color(0.2f, 0.7f, 1f, 0.6f);
                Gizmos.DrawLine(transform.position, approach.position);
                Gizmos.DrawWireCube(approach.position, Vector3.one * 0.2f);
            }
        }
    }
}
