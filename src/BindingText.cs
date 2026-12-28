using System;
using System.Text.RegularExpressions;

namespace GrappleBound
{
    internal static class BindingText
    {
        private const string Warning = "Don't lose them.";

        // Trinket.GetDescription already writes the type, title and period.
        internal const string Picker =
            "You can barely walk or climb, but at least you've got a pair of highly experimental pitons. " + Warning;

        internal const string Dropped =
            "<color=#36F3FF>" + Rules.ItemName + "</color>\n" +
            "<color=white>This piton will automatically release if you jump or fire another.\nKeep it close.</color>";

        // UI_Perk_Icon supplies the heading and excludes flavorText. Perk.GetDescription
        // inserts the native sign colors and one space in place of each (-) or (+).
        private const string Stats =
            "<color=white>(-)20% Reach\n" +
            "(-)75% Climb Speed\n" +
            "(-)90% Walk Speed\n" +
            "(-)100% Jump Height\n" +
            "(+)2 Bound Grapple Pitons\n" +
            "Bound Grapple Pitons can be retrieved by jumping or firing another Grapple Piton, " +
            "if they are fully anchored and retracted.</color>\n";

        internal static string Inventory(WKAssetDatabase db)
        {
            // Use the local Roach Mode wave settings when present. Accept only
            // Febucci's numeric wave modifiers, never copy any other perk text.
            var roach = db?.perkAssets?.Find(p => p != null &&
                (string.Equals(p.id, "Perk_Binding_RoachMode", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(p.name, "Perk_Binding_RoachMode", StringComparison.OrdinalIgnoreCase)));
            string wave = WaveTag(roach?.description) ?? WaveTag(roach?.flavorText) ?? "<wave a=0.25 f=0.75>";
            return Stats + "<color=#808080>" + wave + Warning + "</wave></color>";
        }

        private static string WaveTag(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var match = Regex.Match(text, @"<wave(?:[ ]+[afw]=[+-]?(?:[0-9]+(?:\.[0-9]+)?|\.[0-9]+))*[ ]*>");
            return match.Success ? match.Value : null;
        }
    }
}
