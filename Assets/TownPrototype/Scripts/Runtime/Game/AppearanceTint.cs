using UnityEngine;

namespace TownPrototype
{
    /// <summary>
    /// Recolours a shared character model for one person: parts whose names start with an outfit prefix take the
    /// outfit colour, parts starting with a hair prefix the hair colour (MaterialPropertyBlock, so the shared
    /// materials are untouched). Used for the people born in the game, who share the child / teen / grown-up models.
    /// </summary>
    public class AppearanceTint : MonoBehaviour
    {
        public string[] outfitPrefixes = { "Torso", "Sleeve", "Forearm_Sleeve", "Skirt", "Tunic", "Dress" };
        public string[] hairPrefixes = { "Hair", "Fringe", "Bun", "Pigtail", "Ponytail" };

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int LegacyColor = Shader.PropertyToID("_Color");

        public void Apply(string outfitHex, string hairHex)
        {
            bool hasOutfit = ColorUtility.TryParseHtmlString(outfitHex ?? string.Empty, out var outfit);
            bool hasHair = ColorUtility.TryParseHtmlString(hairHex ?? string.Empty, out var hair);
            if (!hasOutfit && !hasHair) return;
            var block = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                Color c;
                if (hasHair && StartsWithAny(n, hairPrefixes)) c = hair;
                else if (hasOutfit && StartsWithAny(n, outfitPrefixes)) c = outfit;
                else continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColor, c);
                block.SetColor(LegacyColor, c);
                r.SetPropertyBlock(block);
            }
        }

        static bool StartsWithAny(string name, string[] prefixes)
        {
            if (prefixes == null) return false;
            foreach (var p in prefixes)
                if (!string.IsNullOrEmpty(p) && name.StartsWith(p, System.StringComparison.Ordinal)) return true;
            return false;
        }
    }
}
