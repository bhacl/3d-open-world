using System;
using System.Collections.Generic;
using System.Globalization;

namespace TownPrototype
{
    /// <summary>
    /// Tiny condition language shared by schedules, dialogue templates, quests and scene props.
    ///
    ///   expr   := group ('|' group)*        any group true
    ///   group  := atom ('&amp;' atom)*          all atoms true
    ///   atom   := ['!'] term
    ///
    /// Terms:
    ///   day&gt;=2  hour&lt;13  minute&gt;=600  phase==evening
    ///   flag:key   item:ash_wood   seen:template_id   talked_today   true   false
    ///   counter:smithy_wood&gt;=1   skill:rowan.tool_repair&gt;=1.5
    ///   goal:rowan.repair_hoe==Blocked   quest:side_rowan_repair_hoe==Accepted   quest:id==None
    ///   memory:otto.saw_rowan_short
    ///   doing:mabel.ask_otto              what a resident's schedule has them doing right now
    ///                                     (don't use in schedule conditions: it reads the schedule)
    /// </summary>
    public static class Conditions
    {
        static readonly string[] Operators = { ">=", "<=", "==", "!=", ">", "<" };

        public struct Atom
        {
            public bool negate;
            public string kind;
            public string key;
            public string sub;
            public string op;
            public string value;
        }

        public static bool Evaluate(string expression, WorldState world, string speakerId = null)
        {
            if (string.IsNullOrWhiteSpace(expression)) return true;
            foreach (var group in expression.Split('|'))
            {
                bool all = true;
                foreach (var raw in group.Split('&'))
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    if (!TryParseAtom(raw, out var atom, out _)) { all = false; break; }
                    bool v = EvaluateAtom(atom, world, speakerId);
                    if (atom.negate) v = !v;
                    if (!v) { all = false; break; }
                }
                if (all) return true;
            }
            return false;
        }

        /// <summary>Checks syntax and that every referenced id exists. Returns true when valid.</summary>
        public static bool Validate(string expression, List<string> errors)
        {
            if (string.IsNullOrWhiteSpace(expression)) return true;
            bool ok = true;
            foreach (var group in expression.Split('|'))
            {
                foreach (var raw in group.Split('&'))
                {
                    if (string.IsNullOrWhiteSpace(raw)) { errors.Add($"Empty term in condition '{expression}'."); ok = false; continue; }
                    if (!TryParseAtom(raw, out var atom, out var error)) { errors.Add(error); ok = false; continue; }
                    if (!ValidateAtom(atom, errors)) ok = false;
                }
            }
            return ok;
        }

