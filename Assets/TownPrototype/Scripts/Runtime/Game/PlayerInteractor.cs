using UnityEngine;

namespace TownPrototype
{
    /// <summary>Picks the nearest available Interactable in front of the player, shows the prompt and handles E / F.</summary>
    public class PlayerInteractor : MonoBehaviour
    {
        [Tooltip("How strongly objects in front of the player are preferred over closer ones behind.")]
        public float forwardBias = 0.8f;

        public Interactable Current { get; private set; }

        public void TriggerCurrent()
        {
            var gm = GameManager.Instance;
            if (Current != null && gm != null && gm.IsReady && !gm.IsBusy && !gm.IsPausedOrMenu &&
                (gm.Dialogue == null || !gm.Dialogue.IsOpen))
            {
                gm.Interact(Current);
            }
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsReady) return;

            var dialogue = gm.Dialogue;
            bool blocked = gm.IsBusy || gm.IsPausedOrMenu || dialogue == null || dialogue.IsOpen || Time.frameCount == dialogue.ClosedFrame;
            Current = blocked ? null : FindBest(gm.Session.World);

            var prompt = gm.Prompt;
            if (prompt != null)
            {
                if (Current != null) prompt.Show(Current.GetPrompt());
                else prompt.Hide();
            }

            if (Current != null && InputReader.InteractPressed()) gm.Interact(Current);
        }

        Interactable FindBest(WorldState w)
        {
            Interactable best = null;
            float bestScore = float.MaxValue;
            Vector3 p = transform.position;
            Vector3 f = transform.forward;
            foreach (var i in Interactable.All)
            {
                if (i == null || !i.IsAvailable(w)) continue;
                Vector3 d = i.Position - p;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > i.radius) continue;
                float facing = dist > 0.01f ? Vector3.Dot(f, d / dist) : 1f;
                float score = dist - facing * forwardBias;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }
            return best;
        }
    }
}
