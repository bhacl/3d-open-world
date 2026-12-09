using System;
using System.Collections.Generic;
using System.Globalization;

namespace TownPrototype
{
    /// <summary>Who is asking to change the world. The game's own rules may do anything; suggestions are restricted.</summary>
    public enum EffectPermission
    {
        /// <summary>Handcrafted schedules and overnight rules.</summary>
        System,
        /// <summary>Quest completion/expiry effects proposed by a content provider.</summary>
        Quest,
        /// <summary>Dialogue side-effects proposed by a content provider.</summary>
        Dialogue
    }

    /// <summary>
    /// Effect strings (all ids validated):
    ///   flag:+key  flag:-key
    ///   counter:key+=N  counter:key-=N  counter:key=N
    ///   skill:npc.skill+=X               (System only: the game owns skill progression)
    ///   goal:npc.goal=Status
    ///   rel:npc:target:+N                 target is an npc id or "player"
    ///   memory:npc:tag:text
    ///   news:npc:text
    ///   diary:npc:text                    one line in a resident's day (shown as "Yesterday in town")
    ///   routine:npc:text                  an everyday diary line, shown only if nothing else happened
    ///   item:+id  item:-id                (System only: the game owns rewards)
    ///   coins:+N                          (System only)
    /// </summary>
    public static class Effects
    {
        public static void ApplyAll(WorldState w, IEnumerable<string> effects)
        {
            if (effects == null) return;
            foreach (var e in effects) Apply(w, e);
        }

        public static bool Apply(WorldState w, string effect)
        {
            if (string.IsNullOrWhiteSpace(effect)) return false;
            int colon = effect.IndexOf(':');
            if (colon < 0) return false;
            string kind = effect.Substring(0, colon).Trim();
            string rest = effect.Substring(colon + 1);

            switch (kind)
            {
                case "flag":
                {
                    if (rest.Length < 2) return false;
                    string key = rest.Substring(1).Trim();
                    if (rest.StartsWith("+", StringComparison.Ordinal)) w.SetFlag(key);
                    else if (rest.StartsWith("-", StringComparison.Ordinal)) w.ClearFlag(key);
                    else return false;
                    return true;
                }
                case "counter":
                {
                    if (!SplitAssignment(rest, out var key, out var op, out var value)) return false;
                    int n = (int)Math.Round(value);
                    if (op == "+=") w.AddCounter(key, n);
                    else if (op == "-=") w.AddCounter(key, -n);
                    else w.SetCounter(key, n);
                    return true;
                }
                case "skill":
                {
                    if (!SplitAssignment(rest, out var key, out var op, out var value)) return false;
                    int dot = key.IndexOf('.');
                    if (dot < 0) return false;
                    var npc = w.GetNpc(key.Substring(0, dot));
                    if (npc == null) return false;
                    npc.AddSkill(key.Substring(dot + 1), op == "-=" ? -(float)value : (float)value);
                    return true;
                }
                case "goal":
                {
                    int eq = rest.IndexOf('=');
                    if (eq < 0) return false;
                    string key = rest.Substring(0, eq).Trim();
                    int dot = key.IndexOf('.');
                    if (dot < 0) return false;
                    var npc = w.GetNpc(key.Substring(0, dot));
                    var goal = npc?.GetGoal(key.Substring(dot + 1));
                    if (goal == null) return false;
                    if (!Enum.TryParse(rest.Substring(eq + 1).Trim(), out GoalStatus status)) return false;
                    goal.status = status;
                    return true;
                }
                case "rel":
                {
                    var parts = rest.Split(':');
                    if (parts.Length != 3) return false;
                    var npc = w.GetNpc(parts[0].Trim());
                    if (npc == null) return false;
                    if (!int.TryParse(parts[2].Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var delta)) return false;
                    npc.AddRelationship(parts[1].Trim(), delta);
                    return true;
                }
                case "memory":
                {
                    if (!SplitTriple(rest, out var npcId, out var tag, out var text)) return false;
                    var npc = w.GetNpc(npcId);
                    if (npc == null) return false;
                    if (npc.HasMemory(tag)) return true;
                    npc.memories.Add(new MemoryEntry { day = w.day, minute = w.minute, tag = tag, text = text });
                    if (npc.memories.Count > 40) npc.memories.RemoveAt(0);
                    return true;
                }
                case "news":
                {
                    int c = rest.IndexOf(':');
                    if (c < 0) return false;
                    string npcId = rest.Substring(0, c).Trim();
                    string text = rest.Substring(c + 1).Trim();
                    foreach (var n in w.news) if (n.text == text) return true;
                    w.news.Add(new NewsEntry { day = w.day, sourceNpcId = npcId, text = text });
                    w.TrimNews();
                    return true;
                }
                case "diary":
                case "routine":
                {
                    int c = rest.IndexOf(':');
                    if (c < 0) return false;
                    string npcId = rest.Substring(0, c).Trim();
                    if (w.GetNpc(npcId) == null) return false;
                    w.AddDiary(npcId, rest.Substring(c + 1).Trim(), kind == "routine");
                    return true;
                }
                case "item":
                {
                    if (rest.Length < 2) return false;
                    string id = rest.Substring(1).Trim();
                    if (rest.StartsWith("+", StringComparison.Ordinal)) w.AddItem(id);
                    else if (rest.StartsWith("-", StringComparison.Ordinal)) w.RemoveItem(id);
                    else return false;
                    return true;
                }
                case "coins":
                {
                    if (!int.TryParse(rest.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n)) return false;
                    w.coins = Math.Max(0, w.coins + n);
                    return true;
                }
                default:
                    return false;
            }
        }

