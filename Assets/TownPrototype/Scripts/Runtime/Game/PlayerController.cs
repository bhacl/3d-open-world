using UnityEngine;

namespace TownPrototype
{
    /// <summary>WASD / arrow keys move relative to the camera; Shift runs.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public float walkSpeed = 3.4f;
        public float runSpeed = 5.8f;
        public float turnSpeed = 720f;
        public float gravity = 20f;
        public Transform cameraTransform;

        CharacterController controller;
        CharacterVisual visual;
        float verticalVelocity;
        MountController activeMount;
        Vector3 defaultVisualLocalPos;
        float stepTimer;

        public bool InputEnabled { get; set; } = true;
        public bool IsMounted => activeMount != null;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            visual = GetComponentInChildren<CharacterVisual>();
            if (visual != null) defaultVisualLocalPos = visual.transform.localPosition;
        }

        public void SetMounted(bool mounted, MountController mount)
        {
            activeMount = mounted ? mount : null;
            if (visual != null)
            {
                visual.seatOffset = mounted && mount != null
                    ? new Vector3(0f, mount.riderSeatHeight, mount.riderSeatBackOffset)
                    : Vector3.zero;
                visual.transform.localPosition = defaultVisualLocalPos + visual.seatOffset;
            }
        }

        void Start()
        {
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector2 input = InputEnabled ? InputReader.Move() : Vector2.zero;

            Vector3 forward = Vector3.forward, right = Vector3.right;
            if (cameraTransform != null)
            {
                forward = cameraTransform.forward; forward.y = 0f;
                right = cameraTransform.right; right.y = 0f;
                if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
                forward.Normalize();
                right.Normalize();
            }

            Vector3 dir = forward * input.y + right * input.x;
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            bool running = InputReader.Run();
            float speed = activeMount != null
                ? (running ? activeMount.mountedGallopSpeed : activeMount.mountedWalkSpeed)
                : (running ? runSpeed : walkSpeed);

            if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -1f;
            verticalVelocity -= gravity * dt;
            Vector3 velocity = dir * speed;
            velocity.y = verticalVelocity;
            if (controller.enabled) controller.Move(velocity * dt);

            bool moving = dir.sqrMagnitude > 0.01f;
            if (moving)
            {
                var target = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z));
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * dt);
            }
            if (visual != null)
            {
                if (activeMount != null) visual.SetMode(AnimMode.Ride, moving ? Mathf.Clamp(speed / activeMount.mountedWalkSpeed, 0.7f, 1.6f) : 0.35f);
                else visual.SetMode(moving ? AnimMode.Walk : AnimMode.Idle, moving ? speed / walkSpeed : 1f);
            }
            if (moving && controller.isGrounded)
            {
                stepTimer -= dt;
                if (stepTimer <= 0f)
                {
                    TownAudioManager.PlayFootstep(running, activeMount != null);
                    stepTimer = activeMount != null ? (running ? 0.24f : 0.34f) : (running ? 0.30f : 0.42f);
                }
            }
            else
            {
                stepTimer = 0.08f;
            }
        }

        public void Teleport(Vector3 position, float yaw)
        {
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            controller.enabled = wasEnabled;
            verticalVelocity = 0f;
        }

        public void FaceTowards(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d);
        }
    }
}
