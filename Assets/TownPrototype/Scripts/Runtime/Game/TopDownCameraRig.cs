using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Angled top-down follow camera. Put it on the Main Camera.
    /// Mouse wheel zooms, right mouse drag or Z / C rotates.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class TopDownCameraRig : MonoBehaviour
    {
        public Transform target;
        [Range(25f, 80f)] public float pitch = 48f;
        public float yaw;
        public float distance = 15f;
        public float minDistance = 7f;
        public float maxDistance = 24f;
        public float fieldOfView = 35f;
        public Vector3 focusOffset = new Vector3(0f, 0.9f, 0f);
        public float followSmoothTime = 0.15f;
        public float zoomStep = 1.6f;
        public float zoomSmooth = 10f;
        public float keyRotateSpeed = 90f;
        public float mouseRotateSensitivity = 0.25f;

        Camera cam;
        Vector3 focus;
        Vector3 focusVelocity;
        float targetDistance;

        public bool InputEnabled { get; set; } = true;
        public float Yaw => yaw;
        public float Distance => targetDistance;

        void Awake()
        {
            cam = GetComponent<Camera>();
            targetDistance = distance;
        }

        void Start()
        {
            cam.fieldOfView = fieldOfView;
            SnapToTarget();
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (InputEnabled)
            {
                int zoom = InputReader.ZoomStep();
                if (zoom != 0) targetDistance = Mathf.Clamp(targetDistance - zoom * zoomStep, minDistance, maxDistance);
                yaw += InputReader.RotateKeys() * keyRotateSpeed * dt;
                if (InputReader.OrbitHeld()) yaw += InputReader.MouseDelta().x * mouseRotateSensitivity;
            }

            distance = Mathf.Lerp(distance, targetDistance, 1f - Mathf.Exp(-zoomSmooth * dt));
            if (target != null) focus = Vector3.SmoothDamp(focus, target.position + focusOffset, ref focusVelocity, followSmoothTime);
            ApplyPose();
        }

        public void SnapToTarget()
        {
            if (target != null) focus = target.position + focusOffset;
            focusVelocity = Vector3.zero;
            distance = targetDistance;
            ApplyPose();
        }

        public void SetView(float newYaw, float newDistance)
        {
            yaw = newYaw;
            targetDistance = Mathf.Clamp(newDistance > 0f ? newDistance : targetDistance, minDistance, maxDistance);
            distance = targetDistance;
        }

        void ApplyPose()
        {
            ComputePose(focus, yaw, pitch, distance, out var pos, out var rot);
            transform.SetPositionAndRotation(pos, rot);
        }

        /// <summary>The camera pose for a focus point. Shared with the editor's sample-shot capture.</summary>
        public static void ComputePose(Vector3 focusPoint, float yaw, float pitch, float distance, out Vector3 position, out Quaternion rotation)
        {
            rotation = Quaternion.Euler(pitch, yaw, 0f);
            position = focusPoint - rotation * Vector3.forward * distance;
        }
    }
}
