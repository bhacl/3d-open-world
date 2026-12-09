using System.Text;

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
            if (accepted != null) return $"<b>{accepted.title}</b>\n{ObjectiveText(w, accepted)}";
            if (offered != null) return $"<b>{offered.title}</b>\n{TownDatabase.NpcName(offered.giverNpcId)} is waiting for your answer.";
            if (resolvedToday != null) return $"<b>{resolvedToday.title}</b>\n{OutcomeText(resolvedToday)}";
            return "No active requests.\nTalk to people around town.";
        }

        public static string BuildLog(WorldState w)
        {
            var sb = new StringBuilder();
            sb.AppendLine("<b>MAIN</b>");
            bool anyMain = false;
            foreach (var m in TownDatabase.MainQuests)
            {
                if (!Conditions.Evaluate(m.visibleCondition, w)) continue;
                anyMain = true;
                sb.AppendLine($"• {m.title}");
                sb.AppendLine($"   <i>{m.summary}</i>");
            }
            if (!anyMain) sb.AppendLine("   <i>Ask around town for news.</i>");

            sb.AppendLine();
            sb.AppendLine("<b>REQUESTS</b>");
            bool anyRequest = false;
            foreach (var q in w.quests) if (q.state != QuestState.Available) anyRequest = true;
            if (!anyRequest) sb.AppendLine("   <i>Nobody has asked you for help yet.</i>");
            foreach (var q in w.quests)
            {
                if (q.state == QuestState.Available) continue;
                sb.AppendLine($"• {q.title}  ({TownDatabase.NpcName(q.giverNpcId)})  — {StateText(q)}");
                if (QuestSystem.IsOpen(q))
                {
                    sb.AppendLine($"   {TextTokens.Render(q.description, w)}");
                    sb.AppendLine($"   {ObjectiveText(w, q)}");
                    if (!string.IsNullOrEmpty(q.hint) && w.HasFlag(q.hintFlag))
                        sb.AppendLine($"   <i>Clue: {TextTokens.Render(q.hint, w)}</i>");
                }
                else sb.AppendLine($"   {OutcomeText(q)}");
            }

            sb.AppendLine();
            sb.AppendLine("<b>BAG</b>");
            if (w.inventory.Count == 0) sb.AppendLine("   <i>Empty</i>");
            foreach (var i in w.inventory) sb.AppendLine($"• {TownDatabase.ItemName(i.itemId)} x{i.count}");
            sb.AppendLine($"   Coins: {w.coins}");
            return sb.ToString();
        }

        static string StateText(QuestInstance q)
        {
            switch (q.state)
            {
                case QuestState.Offered: return "waiting for your answer";
                case QuestState.Accepted: return "accepted";
                case QuestState.Declined: return "declined";
                case QuestState.Completed: return "done";
                case QuestState.Expired: return "resolved without you";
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
                    sb.Append($"Bring {TownDatabase.ItemName(o.itemId)} to {TownDatabase.NpcName(o.targetNpcId)}");
                    sb.Append(have ? " (you have it)" : string.Empty);
                }
                else if (o.type == "visit_location") sb.Append($"Visit {TownDatabase.LocationName(o.locationId)}");
                else if (o.type == "talk_to") sb.Append($"Talk to {TownDatabase.NpcName(o.targetNpcId)}");
            }
            sb.Append(q.deadlineDay == w.day ? "  — by tonight" : $"  — by Day {q.deadlineDay}");
            return sb.ToString();
        }

        static string OutcomeText(QuestInstance q)
        {
            switch (q.outcome)
            {
                case "Helped": return $"You helped. (+{q.rewardCoins} coins)";
                case "SubstituteMaterials": return $"{TownDatabase.NpcName(q.giverNpcId)} made do with substitute materials from a neighbour. The work goes on, more slowly.";
                case "Delayed": return "Nobody helped in time. The work is delayed.";
                default: return q.outcome ?? string.Empty;
            }
        }
    }
}
