using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>Compact player HP, Stamina, Weapon and Mount status bar under the date display.</summary>
    public class PlayerVitalsView : MonoBehaviour
    {
        GameObject rootPanel;
        RectTransform hpFill, staFill;
        Text hpText, statusText;

        int lastHp = int.MinValue;
        int lastMaxHp = int.MinValue;
        int lastStaBucket = int.MinValue;
        string lastWeaponId;
        bool lastMounted;
        bool lastTouch;
        bool lastChinese;
        bool hasRendered;

        public static PlayerVitalsView Create(Transform canvasRoot)
        {
            var go = RuntimeUiFactory.Node("UI_PlayerVitals", canvasRoot);
            RuntimeUiFactory.Place(go, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -184f), new Vector2(430f, 88f));
            var view = go.AddComponent<PlayerVitalsView>();
            view.Build();
            return view;
        }

        void OnEnable() => GameLocalization.Changed += OnLanguageChanged;
        void OnDisable() => GameLocalization.Changed -= OnLanguageChanged;

        void OnLanguageChanged()
        {
            hasRendered = false;
            GameLocalization.ApplyFontToHierarchy(transform);
        }

        void Build()
        {
            rootPanel = RuntimeUiFactory.Node("Panel", transform);
            RuntimeUiFactory.Stretch(rootPanel, Vector2.zero, Vector2.zero);
            RuntimeUiFactory.Panel(rootPanel, RuntimeUiFactory.Parchment, raycast: false);

            var hpBg = RuntimeUiFactory.Node("HpBg", rootPanel.transform);
            RuntimeUiFactory.Place(hpBg, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -14f), new Vector2(398f, 20f));
            RuntimeUiFactory.Panel(hpBg, new Color(0.28f, 0.21f, 0.17f, 0.45f), raycast: false, shadow: false);

            var hpGo = RuntimeUiFactory.Node("HpFill", hpBg.transform);
            RuntimeUiFactory.Stretch(hpGo, Vector2.zero, Vector2.zero);
            RuntimeUiFactory.Panel(hpGo, new Color(0.76f, 0.24f, 0.21f, 1f), raycast: false, shadow: false);
            hpFill = (RectTransform)hpGo.transform;

            hpText = RuntimeUiFactory.Label(hpBg.transform, "HpLabel", "HP 100/100", 15, RuntimeUiFactory.Cream, TextAnchor.MiddleCenter, FontStyle.Bold);
            RuntimeUiFactory.Stretch(hpText.gameObject, Vector2.zero, Vector2.zero);

            var staBg = RuntimeUiFactory.Node("StaBg", rootPanel.transform);
            RuntimeUiFactory.Place(staBg, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -40f), new Vector2(398f, 12f));
            RuntimeUiFactory.Panel(staBg, new Color(0.28f, 0.21f, 0.17f, 0.35f), raycast: false, shadow: false);

            var staGo = RuntimeUiFactory.Node("StaFill", staBg.transform);
            RuntimeUiFactory.Stretch(staGo, Vector2.zero, Vector2.zero);
            RuntimeUiFactory.Panel(staGo, new Color(0.27f, 0.62f, 0.36f, 1f), raycast: false, shadow: false);
            staFill = (RectTransform)staGo.transform;

            statusText = RuntimeUiFactory.Label(rootPanel.transform, "Status", "", 17, RuntimeUiFactory.WoodBrown, TextAnchor.MiddleLeft);
            RuntimeUiFactory.Place(statusText.gameObject, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 8f), new Vector2(398f, 24f));

            GameLocalization.ApplyFontToHierarchy(transform);
        }

        public void SetVisible(bool visible)
        {
            if (rootPanel != null && rootPanel.activeSelf != visible) rootPanel.SetActive(visible);
        }

        public void UpdateVitals(WorldState w, bool mounted)
        {
            if (w == null || rootPanel == null) return;
            float hpPct = w.playerMaxHp > 0 ? Mathf.Clamp01((float)w.playerHp / w.playerMaxHp) : 1f;
            float staPct = w.playerMaxStamina > 0f ? Mathf.Clamp01(w.playerStamina / w.playerMaxStamina) : 1f;
            int staBucket = Mathf.RoundToInt(staPct * 200f);
            string weaponId = w.equippedWeaponId ?? "wood_sword";
            bool isTouch = GameManager.Instance != null && GameManager.Instance.TouchControls != null;
            bool isZh = GameLocalization.IsChinese;

            if (hasRendered && w.playerHp == lastHp && w.playerMaxHp == lastMaxHp && staBucket == lastStaBucket &&
                weaponId == lastWeaponId && mounted == lastMounted && isTouch == lastTouch && isZh == lastChinese)
                return;

            if (!hasRendered || w.playerHp != lastHp || w.playerMaxHp != lastMaxHp || isZh != lastChinese)
            {
                if (hpFill != null) hpFill.anchorMax = new Vector2(hpPct, 1f);
                if (hpText != null)
                    hpText.text = isZh ? $"生命 {w.playerHp}/{w.playerMaxHp}" : $"HP {w.playerHp}/{w.playerMaxHp}";
            }

            if (!hasRendered || staBucket != lastStaBucket)
            {
                if (staFill != null) staFill.anchorMax = new Vector2(staPct, 1f);
            }

            if (!hasRendered || weaponId != lastWeaponId || mounted != lastMounted || isTouch != lastTouch || isZh != lastChinese)
            {
                if (statusText != null)
                {
                    string weapon = TownDatabase.ItemName(weaponId);
                    string mountStr = mounted
                        ? (isTouch ? GameLocalization.T("Mounted", "骑乘中") : GameLocalization.T("Mounted (M dismount)", "骑乘中（按 M 下马）"))
                        : (isTouch ? GameLocalization.T("Ready", "探索中") : GameLocalization.T("M: Mount · I: Bag", "M 坐骑 · I 背包"));
                    statusText.text = $"{weapon}  ·  {mountStr}";
                }
            }

            lastHp = w.playerHp;
            lastMaxHp = w.playerMaxHp;
            lastStaBucket = staBucket;
            lastWeaponId = weaponId;
            lastMounted = mounted;
            lastTouch = isTouch;
            lastChinese = isZh;
            hasRendered = true;
        }
    }
}
