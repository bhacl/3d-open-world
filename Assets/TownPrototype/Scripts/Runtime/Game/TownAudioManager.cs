using System;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Cozy procedural storybook sound effects engine (zero external audio asset dependencies, 100% WebGL &amp; Mobile safe).
    /// Synthesizes gentle marimba clicks, dialogue blips, sparkling quest chimes, soft footsteps, pony hooves,
    /// sword swings and bouncy hits once into cached AudioClips, with PlayerPrefs mute toggle.
    /// </summary>
    public sealed class TownAudioManager : MonoBehaviour
    {
        public const string PrefSfxKey = "TownPrototype.SfxEnabled";
        const int SampleRate = 22050;

        static TownAudioManager instance;
        static bool sfxEnabled = true;
        static bool prefLoaded;

        public static event Action<bool> Changed;
        public static bool SfxEnabled
        {
            get
            {
                EnsurePrefLoaded();
                return sfxEnabled;
            }
        }

        AudioSource uiSource;
        AudioSource worldSource;

        AudioClip clipUiClick;
        AudioClip clipDialogueOpen;
        AudioClip clipDialogueBlip;
        AudioClip clipDialogueClose;
        AudioClip clipQuestProgress;
        AudioClip clipFanfare;
        AudioClip clipPickup;
        AudioClip clipAttackSwing;
        AudioClip clipHit;
        AudioClip clipFootstep;
        AudioClip clipHoofstep;
        AudioClip clipMount;
        AudioClip clipDoor;

        float lastClickTime = -1f;
        float lastBlipTime = -1f;

        static void EnsurePrefLoaded()
        {
            if (prefLoaded) return;
            prefLoaded = true;
            sfxEnabled = PlayerPrefs.GetInt(PrefSfxKey, 1) != 0;
        }

        public static void SetSfxEnabled(bool enabled, bool save = true)
        {
            prefLoaded = true;
            sfxEnabled = enabled;
            if (save)
            {
                PlayerPrefs.SetInt(PrefSfxKey, enabled ? 1 : 0);
                PlayerPrefs.Save();
            }
            Changed?.Invoke(sfxEnabled);
            if (sfxEnabled) PlayUiClick();
        }

        public static bool ToggleSfx(bool save = true)
        {
            SetSfxEnabled(!SfxEnabled, save);
            return sfxEnabled;
        }

        public static string ButtonLabel() => GameLocalization.IsChinese
            ? (SfxEnabled ? "基础音效：开启（点击切换）" : "基础音效：关闭（点击切换）")
            : (SfxEnabled ? "Sound FX: On (Tap to toggle)" : "Sound FX: Off (Tap to toggle)");

        public static void EnsureInScene()
        {
            EnsurePrefLoaded();
            if (!Application.isPlaying) return;
            if (instance != null) return;

            var go = new GameObject("[TownAudioManager]");
            instance = go.AddComponent<TownAudioManager>();
            instance.Init();
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void Init()
        {
            EnsureAudioListener();

            uiSource = gameObject.AddComponent<AudioSource>();
            uiSource.playOnAwake = false;
            uiSource.spatialBlend = 0f;

            worldSource = gameObject.AddComponent<AudioSource>();
            worldSource.playOnAwake = false;
            worldSource.spatialBlend = 0f;

            clipUiClick = BuildMarimbaPop("SFX_UiClick", 660f, 820f, 0.065f, 0.30f);
            clipDialogueOpen = BuildTwoToneChime("SFX_DlgOpen", 523.25f, 659.25f, 0.055f, 0.14f, 0.28f);
            clipDialogueBlip = BuildMarimbaPop("SFX_DlgBlip", 587.33f, 640f, 0.06f, 0.24f);
            clipDialogueClose = BuildTwoToneChime("SFX_DlgClose", 587.33f, 440f, 0.05f, 0.14f, 0.24f);
            clipQuestProgress = BuildTwoToneChime("SFX_QuestProg", 659.25f, 987.77f, 0.08f, 0.26f, 0.34f);
            clipFanfare = BuildArpeggio("SFX_Fanfare", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.085f, 0.42f, 0.34f);
            clipPickup = BuildTwoToneChime("SFX_Pickup", 783.99f, 1174.66f, 0.05f, 0.19f, 0.30f);
            clipAttackSwing = BuildWhoosh("SFX_Swing", 0.13f, 0.26f);
            clipHit = BuildBouncyHit("SFX_Hit", 260f, 120f, 0.11f, 0.34f);
            clipFootstep = BuildSoftStep("SFX_Step", 155f, 0.055f, 0.14f);
            clipHoofstep = BuildSoftStep("SFX_Hoof", 230f, 0.065f, 0.18f);
            clipMount = BuildTwoToneChime("SFX_Mount", 440f, 659.25f, 0.07f, 0.22f, 0.28f);
            clipDoor = BuildTwoToneChime("SFX_Door", 293.66f, 392.00f, 0.06f, 0.18f, 0.30f);
        }

        static void EnsureAudioListener()
        {
            if (FindAnyObjectByType<AudioListener>() != null) return;
            var cam = Camera.main;
            if (cam != null) cam.gameObject.AddComponent<AudioListener>();
        }

        // ------------------------------------------------------------------ public triggers

        public static void PlayUiClick()
        {
            if (!CanPlay() || instance.clipUiClick == null) return;
            if (Time.unscaledTime - instance.lastClickTime < 0.04f) return;
            instance.lastClickTime = Time.unscaledTime;
            instance.uiSource.pitch = UnityEngine.Random.Range(0.96f, 1.05f);
            instance.uiSource.PlayOneShot(instance.clipUiClick, 0.65f);
        }

        public static void PlayDialogueOpen()
        {
            if (!CanPlay() || instance.clipDialogueOpen == null) return;
            instance.uiSource.pitch = 1f;
            instance.uiSource.PlayOneShot(instance.clipDialogueOpen, 0.72f);
        }

        public static void PlayDialogueBlip(int lineIndex = 0)
        {
            if (!CanPlay() || instance.clipDialogueBlip == null) return;
            if (Time.unscaledTime - instance.lastBlipTime < 0.05f) return;
            instance.lastBlipTime = Time.unscaledTime;
            float[] scale = { 0.94f, 1.00f, 1.06f, 1.12f };
            instance.uiSource.pitch = scale[Mathf.Abs(lineIndex) % scale.Length];
            instance.uiSource.PlayOneShot(instance.clipDialogueBlip, 0.60f);
        }

        public static void PlayDialogueClose()
        {
            if (!CanPlay() || instance.clipDialogueClose == null) return;
            instance.uiSource.pitch = 1f;
            instance.uiSource.PlayOneShot(instance.clipDialogueClose, 0.62f);
        }

        public static void PlayQuestProgress()
        {
            if (!CanPlay() || instance.clipQuestProgress == null) return;
            instance.uiSource.pitch = 1f;
            instance.uiSource.PlayOneShot(instance.clipQuestProgress, 0.78f);
        }

        public static void PlayFanfare()
        {
            if (!CanPlay() || instance.clipFanfare == null) return;
            instance.uiSource.pitch = 1f;
            instance.uiSource.PlayOneShot(instance.clipFanfare, 0.82f);
        }

        public static void PlayPickup()
        {
            if (!CanPlay() || instance.clipPickup == null) return;
            instance.worldSource.pitch = UnityEngine.Random.Range(0.96f, 1.08f);
            instance.worldSource.PlayOneShot(instance.clipPickup, 0.72f);
        }

        public static void PlayAttackSwing()
        {
            if (!CanPlay() || instance.clipAttackSwing == null) return;
            instance.worldSource.pitch = UnityEngine.Random.Range(0.92f, 1.10f);
            instance.worldSource.PlayOneShot(instance.clipAttackSwing, 0.68f);
        }

        public static void PlayHit()
        {
            if (!CanPlay() || instance.clipHit == null) return;
            instance.worldSource.pitch = UnityEngine.Random.Range(0.92f, 1.12f);
            instance.worldSource.PlayOneShot(instance.clipHit, 0.78f);
        }

        public static void PlayFootstep(bool running, bool mounted)
        {
            if (!CanPlay()) return;
            var clip = mounted ? instance.clipHoofstep : instance.clipFootstep;
            if (clip == null) return;
            instance.worldSource.pitch = mounted
                ? UnityEngine.Random.Range(0.92f, 1.10f)
                : UnityEngine.Random.Range(0.88f, 1.14f);
            instance.worldSource.PlayOneShot(clip, running ? 0.55f : 0.38f);
        }

        public static void PlayMount(bool mounting)
        {
            if (!CanPlay() || instance.clipMount == null) return;
            instance.worldSource.pitch = mounting ? 1.06f : 0.88f;
            instance.worldSource.PlayOneShot(instance.clipMount, 0.72f);
        }

        public static void PlayDoor()
        {
            if (!CanPlay() || instance.clipDoor == null) return;
            instance.uiSource.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
            instance.uiSource.PlayOneShot(instance.clipDoor, 0.76f);
        }

        static bool CanPlay()
        {
            EnsurePrefLoaded();
            if (!sfxEnabled || !Application.isPlaying) return false;
            if (instance == null) EnsureInScene();
            return instance != null && instance.uiSource != null;
        }

        // ------------------------------------------------------------------ procedural warm synth

        static AudioClip BuildMarimbaPop(string name, float fStart, float fEnd, float duration, float amp)
        {
            int len = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
            var data = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float attack = Mathf.Clamp01(t * 14f);
                float env = attack * Mathf.Pow(1f - t, 2.2f);
                float wave = Mathf.Sin(phase) * 0.82f + Mathf.Sin(phase * 2f) * 0.18f;
                data[i] = wave * env * amp;
            }
            return MakeClip(name, data);
        }

        static AudioClip BuildTwoToneChime(string name, float f1, float f2, float gapSec, float totalSec, float amp)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * totalSec));
            int gap = Mathf.RoundToInt(SampleRate * gapSec);
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float s = 0f;
                // Note 1
                float t1 = (float)i / SampleRate;
                float env1 = Mathf.Clamp01(t1 * 60f) * Mathf.Exp(-t1 * 18f);
                s += (Mathf.Sin(2f * Mathf.PI * f1 * t1) * 0.8f + Mathf.Sin(4f * Mathf.PI * f1 * t1) * 0.2f) * env1;

                // Note 2
                if (i >= gap)
                {
                    float t2 = (float)(i - gap) / SampleRate;
                    float env2 = Mathf.Clamp01(t2 * 60f) * Mathf.Exp(-t2 * 12f);
                    s += (Mathf.Sin(2f * Mathf.PI * f2 * t2) * 0.82f + Mathf.Sin(4f * Mathf.PI * f2 * t2) * 0.18f) * env2;
                }
                data[i] = Mathf.Clamp(s * amp, -0.95f, 0.95f);
            }
            return MakeClip(name, data);
        }

        static AudioClip BuildArpeggio(string name, float[] notes, float stepSec, float totalSec, float amp)
        {
            int len = Mathf.Max(256, Mathf.RoundToInt(SampleRate * totalSec));
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float tGlobal = (float)i / SampleRate;
                float s = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float start = n * stepSec;
                    if (tGlobal < start) continue;
                    float tn = tGlobal - start;
                    float env = Mathf.Clamp01(tn * 70f) * Mathf.Exp(-tn * 8.5f);
                    float f = notes[n];
                    s += (Mathf.Sin(2f * Mathf.PI * f * tn) * 0.78f + Mathf.Sin(4f * Mathf.PI * f * tn) * 0.22f) * env;
                }
                data[i] = Mathf.Clamp(s * amp * 0.72f, -0.95f, 0.95f);
            }
            return MakeClip(name, data);
        }

        static AudioClip BuildWhoosh(string name, float duration, float amp)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            var data = new float[len];
            var rng = new System.Random(1337);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float cutoff = Mathf.Lerp(0.32f, 0.08f, t);
                lp += (noise - lp) * cutoff;
                float env = Mathf.Sin(t * Mathf.PI) * Mathf.Pow(1f - t, 0.7f);
                data[i] = lp * env * amp;
            }
            return MakeClip(name, data);
        }

        static AudioClip BuildBouncyHit(string name, float fStart, float fEnd, float duration, float amp)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            var data = new float[len];
            var rng = new System.Random(42);
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float env = Mathf.Clamp01(t * 40f) * Mathf.Exp(-t * 9f);
                float thud = Mathf.Sin(phase) * 0.85f + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.15f * (1f - t);
                data[i] = thud * env * amp;
            }
            return MakeClip(name, data);
        }

        static AudioClip BuildSoftStep(string name, float baseFreq, float duration, float amp)
        {
            int len = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
            var data = new float[len];
            var rng = new System.Random(77);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.22f;
                float tone = Mathf.Sin(2f * Mathf.PI * baseFreq * (1f - t * 0.45f) * (i / (float)SampleRate));
                float env = Mathf.Clamp01(t * 28f) * Mathf.Exp(-t * 14f);
                data[i] = (tone * 0.55f + lp * 0.45f) * env * amp;
            }
            return MakeClip(name, data);
        }

        static AudioClip MakeClip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
