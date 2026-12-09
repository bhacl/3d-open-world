using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>"[E] Talk to Rowan" prompt. Prefab: Prefabs/UI/UI_InteractionPrompt.</summary>
    public class InteractionPromptView : MonoBehaviour
    {
        public GameObject panel;
        public Text keyText;
        public Text label;
        string current;

        public void Show(string text)
        {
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
