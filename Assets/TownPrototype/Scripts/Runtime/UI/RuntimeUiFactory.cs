using System;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>
    /// Shared uGUI construction helpers matching the warm parchment/wood/ink aesthetic of UiPrefabs.
    /// Allows new menus (Home Screen, Pause Menu, AI Settings, Inventory, Shop, Crafting, Vitals)
    /// to work automatically in both freshly generated scenes and existing saved scenes.
    /// </summary>
    public static class RuntimeUiFactory
    {
        public static readonly Color Parchment = new Color(0.957f, 0.922f, 0.851f, 0.97f);
        public static readonly Color ParchmentDark = new Color(0.902f, 0.855f, 0.761f, 1f);
        public static readonly Color Ink = new Color(0.231f, 0.165f, 0.118f, 1f);
        public static readonly Color BrickRed = new Color(0.659f, 0.263f, 0.184f, 1f);
        public static readonly Color WoodBrown = new Color(0.42f, 0.29f, 0.19f, 1f);
        public static readonly Color Cream = new Color(0.98f, 0.95f, 0.88f, 1f);
        public static readonly Color ForestGreen = new Color(0.24f, 0.49f, 0.30f, 1f);
        public static readonly Color NightBackdrop = new Color(0.11f, 0.08f, 0.06f, 0.62f);
        public static readonly Color DarkPanel = new Color(0.21f, 0.15f, 0.11f, 0.92f);

        public static GameObject Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        public static void Stretch(GameObject go, Vector2 offsetMin, Vector2 offsetMax)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        public static void Place(GameObject go, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        public static Image Panel(GameObject go, Color color, bool raycast = true, bool shadow = true)
        {
            var img = go.GetComponent<Image>() ?? go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            if (shadow && go.GetComponent<Shadow>() == null)
            {
                var sh = go.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.26f);
                sh.effectDistance = new Vector2(4f, -5f);
            }
            return img;
        }

        public static Text Label(Transform parent, string name, string text, int size, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var go = Node(name, parent);
            var t = go.AddComponent<Text>();
            t.font = GameLocalization.GetUiFont(size);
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

        public static (Button button, Text label, Image bg) MakeButton(Transform parent, string name, string text,
            Color bgColor, Color textColor, float height = 54f, int fontSize = 24, Action onClick = null)
        {
            var go = Node(name, parent);
            var img = Panel(go, bgColor, raycast: true, shadow: true);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.06f, 1.02f, 0.94f, 1f);
            colors.pressedColor = new Color(0.86f, 0.80f, 0.72f, 1f);
            colors.disabledColor = new Color(0.65f, 0.62f, 0.58f, 0.6f);
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            var lbl = Label(go.transform, "Label", text, fontSize, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(lbl.gameObject, new Vector2(14f, 4f), new Vector2(-14f, -4f));
            return (btn, lbl, img);
        }

        public static InputField MakeInputField(Transform parent, string name, string placeholder, float height = 46f,
            InputField.ContentType contentType = InputField.ContentType.Standard)
        {
            var go = Node(name, parent);
            Panel(go, Color.white, raycast: true, shadow: false);
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.42f, 0.29f, 0.19f, 0.45f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            var ph = Label(go.transform, "Placeholder", placeholder, 20, new Color(0.55f, 0.48f, 0.42f, 0.85f), TextAnchor.MiddleLeft, FontStyle.Italic);
            Stretch(ph.gameObject, new Vector2(14f, 4f), new Vector2(-14f, -4f));

            var text = Label(go.transform, "Text", "", 21, Ink, TextAnchor.MiddleLeft);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            Stretch(text.gameObject, new Vector2(14f, 4f), new Vector2(-14f, -4f));

            var field = go.AddComponent<InputField>();
            field.textComponent = text;
            field.placeholder = ph;
            field.contentType = contentType;
            return field;
        }

        public static (ScrollRect scroll, RectTransform content) MakeScrollArea(Transform parent, string name, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = Node(name, parent);
            Stretch(go, offsetMin, offsetMax);
            Panel(go, new Color(0.92f, 0.88f, 0.80f, 0.7f), raycast: true, shadow: false);
            go.AddComponent<RectMask2D>();

            var contentGo = Node("Content", go.transform);
            var crt = (RectTransform)contentGo.transform;
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = Vector2.zero;

            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 12, 12);
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = contentGo.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = go.AddComponent<ScrollRect>();
            sr.content = crt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 32f;
            return (sr, crt);
        }
    }
}
