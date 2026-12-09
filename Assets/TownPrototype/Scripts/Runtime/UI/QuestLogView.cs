using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>Always-visible tracker plus a toggleable full quest log. Prefab: Prefabs/UI/UI_QuestLog.</summary>
    public class QuestLogView : MonoBehaviour
    {
        public Text trackerText;
        public GameObject logPanel;
        public Text logText;

        public bool IsOpen => logPanel != null && logPanel.activeSelf;

        void Awake()
        {
            if (logPanel != null) logPanel.SetActive(false);
        }

        public void SetContent(string tracker, string log)
        {
            if (trackerText != null) trackerText.text = tracker;
            if (logText != null) logText.text = log;
        }

        public void Toggle() => SetOpen(!IsOpen);

        public void SetOpen(bool open)
        {
            if (logPanel != null) logPanel.SetActive(open);
        }
    }
}
