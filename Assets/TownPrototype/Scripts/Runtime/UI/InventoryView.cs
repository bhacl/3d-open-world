using System;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>Player bag panel (I key): shows coins, weapon, inventory stacks, Use/Equip and Gift to nearby NPC.</summary>
    public class InventoryView : MonoBehaviour
    {
        public bool IsOpen => panel != null && panel.activeSelf;

        GameObject panel;
        Text titleText, summaryText, closeLabel, giftTargetText;
        RectTransform listContent;

        string giftTargetNpcId;
        Action onWorldChanged;

        public static InventoryView Create(Transform canvasRoot)
        {
            var go = RuntimeUiFactory.Node("UI_Inventory", canvasRoot);
            RuntimeUiFactory.Stretch(go, Vector2.zero, Vector2.zero);
            var view = go.AddComponent<InventoryView>();
            view.Build();
            return view;
        }

        void Build()
        {
            panel = RuntimeUiFactory.Node("Panel", transform);
            RuntimeUiFactory.Stretch(panel, Vector2.zero, Vector2.zero);
            RuntimeUiFactory.Panel(panel, RuntimeUiFactory.NightBackdrop, raycast: true, shadow: false);

            var card = RuntimeUiFactory.Node("Card", panel.transform);
            RuntimeUiFactory.Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 640f));
            RuntimeUiFactory.Panel(card, RuntimeUiFactory.Parchment);

            titleText = RuntimeUiFactory.Label(card.transform, "Title", "", 32, RuntimeUiFactory.BrickRed, TextAnchor.MiddleLeft, FontStyle.Bold);
            RuntimeUiFactory.Place(titleText.gameObject, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(520f, 44f));

            summaryText = RuntimeUiFactory.Label(card.transform, "Summary", "", 20, RuntimeUiFactory.WoodBrown, TextAnchor.MiddleLeft);
            RuntimeUiFactory.Place(summaryText.gameObject, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -66f), new Vector2(720f, 32f));

            giftTargetText = RuntimeUiFactory.Label(card.transform, "GiftTarget", "", 19, RuntimeUiFactory.ForestGreen, TextAnchor.MiddleLeft, FontStyle.Bold);
            RuntimeUiFactory.Place(giftTargetText.gameObject, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -98f), new Vector2(720f, 28f));

            (_, listContent) = RuntimeUiFactory.MakeScrollArea(card.transform, "Scroll", new Vector2(26f, 84f), new Vector2(-26f, -132f));

            var (closeBtn, cLbl, _) = RuntimeUiFactory.MakeButton(card.transform, "BtnClose", "", RuntimeUiFactory.BrickRed, RuntimeUiFactory.Cream, 48f, 22, Hide);
            RuntimeUiFactory.Place(closeBtn.gameObject, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-26f, 20f), new Vector2(180f, 48f));
            closeLabel = cLbl;

            panel.SetActive(false);
        }

        public void Bind(Action worldChangedCallback) => onWorldChanged = worldChangedCallback;

        public void Open(string nearbyNpcId = null)
        {
            giftTargetNpcId = nearbyNpcId;
            panel.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        public void Toggle(string nearbyNpcId = null)
        {
            if (IsOpen) Hide();
            else Open(nearbyNpcId);
        }

        public void Hide()
        {
            if (panel != null) panel.SetActive(false);
        }

        public void Refresh()
        {
            if (panel == null || !panel.activeSelf) return;
            var gm = GameManager.Instance;
            var w = gm?.Session?.World;
            if (w == null) return;

            GameLocalization.ApplyFontToHierarchy(transform);
            titleText.text = GameLocalization.T("Backpack & Equipment", "背包与装备");
            string weaponName = TownDatabase.ItemName(w.equippedWeaponId ?? "wood_sword");
            int dmg = TownEconomy.GetWeaponDamage(w);
            summaryText.text = GameLocalization.IsChinese
                ? $"金币：{w.coins}   ·   生命：{w.playerHp}/{w.playerMaxHp}   ·   武器：{weaponName}（攻击 {dmg}）"
                : $"Coins: {w.coins}   ·   HP: {w.playerHp}/{w.playerMaxHp}   ·   Weapon: {weaponName} ({dmg} DMG)";
            giftTargetText.text = !string.IsNullOrEmpty(giftTargetNpcId)
                ? (GameLocalization.IsChinese
                    ? $"附近村民：{TownDatabase.NpcName(giftTargetNpcId)}（点击“赠送”可提升好感）"
                    : $"Nearby: {TownDatabase.NpcName(giftTargetNpcId)} (Click Gift to build friendship)")
                : GameLocalization.T("Tip: Stand near a villager or open Bag from dialogue to give gifts.", "提示：靠近村民或在对话中点“送礼”即可赠送礼物提升好感。");
            closeLabel.text = GameLocalization.T("Close (I / Esc)", "关闭 (I / Esc)");

            for (int i = listContent.childCount - 1; i >= 0; i--)
                Destroy(listContent.GetChild(i).gameObject);

            if (w.inventory.Count == 0)
            {
                var empty = RuntimeUiFactory.Label(listContent, "Empty",
                    GameLocalization.T("Your bag is empty. Gather timber/herbs in the West Wilds or shop in town!", "背包空空如也。去西林荒野采集原木/草药，或在镇上买些种子吧！"),
                    22, RuntimeUiFactory.WoodBrown, TextAnchor.MiddleCenter);
                var le = empty.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 80f;
                return;
            }

            foreach (var stack in w.inventory)
            {
                var itemId = stack.itemId;
                var info = TownEconomy.GetInfo(itemId);

                var row = RuntimeUiFactory.Node("Row_" + itemId, listContent);
                RuntimeUiFactory.Panel(row, RuntimeUiFactory.ParchmentDark, raycast: false, shadow: false);
                var rle = row.AddComponent<LayoutElement>();
                rle.preferredHeight = 56f;
                rle.minHeight = 56f;

                var hlg = row.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(14, 10, 6, 6);
                hlg.spacing = 10f;
                hlg.childControlWidth = false;
                hlg.childControlHeight = true;
                hlg.childAlignment = TextAnchor.MiddleLeft;

                string meta = string.Empty;
                if (info != null)
                {
                    if (info.healHp > 0) meta = GameLocalization.IsChinese ? $"  [+{info.healHp}生命]" : $"  [+{info.healHp} HP]";
                    else if (info.weaponDamage > 0) meta = GameLocalization.IsChinese ? $"  [攻击 {info.weaponDamage}]" : $"  [{info.weaponDamage} DMG]";
                    else if (info.sellable && info.sellPrice > 0) meta = GameLocalization.IsChinese ? $"  [售价 {info.sellPrice}金]" : $"  [Sell {info.sellPrice}g]";
                }

                var lbl = RuntimeUiFactory.Label(row.transform, "Name", $"<b>{TownDatabase.ItemName(itemId)}</b>  ×{stack.count}{meta}", 21, RuntimeUiFactory.Ink, TextAnchor.MiddleLeft);
                var lle = lbl.gameObject.AddComponent<LayoutElement>();
                lle.preferredWidth = 420f;

                bool canUse = info != null && (info.healHp > 0 || info.healStamina > 0f || info.category == ItemCategory.Weapon);
                if (canUse)
                {
                    string btnText = info.category == ItemCategory.Weapon ? GameLocalization.T("Equip", "装备") : GameLocalization.T("Use", "使用");
                    var (btn, _, _) = RuntimeUiFactory.MakeButton(row.transform, "Use", btnText, RuntimeUiFactory.ForestGreen, RuntimeUiFactory.Cream, 42f, 19, () =>
                    {
                        TownEconomy.TryConsumeOrEquip(w, itemId, out var msg);
                        gm.ShowToast(msg);
                        onWorldChanged?.Invoke();
                        Refresh();
                    });
                    var ble = btn.GetComponent<LayoutElement>();
                    ble.preferredWidth = 104f;
                }

                bool canGift = !string.IsNullOrEmpty(giftTargetNpcId) && info != null && info.giftBonus > 0;
                if (canGift)
                {
                    var (gbtn, _, _) = RuntimeUiFactory.MakeButton(row.transform, "Gift", GameLocalization.T("Gift", "赠送"), RuntimeUiFactory.BrickRed, RuntimeUiFactory.Cream, 42f, 19, () =>
                    {
                        TownEconomy.TryGift(w, giftTargetNpcId, itemId, out var msg);
                        gm.ShowToast(msg);
                        onWorldChanged?.Invoke();
                        Refresh();
                    });
                    var gle = gbtn.GetComponent<LayoutElement>();
                    gle.preferredWidth = 104f;
                }
            }
        }
    }
}
