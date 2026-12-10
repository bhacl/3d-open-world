using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>
    /// Adapts HUD CanvasScaler and corner HUD elements across desktop 16:9, mobile ultra-wide landscape (19.5:9 / 21:9),
    /// and mobile portrait (9:19.5), while applying real safe-area insets (including CSS env(safe-area-inset-*) on WebGL).
    /// Also provides a cached anti-aliased procedural circle sprite for sleek touch controls.
    /// </summary>
    [RequireComponent(typeof(CanvasScaler))]
    public sealed class ResponsiveViewportAdapter : MonoBehaviour
    {
        public static bool IsPortrait => Screen.height > Screen.width;

        static Sprite cachedCircleSprite;

        public static Sprite CircleSprite
        {
            get
            {
                if (cachedCircleSprite != null) return cachedCircleSprite;
                const int size = 128;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "RuntimeCircleSprite",
                };
                float half = (size - 1) * 0.5f;
                float radius = half - 1.5f;
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = x - half;
                        float dy = y - half;
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        float alpha = Mathf.Clamp01((radius - dist) * 0.85f + 0.5f);
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                    }
                }
                tex.SetPixels32(pixels);
                tex.Apply(false, true);
                cachedCircleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                return cachedCircleSprite;
            }
        }

        CanvasScaler scaler;
        Vector2Int lastScreen;
        Vector4 lastInsets;
        bool lastTouchMode;
        float nextInsetPollTime;

        RectTransform dateRect, vitalsRect, questRect, controlsHelpRect;
        Vector2 baseDatePos, baseVitalsPos, baseQuestPos;
        bool capturedBases;

        public static ResponsiveViewportAdapter Attach(Canvas canvas)
        {
            if (canvas == null) return null;
            var adapter = canvas.GetComponent<ResponsiveViewportAdapter>() ?? canvas.gameObject.AddComponent<ResponsiveViewportAdapter>();
            adapter.Refresh(force: true);
            return adapter;
        }

        void Awake()
        {
            scaler = GetComponent<CanvasScaler>();
        }

        void LateUpdate()
        {
            Refresh(force: false);
        }

        public void BindHudElements(DateDisplayView date, PlayerVitalsView vitals, QuestLogView quest, ControlsHelpView help)
        {
            dateRect = date != null ? date.transform as RectTransform : null;
            vitalsRect = vitals != null ? vitals.transform as RectTransform : null;
            questRect = quest != null ? quest.transform as RectTransform : null;
            controlsHelpRect = help != null ? help.transform as RectTransform : null;
            CaptureBasePositions();
            Refresh(force: true);
        }

        void CaptureBasePositions()
        {
            if (capturedBases) return;
            capturedBases = true;
            if (dateRect != null) baseDatePos = dateRect.anchoredPosition;
            if (vitalsRect != null) baseVitalsPos = vitalsRect.anchoredPosition;
            if (questRect != null) baseQuestPos = questRect.anchoredPosition;
        }

        public void Refresh(bool force)
        {
            if (scaler == null) scaler = GetComponent<CanvasScaler>();
            if (scaler == null) return;

            int w = Mathf.Max(1, Screen.width);
            int h = Mathf.Max(1, Screen.height);
            var screen = new Vector2Int(w, h);
            bool touchMode = GameManager.Instance != null && GameManager.Instance.TouchControls != null;
            bool pollInsets = force || screen != lastScreen || Time.unscaledTime >= nextInsetPollTime;
            var insets = pollInsets ? GraphicsQualityManager.GetCombinedSafeAreaInsets(w, h) : lastInsets;
            if (pollInsets) nextInsetPollTime = Time.unscaledTime + 0.5f;

            if (!force && screen == lastScreen && insets == lastInsets && touchMode == lastTouchMode) return;
            lastScreen = screen;
            lastInsets = insets;
            lastTouchMode = touchMode;

            bool portrait = h > w;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = portrait ? new Vector2(1080f, 1920f) : new Vector2(1920f, 1080f);

            // Convert physical pixel insets to logical canvas units under Expand mode.
            float scaleFactor = Mathf.Min(w / scaler.referenceResolution.x, h / scaler.referenceResolution.y);
            scaleFactor = Mathf.Max(0.1f, scaleFactor);
            float padLeft = insets.x / scaleFactor;
            float padRight = insets.y / scaleFactor;
            float padTop = insets.z / scaleFactor;

            float hudScale = touchMode ? (portrait ? 0.84f : 0.90f) : 1f;
            if (dateRect != null)
            {
                dateRect.localScale = Vector3.one * hudScale;
                dateRect.anchoredPosition = new Vector2(baseDatePos.x + padLeft, baseDatePos.y - padTop);
            }
            if (vitalsRect != null)
            {
                vitalsRect.localScale = Vector3.one * hudScale;
                float vitalsY = baseDatePos.y - padTop - (100f * hudScale);
                vitalsRect.anchoredPosition = new Vector2(baseVitalsPos.x + padLeft, vitalsY);
            }
            var fpsView = GetComponentInChildren<FpsCounterView>(true);
            if (fpsView != null && fpsView.transform is RectTransform fpsRt)
            {
                fpsRt.localScale = Vector3.one * hudScale;
                float fpsY = baseDatePos.y - padTop - (184f * hudScale);
                fpsRt.anchoredPosition = new Vector2(baseDatePos.x + padLeft, fpsY);
            }
            if (questRect != null)
            {
                questRect.localScale = Vector3.one * hudScale;
                questRect.anchoredPosition = new Vector2(baseQuestPos.x - padRight, baseQuestPos.y - padTop);
            }
            // Hide desktop keyboard dock & hint on touch devices so they never clash with the left joystick.
            if (controlsHelpRect != null && touchMode)
            {
                if (controlsHelpRect.gameObject.activeSelf) controlsHelpRect.gameObject.SetActive(false);
            }
        }
    }
}
