using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>Warm window and lantern lights that switch on in the evening.</summary>
    public class EveningLight : MonoBehaviour
    {
        public static readonly List<EveningLight> All = new List<EveningLight>();

        public Light[] lights = new Light[0];
        public Renderer[] renderers = new Renderer[0];
        public Material litMaterial;
        public Material darkMaterial;
        [Tooltip("Minute of the day (18:00 = 1080) when the light turns on.")]
        public float onFromMinute = 1080f;
        [Tooltip("Minute of the day when the light turns off again.")]
        public float offBeforeMinute = 390f;

        bool initialized;
        bool isOn;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        public void Apply(float minute)
        {
            bool on = minute >= onFromMinute || minute < offBeforeMinute;
            if (initialized && on == isOn) return;
            initialized = true;
            isOn = on;
            foreach (var l in lights) if (l != null) l.enabled = on;
            var mat = on ? litMaterial : darkMaterial;
            if (mat != null) foreach (var r in renderers) if (r != null) r.sharedMaterial = mat;
        }
    }
}
