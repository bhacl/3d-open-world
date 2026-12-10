using System;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>Shop UI for trading with town vendors (Otto, Hugo, Mabel, Clara, Theo): Buy & Sell tabs.</summary>
    public class ShopView : MonoBehaviour
    {
        public bool IsOpen => panel != null && panel.activeSelf;

        GameObject panel;
        Text titleText, coinsText, buyTabLabel, sellTabLabel, closeLabel;
        Image buyTabBg, sellTabBg;
        RectTransform listContent;

        string vendorId;
        bool sellMode;
        Action onWorldChanged;

        public static ShopView Create(Transform canvasRoot)
        {
            var go = RuntimeUiFactory.Node("UI_Shop", canvasRoot);
            RuntimeUiFactory.Stretch(go, Vector2.zero, Vector2.zero);
            var view = go.AddComponent<ShopView>();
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
            RuntimeUiFactory.Place(titleText.gameObject, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(460f, 44f));

            coinsText = RuntimeUiFactory.Label(card.transform, "Coins", "", 24, RuntimeUiFactory.WoodBrown, TextAnchor.MiddleRight, FontStyle.Bold);
            RuntimeUiFactory.Place(coinsText.gameObject, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(240f, 40f));

            var tabRow = RuntimeUiFactory.Node("Tabs", card.transform);
            RuntimeUiFactory.Place(tabRow, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(728f, 46f));
            var hlg = tabRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;

            (_, buyTabLabel, buyTabBg) = RuntimeUiFactory.MakeButton(tabRow.transform, "TabBuy", "", RuntimeUiFactory.ForestGreen, RuntimeUiFactory.Cream, 44f, 22, () => { sellMode = false; Refresh(); });
            (_, sellTabLabel, sellTabBg) = RuntimeUiFactory.MakeButton(tabRow.transform, "TabSell", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 44f, 22, () => { sellMode = true; Refresh(); });

            (_, listContent) = RuntimeUiFactory.MakeScrollArea(card.transform, "Scroll", new Vector2(26f, 84f), new Vector2(-26f, -136f));

            var (closeBtn, cLbl, _) = RuntimeUiFactory.MakeButton(card.transform, "BtnClose", "", RuntimeUiFactory.BrickRed, RuntimeUiFactory.Cream, 48f, 22, Hide);
            RuntimeUiFactory.Place(closeBtn.gameObject, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-26f, 20f), new Vector2(180f, 48f));
            closeLabel = cLbl;

            panel.SetActive(false);
        }

        public void Bind(Action worldChangedCallback) => onWorldChanged = worldChangedCallback;

        public void Open(string vendorNpcId)
        {
            vendorId = vendorNpcId;
            sellMode = false;
            panel.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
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
            titleText.text = GameLocalization.IsChinese
                ? $"{TownDatabase.NpcName(vendorId)}的店铺"
                : $"{TownDatabase.NpcName(vendorId)}'s Shop";
            coinsText.text = GameLocalization.IsChinese ? $"金币：{w.coins}" : $"Coins: {w.coins}";
            buyTabLabel.text = GameLocalization.T("Buy Goods", "购买商品");
            sellTabLabel.text = GameLocalization.T("Sell From Bag", "出售物品");
            closeLabel.text = GameLocalization.T("Close (Esc)", "关闭 (Esc)");

            buyTabBg.color = !sellMode ? RuntimeUiFactory.ForestGreen : RuntimeUiFactory.ParchmentDark;
            buyTabLabel.color = !sellMode ? RuntimeUiFactory.Cream : RuntimeUiFactory.Ink;
            sellTabBg.color = sellMode ? RuntimeUiFactory.ForestGreen : RuntimeUiFactory.ParchmentDark;
            sellTabLabel.color = sellMode ? RuntimeUiFactory.Cream : RuntimeUiFactory.Ink;

            for (int i = listContent.childCount - 1; i >= 0; i--)
                Destroy(listContent.GetChild(i).gameObject);

            if (!sellMode)
            {
                var offers = TownEconomy.GetOffersFor(vendorId, w);
                foreach (var offer in offers)
                {
                    var o = offer;
                    int owned = w.GetItemCount(o.itemId);
                    var row = MakeRow(listContent);
                    var lbl = RuntimeUiFactory.Label(row.transform, "Name",
                        GameLocalization.IsChinese
                            ? $"<b>{TownDatabase.ItemName(o.itemId)}</b>   （拥有 {owned}）"
                            : $"<b>{TownDatabase.ItemName(o.itemId)}</b>   (Owned: {owned})",
                        21, RuntimeUiFactory.Ink, TextAnchor.MiddleLeft);
                    lbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 480f;

                    var (btn, _, _) = RuntimeUiFactory.MakeButton(row.transform, "Buy",
                        GameLocalization.IsChinese ? $"购买 ({o.price}金)" : $"Buy ({o.price}g)",
                        w.coins >= o.price ? RuntimeUiFactory.ForestGreen : RuntimeUiFactory.WoodBrown,
                        RuntimeUiFactory.Cream, 42f, 19, () =>
                        {
                            TownEconomy.TryBuy(w, vendorId, o.itemId, out var msg);
                            gm.ShowToast(msg);
                            onWorldChanged?.Invoke();
                            Refresh();
                        });
                    btn.interactable = w.coins >= o.price;
                    btn.GetComponent<LayoutElement>().preferredWidth = 170f;
                }
            }
            else
            {
                int shown = 0;
                foreach (var stack in w.inventory)
                {
                    var info = TownEconomy.GetInfo(stack.itemId);
                    if (info == null || !info.sellable || info.sellPrice <= 0) continue;
                    shown++;
                    var id = stack.itemId;
                    var row = MakeRow(listContent);
                    var lbl = RuntimeUiFactory.Label(row.transform, "Name",
                        $"<b>{TownDatabase.ItemName(id)}</b>  ×{stack.count}", 21, RuntimeUiFactory.Ink, TextAnchor.MiddleLeft);
                    lbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 480f;

                    var (btn, _, _) = RuntimeUiFactory.MakeButton(row.transform, "Sell",
                        GameLocalization.IsChinese ? $"出售 (+{info.sellPrice}金)" : $"Sell (+{info.sellPrice}g)",
                        RuntimeUiFactory.BrickRed, RuntimeUiFactory.Cream, 42f, 19, () =>
                        {
                            TownEconomy.TrySell(w, id, out var msg);
                            gm.ShowToast(msg);
                            onWorldChanged?.Invoke();
                            Refresh();
                        });
                    btn.GetComponent<LayoutElement>().preferredWidth = 170f;
                }
                if (shown == 0)
                {
                    var empty = RuntimeUiFactory.Label(listContent, "Empty",
                        GameLocalization.T("No sellable items in your bag. Gather materials, harvest crops, or defeat monsters!", "背包里暂无可出售的物品。去采集、种田或打怪收集材料吧！"),
                        21, RuntimeUiFactory.WoodBrown, TextAnchor.MiddleCenter);
                    empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 80f;
                }
            }
        }

        static GameObject MakeRow(RectTransform parent)
        {
            var row = RuntimeUiFactory.Node("Row", parent);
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
            return row;
        }
    }
}
