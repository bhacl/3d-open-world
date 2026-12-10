using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>Workbench crafting panel for planks, bridge repair kit, potions, bouquets and iron sword.</summary>
    public class CraftingView : MonoBehaviour
    {
        public bool IsOpen => panel != null && panel.activeSelf;

        GameObject panel;
        Text titleText, hintText, closeLabel;
        RectTransform listContent;
        Action onWorldChanged;

        public static CraftingView Create(Transform canvasRoot)
        {
            var go = RuntimeUiFactory.Node("UI_Crafting", canvasRoot);
            RuntimeUiFactory.Stretch(go, Vector2.zero, Vector2.zero);
            var view = go.AddComponent<CraftingView>();
            view.Build();
            return view;
        }

        void Build()
        {
            panel = RuntimeUiFactory.Node("Panel", transform);
            RuntimeUiFactory.Stretch(panel, Vector2.zero, Vector2.zero);
            RuntimeUiFactory.Panel(panel, RuntimeUiFactory.NightBackdrop, raycast: true, shadow: false);

            var card = RuntimeUiFactory.Node("Card", panel.transform);
            RuntimeUiFactory.Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840f, 660f));
            RuntimeUiFactory.Panel(card, RuntimeUiFactory.Parchment);

            titleText = RuntimeUiFactory.Label(card.transform, "Title", "", 32, RuntimeUiFactory.BrickRed, TextAnchor.MiddleLeft, FontStyle.Bold);
            RuntimeUiFactory.Place(titleText.gameObject, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(600f, 44f));

            hintText = RuntimeUiFactory.Label(card.transform, "Hint", "", 19, RuntimeUiFactory.WoodBrown, TextAnchor.MiddleLeft);
            RuntimeUiFactory.Place(hintText.gameObject, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -66f), new Vector2(780f, 30f));

            (_, listContent) = RuntimeUiFactory.MakeScrollArea(card.transform, "Scroll", new Vector2(26f, 84f), new Vector2(-26f, -106f));

            var (closeBtn, cLbl, _) = RuntimeUiFactory.MakeButton(card.transform, "BtnClose", "", RuntimeUiFactory.BrickRed, RuntimeUiFactory.Cream, 48f, 22, Hide);
            RuntimeUiFactory.Place(closeBtn.gameObject, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-26f, 20f), new Vector2(180f, 48f));
            closeLabel = cLbl;

            panel.SetActive(false);
        }

        public void Bind(Action worldChangedCallback) => onWorldChanged = worldChangedCallback;

        public void Open()
        {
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
            titleText.text = GameLocalization.T("Cottage Workbench — Crafting", "小屋工作台 — 手工制作");
            hintText.text = GameLocalization.T(
                "Gather timber, herbs and slime gel in the West Wilds, or mine iron ore across the East Bridge.",
                "在西林荒野采集原木、草药和史莱姆凝胶，或修好东桥后去东岸开采铁矿制作高级装备。");
            closeLabel.text = GameLocalization.T("Close (Esc)", "关闭 (Esc)");

            for (int i = listContent.childCount - 1; i >= 0; i--)
                Destroy(listContent.GetChild(i).gameObject);

            foreach (var recipe in TownEconomy.Recipes)
            {
                var r = recipe;
                bool can = TownEconomy.CanCraft(w, r);

                var row = RuntimeUiFactory.Node("Recipe_" + r.id, listContent);
                RuntimeUiFactory.Panel(row, RuntimeUiFactory.ParchmentDark, raycast: false, shadow: false);
                var rle = row.AddComponent<LayoutElement>();
                rle.preferredHeight = 84f;
                rle.minHeight = 84f;

                var hlg = row.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(14, 12, 8, 8);
                hlg.spacing = 12f;
                hlg.childControlWidth = false;
                hlg.childControlHeight = true;
                hlg.childAlignment = TextAnchor.MiddleLeft;

                var sb = new StringBuilder();
                sb.Append($"<b>{TownDatabase.ItemName(r.outputItemId)} ×{r.outputCount}</b>\n");
                sb.Append($"<size=17>{GameLocalization.T(r.descEn, r.descZh)}</size>\n<size=17>");
                for (int k = 0; k < r.ingredients.Length; k++)
                {
                    var ing = r.ingredients[k];
                    int have = w.GetItemCount(ing.itemId);
                    string color = have >= ing.count ? "#2A6B37" : "#A63D2C";
                    if (k > 0) sb.Append("   ");
                    sb.Append($"<color={color}>{TownDatabase.ItemName(ing.itemId)} {have}/{ing.count}</color>");
                }
                sb.Append("</size>");

                var lbl = RuntimeUiFactory.Label(row.transform, "Info", sb.ToString(), 20, RuntimeUiFactory.Ink, TextAnchor.MiddleLeft);
                lbl.lineSpacing = 1.08f;
                lbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 570f;

                var (btn, _, _) = RuntimeUiFactory.MakeButton(row.transform, "Craft",
                    GameLocalization.T("Craft", "制作"),
                    can ? RuntimeUiFactory.ForestGreen : RuntimeUiFactory.WoodBrown,
                    RuntimeUiFactory.Cream, 46f, 20, () =>
                    {
                        TownEconomy.TryCraft(w, r.id, out var msg);
                        gm.ShowToast(msg);
                        onWorldChanged?.Invoke();
                        Refresh();
                    });
                btn.interactable = can;
                btn.GetComponent<LayoutElement>().preferredWidth = 136f;
            }
        }
    }
}
