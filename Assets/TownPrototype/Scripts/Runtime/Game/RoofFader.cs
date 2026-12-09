using UnityEngine;
using UnityEngine.Rendering;

namespace TownPrototype
{
    /// <summary>
    /// Top-down cut-away: in the top-down view, while the player is near, the listed roof renderers stop drawing
    /// but keep casting shadows, so residents under a canopy or awning stay visible. Inactive in the third-person view.
    /// </summary>
    public class RoofFader : MonoBehaviour
    {
        public Renderer[] renderers = new Renderer[0];
        [Tooltip("Horizontal distance from this object at which the roof is cut away.")]
        public float radius = 7f;

        Transform player;
        bool faded;

        void Update()
        {
            if (player == null)
            {
                var gm = GameManager.Instance;
                if (gm == null || gm.Player == null) return;
                player = gm.Player.transform;
            }
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            var rig = GameCameraRig.Main;
            bool inside = rig != null && rig.IsTopDown && d.sqrMagnitude < radius * radius;
            if (inside == faded) return;
            faded = inside;
            foreach (var r in renderers)
                if (r != null) r.shadowCastingMode = faded ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        void OnDisable()
        {
            if (!faded) return;
            faded = false;
            foreach (var r in renderers)
                if (r != null) r.shadowCastingMode = ShadowCastingMode.On;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
