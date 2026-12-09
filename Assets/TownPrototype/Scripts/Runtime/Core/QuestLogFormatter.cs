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
            if (accepted != null) return $"<b>{accepted.title}</b>\n{ObjectiveText(w, accepted)}";
            if (offered != null) return $"<b>{offered.title}</b>\n{TownDatabase.NpcName(offered.giverNpcId)} is waiting for your answer.";
            if (resolvedToday != null) return $"<b>{resolvedToday.title}</b>\n{OutcomeText(w, resolvedToday)}";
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
                else sb.AppendLine($"   {OutcomeText(w, q)}");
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
                lines.Add($"<b>{npc.displayName}</b>: {TextTokens.Render(string.Join(" ", picked), w)}");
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
                if (p.deceased) { gone.Add($"{name} (Day {p.diedOnDay})"); continue; }
                var stage = LifeSimulation.StageOf(w, p);
                var sb = new System.Text.StringBuilder();
                sb.Append("<b>").Append(name).Append("</b>, ").Append(stage == LifeStage.Baby ? "baby" : LifeSimulation.Age(w, p).ToString());
                sb.Append("  ·  ").Append(LifeSimulation.RoleOf(w, p.id));
                var bond = w.PartnerBond(p.id);
                if (bond != null)
                {
                    string other = TownDatabase.NpcName(bond.Other(p.id));
                    switch (bond.stage)
                    {
                        case BondStage.Dating: sb.Append("  ·  walking out with ").Append(other); break;
                        case BondStage.Engaged: sb.Append("  ·  engaged to ").Append(other); break;
                        case BondStage.Married: sb.Append("  ·  married to ").Append(other); break;
                    }
                }
                if (p.children.Count > 0) sb.Append("  ·  ").Append(p.children.Count).Append(p.children.Count == 1 ? " child" : " children");
                if (p.awayUntilDay > w.day) sb.Append("  ·  away until Day ").Append(p.awayUntilDay);
                lines.Add(sb.ToString());
            }
            if (gone.Count > 0) lines.Add("<i>Remembered: " + string.Join(", ", gone) + "</i>");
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
            if (start > 0) lines.Add($"...and {start} earlier milestones (B: town book).");
            for (int i = start; i < milestones.Count; i++) lines.Add(milestones[i]);
            if (milestones.Count == 0)
                for (int i = Mathf.Max(0, everything.Count - max); i < everything.Count; i++) lines.Add(everything[i]);
            int others = everything.Count - milestones.Count;
            if (milestones.Count > 0 && others > 0) lines.Add($"(and {others} smaller happenings: ask around town)");
            if (lines.Count == 0) lines.Add("A quiet stretch. Nothing much changed.");
            return lines;
        }

        static string OutcomeText(WorldState w, QuestInstance q)
        {
            if (q.state == QuestState.Expired && !string.IsNullOrEmpty(q.expireNote))
                return TextTokens.Render(q.expireNote, w);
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
