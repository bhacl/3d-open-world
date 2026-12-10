using System;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>In-game pause &amp; settings menu toggled with Esc or the touch Settings pill.</summary>
    public class PauseMenuView : MonoBehaviour
    {
        public bool IsOpen => panel != null && panel.activeSelf;

        GameObject panel;
        Text titleText, resumeLabel, saveLabel, loadLabel, qualityLabel, fpsLabel, fullscreenLabel, langLabel, aiLabel, aiLogLabel, homeLabel;
        Action onResume, onSave, onLoad, onOpenAi, onOpenAiLogs, onReturnHome;

        public static PauseMenuView Create(Transform canvasRoot)
        {
            var go = RuntimeUiFactory.Node("UI_PauseMenu", canvasRoot);
            RuntimeUiFactory.Stretch(go, Vector2.zero, Vector2.zero);
            var view = go.AddComponent<PauseMenuView>();
            view.Build();
            return view;
        }

        void Build()
        {
            panel = RuntimeUiFactory.Node("Panel", transform);
            RuntimeUiFactory.Stretch(panel, Vector2.zero, Vector2.zero);
            RuntimeUiFactory.Panel(panel, RuntimeUiFactory.NightBackdrop, raycast: true, shadow: false);

            var card = RuntimeUiFactory.Node("Card", panel.transform);
            RuntimeUiFactory.Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 620f));
            RuntimeUiFactory.Panel(card, RuntimeUiFactory.Parchment);

            titleText = RuntimeUiFactory.Label(card.transform, "Title", "", 30, RuntimeUiFactory.BrickRed, TextAnchor.MiddleCenter, FontStyle.Bold);
            RuntimeUiFactory.Place(titleText.gameObject, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(490f, 40f));

            var col = RuntimeUiFactory.Node("Buttons", card.transform);
            RuntimeUiFactory.Place(col, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(464f, 528f));
            var vlg = col.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            (_, resumeLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnResume", "", RuntimeUiFactory.ForestGreen, RuntimeUiFactory.Cream, 46f, 21, () => onResume?.Invoke());
            (_, saveLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnSave", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 44f, 19, () => onSave?.Invoke());
            (_, loadLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnLoad", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 44f, 19, () => onLoad?.Invoke());
            (_, qualityLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnQuality", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 44f, 18, () =>
            {
                var next = GraphicsQualityManager.CycleQuality(save: true);
                Refresh();
                if (GameManager.Instance != null)
                    GameManager.Instance.ShowToast(GraphicsQualityManager.ToastSummary(next));
            });
            (_, fpsLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnFpsCap", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 44f, 19, () =>
            {
                int next = GraphicsQualityManager.CycleFrameRate(save: true);
                Refresh();
                if (GameManager.Instance != null)
                    GameManager.Instance.ShowToast(GraphicsQualityManager.FpsToastSummary(next));
            });
            (_, fullscreenLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnFullscreen", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 44f, 19, () =>
            {
                GraphicsQualityManager.RequestLandscapeFullscreen();
            });
            (_, langLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnLang", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 44f, 19, () =>
            {
                GameLocalization.ToggleLanguage(save: true);
                Refresh();
            });
            (_, aiLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnAi", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 44f, 19, () => onOpenAi?.Invoke());
            (_, aiLogLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnAiLogs", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 44f, 19, () => onOpenAiLogs?.Invoke());
            (_, homeLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnHome", "", RuntimeUiFactory.BrickRed, RuntimeUiFactory.Cream, 46f, 20, () => onReturnHome?.Invoke());

            panel.SetActive(false);
        }

        void OnEnable()
        {
            GameLocalization.Changed += Refresh;
            GraphicsQualityManager.Changed += OnQualityChanged;
            GraphicsQualityManager.FrameRateChanged += OnFpsChanged;
        }

        void OnDisable()
        {
            GameLocalization.Changed -= Refresh;
            GraphicsQualityManager.Changed -= OnQualityChanged;
            GraphicsQualityManager.FrameRateChanged -= OnFpsChanged;
        }

        void OnQualityChanged(GraphicsQualityLevel _) => Refresh();
        void OnFpsChanged(int _) => Refresh();

        public void Bind(Action resume, Action save, Action load, Action openAi, Action openAiLogs, Action returnHome)
        {
            onResume = resume;
            onSave = save;
            onLoad = load;
            onOpenAi = openAi;
            onOpenAiLogs = openAiLogs;
            onReturnHome = returnHome;
        }

        public void Show()
        {
            if (panel != null) panel.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        public void Hide()
        {
            if (panel != null) panel.SetActive(false);
        }

        public void Refresh()
        {
            if (panel == null) return;
            GameLocalization.ApplyFontToHierarchy(transform);
            bool isTouch = GameManager.Instance != null && GameManager.Instance.TouchControls != null;
            titleText.text = GameLocalization.T("Settings & Pause", "设置与暂停");
            resumeLabel.text = GameLocalization.T("Resume", "继续游玩");
            saveLabel.text = isTouch ? GameLocalization.T("Save Game", "保存进度") : GameLocalization.T("Save Game (F5)", "保存进度 (F5)");
            loadLabel.text = isTouch ? GameLocalization.T("Load Game", "读取存档") : GameLocalization.T("Load Game (F9)", "读取存档 (F9)");
            qualityLabel.text = GraphicsQualityManager.ButtonLabel(GraphicsQualityManager.Current);
            if (fpsLabel != null)
                fpsLabel.text = GraphicsQualityManager.FpsButtonLabel(GraphicsQualityManager.TargetFrameRate);
            fullscreenLabel.text = isTouch
                ? GameLocalization.T("Landscape Fullscreen", "切换横屏全屏")
                : GameLocalization.T("Toggle Fullscreen", "切换全屏显示");
            langLabel.text = GameLocalization.T("Language: English → 中文", "语言：中文 → English");
            aiLabel.text = GameLocalization.T("AI Settings & Daily Limit", "AI 接口与每日上限设置");
            aiLogLabel.text = GameLocalization.T("AI Call Logs & Quota", "AI 调用记录与用量");
            homeLabel.text = GameLocalization.T("Return to Home Screen", "返回首页");
        }
    }
}
