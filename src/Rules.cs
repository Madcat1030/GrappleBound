using System;

namespace GrappleBound
{
    internal static class Rules
    {
        internal const string Binding = "mks_grapple_bound";
        internal const string PerkId = "Perk_mks_GrappleBound";
        internal const string ItemId = "Item_mks_GrappleBound";
        internal const string ItemName = "Bound Grapple Piton";
        internal const string Title = "Grapple Bound";
        internal const float BoundBaseRangeFactor = 0.75f;
        internal const float ReachPenalty = -0.20f;
        internal const float Climb = 0.25f;
        internal const float Walk = 0.10f;

        internal static bool IsOurs(string id) => string.Equals(id, ItemId, StringComparison.Ordinal);

        internal static float Motion(float speed, bool hanging, bool grounded, bool swimming)
            => hanging ? speed * Climb : grounded && !swimming ? speed * Walk : speed;
    }
}
