using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>Bottom dialogue box with speaker name, body text and up to four choices. Prefab: Prefabs/UI/UI_DialogueWindow.</summary>
    public class DialogueWindowView : MonoBehaviour
    {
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

        public bool IsVisible => panel != null && panel.activeSelf;

        public void SetTapAdvance(Action callback)
        {
            onPanelTap = callback;
            EnsurePanelTapButton();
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
                window.localScale = Vector3.one * Mathf.Clamp((parent.rect.width - 36f) / window.rect.width, 0.3f, 1f);
        }

        void Awake()
        {
            EnsureQuickActions();
            EnsurePanelTapButton();
            if (panel != null) panel.SetActive(false);
        }

        void EnsureQuickActions()
        {
            if (panel == null || shopButton != null) return;
            var bar = RuntimeUiFactory.Node("QuickActions", panel.transform);
            RuntimeUiFactory.Place(bar, new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(-36f, -14f), new Vector2(360f, 48f));
            var hlg = bar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;

            (shopButton, shopBtnLabel, _) = RuntimeUiFactory.MakeButton(bar.transform, "BtnShop", "", RuntimeUiFactory.ForestGreen, RuntimeUiFactory.Cream, 44f, 20);
            (giftButton, giftBtnLabel, _) = RuntimeUiFactory.MakeButton(bar.transform, "BtnGift", "", RuntimeUiFactory.BrickRed, RuntimeUiFactory.Cream, 44f, 20);
            shopButton.gameObject.SetActive(false);
            giftButton.gameObject.SetActive(false);
        }

        public void SetQuickActions(bool canShop, Action onShop, bool canGift, Action onGift)
        {
            EnsureQuickActions();
            if (shopButton != null)
            {
                shopButton.gameObject.SetActive(canShop);
                shopButton.onClick.RemoveAllListeners();
                if (canShop)
                {
                    shopBtnLabel.text = GameLocalization.T("Trade / Shop", "商店交易");
                    shopButton.onClick.AddListener(() => onShop?.Invoke());
                }
            }
            if (giftButton != null)
            {
                giftButton.gameObject.SetActive(canGift);
                giftButton.onClick.RemoveAllListeners();
                if (canGift)
                {
                    giftBtnLabel.text = GameLocalization.T("Give Gift", "赠送礼物");
                    giftButton.onClick.AddListener(() => onGift?.Invoke());
                }
            }
            GameLocalization.ApplyFontToHierarchy(transform);
        }

        public void Show(string speaker, string role, string body, string hint)
        {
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