        public static bool Validate(string effect, EffectPermission permission, List<string> errors)
        {
            if (string.IsNullOrWhiteSpace(effect)) { errors.Add("Empty effect."); return false; }
            // Shared templates say "@self" etc.; they are filled in for the speaker before the effect is applied.
            if (effect.IndexOf('@') >= 0)
                foreach (var name in Relations.Names) effect = effect.Replace(name, "rowan");
            int colon = effect.IndexOf(':');
            if (colon < 0) { errors.Add($"Malformed effect '{effect}'."); return false; }
            string kind = effect.Substring(0, colon).Trim();
            string rest = effect.Substring(colon + 1);

            switch (kind)
            {
                case "flag":
                {
                    if (rest.Length < 2 || (rest[0] != '+' && rest[0] != '-')) { errors.Add($"Malformed flag effect '{effect}'."); return false; }
                    string key = rest.Substring(1).Trim();
                    if (!TownDatabase.IsValidFlagKey(key)) { errors.Add($"Bad flag key '{key}'."); return false; }
                    if (permission != EffectPermission.System && TownDatabase.GameOwnedFlags.Contains(key))
                    { errors.Add($"Flag '{key}' is owned by the game and cannot be set by a suggestion."); return false; }
                    if (permission == EffectPermission.Dialogue && rest[0] == '-')
                    { errors.Add($"Dialogue may not clear flags ('{effect}')."); return false; }
                    return true;
                }
                case "counter":
                {
                    if (permission == EffectPermission.Dialogue) { errors.Add($"Dialogue may not change counters ('{effect}')."); return false; }
                    if (!SplitAssignment(rest, out var key, out var op, out var value)) { errors.Add($"Malformed counter effect '{effect}'."); return false; }
                    if (!TownDatabase.IsCounter(key)) { errors.Add($"Unknown counter '{key}'."); return false; }
                    if (permission == EffectPermission.Quest && (op == "=" || Math.Abs(value) > 10))
                    { errors.Add($"Quest counter change too large or absolute ('{effect}')."); return false; }
                    return true;
                }
                case "skill":
                {
                    if (permission != EffectPermission.System) { errors.Add($"Skill progression is owned by the game ('{effect}')."); return false; }
                    if (!SplitAssignment(rest, out var key, out _, out _)) { errors.Add($"Malformed skill effect '{effect}'."); return false; }
                    int dot = key.IndexOf('.');
                    if (dot < 0 || !TownDatabase.IsNpc(key.Substring(0, dot)) || !TownDatabase.IsSkill(key.Substring(dot + 1)))
                    { errors.Add($"Unknown skill reference '{key}'."); return false; }
                    return true;
                }
                case "goal":
                {
                    if (permission == EffectPermission.Dialogue) { errors.Add($"Dialogue may not change goals ('{effect}')."); return false; }
                    int eq = rest.IndexOf('=');
                    if (eq < 0) { errors.Add($"Malformed goal effect '{effect}'."); return false; }
                    string key = rest.Substring(0, eq).Trim();
                    int dot = key.IndexOf('.');
                    if (dot < 0 || !TownDatabase.IsGoal(key.Substring(0, dot), key.Substring(dot + 1)))
                    { errors.Add($"Unknown goal '{key}'."); return false; }
                    if (!Enum.TryParse(rest.Substring(eq + 1).Trim(), out GoalStatus _)) { errors.Add($"Unknown goal status in '{effect}'."); return false; }
                    return true;
                }
                case "rel":
                {
                    var parts = rest.Split(':');
                    if (parts.Length != 3) { errors.Add($"Malformed relationship effect '{effect}'."); return false; }
                    if (!TownDatabase.IsNpc(parts[0].Trim())) { errors.Add($"Unknown character '{parts[0]}'."); return false; }
                    if (!TownDatabase.IsNpcOrPlayer(parts[1].Trim())) { errors.Add($"Unknown character '{parts[1]}'."); return false; }
                    if (!int.TryParse(parts[2].Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var delta))
                    { errors.Add($"Bad relationship delta in '{effect}'."); return false; }
                    int limit = permission == EffectPermission.Dialogue ? 5 : permission == EffectPermission.Quest ? 10 : 100;
                    if (Math.Abs(delta) > limit) { errors.Add($"Relationship change {delta} exceeds the limit of {limit}."); return false; }
                    return true;
                }
                case "memory":
                {
                    if (!SplitTriple(rest, out var npcId, out var tag, out var text)) { errors.Add($"Malformed memory effect '{effect}'."); return false; }
                    if (!TownDatabase.IsNpc(npcId)) { errors.Add($"Unknown character '{npcId}'."); return false; }
                    if (!TownDatabase.IsValidFlagKey(tag)) { errors.Add($"Bad memory tag '{tag}'."); return false; }
                    return TextTokens.Validate(text, errors);
                }
                case "news":
                {
                    int c = rest.IndexOf(':');
                    if (c < 0) { errors.Add($"Malformed news effect '{effect}'."); return false; }
                    if (!TownDatabase.IsNpc(rest.Substring(0, c).Trim())) { errors.Add($"Unknown character in '{effect}'."); return false; }
                    return TextTokens.Validate(rest.Substring(c + 1), errors);
                }
                case "diary":
                case "routine":
                {
                    if (permission == EffectPermission.Dialogue) { errors.Add($"Dialogue may not write diaries ('{effect}')."); return false; }
                    int c = rest.IndexOf(':');
                    if (c < 0) { errors.Add($"Malformed diary effect '{effect}'."); return false; }
                    if (!TownDatabase.IsNpc(rest.Substring(0, c).Trim())) { errors.Add($"Unknown character in '{effect}'."); return false; }
                    return TextTokens.Validate(rest.Substring(c + 1), errors);
                }
                case "item":
                case "coins":
                {
                    if (permission != EffectPermission.System) { errors.Add($"Rewards and items are owned by the game ('{effect}')."); return false; }
                    if (kind == "item" && (rest.Length < 2 || !TownDatabase.IsItem(rest.Substring(1).Trim()))) { errors.Add($"Unknown item in '{effect}'."); return false; }
                    return true;
                }
                default:
                    errors.Add($"Unknown effect '{effect}'.");
                    return false;
            }
        }

        static bool SplitAssignment(string s, out string key, out string op, out double value)
        {
            key = null; op = null; value = 0;
            int idx;
            if ((idx = s.IndexOf("+=", StringComparison.Ordinal)) >= 0) op = "+=";
            else if ((idx = s.IndexOf("-=", StringComparison.Ordinal)) >= 0) op = "-=";
            else if ((idx = s.IndexOf('=')) >= 0) op = "=";
            else return false;
            key = s.Substring(0, idx).Trim();
            return double.TryParse(s.Substring(idx + op.Length).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        static bool SplitTriple(string s, out string a, out string b, out string c)
        {
            a = b = c = null;
            int first = s.IndexOf(':');
            if (first < 0) return false;
            int second = s.IndexOf(':', first + 1);
            if (second < 0) return false;
            a = s.Substring(0, first).Trim();
            b = s.Substring(first + 1, second - first - 1).Trim();
            c = s.Substring(second + 1).Trim();
            return a.Length > 0 && b.Length > 0 && c.Length > 0;
        }
    }
}
