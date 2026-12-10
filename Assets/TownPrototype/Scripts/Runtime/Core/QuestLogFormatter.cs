using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace TownPrototype
{
    /// <summary>Builds the quest tracker and quest log text (uGUI rich text) from the world state.</summary>
    public static class QuestLogFormatter
    {
        public static string BuildTracker(WorldState w)
        {
            QuestInstance accepted = null, offered = null, resolvedToday = null;
            foreach (var q in w.quests)
            {
                if (q.state == QuestState.Accepted && accepted == null) accepted = q;
                else if (q.state == QuestState.Offered && offered == null) offered = q;
                else if ((q.state == QuestState.Completed || q.state == QuestState.Expired) && q.resolvedDay == w.day) resolvedToday = q;
            }
            if (accepted != null) return $"<b>{GameLocalization.QuestTitle(accepted.id, accepted.title)}</b>\n{ObjectiveText(w, accepted)}";
            if (offered != null)
            {
                string title = GameLocalization.QuestTitle(offered.id, offered.title);
                string giver = TownDatabase.NpcName(offered.giverNpcId);
                return GameLocalization.IsChinese
                    ? $"<b>{title}</b>\n{giver}正在等你的答复。"
                    : $"<b>{title}</b>\n{giver} is waiting for your answer.";
            }
            if (resolvedToday != null) return $"<b>{GameLocalization.QuestTitle(resolvedToday.id, resolvedToday.title)}</b>\n{OutcomeText(w, resolvedToday)}";

            // Show active main quest progress in the tracker when no side request is active.
            string mainTracker = BuildActiveMainTracker(w);
            if (!string.IsNullOrEmpty(mainTracker)) return mainTracker;

            return GameLocalization.T("No active requests.\nTalk to people around town.", "暂无进行中的委托。\n去镇上找村民聊聊天吧。");
        }

        static string BuildActiveMainTracker(WorldState w)
        {
            if (w == null) return null;
            if (!w.HasFlag("main_met_town"))
            {
                int met = CountMetVillagers(w);
                return GameLocalization.IsChinese
                    ? $"<b>主线：认识小镇村民</b>\n与村民打招呼（{met}/3）"
                    : $"<b>Main: Meet the Town</b>\nTalk to villagers ({met}/3)";
            }
            if (!w.HasFlag("east_bridge_repaired"))
            {
                bool hasKit = w.HasItem("bridge_kit");
                return GameLocalization.IsChinese
                    ? (hasKit ? "<b>主线：修复东桥</b>\n前往东桥路障旁按 E 修复桥梁！" : "<b>主线：修复东桥</b>\n在小屋工作台制作【桥梁修缮组件】（松木原木×3、铁钉×1）")
                    : (hasKit ? "<b>Main: Mend the East Bridge</b>\nBring the Bridge Repair Kit to the East Bridge and press E!" : "<b>Main: Mend the East Bridge</b>\nCraft a Bridge Repair Kit at your cottage workbench (Timber x3, Iron Nails x1)");
            }
            if (!w.HasFlag("explored_east_valley"))
            {
                return GameLocalization.IsChinese
                    ? "<b>主线：踏上东岸翠谷</b>\n步行或按 M 骑马跨过修好的东桥，探索东岸！"
                    : "<b>Main: Explore East Valley</b>\nCross the repaired East Bridge (M to ride mount) and explore!";
            }
            return null;
        }

        public static int CountMetVillagers(WorldState w)
        {
            if (w == null) return 0;
            int count = 0;
            foreach (var n in w.npcs)
            {
                if (n == null || n.deceased) continue;
                if (n.HasMemory("met_player") || w.TalkedToday(n.id)) count++;
            }
            return count;
        }

        public static string BuildLog(WorldState w)
        {
            var sb = new StringBuilder();
            sb.AppendLine(GameLocalization.T("<b>MAIN</b>", "<b>主线任务</b>"));
            bool anyMain = false;
            foreach (var m in TownDatabase.MainQuests)
            {
                if (!Conditions.Evaluate(m.visibleCondition, w)) continue;
                anyMain = true;
                sb.AppendLine($"• {GameLocalization.QuestTitle(m.id, m.title)}");
                sb.AppendLine($"   <i>{GameLocalization.QuestDescription(m.id, m.summary)}</i>");
            }
            if (!anyMain) sb.AppendLine(GameLocalization.T("   <i>Ask around town for news.</i>", "   <i>在镇上打听消息吧。</i>"));

            sb.AppendLine();
            sb.AppendLine(GameLocalization.T("<b>REQUESTS</b>", "<b>村民委托</b>"));
            bool anyRequest = false;
            foreach (var q in w.quests) if (q.state != QuestState.Available) anyRequest = true;
            if (!anyRequest) sb.AppendLine(GameLocalization.T("   <i>Nobody has asked you for help yet.</i>", "   <i>目前还没有村民向你求助。</i>"));
            foreach (var q in w.quests)
            {
                if (q.state == QuestState.Available) continue;
                string title = GameLocalization.QuestTitle(q.id, q.title);
                string desc = GameLocalization.QuestDescription(q.id, q.description);
                sb.AppendLine($"• {title}  ({TownDatabase.NpcName(q.giverNpcId)})  — {StateText(q)}");
                if (QuestSystem.IsOpen(q))
                {
                    sb.AppendLine($"   {TextTokens.Render(desc, w)}");
                    sb.AppendLine($"   {ObjectiveText(w, q)}");
                    if (!string.IsNullOrEmpty(q.hint) && w.HasFlag(q.hintFlag))
                        sb.AppendLine(GameLocalization.IsChinese
                            ? $"   <i>线索：{TextTokens.Render(q.hint, w)}</i>"
                            : $"   <i>Clue: {TextTokens.Render(q.hint, w)}</i>");
                }
                else sb.AppendLine($"   {OutcomeText(w, q)}");
            }

            sb.AppendLine();
            sb.AppendLine(GameLocalization.T("<b>BAG</b>", "<b>背包物品（按 I 键打开详细背包）</b>"));
            if (w.inventory.Count == 0) sb.AppendLine(GameLocalization.T("   <i>Empty</i>", "   <i>空空如也</i>"));
            foreach (var i in w.inventory) sb.AppendLine($"• {TownDatabase.ItemName(i.itemId)} x{i.count}");
            sb.AppendLine(GameLocalization.IsChinese ? $"   金币：{w.coins}" : $"   Coins: {w.coins}");
            return sb.ToString();
        }

        static string StateText(QuestInstance q)
        {
            switch (q.state)
            {
                case QuestState.Offered: return GameLocalization.T("waiting for your answer", "待答复");
                case QuestState.Accepted: return GameLocalization.T("accepted", "进行中");
                case QuestState.Declined: return GameLocalization.T("declined", "已婉拒");
                case QuestState.Completed: return GameLocalization.T("done", "已完成");
                case QuestState.Expired: return GameLocalization.T("resolved without you", "小镇自行解决");
                default: return q.state.ToString();
            }
        }

        static string ObjectiveText(WorldState w, QuestInstance q)
        {
            var sb = new StringBuilder();
            foreach (var o in q.objectives)
            {
                if (o.type == "deliver_item")
                {
                    bool have = w.HasItem(o.itemId, o.count);
                    if (GameLocalization.IsChinese)
                    {
                        sb.Append($"将{TownDatabase.ItemName(o.itemId)}交给{TownDatabase.NpcName(o.targetNpcId)}");
                        sb.Append(have ? "（已备齐）" : string.Empty);
                    }
                    else
                    {
                        sb.Append($"Bring {TownDatabase.ItemName(o.itemId)} to {TownDatabase.NpcName(o.targetNpcId)}");
                        sb.Append(have ? " (you have it)" : string.Empty);
                    }
                }
                else if (o.type == "visit_location")
                    sb.Append(GameLocalization.IsChinese ? $"前往{TownDatabase.LocationName(o.locationId)}" : $"Visit {TownDatabase.LocationName(o.locationId)}");
                else if (o.type == "talk_to")
                    sb.Append(GameLocalization.IsChinese ? $"与{TownDatabase.NpcName(o.targetNpcId)}交谈" : $"Talk to {TownDatabase.NpcName(o.targetNpcId)}");
            }
            if (GameLocalization.IsChinese)
                sb.Append(q.deadlineDay == w.day ? "  — 今晚截止" : $"  — 第{q.deadlineDay}天截止");
            else
                sb.Append(q.deadlineDay == w.day ? "  — by tonight" : $"  — by Day {q.deadlineDay}");
            return sb.ToString();
        }

        /// <summary>
        /// One line per resident about what they did yesterday ("Rowan: Fitted a seasoned ash handle..."):
        /// their latest notable diary entries, or their routine if nothing else happened. Empty on Day 1.
        /// </summary>
        public static List<string> BuildYesterdayLines(WorldState w, int maxPerResident = 2)
        {
            var lines = new List<string>();
            int day = w.day - 1;
            if (day < 1) return lines;
            foreach (var npc in TownDatabase.Npcs)
            {
                var notable = new List<string>();
                string routine = null;
                foreach (var d in w.diary)
                {
                    if (d.day != day || d.npcId != npc.id) continue;
                    if (d.routine) routine = d.text;
                    else if (!notable.Contains(d.text)) notable.Add(d.text);
                }
                if (notable.Count == 0 && routine != null) notable.Add(routine);
                if (notable.Count == 0) continue;
                int start = Mathf.Max(0, notable.Count - maxPerResident);
                var picked = notable.GetRange(start, notable.Count - start);
                string body = TextTokens.Render(string.Join(" ", picked), w);
                body = GameLocalization.TranslateNoticeOrDiary(body);
                lines.Add($"<b>{TownDatabase.NpcName(npc.id)}</b>: {body}");
            }
            return lines;
        }

        /// <summary>The town book (B): everyone in town today, then the people remembered, then recent milestones.</summary>
        public static List<string> BuildTownBook(WorldState w, int maxMilestones = 5)
        {
            var lines = new List<string>();
            var gone = new List<string>();
            foreach (var p in w.npcs)
            {
                if (!p.lifeTracked) continue;
                string name = TownDatabase.NpcName(p.id);
                if (p.deceased)
                {
                    gone.Add(GameLocalization.IsChinese ? $"{name}（第{p.diedOnDay}天离世）" : $"{name} (Day {p.diedOnDay})");
                    continue;
                }
                var stage = LifeSimulation.StageOf(w, p);
                var sb = new System.Text.StringBuilder();
                if (GameLocalization.IsChinese)
                    sb.Append("<b>").Append(name).Append("</b>，").Append(stage == LifeStage.Baby ? "婴儿" : $"{LifeSimulation.Age(w, p)}岁");
                else
                    sb.Append("<b>").Append(name).Append("</b>, ").Append(stage == LifeStage.Baby ? "baby" : LifeSimulation.Age(w, p).ToString());
                sb.Append("  ·  ").Append(LifeSimulation.RoleOf(w, p.id));
                var bond = w.PartnerBond(p.id);
                if (bond != null)
                {
                    string other = TownDatabase.NpcName(bond.Other(p.id));
                    switch (bond.stage)
                    {
                        case BondStage.Dating: sb.Append(GameLocalization.IsChinese ? $"  ·  正与{other}交往" : $"  ·  walking out with {other}"); break;
                        case BondStage.Engaged: sb.Append(GameLocalization.IsChinese ? $"  ·  已与{other}订婚" : $"  ·  engaged to {other}"); break;
                        case BondStage.Married: sb.Append(GameLocalization.IsChinese ? $"  ·  配偶：{other}" : $"  ·  married to {other}"); break;
                    }
                }
                if (p.children.Count > 0)
                    sb.Append(GameLocalization.IsChinese ? $"  ·  {p.children.Count}个孩子" : $"  ·  {p.children.Count}{(p.children.Count == 1 ? " child" : " children")}");
                if (p.awayUntilDay > w.day)
                    sb.Append(GameLocalization.IsChinese ? $"  ·  外出至第{p.awayUntilDay}天" : $"  ·  away until Day {p.awayUntilDay}");
                lines.Add(sb.ToString());
            }
            if (gone.Count > 0)
                lines.Add(GameLocalization.IsChinese ? $"<i>铭记故人：{string.Join("、", gone)}</i>" : "<i>Remembered: " + string.Join(", ", gone) + "</i>");
            var recent = LifeSimulation.Chronicle(w, 1, milestonesOnly: true);
            for (int i = Mathf.Max(0, recent.Count - maxMilestones); i < recent.Count; i++) lines.Add(recent[i]);
            return lines;
        }

        /// <summary>"While you were away": the milestones since a day, then how much else happened.</summary>
        public static List<string> BuildAwayLines(WorldState w, int sinceDay, int max = 12)
        {
            var milestones = LifeSimulation.Chronicle(w, sinceDay, milestonesOnly: true);
            var everything = LifeSimulation.Chronicle(w, sinceDay);
            var lines = new List<string>();
            int start = Mathf.Max(0, milestones.Count - max);
            if (start > 0)
                lines.Add(GameLocalization.IsChinese ? $"……还有更早的 {start} 件大事（按 B 查看小镇志）。" : $"...and {start} earlier milestones (B: town book).");
            for (int i = start; i < milestones.Count; i++) lines.Add(milestones[i]);
            if (milestones.Count == 0)
                for (int i = Mathf.Max(0, everything.Count - max); i < everything.Count; i++) lines.Add(everything[i]);
            int others = everything.Count - milestones.Count;
            if (milestones.Count > 0 && others > 0)
                lines.Add(GameLocalization.IsChinese ? $"（另有 {others} 件日常小事：找村民聊聊吧）" : $"(and {others} smaller happenings: ask around town)");
            if (lines.Count == 0) lines.Add(GameLocalization.T("A quiet stretch. Nothing much changed.", "平静的日子，镇上一切如常。"));
            return lines;
        }

        static string OutcomeText(WorldState w, QuestInstance q)
        {
            if (q.state == QuestState.Expired && !string.IsNullOrEmpty(q.expireNote))
                return TextTokens.Render(q.expireNote, w);
            switch (q.outcome)
            {
                case "Helped": return GameLocalization.IsChinese ? $"你提供了帮助。（+{q.rewardCoins} 金币）" : $"You helped. (+{q.rewardCoins} coins)";
                case "SubstituteMaterials":
                    return GameLocalization.IsChinese
                        ? $"{TownDatabase.NpcName(q.giverNpcId)}借用了邻里的替代材料，活儿照做但慢了不少。"
                        : $"{TownDatabase.NpcName(q.giverNpcId)} made do with substitute materials from a neighbour. The work goes on, more slowly.";
                case "Delayed": return GameLocalization.T("Nobody helped in time. The work is delayed.", "没人来得及帮忙，这件事暂时耽搁了。");
                default: return q.outcome ?? string.Empty;
            }
        }
    }
}
