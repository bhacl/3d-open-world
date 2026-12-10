using UnityEngine;
using UnityEngine.Rendering;

namespace TownPrototype
{
    /// <summary>Vibrant Ghibli-inspired sunlit daytime sky with Trilight ambient bounce and cozy evening glow.</summary>
    public class DayNightLighting : MonoBehaviour
    {
        public Light sun;
        public Camera targetCamera;
        public bool controlFog = true;
        [Tooltip("Minute of the day used before the game session starts (07:00 = 420).")]
        public float previewMinute = 420f;
        float lastAppliedMinute = -999f;

        struct Key
        {
            public float minute, elevation, yaw, intensity;
            public Color sun, skyAmbient, equatorAmbient, groundAmbient, sky;
            public Key(float minute, float elevation, float yaw, float intensity, Color sun,
                Color skyAmbient, Color equatorAmbient, Color groundAmbient, Color sky)
            {
                this.minute = minute; this.elevation = elevation; this.yaw = yaw; this.intensity = intensity;
                this.sun = sun; this.skyAmbient = skyAmbient; this.equatorAmbient = equatorAmbient;
                this.groundAmbient = groundAmbient; this.sky = sky;
            }
        }

        static readonly Key[] Keys =
        {
            // Dawn 06:00 — rosy peach sunrise
            new Key(360f, 16f, -52f, 0.92f, new Color(1.00f, 0.82f, 0.64f),
                new Color(0.68f, 0.78f, 0.98f), new Color(0.95f, 0.80f, 0.72f), new Color(0.56f, 0.66f, 0.56f),
                new Color(0.96f, 0.79f, 0.70f)),
            // Morning 08:00 — bright crisp azure morning
            new Key(480f, 36f, -34f, 1.22f, new Color(1.00f, 0.96f, 0.88f),
                new Color(0.66f, 0.86f, 1.00f), new Color(0.92f, 0.92f, 0.86f), new Color(0.56f, 0.76f, 0.54f),
                new Color(0.50f, 0.83f, 0.99f)),
            // Noon 13:00 — sparkling vivid summer-spring sky
            new Key(780f, 56f, -8f, 1.32f, new Color(1.00f, 0.98f, 0.93f),
                new Color(0.62f, 0.87f, 1.00f), new Color(0.95f, 0.95f, 0.90f), new Color(0.60f, 0.82f, 0.56f),
                new Color(0.42f, 0.79f, 1.00f)),
            // Afternoon 17:00 — golden honey afternoon
            new Key(1020f, 34f, 34f, 1.18f, new Color(1.00f, 0.89f, 0.68f),
                new Color(0.68f, 0.82f, 0.98f), new Color(0.96f, 0.85f, 0.72f), new Color(0.60f, 0.72f, 0.50f),
                new Color(0.66f, 0.84f, 0.97f)),
            // Sunset 19:00 — coral-gold fairy-tale dusk
            new Key(1140f, 16f, 54f, 0.88f, new Color(1.00f, 0.66f, 0.46f),
                new Color(0.58f, 0.54f, 0.82f), new Color(0.96f, 0.64f, 0.52f), new Color(0.48f, 0.44f, 0.48f),
                new Color(0.98f, 0.63f, 0.52f)),
            // Evening 21:00 — cozy violet-blue twilight
            new Key(1260f, 38f, 30f, 0.42f, new Color(0.58f, 0.68f, 0.96f),
                new Color(0.28f, 0.34f, 0.58f), new Color(0.32f, 0.32f, 0.48f), new Color(0.22f, 0.28f, 0.34f),
                new Color(0.18f, 0.24f, 0.44f)),
            // Night 23:00 — dreamy starlight indigo
            new Key(1380f, 42f, 30f, 0.34f, new Color(0.50f, 0.62f, 0.94f),
                new Color(0.22f, 0.28f, 0.50f), new Color(0.24f, 0.26f, 0.42f), new Color(0.18f, 0.22f, 0.30f),
                new Color(0.12f, 0.16f, 0.34f)),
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
            if (Mathf.Abs(minute - lastAppliedMinute) < 0.04f) return;
            lastAppliedMinute = minute;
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
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = k.skyAmbient;
            RenderSettings.ambientEquatorColor = k.equatorAmbient;
            RenderSettings.ambientGroundColor = k.groundAmbient;
            if (targetCamera != null)
            {
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = k.sky;
            }
            if (controlFog)
            {
                RenderSettings.fogColor = Color.Lerp(k.sky, new Color(0.95f, 0.97f, 1.0f), 0.18f);
                RenderSettings.fogStartDistance = 42f;
                RenderSettings.fogEndDistance = 155f;
            }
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
                    Color.Lerp(a.skyAmbient, b.skyAmbient, t),
                    Color.Lerp(a.equatorAmbient, b.equatorAmbient, t),
                    Color.Lerp(a.groundAmbient, b.groundAmbient, t),
                    Color.Lerp(a.sky, b.sky, t));
                return;
            }
            result = Keys[Keys.Length - 1];
        }
    }
}
