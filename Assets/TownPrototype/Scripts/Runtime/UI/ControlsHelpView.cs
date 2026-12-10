using System;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>
    /// Clickable cozy desktop quick-action dock ([I] Bag, [M] Mount, [J] Quests, [G] Guide, [Esc] Menu, [F1] Help)
    /// plus toggleable Controls cheat-sheet. Automatically hidden on touch devices. Prefab: Prefabs/UI/UI_ControlsHelp.
    /// </summary>
    public class ControlsHelpView : MonoBehaviour
    {
        public GameObject panel;
        public bool IsOpen => panel != null && panel.activeSelf;

        Text hintText, titleText, keysText, actionsText;
        GameObject dockBar;
        Text[] dockLabels;

        void Awake()
        {
            hintText = FindText("Hint");
            titleText = FindText("Title");
            keysText = FindText("Keys");
            actionsText = FindText("Actions");
            BuildQuickActionDock();
            RestyleHelpPanel();
            RefreshLabels();
        }

        void BuildQuickActionDock()
        {
            // Hide legacy plain text hint strip; replace with sleek clickable rounded desktop action pills!
            if (hintText != null) hintText.gameObject.SetActive(false);
            if (dockBar != null) return;

            dockBar = RuntimeUiFactory.Node("QuickActionDock", transform);
            RuntimeUiFactory.Place(dockBar, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(-6f, -6f), new Vector2(690f, 38f));
            var hlg = dockBar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;

            dockLabels = new Text[6];
            dockLabels[0] = MakeDockPill("DockBag", () => GameManager.Instance?.OpenInventory());
            dockLabels[1] = MakeDockPill("DockMount", () =>
            {
                var gm = GameManager.Instance;
                if (gm != null && gm.Player != null && MountController.Instance != null)
                    MountController.Instance.ToggleMount(gm.Player);
            });
            dockLabels[2] = MakeDockPill("DockQuests", () => GameManager.Instance?.questLog?.Toggle());
            dockLabels[3] = MakeDockPill("DockGuide", () => GameManager.Instance?.CycleWaypointFromUi());
            dockLabels[4] = MakeDockPill("DockMenu", () => GameManager.Instance?.OpenPauseMenuFromUi());
            dockLabels[5] = MakeDockPill("DockHelp", Toggle);
        }

        Text MakeDockPill(string name, Action onClick)
        {
            var (btn, lbl, _) = RuntimeUiFactory.MakeButton(dockBar.transform, name, "", RuntimeUiFactory.DarkGlass, RuntimeUiFactory.Cream, 36f, 15, onClick);
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            lbl.resizeTextForBestFit = true;
            lbl.resizeTextMinSize = 12;
            lbl.resizeTextMaxSize = 15;
            return lbl;
        }

        void RestyleHelpPanel()
        {
            if (panel == null) return;
            RuntimeUiFactory.ApplyStorybookCard(panel, RuntimeUiFactory.DarkGlass, RuntimeUiFactory.Gold, raycast: true, shadow: true);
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
            if (dockLabels != null && dockLabels.Length >= 6)
            {
                dockLabels[0].text = GameLocalization.T("[I] Bag", "[I] 背包");
                dockLabels[1].text = GameLocalization.T("[M] Mount", "[M] 坐骑");
                dockLabels[2].text = GameLocalization.T("[J] Log", "[J] 任务");
                dockLabels[3].text = GameLocalization.T("[G] Guide", "[G] 指引");
                dockLabels[4].text = GameLocalization.T("[Esc] Menu", "[Esc] 设置");
                dockLabels[5].text = GameLocalization.T("[F1] Help", "[F1] 帮助");
            }
            if (titleText != null) titleText.text = GameLocalization.T("CONTROLS", "操作指南");
            if (keysText != null)
            {
                keysText.text = GameLocalization.IsChinese
                    ? "WASD / 方向键\nShift\n鼠标 / 滚轮 / Z,C\n左键 / Space\nE 或 F\nG\nM\nI\nJ / Tab\nV\nH / Y / B\nF5 / F9\nN / T\nF6 (+Shift/Ctrl)\nEsc\nF1"
                    : "WASD / Arrows\nShift\nMouse / Wheel / Z,C\nLMB / Space\nE  or  F\nG\nM\nI\nJ  or  Tab\nV\nH / Y / B\nF5  /  F9\nN / T\nF6 (+Shift/Ctrl)\nEsc\nF1";
            }
            if (actionsText != null)
            {
                actionsText.text = GameLocalization.IsChinese
                    ? "移动（对话中走开可自动关闭）\n奔跑 / 策马疾驰\n视角 / 缩放\n攻击 / 闪避翻滚（对话中为继续）\n对话 / 进出房间 / 采集 / 制作 / 种植\n切换任务指引目标\n召唤与上下坐骑\n打开背包\n任务日志\n切换 3D / 俯视视角\n头顶名牌 / 昨日晨报 / 小镇志\n快速存档 / 读档\n睡觉到次日 / 跳过一小时\n快进一周 / 一季 / 一年\n暂停菜单 / 关闭窗口\n展开或隐藏操作面板"
                    : "Move (walk away to close dialogue)\nRun / Gallop\nLook / Zoom camera\nAttack / Dodge (Continue in dialogue)\nTalk, enter room, gather, craft, farm\nCycle quest waypoint target\nSummon / ride mount\nInventory bag\nQuest log\n3D / top-down view\nName tags / Yesterday / Town book\nQuick Save / Load\nSleep / Skip 1 hour\nSkip week / season / year\nPause menu / Close\nToggle controls help";
            }
        }

        Text FindText(string name)
        {
            var t = CharacterVisual.FindDeep(transform, name);
            return t != null ? t.GetComponent<Text>() : null;
        }
    }
}
