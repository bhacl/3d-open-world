using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace TownPrototype
{
    /// <summary>
    /// Opened from the existing Notice Board in the town square.
    /// Tab 1: Notice Board (public notices).
    /// Tab 2: "天道纪事" (Heavenly Dao Chronicle) — dated record of public world events discovered by the player,
    /// showing cause, duration, status, dated follow-ups and final outcome.
    /// </summary>
    public class DaoChronicleView : MonoBehaviour
    {
        public bool IsOpen => panel != null && panel.activeSelf;

        GameObject panel;
        Text titleText, boardTabLabel, daoTabLabel, closeLabel;
        Image boardTabBg, daoTabBg;
        RectTransform listContent;
        bool showChronicleTab;

        public static DaoChronicleView Create(Transform canvasRoot)
        {
            var go = RuntimeUiFactory.Node("UI_DaoChronicle", canvasRoot);
            RuntimeUiFactory.Stretch(go, Vector2.zero, Vector2.zero);
            var view = go.AddComponent<DaoChronicleView>();
            view.Build();
            return view;
        }

        void Build()
        {
            panel = RuntimeUiFactory.Node("Panel", transform);
            RuntimeUiFactory.Stretch(panel, Vector2.zero, Vector2.zero);
            RuntimeUiFactory.Panel(panel, RuntimeUiFactory.NightBackdrop, raycast: true, shadow: false);

            var card = RuntimeUiFactory.Node("Card", panel.transform);
            RuntimeUiFactory.Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 680f));
            RuntimeUiFactory.Panel(card, RuntimeUiFactory.Parchment);

            titleText = RuntimeUiFactory.Label(card.transform, "Title", "", 32, RuntimeUiFactory.BrickRed, TextAnchor.MiddleLeft, FontStyle.Bold);
            RuntimeUiFactory.Place(titleText.gameObject, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(640f, 44f));

            var tabs = RuntimeUiFactory.Node("Tabs", card.transform);
            RuntimeUiFactory.Place(tabs, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -76f), new Vector2(844f, 46f));
            var hlg = tabs.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;

            (_, boardTabLabel, boardTabBg) = RuntimeUiFactory.MakeButton(tabs.transform, "TabBoard", "", RuntimeUiFactory.ForestGreen, RuntimeUiFactory.Cream, 44f, 22, () => { showChronicleTab = false; Refresh(); });
            (_, daoTabLabel, daoTabBg) = RuntimeUiFactory.MakeButton(tabs.transform, "TabDao", "", RuntimeUiFactory.ParchmentDark, RuntimeUiFactory.Ink, 44f, 22, () => { showChronicleTab = true; Refresh(); });

            (_, listContent) = RuntimeUiFactory.MakeScrollArea(card.transform, "Scroll", new Vector2(28f, 82f), new Vector2(-28f, -134f));

            var (closeBtn, cLbl, _) = RuntimeUiFactory.MakeButton(card.transform, "BtnClose", "", RuntimeUiFactory.BrickRed, RuntimeUiFactory.Cream, 46f, 21, Hide);
            RuntimeUiFactory.Place(closeBtn.gameObject, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 20f), new Vector2(180f, 46f));
            closeLabel = cLbl;

            panel.SetActive(false);
        }

        void OnEnable() => GameLocalization.Changed += Refresh;
        void OnDisable() => GameLocalization.Changed -= Refresh;

        public void Open(bool openOnChronicle = false)
        {
            var gm = GameManager.Instance;
            if (gm?.Session?.World != null)
            {
                WorldDao.MarkPublicBoardEventsDiscovered(gm.Session.World);
                gm.Session.RaiseChanged();
            }
            showChronicleTab = openOnChronicle;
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
            titleText.text = showChronicleTab
                ? GameLocalization.T("Heavenly Dao Chronicle", "天道纪事")
                : GameLocalization.T("Town Notice Board", "小镇公告栏");
            boardTabLabel.text = GameLocalization.T("Notice Board", "镇上公告栏");
            daoTabLabel.text = GameLocalization.T("Heavenly Dao Chronicle (Events & Outcomes)", "天道纪事（已知事件与后续）");
            closeLabel.text = GameLocalization.T("Close (Esc)", "关闭 (Esc)");

            boardTabBg.color = !showChronicleTab ? RuntimeUiFactory.ForestGreen : RuntimeUiFactory.ParchmentDark;
            boardTabLabel.color = !showChronicleTab ? RuntimeUiFactory.Cream : RuntimeUiFactory.Ink;
            daoTabBg.color = showChronicleTab ? RuntimeUiFactory.ForestGreen : RuntimeUiFactory.ParchmentDark;
            daoTabLabel.color = showChronicleTab ? RuntimeUiFactory.Cream : RuntimeUiFactory.Ink;

            for (int i = listContent.childCount - 1; i >= 0; i--)
                Destroy(listContent.GetChild(i).gameObject);

            if (!showChronicleTab)
                RenderNoticeBoard(gm);
            else
                RenderChronicle(w);
        }

        void RenderNoticeBoard(GameManager gm)
        {
            var lines = gm.Session.GetNoticeBoardLines();
            foreach (var l in lines)
            {
                var row = RuntimeUiFactory.Node("Notice", listContent);
                RuntimeUiFactory.Panel(row, RuntimeUiFactory.ParchmentDark, raycast: false, shadow: false);
                var le = row.AddComponent<LayoutElement>();
                le.preferredHeight = 68f;
                var txt = RuntimeUiFactory.Label(row.transform, "Txt", "• " + l, 20, RuntimeUiFactory.Ink, TextAnchor.MiddleLeft);
                RuntimeUiFactory.Stretch(txt.gameObject, new Vector2(16f, 6f), new Vector2(-16f, -6f));
            }

            var (jumpBtn, _, _) = RuntimeUiFactory.MakeButton(listContent, "BtnOpenDao",
                GameLocalization.T("Open Heavenly Dao Chronicle →", "查看「天道纪事」完整事件与后续 →"),
                RuntimeUiFactory.ForestGreen, RuntimeUiFactory.Cream, 50f, 21, () =>
                {
                    showChronicleTab = true;
                    Refresh();
                });
            jumpBtn.GetComponent<LayoutElement>().preferredHeight = 50f;
        }

        void RenderChronicle(WorldState w)
        {
            var events = WorldDao.GetDiscoveredEvents(w);
            if (events.Count == 0)
            {
                var empty = RuntimeUiFactory.Label(listContent, "Empty",
                    GameLocalization.T("No major world events recorded yet. Come back after a few days or talk with villagers.", "暂未记录公开的大事件。过几天再来公告栏看看，或找村民聊聊吧。"),
                    20, RuntimeUiFactory.WoodBrown, TextAnchor.MiddleCenter);
                empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 90f;
                return;
            }

            foreach (var evt in events)
            {
                var card = RuntimeUiFactory.Node("DaoEvt_" + evt.id, listContent);
                RuntimeUiFactory.Panel(card, RuntimeUiFactory.ParchmentDark, raycast: false, shadow: false);

                string badge = FormatStatusBadge(evt.status);
                var sb = new StringBuilder();
                if (GameLocalization.IsChinese)
                {
                    sb.AppendLine($"<b>{evt.Title}</b>   {badge}");
                    sb.AppendLine($"<size=17><color=#6B4A30>日期：第{evt.startDay}天 ~ 第{evt.endDay}天（持续{evt.durationDays}天）</color></size>");
                    sb.AppendLine($"<b>起因：</b>{evt.Cause}");
                }
                else
                {
                    sb.AppendLine($"<b>{evt.Title}</b>   {badge}");
                    sb.AppendLine($"<size=17><color=#6B4A30>Days {evt.startDay}–{evt.endDay} ({evt.durationDays}d)</color></size>");
                    sb.AppendLine($"<b>Cause:</b> {evt.Cause}");
                }

                if (evt.notes != null && evt.notes.Count > 0)
                {
                    sb.AppendLine(GameLocalization.IsChinese ? "<b>纪事后续：</b>" : "<b>Chronicle:</b>");
                    foreach (var n in evt.notes)
                    {
                        string text = GameLocalization.T(n.textEn, n.textZh);
                        sb.AppendLine(GameLocalization.IsChinese
                            ? $"• 第{n.day}天：{text}"
                            : $"  • Day {n.day}: {text}");
                    }
                }
                if (!string.IsNullOrEmpty(evt.Outcome))
                {
                    sb.Append(GameLocalization.IsChinese ? $"<b>结果：</b>{evt.Outcome}" : $"<b>Outcome:</b> {evt.Outcome}");
                }

                var txt = RuntimeUiFactory.Label(card.transform, "Body", sb.ToString().TrimEnd(), 18, RuntimeUiFactory.Ink, TextAnchor.UpperLeft);
                txt.lineSpacing = 1.15f;
                RuntimeUiFactory.Stretch(txt.gameObject, new Vector2(16f, 12f), new Vector2(-16f, -12f));

                int lineEst = 4 + (evt.notes != null ? evt.notes.Count * 2 : 0) + (!string.IsNullOrEmpty(evt.Outcome) ? 2 : 0);
                var le = card.AddComponent<LayoutElement>();
                le.preferredHeight = Mathf.Max(140f, lineEst * 27f + 24f);
            }
        }

        static string FormatStatusBadge(DaoEventStatus status)
        {
            switch (status)
            {
                case DaoEventStatus.Active:
                    return $"<color=#B86B14><b>[{GameLocalization.T("Active", "进行中")}]</b></color>";
                case DaoEventStatus.ResolvedByPlayer:
                    return $"<color=#236B36><b>[{GameLocalization.T("You Helped", "你已协助解决")}]</b></color>";
                default:
                    return $"<color=#4A5A78><b>[{GameLocalization.T("Town Resolved", "小镇自行解决")}]</b></color>";
            }
        }
    }
}
