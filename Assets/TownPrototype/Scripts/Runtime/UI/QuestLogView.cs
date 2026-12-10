using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>Always-visible tracker plus a toggleable full quest log. Prefab: Prefabs/UI/UI_QuestLog.</summary>
    public class QuestLogView : MonoBehaviour
    {
        public Text trackerText;
        public GameObject logPanel;
        public Text logText;

        public bool IsOpen => logPanel != null && logPanel.activeSelf;

        Text headerText, titleText, closeHintText;

        void Awake()
        {
            if (logPanel != null) logPanel.SetActive(false);
            headerText = FindText("Header");
            titleText = FindText("Title");
            closeHintText = FindText("CloseHint");
            WireTouchCloseButton();
            RefreshLabels();
        }

        void WireTouchCloseButton()
        {
            if (logPanel != null && logPanel.transform.Find("BtnCloseQuestLog") == null)
            {
                var (btn, lbl, _) = RuntimeUiFactory.MakeButton(logPanel.transform, "BtnCloseQuestLog", "",
                    RuntimeUiFactory.BrickRed, RuntimeUiFactory.Cream, 44f, 20, () => SetOpen(false));
                RuntimeUiFactory.Place(btn.gameObject, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -18f), new Vector2(128f, 44f));
                closeHintText = lbl;
            }
            var tracker = transform.Find("Tracker");
            if (tracker != null && tracker.GetComponent<Button>() == null)
            {
                var img = tracker.GetComponent<Image>();
                var btn = tracker.gameObject.AddComponent<Button>();
                if (img != null) { img.raycastTarget = true; btn.targetGraphic = img; }
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                btn.onClick.AddListener(Toggle);
            }
        }

        void OnEnable() => GameLocalization.Changed += RefreshLabels;
        void OnDisable() => GameLocalization.Changed -= RefreshLabels;

        public void RefreshLabels()
        {
            GameLocalization.ApplyFontToHierarchy(transform);
            bool isTouch = GameManager.Instance != null && GameManager.Instance.TouchControls != null;
            if (headerText != null)
                headerText.text = isTouch
                    ? GameLocalization.T("REQUESTS     <size=18>Tap for log</size>", "当前目标     <size=18>点按展开</size>")
                    : GameLocalization.T("REQUESTS     <size=18>[J] quest log</size>", "当前目标     <size=18>[J] 任务日志</size>");
            if (titleText != null)
                titleText.text = GameLocalization.T("Quest Log", "任务与背包日志");
            if (closeHintText != null)
                closeHintText.text = isTouch
                    ? GameLocalization.T("Close", "关闭")
                    : GameLocalization.T("[J] Close", "[J] 关闭");
        }

        Text FindText(string name)
        {
            var t = CharacterVisual.FindDeep(transform, name);
            return t != null ? t.GetComponent<Text>() : null;
        }

        public void SetContent(string tracker, string log)
        {
            if (trackerText != null) trackerText.text = tracker;
            if (logText != null) logText.text = log;
        }

        public void Toggle() => SetOpen(!IsOpen);

        public void SetOpen(bool open)
        {
            if (logPanel != null) logPanel.SetActive(open);
        }
    }
}
