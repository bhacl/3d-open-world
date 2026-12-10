using UnityEngine;

namespace TownPrototype
{
    public enum CameraViewMode { ThirdPerson, TopDown }

    public enum MouseLookMode { Always, HoldRightButton }

    /// <summary>
    /// The gameplay camera. Put it on the Main Camera.
    ///  - Third person (default): orbits behind the player. Mouse looks around, wheel zooms, it pulls in
    ///    instead of passing through walls, and frames both speakers during conversations.
    ///  - Top-down: the angled overview from the first build. V switches between the two.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class GameCameraRig : MonoBehaviour
    {
        public static GameCameraRig Main { get; private set; }

        public Transform target;
        public CameraViewMode mode = CameraViewMode.ThirdPerson;

        [Header("Third person")]
        public float thirdPersonDistance = 5.5f;
        public float thirdPersonMinDistance = 2.5f;
        public float thirdPersonMaxDistance = 9f;
        public float thirdPersonZoomStep = 0.7f;
        [Range(-30f, 80f)] public float thirdPersonPitch = 18f;
        public float minPitch = -10f;
        public float maxPitch = 70f;
        public float thirdPersonFieldOfView = 55f;
        [Tooltip("Height of the point the camera orbits around (roughly the head of a 1.4 m character).")]
        public float pivotHeight = 1.25f;
        [Tooltip("Sideways offset so the player sits slightly left of centre.")]
        public float shoulderOffset = 0.35f;
        public MouseLookMode mouseLook = MouseLookMode.Always;
        [Tooltip("Degrees per pixel of mouse movement.")]
        public float mouseSensitivity = 0.12f;
        [Tooltip("Hide and lock the cursor while looking around (released for dialogue, the quest log, or while holding Left Alt).")]
        public bool lockCursor = true;
        public float collisionRadius = 0.25f;
        public float conversationDistance = 4.2f;
        public float conversationPitch = 10f;

        [Header("Top-down (V)")]
        [Range(25f, 80f)] public float pitch = 48f;
        public float distance = 15f;
        public float minDistance = 7f;
        public float maxDistance = 24f;
        public float fieldOfView = 35f;
        public Vector3 focusOffset = new Vector3(0f, 0.9f, 0f);
        public float zoomStep = 1.6f;
        public float mouseRotateSensitivity = 0.25f;

        [Header("Shared")]
        public float yaw;
        public float followSmoothTime = 0.12f;
        public float zoomSmooth = 10f;
        public float keyRotateSpeed = 90f;
        public float gamepadLookSpeed = 140f;

        Camera cam;
        Vector3 focus;
        Vector3 focusVelocity;
        float tpTargetDistance, tpDistance, tpPitch, appliedPitch, collisionDistance;
        float tdTargetDistance, tdDistance;
        float currentFov;
        Transform conversationPartner;
        readonly RaycastHit[] hits = new RaycastHit[16];

        public bool InputEnabled { get; set; } = true;
        /// <summary>Mouse look (third person). The GameManager turns it off while UI is open.</summary>
        public bool LookEnabled { get; set; } = true;
        /// <summary>Gentle scenic town orbit shown behind the Home Screen before play begins.</summary>
        public bool HomeOrbitMode { get; set; }
        float homeOrbitYaw = -22f;
        public bool IsTopDown => mode == CameraViewMode.TopDown;
        public float Yaw => yaw;
        public float Pitch => IsTopDown ? pitch : tpPitch;
        public float Distance => IsTopDown ? tdTargetDistance : tpTargetDistance;
        float TargetFov => ComputeAspectAdaptedFov(IsTopDown ? fieldOfView : thirdPersonFieldOfView);

        float ComputeAspectAdaptedFov(float baseFov)
        {
            if (cam == null) return baseFov;
            float aspect = Mathf.Max(0.35f, cam.aspect);
            // Portrait screens narrow horizontal sight drastically under fixed vertical FOV; widen vertically so the street stays readable.
            if (aspect < 1.0f)
            {
                float targetHorizontalRad = Mathf.Deg2Rad * (IsTopDown ? 56f : 68f);
                float vertRad = 2f * Mathf.Atan(Mathf.Tan(targetHorizontalRad * 0.5f) / aspect);
                return Mathf.Clamp(vertRad * Mathf.Rad2Deg, baseFov, IsTopDown ? 56f : 76f);
            }
            // Ultra-wide mobile landscape (19.5:9 ~ 21:9): gently tighten FOV by up to 3 deg to reduce edge stretching.
            if (aspect > 1.9f)
                return Mathf.Max(baseFov - Mathf.Clamp((aspect - 1.9f) * 6f, 0f, 3.5f), 46f);
            return baseFov;
        }

        void Awake()
        {
            cam = GetComponent<Camera>();
            Main = this;
            tpTargetDistance = tpDistance = collisionDistance = thirdPersonDistance;
            tdTargetDistance = tdDistance = distance;
            tpPitch = appliedPitch = thirdPersonPitch;
        }

        void OnDestroy()
        {
            if (Main == this) Main = null;
        }

        void Start()
        {
            if (!IsTopDown && target != null) yaw = target.eulerAngles.y;
            currentFov = TargetFov;
            cam.fieldOfView = currentFov;
            SnapToTarget();
        }

        public void ToggleMode()
        {
            mode = IsTopDown ? CameraViewMode.ThirdPerson : CameraViewMode.TopDown;
            if (!IsTopDown) collisionDistance = tpDistance;
        }

        public void BeginConversation(Transform partner) => conversationPartner = partner;
        public void EndConversation() => conversationPartner = null;

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (HomeOrbitMode)
            {
                homeOrbitYaw += dt * 4.5f;
                ComputePose(new Vector3(4f, 1.8f, -2f), homeOrbitYaw, 24f, 22f, out var hPos, out var hRot);
                transform.SetPositionAndRotation(hPos, hRot);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 48f, 1f - Mathf.Exp(-4f * dt));
                return;
            }
            HandleInput(dt);
            if (target == null) return;
            if (IsTopDown) UpdateTopDown(dt, false);
            else UpdateThirdPerson(dt, false);
            currentFov = Mathf.Lerp(currentFov, TargetFov, 1f - Mathf.Exp(-8f * dt));
            cam.fieldOfView = currentFov;
        }

        void HandleInput(float dt)
        {
            if (!InputEnabled) return;
            int zoom = InputReader.ZoomStep();
            if (zoom != 0)
            {
                if (IsTopDown) tdTargetDistance = Mathf.Clamp(tdTargetDistance - zoom * zoomStep, minDistance, maxDistance);
                else tpTargetDistance = Mathf.Clamp(tpTargetDistance - zoom * thirdPersonZoomStep, thirdPersonMinDistance, thirdPersonMaxDistance);
            }

            float pinchZoom = InputReader.ConsumeTouchZoom();
            if (Mathf.Abs(pinchZoom) > 0.0001f)
            {
                if (IsTopDown) tdTargetDistance = Mathf.Clamp(tdTargetDistance - pinchZoom * 8f, minDistance, maxDistance);
                else tpTargetDistance = Mathf.Clamp(tpTargetDistance - pinchZoom * 4.5f, thirdPersonMinDistance, thirdPersonMaxDistance);
            }

            yaw += InputReader.RotateKeys() * keyRotateSpeed * dt;
            Vector2 stick = InputReader.LookStick();
            yaw += stick.x * gamepadLookSpeed * dt;

            Vector2 swipe = InputReader.ConsumeTouchLook();
            if (LookEnabled && conversationPartner == null && swipe.sqrMagnitude > 0f)
            {
                // Normalize swipe sensitivity to screen height so turning speed feels identical across DPR & phone resolutions.
                float touchSens = 210f / Mathf.Max(360f, Screen.height);
                yaw += swipe.x * touchSens;
                if (!IsTopDown) tpPitch = Mathf.Clamp(tpPitch - swipe.y * touchSens, minPitch, maxPitch);
            }

            if (IsTopDown)
            {
                if (InputReader.OrbitHeld()) yaw += InputReader.MouseDelta().x * mouseRotateSensitivity;
                return;
            }

            tpPitch = Mathf.Clamp(tpPitch - stick.y * gamepadLookSpeed * dt, minPitch, maxPitch);
            bool look = LookEnabled && conversationPartner == null && !InputReader.FreeCursorHeld() &&
                        (mouseLook == MouseLookMode.Always || InputReader.OrbitHeld());
            if (look)
            {
                Vector2 d = InputReader.MouseDelta();
                yaw += d.x * mouseSensitivity;
                tpPitch = Mathf.Clamp(tpPitch - d.y * mouseSensitivity, minPitch, maxPitch);
            }
        }

        void UpdateThirdPerson(float dt, bool snap)
        {
            bool portrait = cam != null && cam.aspect < 1.0f;
            float wantDistance = tpTargetDistance + (portrait ? 1.15f : 0f);
            float wantPitch = tpPitch;
            Vector3 anchor = target.position;
            if (conversationPartner != null)
            {
                bool playerWalkingAway = InputReader.Move().sqrMagnitude > 0.04f;
                Vector3 to = conversationPartner.position - target.position;
                to.y = 0f;
                if (!playerWalkingAway && to.sqrMagnitude > 0.01f)
                {
                    float wantYaw = Quaternion.LookRotation(to).eulerAngles.y + 25f;
                    yaw = snap ? wantYaw : Mathf.LerpAngle(yaw, wantYaw, 1f - Mathf.Exp(-4f * dt));
                }
                anchor = playerWalkingAway
                    ? target.position
                    : Vector3.Lerp(target.position, conversationPartner.position, 0.45f);
                wantDistance = playerWalkingAway ? tpTargetDistance : conversationDistance;
                wantPitch = playerWalkingAway ? tpPitch : conversationPitch;
            }

            Vector3 desiredFocus = anchor + Vector3.up * pivotHeight;
            if (snap)
            {
                focus = desiredFocus;
                focusVelocity = Vector3.zero;
                tpDistance = wantDistance;
                appliedPitch = wantPitch;
            }
            else
            {
                focus = Vector3.SmoothDamp(focus, desiredFocus, ref focusVelocity, followSmoothTime);
                tpDistance = Mathf.Lerp(tpDistance, wantDistance, 1f - Mathf.Exp(-zoomSmooth * dt));
                appliedPitch = Mathf.Lerp(appliedPitch, wantPitch, 1f - Mathf.Exp(-15f * dt));
            }

            var rot = Quaternion.Euler(appliedPitch, yaw, 0f);
            float effectiveShoulder = (cam != null && cam.aspect < 1.0f) ? shoulderOffset * 0.35f : shoulderOffset;
            Vector3 pivot = focus + rot * Vector3.right * effectiveShoulder;
            float d = CollisionDistance(pivot, rot * Vector3.back, tpDistance, snap, dt);
            transform.SetPositionAndRotation(pivot - rot * Vector3.forward * d, rot);
        }

        void UpdateTopDown(float dt, bool snap)
        {
            Vector3 desiredFocus = target.position + focusOffset;
            if (snap)
            {
                focus = desiredFocus;
                focusVelocity = Vector3.zero;
                tdDistance = tdTargetDistance;
            }
            else
            {
                focus = Vector3.SmoothDamp(focus, desiredFocus, ref focusVelocity, followSmoothTime);
                tdDistance = Mathf.Lerp(tdDistance, tdTargetDistance, 1f - Mathf.Exp(-zoomSmooth * dt));
            }
            ComputePose(focus, yaw, pitch, tdDistance, out var pos, out var rot);
            transform.SetPositionAndRotation(pos, rot);
        }

        /// <summary>Pulls the camera in front of walls; lets it ease back out afterwards.</summary>
        float CollisionDistance(Vector3 pivot, Vector3 direction, float wanted, bool snap, float dt)
        {
            float best = wanted;
            int count = Physics.SphereCastNonAlloc(pivot, collisionRadius, direction, hits, wanted, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                if (h.distance <= 0f || h.collider == null) continue;
                if (h.collider.GetComponentInParent<PlayerController>() != null) continue;
                if (h.collider.GetComponentInParent<NpcAgent>() != null) continue;
                best = Mathf.Min(best, Mathf.Max(0.6f, h.distance - 0.05f));
            }
            if (snap || best < collisionDistance) collisionDistance = best;
            else collisionDistance = Mathf.Lerp(collisionDistance, best, 1f - Mathf.Exp(-6f * dt));
            return collisionDistance;
        }

        public void SnapToTarget()
        {
            if (target == null) return;
            if (IsTopDown) UpdateTopDown(0f, true);
            else UpdateThirdPerson(0f, true);
        }

        /// <summary>Restores a saved view.</summary>
        public void RestoreView(CameraViewMode newMode, float newYaw, float newPitch, float newDistance)
        {
            mode = newMode;
            yaw = newYaw;
            if (IsTopDown) tdTargetDistance = Mathf.Clamp(newDistance, minDistance, maxDistance);
            else
            {
                tpPitch = Mathf.Clamp(newPitch, minPitch, maxPitch);
                tpTargetDistance = Mathf.Clamp(newDistance, thirdPersonMinDistance, thirdPersonMaxDistance);
            }
            SnapToTarget();
        }

        /// <summary>Back to the default framing behind (or above) the player.</summary>
        public void ResetView()
        {
            yaw = !IsTopDown && target != null ? target.eulerAngles.y : 0f;
            tpPitch = thirdPersonPitch;
            tpTargetDistance = thirdPersonDistance;
            tdTargetDistance = distance;
            conversationPartner = null;
            SnapToTarget();
        }

        /// <summary>Orbit pose around a focus point (used by the top-down view and the editor's sample capture).</summary>
        public static void ComputePose(Vector3 focusPoint, float yaw, float pitch, float distance, out Vector3 position, out Quaternion rotation)
        {
            rotation = Quaternion.Euler(pitch, yaw, 0f);
            position = focusPoint - rotation * Vector3.forward * distance;
        }

        /// <summary>Default third-person pose behind a character, without wall collision (editor sample capture).</summary>
        public void ComputeThirdPersonPose(Vector3 characterPosition, float yawDegrees, out Vector3 position, out Quaternion rotation)
        {
            rotation = Quaternion.Euler(thirdPersonPitch, yawDegrees, 0f);
            Vector3 pivot = characterPosition + Vector3.up * pivotHeight + rotation * Vector3.right * shoulderOffset;
            position = pivot - rotation * Vector3.forward * thirdPersonDistance;
        }
    }
}
