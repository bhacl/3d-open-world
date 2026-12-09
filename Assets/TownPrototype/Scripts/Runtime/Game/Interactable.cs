using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    public enum InteractionKind { Talk, Pickup, Sleep, NoticeBoard, Inspect }

    /// <summary>Anything the player can press E on. The nearest available one in front of the player is chosen.</summary>
    public class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new List<Interactable>();

        public InteractionKind kind = InteractionKind.Talk;
        [Tooltip("Talk: npc id. Pickup: pickup id. Inspect: discovery flag to set.")]
        public string targetId;
        [Tooltip("Prompt shown after [E]. Leave empty for a default.")]
        public string promptText;
        [Tooltip("Title of the message window for Inspect / NoticeBoard.")]
        public string title;
        [TextArea(2, 6)] public string inspectText;
        [Tooltip("Optional condition (see Conditions) that must hold for the prompt to appear.")]
        public string availableWhen;
        public float radius = 2.2f;
        public Transform focusPoint;

        NpcAgent agent;

        public Vector3 Position => focusPoint != null ? focusPoint.position : transform.position;
        public NpcAgent Agent => agent != null ? agent : (agent = GetComponent<NpcAgent>());

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public bool IsAvailable(WorldState w)
        {
            if (!isActiveAndEnabled || w == null) return false;
            if (kind == InteractionKind.Talk && (Agent == null || !Agent.CanTalk)) return false;
            if (kind == InteractionKind.Pickup)
            {
                var p = TownDatabase.GetPickup(targetId);
                if (p == null || w.HasFlag(p.takenFlag) || !Conditions.Evaluate(p.availableWhen, w)) return false;
            }
            return Conditions.Evaluate(availableWhen, w);
        }

        public string GetPrompt()
        {
            if (!string.IsNullOrEmpty(promptText)) return promptText;
            switch (kind)
            {
                case InteractionKind.Talk:
                {
                    var def = TownDatabase.GetNpc(targetId);
                    return def != null ? $"Talk to {def.displayName}  <size=22>({GameManager.RoleOf(def.id)})</size>" : "Talk";
                }
                case InteractionKind.Pickup:
                {
                    var p = TownDatabase.GetPickup(targetId);
                    return p != null ? p.promptText : "Pick up";
                }
                case InteractionKind.Sleep: return "Sleep until morning";
                case InteractionKind.NoticeBoard: return "Read the notice board";
                default: return "Look";
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.5f);
            Gizmos.DrawWireSphere(Position, radius);
        }
    }
}
