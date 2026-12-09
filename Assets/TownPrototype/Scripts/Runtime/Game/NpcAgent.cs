using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Presents one resident: walks to wherever the simulation says they are, plays the activity animation,
    /// shows the right held prop, hides them indoors at night. All decisions come from WorldState;
    /// this component never changes the world.
    /// </summary>
    [RequireComponent(typeof(Interactable))]
    public class NpcAgent : MonoBehaviour
    {
        public static readonly List<NpcAgent> All = new List<NpcAgent>();

        public string npcId;
        public float walkSpeed = 1.8f;
        public float turnSpeed = 540f;
        [Tooltip("Child that holds the replaceable visual prefab instance.")]
        public Transform visualRoot;
        [Tooltip("Child whose children are held props named hammer, broom, hoe, watering_can, book, trowel, paper.")]
        public Transform heldPropsRoot;

        CharacterVisual visual;
        ScheduleEntry entry;
        LocationAnchor targetAnchor;
        LocationAnchor lastAnchor;
        readonly List<Vector3> path = new List<Vector3>();
        bool hidden;
        Transform talkTarget;
        string shownProp;

        public string CurrentActivity => entry != null ? entry.activity : null;
        public string CurrentLocation => targetAnchor != null ? targetAnchor.locationId : null;
        public bool IsMoving => path.Count > 0 && talkTarget == null;
        public bool IsAtTarget => path.Count == 0;
        public bool CanTalk => !hidden;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Awake()
        {
            if (visualRoot == null) visualRoot = transform.Find("Visual");
            if (heldPropsRoot == null) heldPropsRoot = transform.Find("HeldProps");
            visual = visualRoot != null ? visualRoot.GetComponentInChildren<CharacterVisual>() : GetComponentInChildren<CharacterVisual>();
            var interactable = GetComponent<Interactable>();
            if (interactable != null && string.IsNullOrEmpty(interactable.targetId)) interactable.targetId = npcId;
        }

        /// <summary>Side-by-side slot (metres along the anchor's right axis) at shared places.</summary>
        float SlotOffset()
        {
            switch (npcId)
            {
                case "rowan": return -0.65f;
                case "mabel": return 0.65f;
                default: return 0f;
            }
        }

        Vector3 StandPoint(LocationAnchor anchor)
        {
            var p = anchor.transform.position;
            return anchor.shared ? p + anchor.transform.right * SlotOffset() : p;
        }

        Vector3 ArrivalFacing(LocationAnchor anchor)
        {
            if (!anchor.shared || Mathf.Abs(SlotOffset()) < 0.01f) return anchor.transform.forward;
            Vector3 toCenter = anchor.transform.position - StandPoint(anchor);
            return toCenter.normalized * 0.8f + anchor.transform.forward * 0.5f;
        }

        public static NpcAgent Find(string id)
        {
            foreach (var a in All) if (a.npcId == id) return a;
            return null;
        }

        /// <summary>Re-reads the schedule. With snap, the resident is placed at the destination immediately (load, new day).</summary>
        public void RefreshSchedule(WorldState w, bool snap)
        {
            var def = TownDatabase.GetNpc(npcId);
            if (def == null || w == null) return;
            var newEntry = WorldSimulation.Resolve(def, w, w.minute);
            var anchor = LocationAnchor.Find(newEntry.location ?? def.homeLocation);
            bool activityChanged = entry == null || newEntry.activity != entry.activity;
            entry = newEntry;

            if (anchor == null)
            {
                if (snap) Debug.LogWarning($"[TownPrototype] No LocationAnchor for '{newEntry.location}' ({npcId}).");
                return;
            }

            if (snap)
            {
                path.Clear();
                transform.SetPositionAndRotation(StandPoint(anchor), Quaternion.LookRotation(Flat(ArrivalFacing(anchor))));
                lastAnchor = anchor;
                targetAnchor = anchor;
                SetHidden(entry.activity == ActivityCatalog.HomeInside);
                return;
            }

            if (anchor != targetAnchor)
            {
                if (hidden) SetHidden(false);
                BuildPath(anchor);
                lastAnchor = targetAnchor;
                targetAnchor = anchor;
            }
            else if (activityChanged && entry.activity != ActivityCatalog.HomeInside && hidden)
            {
                SetHidden(false);
            }
        }

        void BuildPath(LocationAnchor destination)
        {
            path.Clear();
            Vector3 pos = transform.position;
            var from = targetAnchor;
            bool sameArea = from != null && !string.IsNullOrEmpty(from.area) && from.area == destination.area;
            if (!sameArea)
            {
                if (from != null && Vector3.Distance(pos, from.transform.position) < 1.5f) from.AppendApproachOut(path);
                destination.AppendApproachIn(path);
            }
            path.Add(StandPoint(destination));
        }

        public void BeginTalk(Transform player) => talkTarget = player;
        public void EndTalk() => talkTarget = null;

        void SetHidden(bool value)
        {
            hidden = value;
            if (visualRoot != null) visualRoot.gameObject.SetActive(!value);
            if (heldPropsRoot != null) heldPropsRoot.gameObject.SetActive(!value);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool moving = false;

            if (talkTarget != null)
            {
                FaceDirection(talkTarget.position - transform.position, dt);
            }
            else if (path.Count > 0)
            {
                Vector3 next = path[0];
                Vector3 to = next - transform.position;
                to.y = 0f;
                float step = walkSpeed * dt;
                if (to.magnitude <= step)
                {
                    transform.position = new Vector3(next.x, transform.position.y, next.z);
                    path.RemoveAt(0);
                }
                else
                {
                    transform.position += to.normalized * step;
                    FaceDirection(to, dt);
                }
                moving = true;
                if (path.Count == 0 && entry != null && entry.activity == ActivityCatalog.HomeInside) SetHidden(true);
            }
            else if (targetAnchor != null)
            {
                FaceDirection(ArrivalFacing(targetAnchor), dt);
            }

            if (visual != null)
            {
                AnimMode mode = talkTarget != null ? AnimMode.Talk : moving ? AnimMode.Walk : ActivityCatalog.ModeFor(CurrentActivity);
                visual.SetMode(mode);
            }
            UpdateHeldProp(moving);
        }

        void LateUpdate()
        {
            if (heldPropsRoot == null || visual == null || visual.HandSocket == null) return;
            heldPropsRoot.SetPositionAndRotation(visual.HandSocket.position, visual.HandSocket.rotation);
        }

        void UpdateHeldProp(bool moving)
        {
            if (heldPropsRoot == null) return;
            string wanted = ActivityCatalog.HeldPropFor(CurrentActivity);
            if (moving && !ActivityCatalog.CarryWhileWalking(CurrentActivity)) wanted = null;
            if (talkTarget != null && !ActivityCatalog.CarryWhileWalking(CurrentActivity)) wanted = null;
            if (wanted == shownProp) return;
            shownProp = wanted;
            for (int i = 0; i < heldPropsRoot.childCount; i++)
            {
                var child = heldPropsRoot.GetChild(i);
                child.gameObject.SetActive(child.name == wanted);
            }
        }

        void FaceDirection(Vector3 dir, float dt)
        {
            dir = Flat(dir);
            if (dir.sqrMagnitude < 0.0001f) return;
            var target = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * dt);
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude < 0.0001f ? Vector3.forward : v.normalized;
        }
    }
}
