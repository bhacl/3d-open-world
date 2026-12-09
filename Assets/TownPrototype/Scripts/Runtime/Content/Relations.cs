using System.Collections.Generic;

namespace TownPrototype
{
    /// <summary>
    /// Fills in relational references in shared templates ("@child", "@teen", "@townsfolk" speakers) for the person
    /// speaking: {npc:@self} becomes {npc:pip}, {npc:@parent} their first parent, and so on. Unresolvable templates
    /// (a child with no godparent) aren't offered.
    /// </summary>
    public static class Relations
    {
        // Longest first, so "@parent2" is never mistaken for "@parent" followed by a 2.
        public static readonly string[] Names = { "@godparent", "@parent2", "@partner", "@parent", "@mentor", "@self" };

        public static string Resolve(string name, string selfId, WorldState w)
        {
            var self = w.GetNpc(selfId);
            if (self == null) return null;
            switch (name)
            {
                case "@self": return selfId;
                case "@partner": return string.IsNullOrEmpty(self.partnerId) ? null : self.partnerId;
                case "@parent": return self.parents.Count > 0 ? self.parents[0] : null;
                case "@parent2": return self.parents.Count > 1 ? self.parents[1] : null;
                case "@godparent": return string.IsNullOrEmpty(self.godparentId) ? null : self.godparentId;
                case "@mentor":
                {
                    var b = w.BusinessApprenticing(selfId);
                    return b != null && !string.IsNullOrEmpty(b.ownerId) ? b.ownerId : null;
                }
                default: return null;
            }
        }

        public static bool CanResolve(DialogueTemplate t, string selfId, WorldState w)
        {
            foreach (var text in Texts(t))
                foreach (var name in Names)
                    if (text.Contains("{npc:" + name + "}") && Resolve(name, selfId, w) == null) return false;
            return true;
        }

        static IEnumerable<string> Texts(DialogueTemplate t)
        {
            if (t.lines != null) foreach (var l in t.lines) if (l != null) yield return l;
            if (t.effects != null) foreach (var e in t.effects) if (e != null) yield return e;
            if (t.choices != null)
                foreach (var c in t.choices)
                {
                    if (c.label != null) yield return c.label;
                    if (c.response != null) foreach (var r in c.response) if (r != null) yield return r;
                }
        }

        static string Fill(string text, string selfId, WorldState w)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('@') < 0) return text;
            foreach (var name in Names)
            {
                string id = Resolve(name, selfId, w);
                if (id != null)
                {
                    text = text.Replace("{npc:" + name + "}", "{npc:" + id + "}");
                    text = text.Replace(name + ":", id + ":");
                    text = text.Replace(name + ".", id + ".");
                }
            }
            return text;
        }

        public static void Resolve(DialogueSuggestion s, string selfId, WorldState w)
        {
            for (int i = 0; i < s.lines.Count; i++) s.lines[i] = Fill(s.lines[i], selfId, w);
            for (int i = 0; i < s.effects.Count; i++) s.effects[i] = Fill(s.effects[i], selfId, w);
            foreach (var c in s.choices)
            {
                c.label = Fill(c.label, selfId, w);
                c.condition = Fill(c.condition, selfId, w);
                for (int i = 0; i < c.response.Count; i++) c.response[i] = Fill(c.response[i], selfId, w);
            }
        }
    }
}
