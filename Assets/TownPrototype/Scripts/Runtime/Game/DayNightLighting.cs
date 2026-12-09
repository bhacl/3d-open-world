using UnityEngine;

namespace TownPrototype
{
    /// <summary>Soft daytime light that warms toward evening; window lights come on after 18:00.</summary>
    public class DayNightLighting : MonoBehaviour
    {
        public Light sun;
        public Camera targetCamera;
        public bool controlFog = true;
        [Tooltip("Minute of the day used before the game session starts (07:00 = 420).")]
        public float previewMinute = 420f;

        struct Key
        {
            public float minute, elevation, yaw, intensity;
            public Color sun, ambient, sky;
            public Key(float minute, float elevation, float yaw, float intensity, Color sun, Color ambient, Color sky)
            {
                this.minute = minute; this.elevation = elevation; this.yaw = yaw; this.intensity = intensity;
                this.sun = sun; this.ambient = ambient; this.sky = sky;
            }
        }

        static readonly Key[] Keys =
        {
            new Key(360f, 12f, -55f, 0.65f, new Color(1.00f, 0.74f, 0.52f), new Color(0.44f, 0.42f, 0.44f), new Color(0.86f, 0.76f, 0.68f)),
            new Key(480f, 30f, -35f, 1.05f, new Color(1.00f, 0.91f, 0.78f), new Color(0.60f, 0.58f, 0.55f), new Color(0.69f, 0.82f, 0.91f)),
            new Key(780f, 55f, 0f, 1.25f, new Color(1.00f, 0.97f, 0.90f), new Color(0.66f, 0.64f, 0.60f), new Color(0.63f, 0.80f, 0.93f)),
            new Key(1020f, 34f, 35f, 1.05f, new Color(1.00f, 0.86f, 0.66f), new Color(0.60f, 0.55f, 0.50f), new Color(0.80f, 0.78f, 0.76f)),
            new Key(1140f, 16f, 55f, 0.70f, new Color(1.00f, 0.62f, 0.40f), new Color(0.47f, 0.38f, 0.37f), new Color(0.93f, 0.63f, 0.48f)),
            new Key(1260f, 38f, 30f, 0.32f, new Color(0.50f, 0.56f, 0.82f), new Color(0.22f, 0.23f, 0.33f), new Color(0.17f, 0.19f, 0.31f)),
            new Key(1380f, 42f, 30f, 0.26f, new Color(0.42f, 0.50f, 0.80f), new Color(0.17f, 0.19f, 0.29f), new Color(0.09f, 0.10f, 0.20f)),
        };

        void Start()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (sun == null) sun = RenderSettings.sun;
        }

        void Update()
        {
            float minute = previewMinute;
            var gm = GameManager.Instance;
            if (gm != null && gm.Session != null)
                minute = gm.Session.World.minute + gm.MinuteFraction;
            Apply(minute);
        }

        [ContextMenu("Preview Morning (07:00)")]
        void PreviewMorning() => Apply(420f);

        [ContextMenu("Preview Evening (19:30)")]
        void PreviewEvening() => Apply(1170f);

        public void Apply(float minute)
        {
            Sample(minute, out var k);
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(k.elevation, k.yaw, 0f);
                sun.color = k.sun;
                sun.intensity = k.intensity;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = k.ambient;
            if (targetCamera != null)
            {
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = k.sky;
            }
            if (controlFog) RenderSettings.fogColor = k.sky; // matches the background so the horizon blends away
            foreach (var e in EveningLight.All) if (e != null) e.Apply(minute);
        }

        static void Sample(float minute, out Key result)
        {
            if (minute <= Keys[0].minute) { result = Keys[0]; return; }
            for (int i = 1; i < Keys.Length; i++)
            {
                if (minute > Keys[i].minute) continue;
                var a = Keys[i - 1];
                var b = Keys[i];
                float t = Mathf.SmoothStep(0f, 1f, (minute - a.minute) / (b.minute - a.minute));
                result = new Key(minute,
                    Mathf.Lerp(a.elevation, b.elevation, t),
                    Mathf.Lerp(a.yaw, b.yaw, t),
                    Mathf.Lerp(a.intensity, b.intensity, t),
                    Color.Lerp(a.sun, b.sun, t),
                    Color.Lerp(a.ambient, b.ambient, t),
                    Color.Lerp(a.sky, b.sky, t));
                return;
            }
            result = Keys[Keys.Length - 1];
        }
    }
}
