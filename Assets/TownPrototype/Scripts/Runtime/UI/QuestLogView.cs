using System;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>
    /// Unified, auto-sizing top-right Quest &amp; Waypoint Guidance Card (zero text overflow, zero duplicate boxes!)
    /// plus a toggleable full quest log. Prefab: Prefabs/UI/UI_QuestLog.
    /// </summary>
    public class QuestLogView : MonoBehaviour
    {
        public Text trackerText;
        public GameObject logPanel;
        public Text logText;

        public bool IsOpen => logPanel != null && logPanel.activeSelf;

        Text headerText, headerBadgeText, titleText, closeHintText;
        GameObject guidanceStrip;
        Image guidanceDot;
        Text guidanceText;
        Action onGuidanceCycle;
        bool builtCozyTracker;
        string lastGuidanceText;
        Color lastGuidanceColor;
        bool lastGuidanceShown;

        void Awake()
        {
            if (logPanel != null) logPanel.SetActive(false);
            titleText = FindText("Title");
            closeHintText = FindText("CloseHint");
            RebuildCozyTrackerLayout();
            RestyleLogPanel();
            RefreshLabels();
        }

        void RebuildCozyTrackerLayout()
        {
            if (builtCozyTracker) return;
            builtCozyTracker = true;

            var rootRt = transform as RectTransform;
            if (rootRt != null)
            {
                rootRt.anchorMin = rootRt.anchorMax = new Vector2(1f, 1f);
                rootRt.pivot = new Vector2(1f, 1f);
                rootRt.anchoredPosition = new Vector2(-34f, -28f);
                rootRt.sizeDelta = new Vector2(468f, 680f);
            }

            var tracker = transform.Find("Tracker");
            if (tracker == null) return;

            // Clear old fixed-height header text so we replace it with a clean auto-expanding VerticalLayoutGroup!
            var oldHeader = tracker.Find("Header");
            if (oldHeader != null) oldHeader.gameObject.SetActive(false);

            var trt = tracker as RectTransform;
            if (trt != null)
            {
                trt.anchorMin = new Vector2(0f, 1f);
                trt.anchorMax = new Vector2(1f, 1f);
                trt.pivot = new Vector2(0.5f, 1f);
                trt.anchoredPosition = Vector2.zero;
                trt.sizeDelta = new Vector2(0f, 130f);
            }

            RuntimeUiFactory.ApplyStorybookCard(tracker.gameObject, RuntimeUiFactory.Parchment, RuntimeUiFactory.BorderWarm, raycast: true, shadow: true);

            // Keep _CardBorder out of vertical layout!
            var border = tracker.Find("_CardBorder");
            if (border != null)
            {
                var ble = border.GetComponent<LayoutElement>() ?? border.gameObject.AddComponent<LayoutElement>();
                ble.ignoreLayout = true;
            }

            var vlg = tracker.GetComponent<VerticalLayoutGroup>() ?? tracker.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 12, 12);
            vlg.spacing = 8f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = tracker.GetComponent<ContentSizeFitter>() ?? tracker.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Row 1: Header row (left accent title pill + right [J] Log badge)
            var headerRow = RuntimeUiFactory.Node("CozyHeaderRow", tracker);
            headerRow.transform.SetAsFirstSibling();
            var hLe = headerRow.AddComponent<LayoutElement>();
            hLe.preferredHeight = 28f;
            hLe.minHeight = 28f;
            var hlg = headerRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = false;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            var tagPill = RuntimeUiFactory.Node("HeaderPill", headerRow.transform);
            var tpLe = tagPill.AddComponent<LayoutElement>();
            tpLe.preferredWidth = 128f;
            tpLe.preferredHeight = 26f;
            RuntimeUiFactory.Panel(tagPill, RuntimeUiFactory.BrickRed, raycast: false, shadow: false);
            headerText = RuntimeUiFactory.Label(tagPill.transform, "Title", "★ 当前目标", 15, RuntimeUiFactory.Cream, TextAnchor.MiddleCenter, FontStyle.Bold);
            RuntimeUiFactory.Stretch(headerText.gameObject, new Vector2(6f, 0f), new Vector2(-6f, 0f));

            var spacer = RuntimeUiFactory.Node("Spacer", headerRow.transform);
            spacer.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var logBadge = RuntimeUiFactory.Node("LogBadge", headerRow.transform);
            var lbLe = logBadge.AddComponent<LayoutElement>();
            lbLe.preferredWidth = 114f;
            lbLe.preferredHeight = 26f;
            var lbImg = RuntimeUiFactory.Panel(logBadge, RuntimeUiFactory.ParchmentDark, raycast: true, shadow: false);
            var lbBtn = logBadge.AddComponent<Button>();
            lbBtn.targetGraphic = lbImg;
            lbBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            lbBtn.onClick.AddListener(() => { TownAudioManager.PlayUiClick(); Toggle(); });
            headerBadgeText = RuntimeUiFactory.Label(logBadge.transform, "BadgeText", "[J] 任务日志", 14, RuntimeUiFactory.WoodBrown, TextAnchor.MiddleCenter, FontStyle.Bold);
            RuntimeUiFactory.Stretch(headerBadgeText.gameObject, new Vector2(4f, 0f), new Vector2(-4f, 0f));

            // Row 2: Auto-wrapped Quest Body text (guaranteed never to clip or overflow!)
            if (trackerText != null)
            {
                trackerText.transform.SetParent(tracker, false);
                trackerText.transform.SetSiblingIndex(1);
                trackerText.fontSize = 19;
                trackerText.lineSpacing = 1.16f;
                trackerText.color = RuntimeUiFactory.Ink;
                trackerText.alignment = TextAnchor.UpperLeft;
                trackerText.horizontalOverflow = HorizontalWrapMode.Wrap;
                trackerText.verticalOverflow = VerticalWrapMode.Overflow;
                trackerText.raycastTarget = false;
                var tLe = trackerText.GetComponent<LayoutElement>() ?? trackerText.gameObject.AddComponent<LayoutElement>();
                tLe.minHeight = 26f;
            }

            // Row 3: Integrated Clickable Guidance Strip (replaces the old redundant separate black pill!)
            guidanceStrip = RuntimeUiFactory.Node("GuidanceStrip", tracker);
            var gLe = guidanceStrip.AddComponent<LayoutElement>();
            gLe.minHeight = 36f;
            gLe.preferredHeight = 36f;
            var gBg = RuntimeUiFactory.Panel(guidanceStrip, RuntimeUiFactory.DarkGlass, raycast: true, shadow: false);
            var gBtn = guidanceStrip.AddComponent<Button>();
            gBtn.targetGraphic = gBg;
            gBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            gBtn.onClick.AddListener(() =>
            {
                TownAudioManager.PlayUiClick();
                onGuidanceCycle?.Invoke();
            });

            var dotGo = RuntimeUiFactory.Node("Dot", guidanceStrip.transform);
            RuntimeUiFactory.Place(dotGo, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(18f, 0f), new Vector2(13f, 13f));
            guidanceDot = dotGo.AddComponent<Image>();
            guidanceDot.sprite = ResponsiveViewportAdapter.CircleSprite;
            guidanceDot.color = RuntimeUiFactory.Gold;
            guidanceDot.raycastTarget = false;

            guidanceText = RuntimeUiFactory.Label(guidanceStrip.transform, "Text", "", 15, RuntimeUiFactory.Cream, TextAnchor.MiddleLeft, FontStyle.Bold);
            guidanceText.resizeTextForBestFit = true;
            guidanceText.resizeTextMinSize = 12;
            guidanceText.resizeTextMaxSize = 16;
            RuntimeUiFactory.Stretch(guidanceText.gameObject, new Vector2(34f, 2f), new Vector2(-10f, -2f));
            guidanceStrip.SetActive(false);

            // Clicking the card body toggles the full quest log
            if (tracker.GetComponent<Button>() == null)
            {
                var img = tracker.GetComponent<Image>();
                var btn = tracker.gameObject.AddComponent<Button>();
                if (img != null) { img.raycastTarget = true; btn.targetGraphic = img; }
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                btn.onClick.AddListener(() => { TownAudioManager.PlayUiClick(); Toggle(); });
            }
        }

        void RestyleLogPanel()
        {
            if (logPanel == null) return;
            var rt = logPanel.transform as RectTransform;
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -220f);
                rt.sizeDelta = new Vector2(0f, 520f);
            }
            RuntimeUiFactory.ApplyStorybookCard(logPanel, RuntimeUiFactory.Parchment, RuntimeUiFactory.BorderWarm, raycast: true, shadow: true);
            if (logPanel.transform.Find("BtnCloseQuestLog") == null)
            {
                var (btn, lbl, _) = RuntimeUiFactory.MakeButton(logPanel.transform, "BtnCloseQuestLog", "",
                    RuntimeUiFactory.BrickRed, RuntimeUiFactory.Cream, 38f, 17, () => SetOpen(false));
                RuntimeUiFactory.Place(btn.gameObject, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -14f), new Vector2(106f, 38f));
                closeHintText = lbl;
            }
            if (titleText != null)
            {
                titleText.color = RuntimeUiFactory.BrickRed;
                titleText.fontSize = 24;
            }
            if (logText != null)
            {
                logText.color = RuntimeUiFactory.Ink;
                logText.fontSize = 18;
            }
        }

        public void SetGuidance(bool show, string text, Color accentColor, Action onCycle)
        {
            onGuidanceCycle = onCycle;
            if (guidanceStrip == null) return;
            if (show != lastGuidanceShown)
            {
                guidanceStrip.SetActive(show);
                lastGuidanceShown = show;
            }
            if (!show) return;
            if (guidanceDot != null && accentColor != lastGuidanceColor)
            {
                guidanceDot.color = accentColor;
                lastGuidanceColor = accentColor;
            }
            if (guidanceText != null && text != lastGuidanceText)
            {
                guidanceText.text = text;
                lastGuidanceText = text;
            }
        }

        void OnEnable() => GameLocalization.Changed += RefreshLabels;
        void OnDisable() => GameLocalization.Changed -= RefreshLabels;

        public void RefreshLabels()
        {
            GameLocalization.ApplyFontToHierarchy(transform);
            bool isTouch = GameManager.Instance != null && GameManager.Instance.TouchControls != null;
            if (headerText != null)
                headerText.text = GameLocalization.T("★ QUEST", "★ 当前目标");
            if (headerBadgeText != null)
                headerBadgeText.text = isTouch
                    ? GameLocalization.T("Tap Log", "点按展开")
                    : GameLocalization.T("[J] Log", "[J] 任务日志");
            if (titleText != null)
                titleText.text = GameLocalization.T("Quest & Bag Log", "任务与背包日志");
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
            if (trackerText != null && trackerText.text != tracker)
            {
                trackerText.text = tracker;
                if (trackerText.transform.parent is RectTransform rt)
                    LayoutRebuilder.MarkLayoutForRebuild(rt);
            }
            if (logText != null && logText.text != log) logText.text = log;
        }

        public void Toggle() => SetOpen(!IsOpen);

        public void SetOpen(bool open)
        {
            if (logPanel != null) logPanel.SetActive(open);
        }
    }
}
