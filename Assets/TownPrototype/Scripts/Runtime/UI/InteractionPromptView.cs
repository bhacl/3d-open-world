using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>"[E] Talk to Rowan" prompt (also directly tappable on touch screens). Prefab: Prefabs/UI/UI_InteractionPrompt.</summary>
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
                    keyText.fontSize = isTouch ? 20 : 28;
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
