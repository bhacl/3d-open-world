using UnityEngine;

namespace TownPrototype
{
    /// <summary>Controls cheat-sheet, toggled with F1. Prefab: Prefabs/UI/UI_ControlsHelp.</summary>
    public class ControlsHelpView : MonoBehaviour
    {
        public GameObject panel;
        public bool IsOpen => panel != null && panel.activeSelf;
        public void Toggle() { if (panel != null) panel.SetActive(!panel.activeSelf); }
    }
}
