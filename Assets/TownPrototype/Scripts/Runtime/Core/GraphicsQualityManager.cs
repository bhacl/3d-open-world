using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TownPrototype
{
    public enum GraphicsQualityLevel
    {
        Performance = 0,
        Balanced = 1,
        High = 2,
    }

    public readonly struct QualityProfile
    {
        public readonly float renderScale;
        public readonly int msaa;
        public readonly float shadowDistance;
        public readonly float webMaxDpr;
        public readonly AntialiasingMode cameraAa;

        public QualityProfile(float renderScale, int msaa, float shadowDistance, float webMaxDpr, AntialiasingMode cameraAa)
        {
            this.renderScale = renderScale;
            this.msaa = msaa;
            this.shadowDistance = shadowDistance;
            this.webMaxDpr = webMaxDpr;
            this.cameraAa = cameraAa;
        }
    }

    /// <summary>
    /// Runtime graphics quality (Performance / Balanced / High) and frame-rate cap controller (default 120 FPS)
    /// with PlayerPrefs persistence, live URP RenderScale/MSAA/Shadow adjustment, VSync override,
    /// and WebGL Canvas DPR synchronization so mobile browsers stay sharp and high-FPS.
    /// </summary>
    public static class GraphicsQualityManager
    {
        public const string PrefKey = "TownPrototype.GraphicsQuality";
        public const string PrefFpsKey = "TownPrototype.TargetFrameRate";
        public const int DefaultTargetFrameRate = 120;

        /// <summary>Selectable FPS cap presets (0 = Unlimited / platform native refresh rate).</summary>
        public static readonly int[] FrameRatePresets = { 120, 90, 60, 0 };

        static GraphicsQualityLevel current = GraphicsQualityLevel.Balanced;
        static int targetFrameRate = DefaultTargetFrameRate;
        static bool initialized;

        public static event Action<GraphicsQualityLevel> Changed;
        public static event Action<int> FrameRateChanged;
        public static GraphicsQualityLevel Current => current;
        public static int TargetFrameRate => targetFrameRate;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int TownPrototype_SetMaxDevicePixelRatio(float maxDpr);
        [DllImport("__Internal")] static extern int TownPrototype_RequestLandscapeFullscreen();
        [DllImport("__Internal")] static extern float TownPrototype_GetSafeInsetLeft();
        [DllImport("__Internal")] static extern float TownPrototype_GetSafeInsetRight();
        [DllImport("__Internal")] static extern float TownPrototype_GetSafeInsetTop();
        [DllImport("__Internal")] static extern float TownPrototype_GetSafeInsetBottom();
#endif

        public static QualityProfile GetProfile(GraphicsQualityLevel level)
        {
            bool isWeb = Application.platform == RuntimePlatform.WebGLPlayer;
            switch (level)
            {
                case GraphicsQualityLevel.Performance:
                    return new QualityProfile(0.85f, 1, 28f, 1.25f, AntialiasingMode.None);
                case GraphicsQualityLevel.High:
                    return new QualityProfile(isWeb ? 1.0f : 1.10f, 4, 55f, 2.5f, AntialiasingMode.FastApproximateAntialiasing);
                default:
                    // MSAA 2x alone gives crisp edges without the extra full-screen FXAA pass cost.
                    return new QualityProfile(1.0f, 2, 42f, 2.0f, AntialiasingMode.None);
            }
        }

        public static int SanitizeFrameRate(int fps)
        {
            for (int i = 0; i < FrameRatePresets.Length; i++)
                if (FrameRatePresets[i] == fps) return fps;
            return DefaultTargetFrameRate;
        }

        public static void Initialize()
        {
            if (!initialized)
            {
                initialized = true;
                int saved = PlayerPrefs.GetInt(PrefKey, (int)GraphicsQualityLevel.Balanced);
                current = (GraphicsQualityLevel)Mathf.Clamp(saved, 0, 2);
                int savedFps = PlayerPrefs.GetInt(PrefFpsKey, DefaultTargetFrameRate);
                targetFrameRate = SanitizeFrameRate(savedFps);
            }
            Apply(current);
            ApplyFrameRate(targetFrameRate);
        }

        public static void SetQuality(GraphicsQualityLevel level, bool save = true)
        {
            initialized = true;
            current = (GraphicsQualityLevel)Mathf.Clamp((int)level, 0, 2);
            if (save)
            {
                PlayerPrefs.SetInt(PrefKey, (int)current);
                PlayerPrefs.Save();
            }
            Apply(current);
            Changed?.Invoke(current);
        }

        public static GraphicsQualityLevel CycleQuality(bool save = true)
        {
            var next = (GraphicsQualityLevel)(((int)current + 1) % 3);
            SetQuality(next, save);
            return next;
        }

        public static void SetTargetFrameRate(int fps, bool save = true)
        {
            initialized = true;
            targetFrameRate = SanitizeFrameRate(fps);
            if (save)
            {
                PlayerPrefs.SetInt(PrefFpsKey, targetFrameRate);
                PlayerPrefs.Save();
            }
            ApplyFrameRate(targetFrameRate);
            FrameRateChanged?.Invoke(targetFrameRate);
        }

        public static int CycleFrameRate(bool save = true)
        {
            int idx = 0;
            for (int i = 0; i < FrameRatePresets.Length; i++)
                if (FrameRatePresets[i] == targetFrameRate) { idx = i; break; }
            int next = FrameRatePresets[(idx + 1) % FrameRatePresets.Length];
            SetTargetFrameRate(next, save);
            return next;
        }

        public static void ApplyFrameRate(int fps)
        {
            int clean = SanitizeFrameRate(fps);
            // Must disable VSync so Application.targetFrameRate (e.g. 120 FPS) is respected across platforms.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = clean > 0 ? clean : -1;
        }

        public static void Apply(GraphicsQualityLevel level)
        {
            var p = GetProfile(level);
            var urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset
                      ?? GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                urp.renderScale = p.renderScale;
                urp.msaaSampleCount = p.msaa;
                urp.shadowDistance = p.shadowDistance;
            }

            if (Application.isPlaying)
            {
                foreach (var cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (cam == null) continue;
                    var data = cam.GetUniversalAdditionalCameraData();
                    if (data != null) data.antialiasing = p.cameraAa;
                }
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            try { TownPrototype_SetMaxDevicePixelRatio(p.webMaxDpr); }
            catch (Exception) { }
#endif
        }

        public static void RequestLandscapeFullscreen()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { TownPrototype_RequestLandscapeFullscreen(); }
            catch (Exception) { }
#else
            Screen.fullScreen = !Screen.fullScreen;
#endif
        }

        /// <summary>
        /// Returns safe-area insets (left, right, top, bottom) in physical screen pixels,
        /// combining Unity's Screen.safeArea with CSS env(safe-area-inset-*) on WebGL mobile browsers.
        /// </summary>
        public static Vector4 GetCombinedSafeAreaInsets(int screenWidth, int screenHeight)
        {
            Rect sa = Screen.safeArea;
            float left = Mathf.Max(0f, sa.xMin);
            float right = Mathf.Max(0f, screenWidth - sa.xMax);
            float bottom = Mathf.Max(0f, sa.yMin);
            float top = Mathf.Max(0f, screenHeight - sa.yMax);

#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                left = Mathf.Max(left, TownPrototype_GetSafeInsetLeft());
                right = Mathf.Max(right, TownPrototype_GetSafeInsetRight());
                top = Mathf.Max(top, TownPrototype_GetSafeInsetTop());
                bottom = Mathf.Max(bottom, TownPrototype_GetSafeInsetBottom());
            }
            catch (Exception) { }
#endif
            // Clamp to sane bounds so malformed values can never collapse the UI.
            float maxH = screenWidth * 0.18f;
            float maxV = screenHeight * 0.18f;
            return new Vector4(
                Mathf.Clamp(left, 0f, maxH),
                Mathf.Clamp(right, 0f, maxH),
                Mathf.Clamp(top, 0f, maxV),
                Mathf.Clamp(bottom, 0f, maxV));
        }

        public static string ShortName(GraphicsQualityLevel level)
        {
            switch (level)
            {
                case GraphicsQualityLevel.Performance: return GameLocalization.T("Smooth", "流畅");
                case GraphicsQualityLevel.High: return GameLocalization.T("High", "高清");
                default: return GameLocalization.T("Balanced", "标准");
            }
        }

        public static string ButtonLabel(GraphicsQualityLevel level)
        {
            var p = GetProfile(level);
            string msaaStr = p.msaa <= 1 ? GameLocalization.T("No AA", "关抗锯齿") : $"MSAA {p.msaa}x";
            int pct = Mathf.RoundToInt(p.renderScale * 100f);
            return GameLocalization.IsChinese
                ? $"画质：{ShortName(level)}（{pct}% · {msaaStr} · 点击切换）"
                : $"Graphics: {ShortName(level)} ({pct}% · {msaaStr} · Tap to switch)";
        }

        public static string ToastSummary(GraphicsQualityLevel level)
        {
            var p = GetProfile(level);
            int pct = Mathf.RoundToInt(p.renderScale * 100f);
            string msaaStr = p.msaa <= 1 ? GameLocalization.T("AA Off", "关闭抗锯齿") : $"MSAA {p.msaa}x";
            return GameLocalization.IsChinese
                ? $"画质已切换为【{ShortName(level)}】：渲染 {pct}% · {msaaStr} · 高分屏 DPR 上限 {p.webMaxDpr:0.##}"
                : $"Graphics set to {ShortName(level)}: {pct}% scale · {msaaStr} · Max DPR {p.webMaxDpr:0.##}";
        }

        public static string FpsShortLabel(int fps)
        {
            int clean = SanitizeFrameRate(fps);
            return clean > 0 ? $"{clean} FPS" : GameLocalization.T("Unlimited", "不限");
        }

        public static string FpsButtonLabel(int fps)
        {
            string val = FpsShortLabel(fps);
            return GameLocalization.IsChinese
                ? $"帧率上限：{val}（点击切换）"
                : $"FPS Cap: {val} (Tap to switch)";
        }

        public static string FpsToastSummary(int fps)
        {
            string val = FpsShortLabel(fps);
            return GameLocalization.IsChinese
                ? $"帧率上限已切换为：{val}（已关闭垂直同步）"
                : $"Frame rate cap set to: {val} (VSync off)";
        }
    }
}
