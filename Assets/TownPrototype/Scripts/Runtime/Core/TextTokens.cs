using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace TownPrototype
{
    /// <summary>
    /// Dialogue text refers to world entities through tokens so the game can validate them:
    ///   {npc:mabel}  {item:ash_wood}  {loc:square_stage}  {day}  {time}
    /// A content provider (local or AI) must use tokens for any character, item or place it mentions.
    /// </summary>
    public static class TextTokens
    {
        public const int MaxLineLength = 400;
        static readonly Regex TokenPattern = new Regex(@"\{([a-z]+)(?::(@?[a-z0-9_]+))?\}");

        public static string Render(string text, WorldState w)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return TokenPattern.Replace(text, m =>
            {
                string kind = m.Groups[1].Value;
                string id = m.Groups[2].Success ? m.Groups[2].Value : null;
                switch (kind)
                {
                    case "npc": return TownDatabase.NpcName(id);
                    case "item": return TownDatabase.ItemName(id);
                    case "loc": return TownDatabase.LocationName(id);
                    case "day": return w != null ? w.day.ToString() : "?";
                    case "time": return w != null ? GameClock.FormatTime(w.minute) : "?";
                    default: return m.Value;
                }
            });
        }

        public static bool Validate(string text, List<string> errors)
        {
            if (string.IsNullOrWhiteSpace(text)) { errors.Add("Empty text."); return false; }
            if (text.Length > MaxLineLength) { errors.Add($"Text longer than {MaxLineLength} characters."); return false; }
            bool ok = true;
            foreach (Match m in TokenPattern.Matches(text))
            {
                string kind = m.Groups[1].Value;
                string id = m.Groups[2].Success ? m.Groups[2].Value : null;
                switch (kind)
                {
                    case "npc":
                        // @self, @parent, ... are filled in per speaker by shared templates (Relations.cs).
                        if (id != null && id.StartsWith("@") ? System.Array.IndexOf(Relations.Names, id) < 0 : !TownDatabase.IsNpc(id))
                        { errors.Add($"Text mentions unknown character '{id}'."); ok = false; }
                        break;
                    case "item":
                        if (!TownDatabase.IsItem(id)) { errors.Add($"Text mentions unknown item '{id}'."); ok = false; }
                        break;
                    case "loc":
                        if (!TownDatabase.IsLocation(id)) { errors.Add($"Text mentions unknown location '{id}'."); ok = false; }
                        break;
                    case "day":
                    case "time":
                        break;
                    default:
                        errors.Add($"Unknown text token '{m.Value}'.");
                        ok = false;
                        break;
                }
            }
            if (text.IndexOf('{') >= 0 && TokenPattern.Matches(text).Count == 0)
            {
                errors.Add($"Malformed token in '{text}'.");
                ok = false;
            }
            return ok;
        }
    }
}
