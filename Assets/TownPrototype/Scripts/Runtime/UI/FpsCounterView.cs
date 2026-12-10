using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>
    /// Ultra-lightweight live FPS &amp; frame-cap pill rendered on its own sub-Canvas so updating twice per second
    /// never dirties the main HUD Canvas. Tapping the pill cycles the FPS cap (120 / 90 / 60 / Unlimited).
    /// </summary>
    public sealed class FpsCounterView : MonoBehaviour
    {
        static readonly Color GoodGreen = new Color(0.45f, 0.94f, 0.62f, 1f);
        static readonly Color MidAmber = new Color(1.00f, 0.84f, 0.36f, 1f);
        static readonly Color LowCoral = new Color(1.00f, 0.46f, 0.42f, 1f);

        GameObject pillGo;
        Text label;
        int frames;
        float elapsed;
        int lastShownFps = -1;
        int lastShownCap = -99;
        bool lastChinese;

        public static FpsCounterView Create(Transform canvasRoot)
        {
            var go = RuntimeUiFactory.Node("UI_FpsCounter", canvasRoot);
            RuntimeUiFactory.Place(go, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -212f), new Vector2(174f, 28f));

            // Isolate on a nested sub-Canvas so periodic text refreshes never trigger full HUD batch rebuilds.
            var subCanvas = go.AddComponent<Canvas>();
            subCanvas.overrideSorting = false;
            go.AddComponent<GraphicRaycaster>();

            var view = go.AddComponent<FpsCounterView>();
            view.Build();
            return view;
        }

        void Build()
        {
            pillGo = RuntimeUiFactory.Node("Pill", transform);
            RuntimeUiFactory.Stretch(pillGo, Vector2.zero, Vector2.zero);
            var bg = RuntimeUiFactory.Panel(pillGo, new Color(0.14f, 0.11f, 0.09f, 0.72f), raycast: true, shadow: false);
            var btn = pillGo.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(() =>
            {
                int next = GraphicsQualityManager.CycleFrameRate(save: true);
                ForceRefresh();
                if (GameManager.Instance != null)
                    GameManager.Instance.ShowToast(GraphicsQualityManager.FpsToastSummary(next));
            });

            label = RuntimeUiFactory.Label(pillGo.transform, "Text", "FPS -- · 120", 15, GoodGreen, TextAnchor.MiddleCenter, FontStyle.Bold);
            RuntimeUiFactory.Stretch(label.gameObject, new Vector2(6f, 0f), new Vector2(-6f, 0f));
            GameLocalization.ApplyFontToHierarchy(transform);
            ForceRefresh();
        }

        void OnEnable()
        {
            GameLocalization.Changed += OnSettingsChanged;
            GraphicsQualityManager.FrameRateChanged += OnCapChanged;
        }

        void OnDisable()
        {
            GameLocalization.Changed -= OnSettingsChanged;
            GraphicsQualityManager.FrameRateChanged -= OnCapChanged;
        }

        void OnSettingsChanged()
        {
            GameLocalization.ApplyFontToHierarchy(transform);
            ForceRefresh();
        }

        void OnCapChanged(int _) => ForceRefresh();

        public void SetVisible(bool visible)
        {
            if (pillGo != null && pillGo.activeSelf != visible) pillGo.SetActive(visible);
        }

        void Update()
        {
            if (pillGo == null || !pillGo.activeSelf) return;
            frames++;
            elapsed += Time.unscaledDeltaTime;
            if (elapsed < 0.5f) return;

            int fps = Mathf.Clamp(Mathf.RoundToInt(frames / Mathf.Max(0.001f, elapsed)), 0, 999);
            frames = 0;
            elapsed = 0f;
            UpdateLabel(fps);
        }

        void ForceRefresh()
        {
            lastShownCap = -99;
            UpdateLabel(lastShownFps > 0 ? lastShownFps : 0);
        }

        void UpdateLabel(int fps)
        {
            int cap = GraphicsQualityManager.TargetFrameRate;
            bool zh = GameLocalization.IsChinese;
            if (fps == lastShownFps && cap == lastShownCap && zh == lastChinese) return;
            lastShownFps = fps;
            lastShownCap = cap;
            lastChinese = zh;
            if (label == null) return;

            string fpsPart = fps > 0 ? $"{fps} FPS" : "-- FPS";
            string capPart = cap > 0
                ? (zh ? $"上限 {cap}" : $"Cap {cap}")
                : (zh ? "不限帧" : "Uncapped");
            label.text = $"{fpsPart}  ·  {capPart}";
            label.color = fps <= 0 || fps >= 55 ? GoodGreen : (fps >= 30 ? MidAmber : LowCoral);
        }
    }
}
