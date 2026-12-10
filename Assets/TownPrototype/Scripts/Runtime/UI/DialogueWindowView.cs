using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>
    /// Sleek, compact Q-chibi storybook dialogue box (dynamically expands only when choices are present,
    /// directly tappable to advance/close, with rounded coral nameplate &amp; quick Shop/Gift buttons).
    /// Prefab: Prefabs/UI/UI_DialogueWindow.
    /// </summary>
    public class DialogueWindowView : MonoBehaviour
    {
        const float CompactHeight = 232f;
        const float ChoicesHeight = 358f;

        public GameObject panel;
        public Text speakerText;
        public Text roleText;
        public Text bodyText;
        public Text hintText;
        public GameObject choicesRoot;
        public Button[] choiceButtons = new Button[0];
        public Text[] choiceLabels = new Text[0];

        Button shopButton, giftButton;
        Text shopBtnLabel, giftBtnLabel;
        Action onPanelTap;
        bool wiredPanelTap;
        bool fitTouchWidth;
        bool styled;

        public bool IsVisible => panel != null && panel.activeSelf;

        public void SetTapAdvance(Action callback)
        {
            onPanelTap = callback;
            EnsurePanelTapButton();
        }

        void ApplyCozyStyle()
        {
            if (styled || panel == null) return;
            styled = true;

            var rt = transform as RectTransform;
            if (rt != null)
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(0f, 34f);
                rt.sizeDelta = new Vector2(1080f, CompactHeight);
            }

            RuntimeUiFactory.ApplyStorybookCard(panel, RuntimeUiFactory.Parchment, RuntimeUiFactory.BorderWarm, raycast: true, shadow: true);

            var nameTag = panel.transform.Find("NameTag");
            if (nameTag != null)
            {
                RuntimeUiFactory.Place(nameTag.gameObject, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(28f, 4f), new Vector2(280f, 48f));
                RuntimeUiFactory.Panel(nameTag.gameObject, RuntimeUiFactory.BrickRed, raycast: false, shadow: true);
            }
            if (speakerText != null)
            {
                speakerText.fontSize = 25;
                speakerText.color = RuntimeUiFactory.Cream;
                speakerText.fontStyle = FontStyle.Bold;
                speakerText.alignment = TextAnchor.MiddleCenter;
                RuntimeUiFactory.Stretch(speakerText.gameObject, new Vector2(14f, 0f), new Vector2(-14f, 0f));
            }
            if (roleText != null)
            {
                RuntimeUiFactory.Place(roleText.gameObject, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(322f, -12f), new Vector2(360f, 28f));
                roleText.fontSize = 18;
                roleText.color = RuntimeUiFactory.WoodBrown;
                roleText.alignment = TextAnchor.MiddleLeft;
            }
            if (bodyText != null)
            {
                var brt = bodyText.rectTransform;
                brt.anchorMin = new Vector2(0f, 1f);
                brt.anchorMax = new Vector2(1f, 1f);
                brt.pivot = new Vector2(0.5f, 1f);
                brt.anchoredPosition = new Vector2(0f, -48f);
                brt.sizeDelta = new Vector2(-64f, 134f);
                bodyText.fontSize = 25;
                bodyText.lineSpacing = 1.22f;
                bodyText.color = RuntimeUiFactory.Ink;
                bodyText.alignment = TextAnchor.UpperLeft;
            }
            if (hintText != null)
            {
                RuntimeUiFactory.Place(hintText.gameObject, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 12f), new Vector2(700f, 26f));
                hintText.fontSize = 16;
                hintText.color = RuntimeUiFactory.WoodBrown;
                hintText.alignment = TextAnchor.LowerRight;
            }
            if (choicesRoot != null)
            {
                var crt = choicesRoot.transform as RectTransform;
                if (crt != null)
                {
                    crt.anchorMin = new Vector2(0f, 0f);
                    crt.anchorMax = new Vector2(1f, 0f);
                    crt.pivot = new Vector2(0.5f, 0f);
                    crt.anchoredPosition = new Vector2(0f, 42f);
                    crt.sizeDelta = new Vector2(-64f, 168f);
                }
            }
            foreach (var b in choiceButtons)
            {
                if (b == null) continue;
                RuntimeUiFactory.ApplyStorybookCard(b.gameObject, RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.BorderWarm, raycast: true, shadow: false);
            }
            foreach (var l in choiceLabels)
            {
                if (l == null) continue;
                l.fontSize = 20;
                l.color = RuntimeUiFactory.Ink;
                l.fontStyle = FontStyle.Bold;
            }
        }

        void EnsurePanelTapButton()
        {
            if (wiredPanelTap || panel == null) return;
            wiredPanelTap = true;
            var img = panel.GetComponent<Image>();
            if (img != null) img.raycastTarget = true;
            var btn = panel.GetComponent<Button>() ?? panel.AddComponent<Button>();
            if (img != null) btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(() => onPanelTap?.Invoke());
        }

        internal void FitTouchWidth()
        {
            fitTouchWidth = true;
            FitToParent();
        }

        void OnRectTransformDimensionsChange()
        {
            if (fitTouchWidth) FitToParent();
        }

        void FitToParent()
        {
            if (transform is RectTransform window && transform.parent is RectTransform parent && window.rect.width > 0f)
                window.localScale = Vector3.one * Mathf.Clamp((parent.rect.width - 48f) / window.rect.width, 0.35f, 1f);
        }

        void Awake()
        {
            ApplyCozyStyle();
            EnsureQuickActions();
            EnsurePanelTapButton();
            if (panel != null) panel.SetActive(false);
        }

        void EnsureQuickActions()
        {
            if (panel == null || shopButton != null) return;
            var bar = RuntimeUiFactory.Node("QuickActions", panel.transform);
            RuntimeUiFactory.Place(bar, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-24f, 4f), new Vector2(300f, 42f));
            var hlg = bar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;

            (shopButton, shopBtnLabel, _) = RuntimeUiFactory.MakeButton(bar.transform, "BtnShop", "", RuntimeUiFactory.ForestGreen, RuntimeUiFactory.Cream, 40f, 17);
            (giftButton, giftBtnLabel, _) = RuntimeUiFactory.MakeButton(bar.transform, "BtnGift", "", RuntimeUiFactory.Gold, RuntimeUiFactory.Ink, 40f, 17);
            shopButton.gameObject.SetActive(false);
            giftButton.gameObject.SetActive(false);
        }

        public void SetQuickActions(bool canShop, Action onShop, bool canGift, Action onGift)
        {
            ApplyCozyStyle();
            EnsureQuickActions();
            if (shopButton != null)
            {
                shopButton.gameObject.SetActive(canShop);
                shopButton.onClick.RemoveAllListeners();
                if (canShop)
                {
                    shopBtnLabel.text = GameLocalization.T("Trade / Shop", "商店交易");
                    shopButton.onClick.AddListener(() => { TownAudioManager.PlayUiClick(); onShop?.Invoke(); });
                }
            }
            if (giftButton != null)
            {
                giftButton.gameObject.SetActive(canGift);
                giftButton.onClick.RemoveAllListeners();
                if (canGift)
                {
                    giftBtnLabel.text = GameLocalization.T("Give Gift", "赠送礼物");
                    giftButton.onClick.AddListener(() => { TownAudioManager.PlayUiClick(); onGift?.Invoke(); });
                }
            }
            GameLocalization.ApplyFontToHierarchy(transform);
        }

        public void Show(string speaker, string role, string body, string hint)
        {
            ApplyCozyStyle();
            GameLocalization.ApplyFontToHierarchy(transform);
            if (panel != null) panel.SetActive(true);
            if (speakerText != null) speakerText.text = speaker;
            if (roleText != null) roleText.text = role;
            if (bodyText != null) bodyText.text = body;
            if (hintText != null) hintText.text = hint;
        }

        public void SetChoices(IList<string> labels, Action<int> onChoose)
        {
            int count = labels != null ? labels.Count : 0;
            if (choicesRoot != null) choicesRoot.SetActive(count > 0);
            if (transform is RectTransform rt)
                rt.sizeDelta = new Vector2(1080f, count > 0 ? ChoicesHeight : CompactHeight);
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                var button = choiceButtons[i];
                if (button == null) continue;
                bool used = i < count;
                button.gameObject.SetActive(used);
                button.onClick.RemoveAllListeners();
                if (!used) continue;
                int index = i;
                if (i < choiceLabels.Length && choiceLabels[i] != null) choiceLabels[i].text = $"{i + 1}.  {labels[i]}";
                button.onClick.AddListener(() => onChoose?.Invoke(index));
            }
        }

        public void Hide()
        {
            SetChoices(null, null);
            if (panel != null) panel.SetActive(false);
        }
    }
}
