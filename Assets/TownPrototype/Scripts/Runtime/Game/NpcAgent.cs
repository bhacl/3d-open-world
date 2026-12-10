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
        [Tooltip("Child whose children are right-hand props (hammer, broom, hoe, shears, quill, ...). Names match ActivityCatalog.")]
        public Transform heldPropsRoot;
        [Tooltip("Child whose children are left-hand props (tongs, raffia, wool).")]
        public Transform heldPropsRootL;

        CharacterVisual visual;
        ScheduleEntry entry;
        LocationAnchor targetAnchor;
        LocationAnchor lastAnchor;
        readonly List<Vector3> path = new List<Vector3>();
        bool hidden;
        Transform talkTarget;
        string shownProp;
        string shownPropL;
        bool propsDirty = true;

        public string CurrentActivity => entry != null ? entry.activity : null;
        public string DisplayName => TownDatabase.NpcName(npcId);
        public CharacterVisual Visual => visual;
        public bool IsHidden => hidden;

        /// <summary>Review capture: stand still in an idle pose, hands empty, looking at the given point.</summary>
        public bool HoldForPhoto { get; set; }
        public Vector3 PhotoLookPoint { get; set; }
        public string CurrentLocation => targetAnchor != null ? targetAnchor.locationId : null;
        public bool IsMoving => path.Count > 0 && talkTarget == null;
        public bool IsAtTarget => path.Count == 0;
        public bool CanTalk => !hidden;
        /// <summary>Updated passively by active gameplay camera visibility checks; entering view never triggers AI.</summary>
        public bool IsVisibleToPlayer { get; private set; }
        public string LastVisibilityReason { get; private set; } = "uninitialized";
        float visibilityCheckTimer;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); ReleaseSlot(); }

        void Awake()
        {
            if (visualRoot == null) visualRoot = transform.Find("Visual");
            if (heldPropsRoot == null) heldPropsRoot = transform.Find("HeldProps");
            if (heldPropsRootL == null) heldPropsRootL = transform.Find("HeldPropsL");
            visual = visualRoot != null ? visualRoot.GetComponentInChildren<CharacterVisual>() : GetComponentInChildren<CharacterVisual>();
            if (visual != null) visual.AttachProps(heldPropsRoot, heldPropsRootL);
            var interactable = GetComponent<Interactable>();
            if (interactable != null && string.IsNullOrEmpty(interactable.targetId)) interactable.targetId = npcId;
        }

        // Side-by-side slots (metres along the anchor's right axis) at shared places. Whoever arrives takes the first
        // free one, so a couple at the inn table, the wedding pair on the stage and a crowd at the well don't overlap.
        static readonly float[] SlotOffsets = { -0.65f, 0.65f, -1.3f, 1.3f, 0f, -1.95f, 1.95f, -2.6f, 2.6f };
        static readonly Dictionary<LocationAnchor, string[]> Slots = new Dictionary<LocationAnchor, string[]>();
        LocationAnchor slotAnchor;
        int slot = -1;

        void ClaimSlot(LocationAnchor anchor)
        {
            if (anchor == slotAnchor && slot >= 0) return;
            ReleaseSlot();
            if (anchor == null || !anchor.shared) return;
            if (!Slots.TryGetValue(anchor, out var taken)) Slots[anchor] = taken = new string[SlotOffsets.Length];
            int preferred = npcId == "rowan" ? 0 : npcId == "mabel" ? 1 : -1;
            if (preferred >= 0 && taken[preferred] == null) slot = preferred;
            else slot = System.Array.IndexOf(taken, null);
            if (slot < 0) return;
            taken[slot] = npcId;
            slotAnchor = anchor;
        }

        void ReleaseSlot()
        {
            if (slotAnchor != null && slot >= 0 && Slots.TryGetValue(slotAnchor, out var taken) && taken[slot] == npcId)
                taken[slot] = null;
            slotAnchor = null;
            slot = -1;
        }

        float SlotOffset() => slot >= 0 ? SlotOffsets[slot] : 0f;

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

            // Away travelling, or passed away: not in town at all, so no walk home first.
            bool absent = ActivityCatalog.IsAbsent(entry.activity);
            if (snap || absent)
            {
                path.Clear();
                if (absent) ReleaseSlot(); else ClaimSlot(anchor);
                transform.SetPositionAndRotation(StandPoint(anchor), Quaternion.LookRotation(Flat(ArrivalFacing(anchor))));
                lastAnchor = anchor;
                targetAnchor = anchor;
                SetHidden(absent || entry.activity == ActivityCatalog.HomeInside);
                return;
            }

            if (anchor != targetAnchor)
            {
                if (hidden) SetHidden(false);
                ClaimSlot(anchor);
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
            if (heldPropsRootL != null) heldPropsRootL.gameObject.SetActive(!value);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool moving = false;

            if (HoldForPhoto)
            {
                // Visible even if the schedule has them indoors; GameManager.SnapWorld restores that afterwards.
                if (visualRoot != null && !visualRoot.gameObject.activeSelf) visualRoot.gameObject.SetActive(true);
                if (visual != null)
                {
                    visual.SetMode(AnimMode.Idle);
                    visual.SetWorkTarget(null);
                    visual.SetLookPoint(PhotoLookPoint);
                }
                ShowOnly(heldPropsRoot, null);
                ShowOnly(heldPropsRootL, null);
                shownProp = shownPropL = null;
                propsDirty = true;
                return;
            }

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
                bool working = !moving && talkTarget == null && targetAnchor != null;
                visual.SetWorkTarget(working ? targetAnchor.WorkTarget : null);
                visual.SetLookPoint(LookPoint(moving));
            }
            UpdateHeldProps(moving);
            UpdatePassiveVisibility(dt);
        }

        void UpdatePassiveVisibility(float dt)
        {
            visibilityCheckTimer -= dt;
            if (visibilityCheckTimer > 0f) return;
            visibilityCheckTimer = 0.15f;
            var cam = NpcVisibilityChecker.ActiveGameplayCamera();
            var player = GameManager.Instance != null && GameManager.Instance.Player != null
                ? GameManager.Instance.Player.transform
                : null;
            IsVisibleToPlayer = NpcVisibilityChecker.Evaluate(this, cam, player, NpcVisibilityChecker.DefaultMaxDistance, out var reason);
            LastVisibilityReason = reason;
        }

        void LateUpdate()
        {
            // CharacterVisual keeps the props in the hands. This is only a fallback for a replacement model
            // without CharacterVisual: put the props at a Socket_HandR / Socket_HandL if the model has them.
            if (visual != null) return;
            var socketR = visualRoot != null ? CharacterVisual.FindDeep(visualRoot, "Socket_HandR") : null;
            var socketL = visualRoot != null ? CharacterVisual.FindDeep(visualRoot, "Socket_HandL") : null;
            if (heldPropsRoot != null && socketR != null) heldPropsRoot.SetPositionAndRotation(socketR.position, socketR.rotation);
            if (heldPropsRootL != null && socketL != null) heldPropsRootL.SetPositionAndRotation(socketL.position, socketL.rotation);
        }

        /// <summary>Who to look at: the player while talking, a neighbour at the same spot while chatting.</summary>
        Vector3? LookPoint(bool moving)
        {
            if (talkTarget != null) return talkTarget.position + Vector3.up * 1.15f;
            if (moving || targetAnchor == null || !targetAnchor.shared) return null;
            NpcAgent closest = null;
            float best = 3f;
            foreach (var other in All)
            {
                if (other == this || other.hidden || other.targetAnchor != targetAnchor || other.IsMoving) continue;
                float d = Vector3.Distance(other.transform.position, transform.position);
                if (d < best) { best = d; closest = other; }
            }
            return closest != null ? closest.transform.position + Vector3.up * 1.05f : (Vector3?)null;
        }

        void UpdateHeldProps(bool moving)
        {
            bool carry = ActivityCatalog.CarryWhileWalking(CurrentActivity);
            bool handsFree = (moving || talkTarget != null) && !carry;
            string wanted = handsFree ? null : ActivityCatalog.HeldPropFor(CurrentActivity);
            string wantedL = handsFree ? null : ActivityCatalog.LeftPropFor(CurrentActivity);
            if (!propsDirty && wanted == shownProp && wantedL == shownPropL) return;
            propsDirty = false;
            shownProp = wanted;
            shownPropL = wantedL;
            var right = ShowOnly(heldPropsRoot, wanted);
            var left = ShowOnly(heldPropsRootL, wantedL);
            if (visual != null)
            {
                visual.SetPropContacts(
                    ContactIn(heldPropsRoot, right),
                    ContactIn(heldPropsRootL, left),
                    right != null ? CharacterVisual.FindDeep(right, "Snip") : null,
                    carry && wanted != null);
            }
        }

        static Transform ShowOnly(Transform root, string name)
        {
            if (root == null) return null;
            Transform shown = null;
            for (int i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                bool on = child.name == name;
                child.gameObject.SetActive(on);
                if (on) shown = child;
            }
            return shown;
        }

        /// <summary>The prop's "Contact" child (hammer face, shear tips, quill nib) in hand-socket space.</summary>
        static Vector3 ContactIn(Transform root, Transform prop)
        {
            if (root == null || prop == null) return Vector3.zero;
            var contact = CharacterVisual.FindDeep(prop, "Contact");
            return contact != null ? root.InverseTransformPoint(contact.position) : Vector3.zero;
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
