using System;
using System.Collections.Generic;
using UnityEngine;

namespace TownPrototype
{
    [Serializable]
    public class DialogueChoiceTemplate
    {
        public string label;
        public string action;
        public string condition;
        public string[] response = new string[0];
    }

    [Serializable]
    public class DialogueTemplate
    {
        public string id;
        public string speaker;
        public int priority;
        public string topic;
        /// <summary>Condition expression, see <see cref="Conditions"/>.</summary>
        public string conditions;
        /// <summary>Never shown again once seen.</summary>
        public bool once;
        /// <summary>May be chosen again on the same day (offers and catch-all lines).</summary>
        public bool repeatable;
        public string[] lines = new string[0];
        public DialogueChoiceTemplate[] choices = new DialogueChoiceTemplate[0];
        public string[] effects = new string[0];
        public string offerQuest;
    }

    [Serializable]
    public class NewsTemplate
    {
        public string id;
        public string source;
        public string conditions;
        public string text;
    }

    [Serializable]
    public class DialogueChoiceTranslation
    {
        public string label;
        public string[] response = new string[0];
    }

    [Serializable]
    public class DialogueTemplateTranslation
    {
        public string id;
        public string[] lines = new string[0];
        public DialogueChoiceTranslation[] choices = new DialogueChoiceTranslation[0];
    }

    [Serializable]
    public class NewsTranslation
    {
        public string id;
        public string text;
    }

    [Serializable]
    public class DialogueTranslationSet
    {
        public DialogueTemplateTranslation[] templates = new DialogueTemplateTranslation[0];
        public NewsTranslation[] news = new NewsTranslation[0];

        public const string ChineseResourcePath = "TownPrototype/DialogueTemplates_zh";

        Dictionary<string, DialogueTemplateTranslation> templateMap;
        Dictionary<string, NewsTranslation> newsMap;

        static DialogueTranslationSet cachedChinese;

        public static DialogueTranslationSet LoadChinese()
        {
            if (cachedChinese != null) return cachedChinese;
            var asset = Resources.Load<TextAsset>(ChineseResourcePath);
            if (asset == null)
            {
                cachedChinese = new DialogueTranslationSet();
                return cachedChinese;
            }
            cachedChinese = FromJson(asset.text);
            return cachedChinese;
        }

        public static void ClearCache() => cachedChinese = null;

        public static DialogueTranslationSet FromJson(string json)
        {
            var set = JsonUtility.FromJson<DialogueTranslationSet>(json) ?? new DialogueTranslationSet();
            if (set.templates == null) set.templates = new DialogueTemplateTranslation[0];
            if (set.news == null) set.news = new NewsTranslation[0];
            set.BuildIndex();
            return set;
        }

        void BuildIndex()
        {
            templateMap = new Dictionary<string, DialogueTemplateTranslation>();
            foreach (var t in templates)
                if (t != null && !string.IsNullOrEmpty(t.id)) templateMap[t.id] = t;
            newsMap = new Dictionary<string, NewsTranslation>();
            foreach (var n in news)
                if (n != null && !string.IsNullOrEmpty(n.id)) newsMap[n.id] = n;
        }

        public bool TryGetTemplate(string id, out DialogueTemplateTranslation entry)
        {
            if (templateMap == null) BuildIndex();
            entry = null;
            return !string.IsNullOrEmpty(id) && templateMap.TryGetValue(id, out entry);
        }

        public bool TryGetNews(string id, out NewsTranslation entry)
        {
            if (newsMap == null) BuildIndex();
            entry = null;
            return !string.IsNullOrEmpty(id) && newsMap.TryGetValue(id, out entry);
        }

        public List<string> ValidateAll()
        {
            var errors = new List<string>();
            foreach (var t in templates)
            {
                if (t == null) continue;
                var local = new List<string>();
                if (t.lines != null) foreach (var l in t.lines) TextTokens.Validate(l, local);
                if (t.choices != null)
                {
                    foreach (var c in t.choices)
                    {
                        if (c == null) continue;
                        if (!string.IsNullOrEmpty(c.label)) TextTokens.Validate(c.label, local);
                        if (c.response != null) foreach (var r in c.response) TextTokens.Validate(r, local);
                    }
                }
                foreach (var e in local) errors.Add($"[zh:{t.id}] {e}");
            }
            foreach (var n in news)
            {
                if (n == null) continue;
                var local = new List<string>();
                TextTokens.Validate(n.text, local);
                foreach (var e in local) errors.Add($"[zh news:{n.id}] {e}");
            }
            return errors;
        }
    }

    [Serializable]
    public class DialogueTemplateSet
    {
        public DialogueTemplate[] templates = new DialogueTemplate[0];
        public NewsTemplate[] news = new NewsTemplate[0];

        public const string ResourcePath = "TownPrototype/DialogueTemplates";

        public static DialogueTemplateSet FromJson(string json)
        {
            var set = JsonUtility.FromJson<DialogueTemplateSet>(json);
            if (set == null) set = new DialogueTemplateSet();
            if (set.templates == null) set.templates = new DialogueTemplate[0];
            if (set.news == null) set.news = new NewsTemplate[0];
            return set;
        }

        public static DialogueTemplateSet LoadFromResources()
        {
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null)
            {
                Debug.LogError($"[TownPrototype] Missing Resources/{ResourcePath}.json");
                return new DialogueTemplateSet();
            }
            return FromJson(asset.text);
        }

        /// <summary>Validates every template against the world registry. Used by tests and on load.</summary>
        public List<string> ValidateAll()
        {
            var errors = new List<string>();
            var ids = new HashSet<string>();
            foreach (var t in templates)
            {
                var local = new List<string>();
                if (string.IsNullOrEmpty(t.id)) local.Add("Template without id.");
                else if (!ids.Add(t.id)) local.Add("Duplicate template id.");
                if (LocalRuleContentProvider.IsRoleSpeaker(t.speaker))
                {
                    if (t.speaker != "@child" && t.speaker != "@teen" && t.speaker != "@townsfolk") local.Add($"Unknown speaker group '{t.speaker}'.");
                }
                else if (!TownDatabase.IsNpc(t.speaker)) local.Add($"Unknown speaker '{t.speaker}'.");
                Conditions.Validate(t.conditions, local);
                if (t.lines == null || t.lines.Length == 0) local.Add("No lines.");
                else foreach (var l in t.lines) TextTokens.Validate(l, local);
                if (t.effects != null) foreach (var e in t.effects) Effects.Validate(e, EffectPermission.Dialogue, local);
                if (t.choices != null)
                {
                    foreach (var c in t.choices)
                    {
                        TextTokens.Validate(c.label, local);
                        Conditions.Validate(c.condition, local);
                        if (c.response != null) foreach (var r in c.response) TextTokens.Validate(r, local);
                    }
                }
                foreach (var e in local) errors.Add($"[{t.id}] {e}");
            }
            foreach (var n in news)
            {
                var local = new List<string>();
                if (!TownDatabase.IsNpc(n.source)) local.Add($"Unknown news source '{n.source}'.");
                Conditions.Validate(n.conditions, local);
                TextTokens.Validate(n.text, local);
                foreach (var e in local) errors.Add($"[news {n.id}] {e}");
            }
            return errors;
        }
    }
}
