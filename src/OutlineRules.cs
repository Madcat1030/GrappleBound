using System;

namespace GrappleBound
{
    internal static class OutlineRules
    {
        // Prefer the native Scissors controller. Only accept a precise P-Beans name
        // as a second reference. Ordinary beans and cosmetics are poor substitutes.
        internal static int Rank(bool scissors, string id, string title)
        {
            if (scissors) return 3;
            string a = Key(id), b = Key(title);
            if (a == "itemscissors" || b == "scissors") return 2;
            if (a == "itempbeans" || a == "itembeansp" || b == "pbeans") return 1;
            return 0;
        }

        private static string Key(string value) => (value ?? "").ToLowerInvariant()
            .Replace("_","").Replace("-","").Replace(" ","").Replace(".","");

        // A material may expose a rim and a separate outline. Select a single
        // family of color and numeric controls, never a mix of several families.
        internal enum Family { None, Outline, Edge, Rim, Fresnel }

        internal static Family Group(string name)
        {
            string key = Key(name);
            if (key.Contains("mask") || key.Contains("stamina") || key.Contains("tex")) return Family.None;
            if (key.Contains("outline")) return Family.Outline;
            if (key.StartsWith("edgecolor") || key.StartsWith("edgewidth")) return Family.Edge;
            if (key.StartsWith("rim")) return Family.Rim;
            if (key.StartsWith("fresnel")) return Family.Fresnel;
            return Family.None;
        }

        internal const float ShellExpansion = .023f;
        internal const float SpriteOffset = .65f;
        internal const float HighlightStrength = .55f;

        // Standard-shader artifacts sometimes differ by a native moving highlight
        // rather than a separate edge pass. Require stronger settings on the example.
        internal static bool DistinctHighlight(float example, float ordinary) =>
            example > .001f && example > ordinary + .001f;

        // Never classify an emission, texture, hand stamina mask or ordinary
        // surface color as an outline color.
        internal static bool EdgeColor(string name) => Group(name) != Family.None;
    }
}
