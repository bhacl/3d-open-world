using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Shows a small effect (anvil sparks, a flickering light) while a resident is doing a given activity at this spot.
    /// Leave npcId empty for an always-on flicker (e.g. the forge fire).
    /// </summary>
    public class ActivityEffect : MonoBehaviour
    {
        public string npcId;
        [Tooltip("Comma separated activity ids, e.g. practice_repair,fit_handle")]
        public string activities;
        public GameObject effectRoot;
        public Light flickerLight;
        public float baseIntensity = 2f;
        public float flickerAmount = 0.6f;
        public float sparkJitter = 0.25f;

        NpcAgent agent;
        Vector3[] sparkRest;
        float t;

        void Start()
        {
            if (effectRoot != null)
            {
                sparkRest = new Vector3[effectRoot.transform.childCount];
                for (int i = 0; i < sparkRest.Length; i++) sparkRest[i] = effectRoot.transform.GetChild(i).localPosition;
            }
        }

        void Update()
        {
            t += Time.deltaTime;
            bool active = true;
            if (!string.IsNullOrEmpty(npcId))
            {
                if (agent == null) agent = NpcAgent.Find(npcId);
                active = agent != null && agent.IsAtTarget && agent.CanTalk && Matches(agent.CurrentActivity);
            }

            if (effectRoot != null && effectRoot.activeSelf != active) effectRoot.SetActive(active);
            if (flickerLight != null)
            {
                flickerLight.enabled = active;
                if (active) flickerLight.intensity = baseIntensity + (Mathf.PerlinNoise(t * 6f, 0.3f) - 0.5f) * 2f * flickerAmount;
            }

            if (active && effectRoot != null && sparkRest != null)
            {
                // Sparks pop on the hammer strike (matches CharacterVisual's 1.2 Hz hammer cycle).
                float p = Mathf.Repeat(t * 1.2f, 1f);
                bool burst = p > 0.95f || p < 0.15f;
                for (int i = 0; i < sparkRest.Length && i < effectRoot.transform.childCount; i++)
                {
                    var s = effectRoot.transform.GetChild(i);
                    s.gameObject.SetActive(burst);
                    if (burst)
                    {
                        float k = (p < 0.15f ? p + 0.05f : p - 0.95f) * 6f;
                        s.localPosition = sparkRest[i] + new Vector3(Mathf.Sin(i * 1.7f), 0.6f + Mathf.Cos(i * 2.3f) * 0.3f, Mathf.Cos(i * 1.1f)) * sparkJitter * k;
                    }
                }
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
