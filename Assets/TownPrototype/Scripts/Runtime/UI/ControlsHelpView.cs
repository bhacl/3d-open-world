using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>Controls cheat-sheet, toggled with F1. Prefab: Prefabs/UI/UI_ControlsHelp.</summary>
    public class ControlsHelpView : MonoBehaviour
    {
        public GameObject panel;
        public bool IsOpen => panel != null && panel.activeSelf;

        Text hintText, titleText, keysText, actionsText;

        void Awake()
        {
            hintText = FindText("Hint");
            titleText = FindText("Title");
            keysText = FindText("Keys");
            actionsText = FindText("Actions");
            RefreshLabels();
        }

        void OnEnable() => GameLocalization.Changed += RefreshLabels;
        void OnDisable() => GameLocalization.Changed -= RefreshLabels;

        public void Toggle()
        {
            if (panel == null) return;
            panel.SetActive(!panel.activeSelf);
            if (panel.activeSelf) RefreshLabels();
        }

        public void RefreshLabels()
        {
            GameLocalization.ApplyFontToHierarchy(transform);
            if (hintText != null)
            {
                hintText.text = GameLocalization.T("F1  Controls  ·  I  Bag  ·  M  Mount  ·  Esc  Menu", "F1 操作  ·  I 背包  ·  M 坐骑  ·  Esc 菜单");
                hintText.rectTransform.sizeDelta = new Vector2(560f, 28f);
            }
            if (titleText != null) titleText.text = GameLocalization.T("CONTROLS", "操作指南");
            if (keysText != null)
            {
                keysText.text = GameLocalization.IsChinese
                    ? "WASD / 方向键\nShift\n鼠标 / 滚轮 / Z,C\n左键 / Space\nE 或 F\nM\nI\nJ / Tab\nV\nH / Y / B\nF5 / F9\nN / T\nF6 (+Shift/Ctrl)\nEsc\nF1"
                    : "WASD / Arrows\nShift\nMouse / Wheel / Z,C\nLMB / Space\nE  or  F\nM\nI\nJ  or  Tab\nV\nH / Y / B\nF5  /  F9\nN / T\nF6 (+Shift/Ctrl)\nEsc\nF1";
            }
            if (actionsText != null)
            {
                actionsText.text = GameLocalization.IsChinese
                    ? "移动\n奔跑\n视角 / 缩放\n攻击 / 闪避翻滚（对话中为继续）\n对话 / 拾取 / 采集 / 制作 / 种植\n召唤与上下坐骑\n打开背包\n任务日志\n切换 3D / 俯视视角\n头顶名牌 / 昨日晨报 / 小镇志\n快速存档 / 读档\n睡觉到次日 / 跳过一小时\n快进一周 / 一季 / 一年\n暂停菜单 / 关闭窗口\n展开或隐藏操作面板"
                    : "Move\nRun\nLook / Zoom camera\nAttack / Dodge (Continue in dialogue)\nTalk, gather, craft, farm, mount\nSummon / ride mount\nInventory bag\nQuest log\n3D / top-down view\nName tags / Yesterday / Town book\nQuick Save / Load\nSleep / Skip 1 hour\nSkip week / season / year\nPause menu / Close\nToggle controls help";
            }
        }

        Text FindText(string name)
        {
            var t = CharacterVisual.FindDeep(transform, name);
            return t != null ? t.GetComponent<Text>() : null;
        }
    }
}
