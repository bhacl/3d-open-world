using System;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>
    /// Shared cozy Q-chibi storybook UI factory used by all runtime overlays and restyled HUD cards.
    /// Provides crisp 9-slice rounded cards, warm caramel borders, candy-bright storybook accents,
    /// automatic UI click SFX, and consistent typography.
    /// </summary>
    public static class RuntimeUiFactory
    {
        public static readonly Color Parchment = new Color(1.00f, 0.984f, 0.945f, 0.97f);
        public static readonly Color ParchmentDark = new Color(0.96f, 0.91f, 0.82f, 1f);
        public static readonly Color BorderWarm = new Color(0.86f, 0.74f, 0.56f, 0.95f);
        public static readonly Color Ink = new Color(0.21f, 0.14f, 0.10f, 1f);
        public static readonly Color BrickRed = new Color(0.95f, 0.39f, 0.34f, 1f);
        public static readonly Color ForestGreen = new Color(0.18f, 0.76f, 0.51f, 1f);
        public static readonly Color WoodBrown = new Color(0.46f, 0.34f, 0.25f, 1f);
        public static readonly Color Cream = new Color(1.00f, 0.99f, 0.95f, 1f);
        public static readonly Color Gold = new Color(1.00f, 0.73f, 0.19f, 1f);
        public static readonly Color SkyBlue = new Color(0.29f, 0.72f, 0.95f, 1f);
        public static readonly Color DarkGlass = new Color(0.15f, 0.11f, 0.08f, 0.82f);
        public static readonly Color NightBackdrop = new Color(0.11f, 0.08f, 0.06f, 0.62f);

        static Sprite cachedRoundedSprite;
        static Sprite cachedBorderSprite;

        public static Sprite RoundedRectSprite
        {
            get
            {
                if (cachedRoundedSprite != null) return cachedRoundedSprite;
                cachedRoundedSprite = CreateRoundedSprite("RuntimeRoundedRect", 96, 22f, strokeOnly: false, strokeWidth: 0f);
                return cachedRoundedSprite;
            }
        }

        public static Sprite RoundedBorderSprite
        {
            get
            {
                if (cachedBorderSprite != null) return cachedBorderSprite;
                cachedBorderSprite = CreateRoundedSprite("RuntimeRoundedBorder", 96, 22f, strokeOnly: true, strokeWidth: 3.5f);
                return cachedBorderSprite;
            }
        }

        static Sprite CreateRoundedSprite(string name, int size, float radius, bool strokeOnly, float strokeWidth)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = name,
            };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            float inner = half - radius;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - half) - inner);
                    float dy = Mathf.Max(0f, Mathf.Abs(y - half) - inner);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float outerAlpha = Mathf.Clamp01(radius - dist + 0.5f);
                    float alpha = outerAlpha;
                    if (strokeOnly)
                    {
                        float innerEdge = radius - strokeWidth;
                        float innerHole = Mathf.Clamp01(innerEdge - dist + 0.5f);
                        alpha = Mathf.Clamp01(outerAlpha - innerHole);
                    }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            int b = Mathf.RoundToInt(radius) + 4;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        public static GameObject Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        public static void Stretch(GameObject go, Vector2 minOff, Vector2 maxOff)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = minOff;
            rt.offsetMax = maxOff;
        }

        public static void Place(GameObject go, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        public static Image Panel(GameObject go, Color color, bool raycast = true, bool shadow = true)
        {
            var img = go.GetComponent<Image>() ?? go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            if (color.a > 0.01f)
            {
                img.sprite = RoundedRectSprite;
                img.type = Image.Type.Sliced;
            }
            if (shadow && go.GetComponent<Shadow>() == null)
            {
                var sh = go.AddComponent<Shadow>();
                sh.effectColor = new Color(0.18f, 0.12f, 0.08f, 0.22f);
                sh.effectDistance = new Vector2(0f, -4f);
            }
            return img;
        }

        /// <summary>Applies our cozy rounded fill + soft caramel border stroke to any card GameObject (idempotent).</summary>
        public static Image ApplyStorybookCard(GameObject go, Color fill, Color? borderColor = null, bool raycast = true, bool shadow = true)
        {
            var img = Panel(go, fill, raycast, shadow);
            var existing = go.transform.Find("_CardBorder");
            Image bImg;
            if (existing != null)
            {
                bImg = existing.GetComponent<Image>();
            }
            else
            {
                var bGo = Node("_CardBorder", go.transform);
                Stretch(bGo, Vector2.zero, Vector2.zero);
                bImg = bGo.AddComponent<Image>();
                bImg.raycastTarget = false;
            }
            if (bImg != null)
            {
                bImg.sprite = RoundedBorderSprite;
                bImg.type = Image.Type.Sliced;
                bImg.color = borderColor ?? BorderWarm;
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
            btn.onClick.AddListener(() =>
            {
                TownAudioManager.PlayUiClick();
                onClick?.Invoke();
            });

            var lbl = Label(go.transform, "Label", text, fontSize, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(lbl.gameObject, new Vector2(14f, 4f), new Vector2(-14f, -4f));
            return (btn, lbl, img);
        }

        public static InputField MakeInputField(Transform parent, string name, string placeholder, float height = 46f,
            InputField.ContentType contentType = InputField.ContentType.Standard, int fontSize = 20)
        {
            var go = Node(name, parent);
            var bg = ApplyStorybookCard(go, Color.white, BorderWarm, raycast: true, shadow: false);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            var text = Label(go.transform, "Text", string.Empty, fontSize, Ink, TextAnchor.MiddleLeft);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            Stretch(text.gameObject, new Vector2(14f, 4f), new Vector2(-14f, -4f));

            var ph = Label(go.transform, "Placeholder", placeholder, fontSize, new Color(0.55f, 0.45f, 0.36f, 0.7f), TextAnchor.MiddleLeft, FontStyle.Italic);
            Stretch(ph.gameObject, new Vector2(14f, 4f), new Vector2(-14f, -4f));

            var input = go.AddComponent<InputField>();
            input.targetGraphic = bg;
            input.textComponent = text;
            input.placeholder = ph;
            input.contentType = contentType;
            return input;
        }

        public static (ScrollRect scroll, RectTransform content) MakeScrollArea(Transform parent, string name,
            Vector2 minOff = default, Vector2 maxOff = default)
        {
            var go = Node(name, parent);
            Stretch(go, minOff, maxOff);
            Panel(go, new Color(0.95f, 0.90f, 0.81f, 0.72f), raycast: true, shadow: false);
            var viewport = Node("Viewport", go.transform);
            Stretch(viewport, new Vector2(6f, 6f), new Vector2(-6f, -6f));
            viewport.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.01f);
            viewport.AddComponent<Mask>().showMaskGraphic = false;

            var content = Node("Content", viewport.transform);
            var crt = (RectTransform)content.transform;
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = new Vector2(0f, 200f);

            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fitter = content.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = go.AddComponent<ScrollRect>();
            scroll.viewport = (RectTransform)viewport.transform;
            scroll.content = crt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 28f;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            return (scroll, crt);
        }
    }
}
