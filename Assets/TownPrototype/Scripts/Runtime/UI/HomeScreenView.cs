using System;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>
    /// Full-screen cozy title / home screen with Continue, New Game, Chinese-English toggle,
    /// AI Story Engine settings, and Quit. Built cleanly onto the HUD Canvas at runtime.
    /// </summary>
    public class HomeScreenView : MonoBehaviour
    {
        public bool IsOpen => panel != null && panel.activeSelf;

        GameObject panel;
        Text titleText, subtitleText, aiBadgeText, footerText;
        Button continueBtn;
        Text continueLabel, newGameLabel, qualityLabel, fpsLabel, langLabel, aiLabel, quitLabel;

        Action onContinue, onNewGame, onOpenAiSettings, onQuit;

        public static HomeScreenView Create(Transform canvasRoot)
        {
            var go = RuntimeUiFactory.Node("UI_HomeScreen", canvasRoot);
            RuntimeUiFactory.Stretch(go, Vector2.zero, Vector2.zero);
            var view = go.AddComponent<HomeScreenView>();
            view.Build();
            return view;
        }

        void Build()
        {
            panel = RuntimeUiFactory.Node("Panel", transform);
            RuntimeUiFactory.Stretch(panel, Vector2.zero, Vector2.zero);
            RuntimeUiFactory.Panel(panel, new Color(0.11f, 0.085f, 0.065f, 0.56f), raycast: true, shadow: false);

            var card = RuntimeUiFactory.Node("Card", panel.transform);
            RuntimeUiFactory.Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 754f));
            RuntimeUiFactory.ApplyStorybookCard(card, RuntimeUiFactory.Parchment, RuntimeUiFactory.BorderWarm, raycast: true, shadow: true);

            // Top decorative header bar
            var header = RuntimeUiFactory.Node("Header", card.transform);
            RuntimeUiFactory.Place(header, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(652f, 142f));
            RuntimeUiFactory.Panel(header, RuntimeUiFactory.BrickRed, raycast: false, shadow: false);

            titleText = RuntimeUiFactory.Label(header.transform, "Title", "", 46, RuntimeUiFactory.Cream, TextAnchor.MiddleCenter, FontStyle.Bold);
            RuntimeUiFactory.Place(titleText.gameObject, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(620f, 66f));

            subtitleText = RuntimeUiFactory.Label(header.transform, "Subtitle", "", 20, new Color(0.98f, 0.90f, 0.75f, 1f), TextAnchor.MiddleCenter);
            RuntimeUiFactory.Place(subtitleText.gameObject, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(620f, 48f));

            // Button column
            var col = RuntimeUiFactory.Node("Buttons", card.transform);
            RuntimeUiFactory.Place(col, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -56f), new Vector2(540f, 504f));
            var vlg = col.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            (continueBtn, continueLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnContinue", "", RuntimeUiFactory.ForestGreen, RuntimeUiFactory.Cream, 50f, 24, () => onContinue?.Invoke());
            (_, newGameLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnNewGame", "", RuntimeUiFactory.BrickRed, RuntimeUiFactory.Cream, 50f, 24, () => onNewGame?.Invoke());
            (_, qualityLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnQuality", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 46f, 20, () =>
            {
                var next = GraphicsQualityManager.CycleQuality(save: true);
                Refresh();
                if (GameManager.Instance != null)
                    GameManager.Instance.ShowToast(GraphicsQualityManager.ToastSummary(next));
            });
            (_, fpsLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnFpsCap", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 46f, 20, () =>
            {
                int next = GraphicsQualityManager.CycleFrameRate(save: true);
                Refresh();
                if (GameManager.Instance != null)
                    GameManager.Instance.ShowToast(GraphicsQualityManager.FpsToastSummary(next));
            });
            (_, langLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnLang", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 46f, 21, () =>
            {
                GameLocalization.ToggleLanguage(save: true);
                Refresh();
            });
            (_, aiLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnAi", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 46f, 21, () => onOpenAiSettings?.Invoke());
            (_, quitLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnQuit", "", new Color(0.84f, 0.78f, 0.69f, 1f), RuntimeUiFactory.WoodBrown, 44f, 20, () => onQuit?.Invoke());

            aiBadgeText = RuntimeUiFactory.Label(card.transform, "AiBadge", "", 18, RuntimeUiFactory.WoodBrown, TextAnchor.MiddleCenter, FontStyle.Italic);
            RuntimeUiFactory.Place(aiBadgeText.gameObject, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(620f, 28f));

            footerText = RuntimeUiFactory.Label(card.transform, "Footer", "", 17, new Color(0.45f, 0.36f, 0.28f, 0.9f), TextAnchor.MiddleCenter);
            RuntimeUiFactory.Place(footerText.gameObject, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(620f, 26f));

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

        public void Bind(Action continueAction, Action newGameAction, Action aiSettingsAction, Action quitAction)
        {
            onContinue = continueAction;
            onNewGame = newGameAction;
            onOpenAiSettings = aiSettingsAction;
            onQuit = quitAction;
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
            bool hasSave = SaveSystem.Exists(GameManager.Instance != null ? GameManager.Instance.saveSlot : 1);
            if (continueBtn != null) continueBtn.interactable = hasSave;

            titleText.text = GameLocalization.T("Sunlit Hollow", "暖阳小镇");
            subtitleText.text = GameLocalization.T(
                "Cozy 3D Open-World Life Sim · Living Villagers & AI Quests",
                "Q 版第三人称开放世界养成 · 自主生活村民与 AI 支线");
            continueLabel.text = hasSave
                ? GameLocalization.T("Continue Saved Town", "继续小镇旅程（读取存档）")
                : GameLocalization.T("Continue (No Save Yet)", "继续旅程（暂无存档）");
            newGameLabel.text = GameLocalization.T("Start New Journey", "开始新旅程");
            if (qualityLabel != null)
                qualityLabel.text = GraphicsQualityManager.ButtonLabel(GraphicsQualityManager.Current);
            if (fpsLabel != null)
                fpsLabel.text = GraphicsQualityManager.FpsButtonLabel(GraphicsQualityManager.TargetFrameRate);
            langLabel.text = GameLocalization.T("Language: English  →  切换中文", "语言：简体中文  →  Switch to English");
            aiLabel.text = GameLocalization.T("AI Story Engine Settings", "AI 剧情与支线引擎设置");
            quitLabel.text = GameLocalization.T("Quit Game", "退出游戏");

            var cfg = GameManager.Instance != null ? GameManager.Instance.AiConfig : AiContentConfig.Load();
            aiBadgeText.text = cfg != null && cfg.IsConfigured
                ? GameLocalization.T($"Content Engine: Live AI ({cfg.model}) + Local Fallback", $"当前剧情引擎：实时 AI（{cfg.model}）+ 本地规则兜底")
                : GameLocalization.T("Content Engine: Offline Living Rules (AI Optional)", "当前剧情引擎：离线自主生活规则（可选接入 AI）");

            footerText.text = GameManager.Instance != null && GameManager.Instance.TouchControls != null
                ? GameLocalization.T("Left drag to move (outer ring sprints) · Right drag look & pinch zoom",
                    "左侧滑动移动（外圈冲刺）· 右侧滑屏转视角/双指缩放 · 右下角交互")
                : GameLocalization.T("WASD Move · E Interact · M Mount · I Bag · LMB Attack · B Town Book",
                    "WASD 移动 · E 交互 · M 坐骑 · I 背包 · 左键攻击 · B 小镇志");
        }
    }
}
