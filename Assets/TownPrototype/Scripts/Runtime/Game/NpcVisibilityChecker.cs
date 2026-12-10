using System;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Evaluates whether an NPC is genuinely visible to the player through the active gameplay camera:
    ///   1. Within max distance of the player/camera
    ///   2. Inside the active camera frustum and viewport
    ///   3. Unobstructed by walls, buildings or terrain (line-of-sight raycast from player &amp; camera)
    /// Entering the camera frame only updates NpcAgent.IsVisibleToPlayer and NEVER triggers AI requests.
    /// </summary>
    public static class NpcVisibilityChecker
    {
        public const float DefaultMaxDistance = 16f;

        /// <summary>Optional test/headless override; null in normal PlayMode so live camera + physics run.</summary>
        public static Func<string, (bool visible, string reason)> OverrideEvaluator;

        public static bool IsNpcVisible(string npcId, out string reason, float maxDistance = DefaultMaxDistance)
        {
            if (OverrideEvaluator != null)
            {
                var r = OverrideEvaluator(npcId);
                reason = r.reason;
                return r.visible;
            }
            var agent = NpcAgent.Find(npcId);
            var cam = ActiveGameplayCamera();
            var player = GameManager.Instance != null && GameManager.Instance.Player != null
                ? GameManager.Instance.Player.transform
                : null;
            return Evaluate(agent, cam, player, maxDistance, out reason);
        }

        public static Camera ActiveGameplayCamera()
        {
            if (GameCameraRig.Main != null)
            {
                var c = GameCameraRig.Main.GetComponent<Camera>();
                if (c != null && c.isActiveAndEnabled) return c;
            }
            return Camera.main;
        }

        public static bool Evaluate(NpcAgent agent, Camera cam, Transform player, float maxDistance, out string reason)
        {
            if (agent == null || agent.IsHidden || !agent.gameObject.activeInHierarchy)
            {
                reason = "npc_hidden";
                return false;
            }
            return EvaluateTransform(agent.transform, cam, player, maxDistance, out reason);
        }

        /// <summary>Pure Camera + Physics check usable both in PlayMode and in real-camera/collider EditMode tests.</summary>
        public static bool EvaluateTransform(Transform npcTransform, Camera cam, Transform player, float maxDistance, out string reason)
        {
            if (npcTransform == null || !npcTransform.gameObject.activeInHierarchy)
            {
                reason = "npc_missing";
                return false;
            }
            if (cam == null || !cam.isActiveAndEnabled)
            {
                reason = "no_camera";
                return false;
            }

            Vector3 npcPos = npcTransform.position;
            Vector3 npcChest = npcPos + Vector3.up * 1.05f;
            Vector3 refPos = player != null ? player.position : cam.transform.position;
            if (Vector3.Distance(refPos, npcPos) > maxDistance)
            {
                reason = "out_of_range";
                return false;
            }

            // Active camera frustum + viewport check
            var bounds = new Bounds(npcPos + Vector3.up * 0.85f, new Vector3(0.7f, 1.5f, 0.7f));
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            if (!GeometryUtility.TestPlanesAABB(planes, bounds))
            {
                reason = "outside_frustum";
                return false;
            }
            Vector3 vp = cam.WorldToViewportPoint(npcChest);
            if (vp.z <= 0.05f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f)
            {
                reason = "outside_viewport";
                return false;
            }

            // Line-of-sight occlusion check from player eyes (when player exists) and from active camera
            if (player != null)
            {
                Vector3 playerEye = player.position + Vector3.up * 1.2f;
                if (IsOccluded(playerEye, npcChest, player, npcTransform, out var blocker))
                {
                    reason = "occluded_player:" + blocker;
                    return false;
                }
            }
            if (IsOccluded(cam.transform.position, npcChest, player, npcTransform, out var camBlocker))
            {
                reason = "occluded_camera:" + camBlocker;
                return false;
            }

            reason = "visible";
            return true;
        }

        static bool IsOccluded(Vector3 from, Vector3 to, Transform ignorePlayer, Transform ignoreNpc, out string blockerName)
        {
            blockerName = null;
            Vector3 dir = to - from;
            float dist = dir.magnitude;
            if (dist <= 0.15f) return false;

            var hits = Physics.RaycastAll(from, dir / dist, dist - 0.1f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (h.collider == null) continue;
                var tr = h.collider.transform;
                if (ignorePlayer != null && (tr == ignorePlayer || tr.IsChildOf(ignorePlayer))) continue;
                if (ignoreNpc != null && (tr == ignoreNpc || tr.IsChildOf(ignoreNpc))) continue;
                if (tr.GetComponentInParent<PlayerController>() != null) continue;
                if (tr.GetComponentInParent<MountController>() != null) continue;
                if (tr.GetComponentInParent<NpcAgent>() != null && (ignoreNpc == null || tr.GetComponentInParent<NpcAgent>().transform == ignoreNpc)) continue;
                blockerName = h.collider.name;
                return true;
            }
            return false;
        }
    }
}
