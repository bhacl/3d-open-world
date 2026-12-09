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
    ///   day&gt;=2  hour&lt;13  minute&gt;=600  phase==evening  year&gt;=2  weekday==Sat  season==Summer
    ///   flag:key   item:ash_wood   seen:template_id   talked_today   true   false
    ///   counter:smithy_wood&gt;=1   skill:rowan.tool_repair&gt;=1.5
    ///   goal:rowan.repair_hoe==Blocked   quest:side_rowan_repair_hoe==Accepted   quest:id==None
    ///   memory:otto.saw_rowan_short
    ///   doing:mabel.ask_otto              what a resident's schedule has them doing right now
    ///                                     (don't use in schedule conditions: it reads the schedule)
    /// Life (LifeSimulation):
    ///   alive:bram  away:bram  retired:bram  married:hugo  dating:hugo (dating or engaged)  engaged:hugo  single:wren
    ///   parent:hugo  stage:pip==Child (or &gt;=Teen)  age:otto&gt;=70  children:hugo&gt;=1
    ///   bond:hugo.wren&gt;=Dating   romance:wren.hugo&gt;=50 (Wren's feelings for Hugo)
    ///   partner:wren==hugo   lives:wren==inn_rooms   owns:rowan==forge   owner:shop==otto
    ///   mark:wedding_hugo_wren   ago:wedding_hugo_wren&lt;=3 (days since a marked moment)
    ///   expecting:wren (a baby on the way)   vacant:wren_cabin (nobody lives there)
    /// No brackets: write "a | b &amp; c" for a or (b and c).
    /// In dialogue templates "@self" is the speaker and "@partner" their partner: married:@self, bond:@self.wren&gt;=Close.
    /// </summary>
    public static class Conditions
    {
        static readonly string[] Operators = { ">=", "<=", "==", "!=", ">", "<" };
        static readonly Dictionary<string, Atom[][]> Parsed = new Dictionary<string, Atom[][]>();
        static readonly Atom Invalid = new Atom { kind = "false" };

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
            foreach (var group in Parse(expression))
            {
                bool all = true;
                foreach (var atom in group)
                {
                    bool v = EvaluateAtom(atom, world, speakerId);
                    if (atom.negate) v = !v;
                    if (!v) { all = false; break; }
                }
                if (all) return true;
            }
            return false;
        }

        /// <summary>Parsed once and cached: schedules are checked every hour of every simulated day.</summary>
        static Atom[][] Parse(string expression)
        {
            if (Parsed.TryGetValue(expression, out var cached)) return cached;
            var groups = new List<Atom[]>();
            foreach (var group in expression.Split('|'))
            {
                var atoms = new List<Atom>();
                foreach (var raw in group.Split('&'))
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    atoms.Add(TryParseAtom(raw, out var atom, out _) ? atom : Invalid);
                }
                groups.Add(atoms.ToArray());
            }
            var result = groups.ToArray();
            if (Parsed.Count > 4000) Parsed.Clear();
            Parsed[expression] = result;
            return result;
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

        static bool IsDotted(string kind) =>
            kind == "skill" || kind == "goal" || kind == "memory" || kind == "doing" || kind == "bond" || kind == "romance";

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
                if (dot >= 0 && IsDotted(atom.kind))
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
                case "year":
                case "counter":
                case "skill":
                case "age":
                case "children":
                case "ago":
                case "romance":
                    if (atom.op == null || !double.TryParse(atom.value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                    { error = $"'{raw}' needs a numeric comparison."; return false; }
                    break;
                case "phase":
                case "goal":
                case "weekday":
                case "season":
                case "partner":
                case "lives":
                case "owns":
                case "owner":
                    if (atom.op != "==" && atom.op != "!=") { error = $"'{raw}' must use == or !=."; return false; }
                    break;
                case "stage":
                case "bond":
                    if (atom.op == null) { error = $"'{raw}' needs a comparison, e.g. {atom.kind}:...>=Adult."; return false; }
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
                case "alive":
                case "away":
                case "retired":
                case "married":
                case "dating":
                case "engaged":
                case "single":
                case "parent":
                case "expecting":
                case "vacant":
                case "mark":
                    if (atom.op != null) { error = $"'{raw}' does not take a comparison."; return false; }
                    break;
                default:
                    error = $"Unknown condition term '{raw}'.";
                    return false;
            }
            if (IsDotted(atom.kind) && string.IsNullOrEmpty(atom.sub))
            {
                error = $"'{raw}' must be written as {atom.kind}:npc.name.";
                return false;
            }
            return true;
        }

        static bool IsPerson(string id) => id != null && (Array.IndexOf(Relations.Names, id) >= 0 || TownDatabase.IsNpc(id));

        static bool ValidateAtom(Atom a, List<string> errors)
        {
            switch (a.kind)
            {
                case "flag":
                    if (!TownDatabase.IsValidFlagKey(a.key)) { errors.Add($"Bad flag key '{a.key}'."); return false; }
                    return true;
                case "mark":
                case "ago":
                    if (!TownDatabase.IsValidFlagKey(a.key)) { errors.Add($"Bad mark key '{a.key}'."); return false; }
                    return true;
                case "vacant":
                    if (!TownDatabase.IsHome(a.key)) { errors.Add($"Unknown home '{a.key}'."); return false; }
                    return true;
                case "item":
                    if (!TownDatabase.IsItem(a.key)) { errors.Add($"Unknown item '{a.key}'."); return false; }
                    return true;
                case "counter":
                    if (!TownDatabase.IsCounter(a.key)) { errors.Add($"Unknown counter '{a.key}'."); return false; }
                    return true;
                case "skill":
                    if (!IsPerson(a.key)) { errors.Add($"Unknown character '{a.key}'."); return false; }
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
                case "alive":
                case "away":
                case "retired":
                case "married":
                case "dating":
                case "engaged":
                case "single":
                case "parent":
                case "expecting":
                case "age":
                case "children":
                    if (!IsPerson(a.key)) { errors.Add($"Unknown character '{a.key}'."); return false; }
                    return true;
                case "bond":
                case "romance":
                    if (!IsPerson(a.key) || !IsPerson(a.sub)) { errors.Add($"Unknown character in '{a.kind}:{a.key}.{a.sub}'."); return false; }
                    if (a.kind == "bond" && !Enum.TryParse(a.value, out BondStage _)) { errors.Add($"Unknown relationship stage '{a.value}'."); return false; }
                    return true;
                case "stage":
                    if (!IsPerson(a.key)) { errors.Add($"Unknown character '{a.key}'."); return false; }
                    if (!Enum.TryParse(a.value, out LifeStage _)) { errors.Add($"Unknown life stage '{a.value}'."); return false; }
                    return true;
                case "partner":
                    if (!IsPerson(a.key) || (a.value != "none" && !IsPerson(a.value))) { errors.Add($"Unknown character in 'partner:{a.key}'."); return false; }
                    return true;
                case "lives":
                    if (!IsPerson(a.key)) { errors.Add($"Unknown character '{a.key}'."); return false; }
                    if (!TownDatabase.IsHome(a.value)) { errors.Add($"Unknown home '{a.value}'."); return false; }
                    return true;
                case "owns":
                    if (!IsPerson(a.key)) { errors.Add($"Unknown character '{a.key}'."); return false; }
                    if (!TownDatabase.IsBusiness(a.value)) { errors.Add($"Unknown business '{a.value}'."); return false; }
                    return true;
                case "owner":
                    if (!TownDatabase.IsBusiness(a.key)) { errors.Add($"Unknown business '{a.key}'."); return false; }
                    if (a.value != "none" && !IsPerson(a.value)) { errors.Add($"Unknown character '{a.value}'."); return false; }
                    return true;
                case "weekday":
                    if (WeekdayIndex(a.value) < 0) { errors.Add($"Unknown weekday '{a.value}'."); return false; }
                    return true;
                case "season":
                    if (Array.FindIndex(GameCalendar.SeasonNames, n => string.Equals(n, a.value, StringComparison.OrdinalIgnoreCase)) < 0)
                    { errors.Add($"Unknown season '{a.value}'."); return false; }
                    return true;
                case "phase":
                    var p = a.value.ToLowerInvariant();
                    if (p != "morning" && p != "afternoon" && p != "evening" && p != "night") { errors.Add($"Unknown phase '{a.value}'."); return false; }
                    return true;
                default:
                    return true;
            }
        }

        static int WeekdayIndex(string value)
        {
            if (string.IsNullOrEmpty(value)) return -1;
            for (int i = 0; i < 7; i++)
            {
                if (string.Equals(GameCalendar.WeekdayShort[i], value, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(GameCalendar.WeekdayNames[i], value, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        /// <summary>"@self" is the speaker, "@partner" the speaker's partner (or nobody).</summary>
        static string Ref(string id, WorldState w, string speakerId)
        {
            if (string.IsNullOrEmpty(id) || id[0] != '@') return id;
            if (id == "@self") return speakerId;
            return speakerId != null ? Relations.Resolve(id, speakerId, w) : null;
        }

        static bool EqualsOp(string op, bool equal) => op == "==" ? equal : !equal;

        static bool EvaluateAtom(Atom a, WorldState w, string speakerId)
        {
            switch (a.kind)
            {
                case "true": return true;
                case "false": return false;
                case "day": return Compare(w.day, a.op, Num(a.value));
                case "hour": return Compare(w.minute / 60, a.op, Num(a.value));
                case "minute": return Compare(w.minute, a.op, Num(a.value));
                case "year": return Compare(GameCalendar.Year(w.day), a.op, Num(a.value));
                case "weekday": return EqualsOp(a.op, GameCalendar.Weekday(w.day) == WeekdayIndex(a.value));
                case "season": return EqualsOp(a.op, string.Equals(GameCalendar.SeasonName(w.day), a.value, StringComparison.OrdinalIgnoreCase));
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
                    var npc = w.GetNpc(Ref(a.key, w, speakerId));
                    return npc != null && Compare(npc.GetSkill(a.sub), a.op, Num(a.value));
                }
                case "memory":
                {
                    var npc = w.GetNpc(Ref(a.key, w, speakerId));
                    return npc != null && npc.HasMemory(a.sub);
                }
                case "doing":
                {
                    var def = TownDatabase.GetNpc(Ref(a.key, w, speakerId));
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
                default:
                    return EvaluateLife(a, w, speakerId);
            }
        }

        static bool EvaluateLife(Atom a, WorldState w, string speakerId)
        {
            string id = Ref(a.key, w, speakerId);
            var p = string.IsNullOrEmpty(id) ? null : w.GetNpc(id);
            switch (a.kind)
            {
                case "alive": return p != null && !p.deceased;
                case "away": return p != null && !p.deceased && p.awayUntilDay > w.day;
                case "retired": return p != null && p.retired;
                case "married":
                {
                    var b = p != null ? w.PartnerBond(p.id) : null;
                    return b != null && b.stage == BondStage.Married;
                }
                case "dating":
                {
                    var b = p != null ? w.PartnerBond(p.id) : null;
                    return b != null && (b.stage == BondStage.Dating || b.stage == BondStage.Engaged);
                }
                case "engaged":
                {
                    var b = p != null ? w.PartnerBond(p.id) : null;
                    return b != null && b.stage == BondStage.Engaged;
                }
                case "single": return p != null && string.IsNullOrEmpty(p.partnerId);
                case "expecting":
                {
                    var b = p != null ? w.PartnerBond(p.id) : null;
                    return b != null && b.expectingSinceDay >= 0;
                }
                case "parent": return p != null && p.children.Count > 0;
                case "age": return p != null && Compare(LifeSimulation.Age(w, p), a.op, Num(a.value));
                case "children": return p != null && Compare(p.children.Count, a.op, Num(a.value));
                case "stage":
                {
                    if (p == null || !Enum.TryParse(a.value, out LifeStage wanted)) return false;
                    return Compare((int)LifeSimulation.StageOf(w, p), a.op, (int)wanted);
                }
                case "bond":
                {
                    string other = Ref(a.sub, w, speakerId);
                    if (p == null || string.IsNullOrEmpty(other) || !Enum.TryParse(a.value, out BondStage wanted)) return false;
                    var stage = w.StageBetween(p.id, other);
                    // Separated is apart from the ladder: only == and != make sense for it.
                    if (stage == BondStage.Separated || wanted == BondStage.Separated)
                        return a.op == "==" ? stage == wanted : a.op == "!=" && stage != wanted;
                    return Compare((int)stage, a.op, (int)wanted);
                }
                case "romance":
                {
                    string other = Ref(a.sub, w, speakerId);
                    var b = p != null ? w.GetBond(p.id, other) : null;
                    return b != null && Compare(b.RomanceOf(p.id), a.op, Num(a.value));
                }
                case "partner":
                {
                    string wanted = a.value == "none" ? null : Ref(a.value, w, speakerId);
                    string actual = p?.partnerId;
                    bool eq = string.IsNullOrEmpty(wanted) ? string.IsNullOrEmpty(actual) : actual == wanted;
                    return EqualsOp(a.op, eq);
                }
                case "lives": return p != null && EqualsOp(a.op, LifeSimulation.HomeOf(w, p) == a.value);
                case "owns":
                {
                    var b = w.GetBusiness(a.value);
                    return EqualsOp(a.op, b != null && !b.closed && p != null && b.ownerId == p.id);
                }
                case "owner":
                {
                    var b = w.GetBusiness(a.key);
                    string owner = b != null && !b.closed ? b.ownerId : null;
                    string wanted = a.value == "none" ? null : Ref(a.value, w, speakerId);
                    return EqualsOp(a.op, string.IsNullOrEmpty(wanted) ? string.IsNullOrEmpty(owner) : owner == wanted);
                }
                case "mark": return w.TryGetMark(a.key, out _);
                case "vacant":
                {
                    var home = w.GetHome(a.key);
                    return home == null || home.Vacant;
                }
                case "ago": return w.TryGetMark(a.key, out int day) && w.day >= day && Compare(w.day - day, a.op, Num(a.value));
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