        public static bool TryParseAtom(string raw, out Atom atom, out string error)
        {
            atom = new Atom();
            error = null;
            string s = raw.Trim();
            if (s.StartsWith("!", StringComparison.Ordinal) && !s.StartsWith("!=", StringComparison.Ordinal))
            {
                atom.negate = true;
                s = s.Substring(1).Trim();
            }
            if (s.Length == 0) { error = $"Empty condition term '{raw}'."; return false; }

            int bestIndex = -1;
            string bestOp = null;
            foreach (var op in Operators)
            {
                int idx = s.IndexOf(op, StringComparison.Ordinal);
                if (idx >= 0 && (bestIndex < 0 || idx < bestIndex))
                {
                    bestIndex = idx;
                    bestOp = op;
                }
            }

            string left = s;
            if (bestIndex >= 0)
            {
                left = s.Substring(0, bestIndex).Trim();
                atom.op = bestOp;
                atom.value = s.Substring(bestIndex + bestOp.Length).Trim();
            }

            int colon = left.IndexOf(':');
            if (colon >= 0)
            {
                atom.kind = left.Substring(0, colon).Trim().ToLowerInvariant();
                atom.key = left.Substring(colon + 1).Trim();
                int dot = atom.key.IndexOf('.');
                if (dot >= 0 && (atom.kind == "skill" || atom.kind == "goal" || atom.kind == "memory" || atom.kind == "doing"))
                {
                    atom.sub = atom.key.Substring(dot + 1);
                    atom.key = atom.key.Substring(0, dot);
                }
            }
            else
            {
                atom.kind = left.ToLowerInvariant();
            }

            switch (atom.kind)
            {
                case "day":
                case "hour":
                case "minute":
                case "counter":
                case "skill":
                    if (atom.op == null || !double.TryParse(atom.value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                    { error = $"'{raw}' needs a numeric comparison."; return false; }
                    break;
                case "phase":
                case "goal":
                    if (atom.op != "==" && atom.op != "!=") { error = $"'{raw}' must use == or !=."; return false; }
                    break;
                case "quest":
                    if (atom.op != null && atom.op != "==" && atom.op != "!=") { error = $"'{raw}' must use == or !=."; return false; }
                    break;
                case "flag":
                case "item":
                case "seen":
                case "memory":
                case "doing":
                case "talked_today":
                case "true":
                case "false":
                    if (atom.op != null) { error = $"'{raw}' does not take a comparison."; return false; }
                    break;
                default:
                    error = $"Unknown condition term '{raw}'.";
                    return false;
            }
            if ((atom.kind == "skill" || atom.kind == "goal" || atom.kind == "memory" || atom.kind == "doing") && string.IsNullOrEmpty(atom.sub))
            {
                error = $"'{raw}' must be written as {atom.kind}:npc.name.";
                return false;
            }
            return true;
        }

        static bool ValidateAtom(Atom a, List<string> errors)
        {
            switch (a.kind)
            {
                case "flag":
                    if (!TownDatabase.IsValidFlagKey(a.key)) { errors.Add($"Bad flag key '{a.key}'."); return false; }
                    return true;
                case "item":
                    if (!TownDatabase.IsItem(a.key)) { errors.Add($"Unknown item '{a.key}'."); return false; }
                    return true;
                case "counter":
                    if (!TownDatabase.IsCounter(a.key)) { errors.Add($"Unknown counter '{a.key}'."); return false; }
                    return true;
                case "skill":
                    if (!TownDatabase.IsNpc(a.key)) { errors.Add($"Unknown character '{a.key}'."); return false; }
                    if (!TownDatabase.IsSkill(a.sub)) { errors.Add($"Unknown skill '{a.sub}'."); return false; }
                    return true;
                case "goal":
                    if (!TownDatabase.IsGoal(a.key, a.sub)) { errors.Add($"Unknown goal '{a.key}.{a.sub}'."); return false; }
                    if (!Enum.TryParse(a.value, out GoalStatus _)) { errors.Add($"Unknown goal status '{a.value}'."); return false; }
                    return true;
                case "quest":
                    if (a.op != null && a.value != "None" && !Enum.TryParse(a.value, out QuestState _)) { errors.Add($"Unknown quest state '{a.value}'."); return false; }
                    return true;
                case "memory":
                case "doing":
                    if (!TownDatabase.IsNpc(a.key)) { errors.Add($"Unknown character '{a.key}'."); return false; }
                    return true;
                case "phase":
                    var p = a.value.ToLowerInvariant();
                    if (p != "morning" && p != "afternoon" && p != "evening" && p != "night") { errors.Add($"Unknown phase '{a.value}'."); return false; }
                    return true;
                default:
                    return true;
            }
        }

        static bool EvaluateAtom(Atom a, WorldState w, string speakerId)
        {
            switch (a.kind)
            {
                case "true": return true;
                case "false": return false;
                case "day": return Compare(w.day, a.op, Num(a.value));
                case "hour": return Compare(w.minute / 60, a.op, Num(a.value));
                case "minute": return Compare(w.minute, a.op, Num(a.value));
                case "phase":
                {
                    bool eq = string.Equals(GameClock.PhaseName(w.minute), a.value, StringComparison.OrdinalIgnoreCase);
                    return a.op == "==" ? eq : !eq;
                }
                case "flag": return w.HasFlag(a.key);
                case "item": return w.HasItem(a.key);
                case "seen": return w.WasSeen(a.key);
                case "talked_today": return speakerId != null && w.TalkedToday(speakerId);
                case "counter": return Compare(w.GetCounter(a.key), a.op, Num(a.value));
                case "skill":
                {
                    var npc = w.GetNpc(a.key);
                    return npc != null && Compare(npc.GetSkill(a.sub), a.op, Num(a.value));
                }
                case "memory":
                {
                    var npc = w.GetNpc(a.key);
                    return npc != null && npc.HasMemory(a.sub);
                }
                case "doing":
                {
                    var def = TownDatabase.GetNpc(a.key);
                    return def != null && WorldSimulation.Resolve(def, w, w.minute).activity == a.sub;
                }
                case "goal":
                {
                    var npc = w.GetNpc(a.key);
                    var goal = npc?.GetGoal(a.sub);
                    if (goal == null) return false;
                    bool eq = string.Equals(goal.status.ToString(), a.value, StringComparison.OrdinalIgnoreCase);
                    return a.op == "==" ? eq : !eq;
                }
                case "quest":
                {
                    var q = w.GetQuest(a.key);
                    if (a.op == null) return q != null;
                    string state = q == null ? "None" : q.state.ToString();
                    bool eq = string.Equals(state, a.value, StringComparison.OrdinalIgnoreCase);
                    return a.op == "==" ? eq : !eq;
                }
                default: return false;
            }
        }

        static double Num(string s) => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        static bool Compare(double a, string op, double b)
        {
            const double eps = 0.0001;
            switch (op)
            {
                case ">=": return a >= b - eps;
                case "<=": return a <= b + eps;
                case "==": return Math.Abs(a - b) < eps;
                case "!=": return Math.Abs(a - b) >= eps;
                case ">": return a > b + eps;
                case "<": return a < b - eps;
                default: return false;
            }
        }
    }
}
