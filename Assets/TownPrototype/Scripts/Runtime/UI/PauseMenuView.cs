using System;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>In-game pause menu toggled with Esc when no other overlay is open.</summary>
    public class PauseMenuView : MonoBehaviour
    {
        public bool IsOpen => panel != null && panel.activeSelf;

        GameObject panel;
        Text titleText, resumeLabel, saveLabel, loadLabel, langLabel, aiLabel, homeLabel;
        Action onResume, onSave, onLoad, onOpenAi, onReturnHome;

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
            RuntimeUiFactory.Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(480f, 520f));
            RuntimeUiFactory.Panel(card, RuntimeUiFactory.Parchment);

            titleText = RuntimeUiFactory.Label(card.transform, "Title", "", 34, RuntimeUiFactory.BrickRed, TextAnchor.MiddleCenter, FontStyle.Bold);
            RuntimeUiFactory.Place(titleText.gameObject, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(440f, 48f));

            var col = RuntimeUiFactory.Node("Buttons", card.transform);
            RuntimeUiFactory.Place(col, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(390f, 400f));
            var vlg = col.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            (_, resumeLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnResume", "", RuntimeUiFactory.ForestGreen, RuntimeUiFactory.Cream, 52f, 24, () => onResume?.Invoke());
            (_, saveLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnSave", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 50f, 22, () => onSave?.Invoke());
            (_, loadLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnLoad", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 50f, 22, () => onLoad?.Invoke());
            (_, langLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnLang", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 50f, 22, () =>
            {
                GameLocalization.ToggleLanguage(save: true);
                Refresh();
            });
            (_, aiLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnAi", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 50f, 22, () => onOpenAi?.Invoke());
            (_, homeLabel, _) = RuntimeUiFactory.MakeButton(col.transform, "BtnHome", "", RuntimeUiFactory.BrickRed, RuntimeUiFactory.Cream, 50f, 22, () => onReturnHome?.Invoke());

            panel.SetActive(false);
        }

        void OnEnable() => GameLocalization.Changed += Refresh;
        void OnDisable() => GameLocalization.Changed -= Refresh;

        public void Bind(Action resume, Action save, Action load, Action openAi, Action returnHome)
        {
            onResume = resume;
            onSave = save;
            onLoad = load;
            onOpenAi = openAi;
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
            titleText.text = GameLocalization.T("Paused", "游戏暂停");
            resumeLabel.text = GameLocalization.T("Resume", "继续游玩");
            saveLabel.text = GameLocalization.T("Save Game (F5)", "保存进度 (F5)");
            loadLabel.text = GameLocalization.T("Load Game (F9)", "读取存档 (F9)");
            langLabel.text = GameLocalization.T("Language: English → 中文", "语言：中文 → English");
            aiLabel.text = GameLocalization.T("AI Story Settings", "AI 剧情引擎设置");
            homeLabel.text = GameLocalization.T("Return to Home Screen", "返回首页");
        }
    }
}
