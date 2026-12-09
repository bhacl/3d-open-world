using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// A small effect while a resident is doing a given activity here: anvil sparks on each hammer strike,
    /// rose clippings when the shears close, soil when the trowel digs, a flickering light.
    /// Bursts are triggered by the resident's CharacterVisual.ContactPulse, so they happen exactly where and when
    /// the tool makes contact. Leave npcId empty for an always-on flicker (e.g. the forge fire).
    /// </summary>
    public class ActivityEffect : MonoBehaviour
    {
        [Tooltip("Resident id, or several separated by commas (whoever of them is doing the activity here: the master or the apprentice who took over).")]
        public string npcId;
        [Tooltip("Comma separated activity ids, e.g. practice_repair,fit_handle")]
        public string activities;
        [Tooltip("Its children are the burst particles (small meshes).")]
        public GameObject effectRoot;
        public Light flickerLight;
        public float baseIntensity = 2f;
        public float flickerAmount = 0.6f;
        [Tooltip("Spread of the burst (metres per second).")]
        public float sparkJitter = 0.25f;
        [Tooltip("Initial upward speed of the burst particles.")]
        public float burstUp = 1.4f;
        [Tooltip("Downward acceleration. Sparks ~6, falling leaves ~1.")]
        public float gravity = 6f;
        public float burstLifetime = 0.35f;
        [Tooltip("Move the burst to the contact point. Off: burst where the effect root sits.")]
        public bool followContact = true;
        [Tooltip("Brighten the light briefly on each contact (anvil strike).")]
        public float pulseLightBoost = 1.5f;

        NpcAgent agent;
        CharacterVisual subscribed;
        Vector3[] restLocal;
        Vector3[] velocity;
        Vector3 restRootLocal;
        float burstAge = 99f;
        float lastPulse = -99f;
        float t;
        bool active;

        void Start()
        {
            if (effectRoot == null) return;
            restRootLocal = effectRoot.transform.localPosition;
            int n = effectRoot.transform.childCount;
            restLocal = new Vector3[n];
            velocity = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var c = effectRoot.transform.GetChild(i);
                restLocal[i] = c.localPosition;
                c.gameObject.SetActive(false);
            }
        }

        void OnDisable() => Unsubscribe();

        void Unsubscribe()
        {
            if (subscribed != null) subscribed.ContactPulse -= OnContact;
            subscribed = null;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            t += dt;
            active = true;
            if (!string.IsNullOrEmpty(npcId))
            {
                agent = PickAgent();
                active = agent != null;
                var v = agent != null ? agent.Visual : null;
                if (v != subscribed)
                {
                    Unsubscribe();
                    if (v != null) { v.ContactPulse += OnContact; subscribed = v; }
                }
            }

            if (effectRoot != null && !effectRoot.activeSelf && active) effectRoot.SetActive(true);
            if (flickerLight != null)
            {
                flickerLight.enabled = active;
                if (active)
                {
                    float boost = Mathf.Clamp01(1f - (t - lastPulse) / 0.15f) * pulseLightBoost;
                    flickerLight.intensity = baseIntensity + boost + (Mathf.PerlinNoise(t * 6f, 0.3f) - 0.5f) * 2f * flickerAmount;
                }
            }

            // Without a CharacterVisual (e.g. a replacement model with an Animator) fall back to a steady rhythm.
            if (active && subscribed == null && !string.IsNullOrEmpty(npcId) && t - lastPulse > 0.83f)
                Burst(effectRoot != null ? effectRoot.transform.position : transform.position);

            Animate(dt);
        }

        NpcAgent PickAgent()
        {
            foreach (var raw in npcId.Split(','))
            {
                var a = NpcAgent.Find(raw.Trim());
                if (a != null && a.IsAtTarget && a.CanTalk && Matches(a.CurrentActivity)) return a;
            }
            return null;
        }

        void OnContact(Vector3 at)
        {
            if (!active) return;
            Burst(at);
        }

        void Burst(Vector3 at)
        {
            lastPulse = t;
            if (effectRoot == null || restLocal == null) return;
            if (followContact) effectRoot.transform.position = at;
            else effectRoot.transform.localPosition = restRootLocal;
            burstAge = 0f;
            for (int i = 0; i < restLocal.Length && i < effectRoot.transform.childCount; i++)
            {
                var c = effectRoot.transform.GetChild(i);
                c.localPosition = followContact ? Vector3.zero : restLocal[i];
                float a = i * 2.39996f + t * 3.1f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (0.5f + 0.5f * Mathf.Sin(i * 1.7f + t));
                velocity[i] = dir * sparkJitter * 6f + Vector3.up * burstUp * (0.6f + 0.4f * Mathf.Cos(i * 2.3f));
                c.gameObject.SetActive(true);
            }
        }

        void Animate(float dt)
        {
            if (effectRoot == null || restLocal == null) return;
            if (burstAge > burstLifetime + 1f) return;
            burstAge += dt;
            bool alive = burstAge < burstLifetime;
            for (int i = 0; i < restLocal.Length && i < effectRoot.transform.childCount; i++)
            {
                var c = effectRoot.transform.GetChild(i);
                if (!alive)
                {
                    if (c.gameObject.activeSelf) c.gameObject.SetActive(false);
                    continue;
                }
                velocity[i] += Vector3.down * gravity * dt;
                c.position += velocity[i] * dt;
            }
        }

        bool Matches(string activity)
        {
            if (string.IsNullOrEmpty(activities) || string.IsNullOrEmpty(activity)) return false;
            foreach (var a in activities.Split(','))
                if (a.Trim() == activity) return true;
            return false;
        }
    }
}
