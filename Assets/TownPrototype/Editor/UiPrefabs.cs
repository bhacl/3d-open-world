using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype.EditorTools
{
    /// <summary>
    /// Builds the HUD prefabs under Prefabs/UI (1920x1080 reference). Existing prefabs are never overwritten
    /// unless you explicitly run "Rebuild UI Prefabs", so your layout edits survive regeneration.
    /// </summary>
    public static class UiPrefabs
    {
        public const string DateDisplay = "UI_DateDisplay";
        public const string InteractionPrompt = "UI_InteractionPrompt";
        public const string DialogueWindow = "UI_DialogueWindow";
        public const string QuestLog = "UI_QuestLog";
        public const string Toast = "UI_Toast";
        public const string DayTransition = "UI_DayTransition";
        public const string ControlsHelp = "UI_ControlsHelp";
        public const string NameTags = "UI_NameTags";
        public const string MorningReport = "UI_MorningReport";

        /// <summary>Draw order inside the HUD canvas (later = on top).</summary>
        public static readonly string[] All = { NameTags, DateDisplay, QuestLog, InteractionPrompt, DialogueWindow, ControlsHelp, MorningReport, Toast, DayTransition };

        /// <summary>Added in the second iteration. The scene updater adds these to an existing HUD without touching the rest.</summary>
        public static readonly string[] AddedInV2 = { NameTags, MorningReport };

        static readonly Color Parchment = new Color(0.957f, 0.922f, 0.851f, 0.95f);
        static readonly Color ParchmentDark = new Color(0.918f, 0.875f, 0.784f, 1f);
        static readonly Color Ink = new Color(0.231f, 0.165f, 0.118f, 1f);
        static readonly Color BrickRed = new Color(0.659f, 0.263f, 0.184f, 1f);
        static readonly Color WoodBrown = new Color(0.42f, 0.29f, 0.19f, 1f);
        static readonly Color Cream = new Color(0.98f, 0.95f, 0.88f, 1f);
        static readonly Color Night = new Color(0.231f, 0.165f, 0.118f, 0.9f);

        static Font font;
        static Sprite rounded;

        static Font UiFont => font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        static Sprite Rounded => rounded != null ? rounded : (rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"));

        public static string PathFor(string name) => $"{TownAssets.UiPrefabsFolder}/{name}.prefab";

        public static GameObject Get(string name, bool overwrite = false)
        {
            string path = PathFor(name);
            if (!overwrite)
            {
                var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (existing != null) return existing;
            }
            GameObject root;
            switch (name)
            {
                case DateDisplay: root = BuildDateDisplay(); break;
                case InteractionPrompt: root = BuildInteractionPrompt(); break;
                case DialogueWindow: root = BuildDialogueWindow(); break;
                case QuestLog: root = BuildQuestLog(); break;
                case Toast: root = BuildToast(); break;
                case DayTransition: root = BuildDayTransition(); break;
                case ControlsHelp: root = BuildControlsHelp(); break;
                case NameTags: root = BuildNameTags(); break;
                case MorningReport: root = BuildMorningReport(); break;
                default: Debug.LogError($"[TownPrototype] Unknown UI prefab {name}"); return null;
            }
            try { return PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { Object.DestroyImmediate(root); }
        }

        // ------------------------------------------------------------------ builders

        /// <summary>Full-screen layer; each resident gets a copy of TagTemplate positioned over their head.</summary>
        static GameObject BuildNameTags()
        {
            var root = Node(NameTags, null);
            Stretch(root, Vector2.zero, Vector2.zero);
            var template = Node("TagTemplate", root.transform);
            var rt = (RectTransform)template.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(380f, 64f);
            template.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var bg = AddPanel(template, new Color(0.231f, 0.165f, 0.118f, 0.72f));
            bg.GetComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
            var title = Label(template.transform, "Title", "<b>Rowan</b>  ·  Blacksmith's apprentice", 22, Cream, TextAnchor.UpperCenter);
            TopStretch(title.gameObject, -6f, 28f);
            var activity = Label(template.transform, "Activity", "Practising repairs at the anvil", 19, new Color(0.98f, 0.85f, 0.6f, 1f), TextAnchor.UpperCenter, FontStyle.Italic);
            TopStretch(activity.gameObject, -34f, 26f);
            template.SetActive(false);
            var view = root.AddComponent<NameTagsView>();
            view.tagTemplate = rt;
            return root;
        }

        /// <summary>"Yesterday in town" card at the top centre, shown each morning.</summary>
        static GameObject BuildMorningReport()
        {
            var root = Node(MorningReport, null);
            Place(root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(1000f, 300f));
            var group = root.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            AddPanel(root, Parchment);
            var title = TopLabel(root.transform, "TitleText", "Yesterday in town  ·  Day 1", 30, BrickRed, FontStyle.Bold, -16f, 40f);
            var body = TopLabel(root.transform, "BodyText", "• <b>Rowan</b>: Used the last of the smithy's wood on practice.", 24, Ink, FontStyle.Normal, -62f, 200f);
            body.lineSpacing = 1.1f;
            var hint = Label(root.transform, "HintText", "Enter / Space: close   ·   Y: show again", 18, WoodBrown, TextAnchor.LowerRight, FontStyle.Italic);
            Place(hint.gameObject, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 10f), new Vector2(520f, 26f));
            var view = root.AddComponent<MorningReportView>();
            view.group = group;
            view.titleText = title;
            view.bodyText = body;
            view.hintText = hint;
            return root;
        }

        static GameObject BuildDateDisplay()
        {
            var root = Node(DateDisplay, null);
            Place(root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -36f), new Vector2(430f, 136f));
            AddPanel(root, Parchment);
            var view = root.AddComponent<DateDisplayView>();
            view.dayText = TopLabel(root.transform, "DayText", "Day 1  ·  Spring 12", 32, Ink, FontStyle.Bold, -16f, 42f);
            view.timeText = TopLabel(root.transform, "TimeText", "07:00  ·  Morning", 27, BrickRed, FontStyle.Normal, -60f, 36f);
            view.coinsText = TopLabel(root.transform, "CoinsText", "Coins: 0", 22, WoodBrown, FontStyle.Normal, -98f, 30f);
            return root;
        }

        static GameObject BuildInteractionPrompt()
        {
            var root = Node(InteractionPrompt, null);
            Place(root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(640f, 70f));
            var panel = Node("Panel", root.transform);
            Stretch(panel, Vector2.zero, Vector2.zero);
            AddPanel(panel, Parchment);

            var badge = Node("KeyBadge", panel.transform);
            Place(badge, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(54f, 48f));
            AddPanel(badge, Ink);
            var key = Label(badge.transform, "KeyText", "E", 28, Cream, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(key.gameObject, Vector2.zero, Vector2.zero);

            var label = Label(panel.transform, "Label", "Talk to Rowan", 28, Ink, TextAnchor.MiddleLeft);
            Stretch(label.gameObject, new Vector2(84f, 0f), new Vector2(-16f, 0f));

            var view = root.AddComponent<InteractionPromptView>();
            view.panel = panel;
            view.keyText = key;
            view.label = label;
            panel.SetActive(false);
            return root;
        }

        static GameObject BuildDialogueWindow()
        {
            var root = Node(DialogueWindow, null);
            Place(root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1400f, 400f));
            var panel = Node("Panel", root.transform);
            Stretch(panel, Vector2.zero, Vector2.zero);
            AddPanel(panel, Parchment);

            var nameTag = Node("NameTag", panel.transform);
            Place(nameTag, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(36f, -14f), new Vector2(380f, 58f));
            AddPanel(nameTag, BrickRed);
            var speaker = Label(nameTag.transform, "SpeakerText", "Rowan", 30, Cream, TextAnchor.MiddleLeft, FontStyle.Bold);
            Stretch(speaker.gameObject, new Vector2(20f, 0f), new Vector2(-12f, 0f));

            var role = Label(panel.transform, "RoleText", "Blacksmith's apprentice", 22, WoodBrown, TextAnchor.UpperRight, FontStyle.Italic);
            Place(role.gameObject, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36f, -16f), new Vector2(560f, 34f));

            var body = TopLabel(panel.transform, "BodyText", "Dialogue text appears here.", 30, Ink, FontStyle.Normal, -58f, 112f);
            body.lineSpacing = 1.15f;

            var choices = Node("Choices", panel.transform);
            var crt = (RectTransform)choices.transform;
            crt.anchorMin = new Vector2(0f, 0f);
            crt.anchorMax = new Vector2(1f, 0f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.anchoredPosition = new Vector2(0f, 46f);
            crt.sizeDelta = new Vector2(-80f, 186f);
            var layout = choices.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.LowerLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var buttons = new Button[4];
            var labels = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                var b = Node($"Choice_{i + 1}", choices.transform);
                var img = AddPanel(b, ParchmentDark);
                img.raycastTarget = true;
                var le = b.AddComponent<LayoutElement>();
                le.preferredHeight = 42f;
                le.minHeight = 42f;
                var button = b.AddComponent<Button>();
                button.targetGraphic = img;
                var colors = button.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(1f, 0.93f, 0.8f, 1f);
                colors.pressedColor = new Color(0.88f, 0.8f, 0.66f, 1f);
                colors.selectedColor = new Color(1f, 0.93f, 0.8f, 1f);
                button.colors = colors;
                var t = Label(b.transform, "Label", $"{i + 1}.  Choice", 26, Ink, TextAnchor.MiddleLeft);
                Stretch(t.gameObject, new Vector2(18f, 0f), new Vector2(-18f, 0f));
                buttons[i] = button;
                labels[i] = t;
            }

            var hint = Label(panel.transform, "HintText", "[Space] Continue", 20, WoodBrown, TextAnchor.LowerRight, FontStyle.Italic);
            Place(hint.gameObject, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-36f, 12f), new Vector2(760f, 30f));

            var view = root.AddComponent<DialogueWindowView>();
            view.panel = panel;
            view.speakerText = speaker;
            view.roleText = role;
            view.bodyText = body;
            view.hintText = hint;
            view.choicesRoot = choices;
            view.choiceButtons = buttons;
            view.choiceLabels = labels;
            panel.SetActive(false);
            return root;
        }

        static GameObject BuildQuestLog()
        {
            var root = Node(QuestLog, null);
            Place(root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -36f), new Vector2(540f, 680f));

            var tracker = Node("Tracker", root.transform);
            TopStretch(tracker, 0f, 132f);
            AddPanel(tracker, Parchment);
            TopLabel(tracker.transform, "Header", "REQUESTS     <size=18>[J] quest log</size>", 22, BrickRed, FontStyle.Bold, -12f, 30f);
            var trackerText = TopLabel(tracker.transform, "TrackerText", "No active requests.", 24, Ink, FontStyle.Normal, -46f, 80f);

            var logPanel = Node("LogPanel", root.transform);
            TopStretch(logPanel, -144f, 536f);
            AddPanel(logPanel, Parchment);
            TopLabel(logPanel.transform, "Title", "Quest Log", 30, Ink, FontStyle.Bold, -16f, 40f);
            var logText = TopLabel(logPanel.transform, "LogText", "", 21, Ink, FontStyle.Normal, -64f, 430f);
            logText.lineSpacing = 1.05f;
            var close = Label(logPanel.transform, "CloseHint", "[J] Close", 18, WoodBrown, TextAnchor.LowerRight, FontStyle.Italic);
            Place(close.gameObject, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 10f), new Vector2(200f, 26f));

            var view = root.AddComponent<QuestLogView>();
            view.trackerText = trackerText;
            view.logPanel = logPanel;
            view.logText = logText;
            logPanel.SetActive(false);
            return root;
        }

        static GameObject BuildToast()
        {
            var root = Node(Toast, null);
            Place(root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(820f, 62f));
            var group = root.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            AddPanel(root, Night);
            var label = Label(root.transform, "Label", "Saved", 26, Cream, TextAnchor.MiddleCenter);
            Stretch(label.gameObject, new Vector2(20f, 0f), new Vector2(-20f, 0f));
            var view = root.AddComponent<ToastView>();
            view.group = group;
            view.label = label;
            return root;
        }

        static GameObject BuildDayTransition()
        {
            var root = Node(DayTransition, null);
            Stretch(root, Vector2.zero, Vector2.zero);
            var group = root.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            var img = root.AddComponent<Image>();
            img.color = new Color(0.106f, 0.078f, 0.063f, 1f);
            img.raycastTarget = true;
            var title = Label(root.transform, "TitleText", "Day 2", 84, Cream, TextAnchor.MiddleCenter, FontStyle.Bold);
            Place(title.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1200f, 120f));
            var subtitle = Label(root.transform, "SubtitleText", "Spring 13  ·  Morning", 34, new Color(0.85f, 0.79f, 0.66f, 1f), TextAnchor.MiddleCenter);
            Place(subtitle.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(1200f, 60f));
            var view = root.AddComponent<DayTransitionView>();
            view.group = group;
            view.titleText = title;
            view.subtitleText = subtitle;
            return root;
        }

        static GameObject BuildControlsHelp()
        {
            var root = Node(ControlsHelp, null);
            Place(root, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 36f), new Vector2(620f, 630f));

            var hint = Label(root.transform, "Hint", "F1  Controls", 20, Cream, TextAnchor.LowerLeft, FontStyle.Bold);
            Place(hint.gameObject, new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(300f, 28f));
            var shadow = hint.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);

            var panel = Node("Panel", root.transform);
            var prt = (RectTransform)panel.transform;
            prt.anchorMin = Vector2.zero;
            prt.anchorMax = Vector2.one;
            prt.offsetMin = new Vector2(0f, 36f);
            prt.offsetMax = Vector2.zero;
            AddPanel(panel, Night);
            var title = TopLabel(panel.transform, "Title", "CONTROLS", 24, new Color(0.95f, 0.8f, 0.55f, 1f), FontStyle.Bold, -14f, 32f);
            title.alignment = TextAnchor.UpperLeft;
            var keys = Label(panel.transform, "Keys",
                "WASD / Arrows\nShift\nMouse\nWheel  /  Z, C\nV\nLeft Alt (hold)\nE  or  F\nSpace / Enter\n1 - 4  or click\nEsc\nJ  or  Tab\nH\nY\nB\nF5  /  F9\nN\nT\nF6 (+Shift / Ctrl)\nF8\nF3\nF12", 20, Cream, TextAnchor.UpperLeft, FontStyle.Bold);
            Place(keys.gameObject, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -54f), new Vector2(250f, 540f));
            var actions = Label(panel.transform, "Actions",
                "Move\nRun\nLook around\nZoom / turn camera\n3D view / top-down view\nShow the mouse cursor\nTalk, pick up, use\nContinue dialogue\nChoose an answer\nWalk away / close\nQuest log\nName tags on / off\nYesterday in town\nTown book (who's who)\nSave / Load\nSleep until morning\nSkip one hour\nLet a week / season / year pass\nRestart from Day 1\nDebug readout\nSave review pictures", 20, Cream, TextAnchor.UpperLeft);
            Place(actions.gameObject, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(280f, -54f), new Vector2(320f, 540f));

            var view = root.AddComponent<ControlsHelpView>();
            view.panel = panel;
            panel.SetActive(false);
            return root;
        }

        // ------------------------------------------------------------------ helpers

        static GameObject Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        static void Place(GameObject go, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        static void Stretch(GameObject go, Vector2 offsetMin, Vector2 offsetMax)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        /// <summary>Full width of the parent, anchored to its top edge.</summary>
        static void TopStretch(GameObject go, float y, float height)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(0f, height);
        }

        static Image AddPanel(GameObject go, Color color)
        {
            var img = go.AddComponent<Image>();
            img.sprite = Rounded;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.22f);
            shadow.effectDistance = new Vector2(3f, -4f);
            return img;
        }

        static Text Label(Transform parent, string name, string text, int size, Color color, TextAnchor align, FontStyle style = FontStyle.Normal)
        {
            var go = Node(name, parent);
            var t = go.AddComponent<Text>();
            t.font = UiFont;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>A label spanning the parent's width (20 px margins), placed from the parent's top edge.</summary>
        static Text TopLabel(Transform parent, string name, string text, int size, Color color, FontStyle style, float y, float height)
        {
            var t = Label(parent, name, text, size, color, TextAnchor.UpperLeft, style);
            var rt = (RectTransform)t.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(-40f, height);
            return t;
        }
    }
}
