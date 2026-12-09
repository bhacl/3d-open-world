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

        public bool IsVisible => panel != null && panel.activeSelf;

        void Awake()
        {
            if (panel != null) panel.SetActive(false);
        }

        public void Show(string speaker, string role, string body, string hint)
        {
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
