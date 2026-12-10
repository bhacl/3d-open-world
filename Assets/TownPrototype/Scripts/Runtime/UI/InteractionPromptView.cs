using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>
    /// Cozy rounded floating interaction prompt ("[E] Talk to Rowan" / "[点按] 进入主角小屋"),
    /// directly clickable on desktop &amp; mobile. Prefab: Prefabs/UI/UI_InteractionPrompt.
    /// </summary>
    public class InteractionPromptView : MonoBehaviour
    {
        public GameObject panel;
        public Text keyText;
        public Text label;
        string current;
        bool wiredTapButton;

        void EnsureTapButton()
        {
            if (wiredTapButton || panel == null) return;
            wiredTapButton = true;

            var rt = transform as RectTransform;
            if (rt != null)
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(0f, 114f);
                rt.sizeDelta = new Vector2(540f, 60f);
            }
            RuntimeUiFactory.ApplyStorybookCard(panel, RuntimeUiFactory.Parchment, RuntimeUiFactory.Gold, raycast: true, shadow: true);

            var keyBadge = panel.transform.Find("KeyBadge");
            if (keyBadge != null)
            {
                RuntimeUiFactory.Place(keyBadge.gameObject, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(54f, 40f));
                RuntimeUiFactory.Panel(keyBadge.gameObject, RuntimeUiFactory.BrickRed, raycast: false, shadow: false);
            }
            if (keyText != null)
            {
                keyText.color = RuntimeUiFactory.Cream;
                keyText.fontStyle = FontStyle.Bold;
            }
            if (label != null)
            {
                label.color = RuntimeUiFactory.Ink;
                label.fontStyle = FontStyle.Bold;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 15;
                label.resizeTextMaxSize = 23;
                RuntimeUiFactory.Stretch(label.gameObject, new Vector2(78f, 4f), new Vector2(-16f, -4f));
            }

            var btn = panel.GetComponent<Button>() ?? panel.AddComponent<Button>();
            var img = panel.GetComponent<Image>();
            if (img != null)
            {
                img.raycastTarget = true;
                btn.targetGraphic = img;
            }
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(() =>
            {
                var gm = GameManager.Instance;
                var interactor = gm != null && gm.Player != null ? gm.Player.GetComponent<PlayerInteractor>() : null;
                if (interactor != null) interactor.TriggerCurrent();
            });
            GameLocalization.ApplyFontToHierarchy(transform);
        }

        public void Show(string text)
        {
            EnsureTapButton();
            bool isTouch = GameManager.Instance != null && GameManager.Instance.TouchControls != null;
            if (keyText != null)
            {
                string wantKey = isTouch ? GameLocalization.T("TAP", "点按") : "E";
                if (keyText.text != wantKey)
                {
                    keyText.text = wantKey;
                    keyText.fontSize = isTouch ? 18 : 24;
                }
            }
            if (panel != null && !panel.activeSelf) panel.SetActive(true);
            if (text == current) return;
            current = text;
            if (label != null) label.text = text;
        }

        public void Hide()
        {
            current = null;
            if (panel != null && panel.activeSelf) panel.SetActive(false);
        }
    }
}
