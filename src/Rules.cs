using System;

namespace GrappleBound
{
    internal static class Rules
    {
        internal const string Binding = "mks_grapple_bound";
        internal const string PerkId = "Perk_mks_GrappleBound";
        internal const string BindingFlag = "mks.grapplebound.active.v1";
        internal const string ItemId = "Item_mks_GrappleBound";
        internal const string ItemName = "Bound Grapple Piton";
        internal const string Title = "Grapple Bound";
        internal const float Climb = 0.25f;
        internal const float Walk = 0.10f;

        internal static bool IsOurs(string id) => string.Equals(id, ItemId, StringComparison.Ordinal);
        // Reach bonuses are percentage points relative to the game's unbuffed arm length.
        internal static float Reach(float current, float unbuffed)
            => Math.Max(0f, current - 0.20f * Math.Max(0f, unbuffed));

        internal static float Shot(float baseRange, float bonusMetres, float armLength, float unbuffed)
            => Math.Max(0f, baseRange + bonusMetres) *
               (unbuffed > 0f ? Math.Max(0f, armLength / unbuffed) : 0f);

        internal static float Motion(float speed, bool hanging, bool grounded, bool swimming)
            => hanging ? speed * Climb : grounded && !swimming ? speed * Walk : speed;

        // Distance to the exit of the range sphere on this frame's swept segment.
        // offsetSq = |previous - muzzle|². along = dot(previous - muzzle, unit travel).
        internal static float LimitStep(float step, float offsetSq, float along, float range)
        {
            if (range <= 0f || step <= 0f) return 0f;
            float left = range * range - offsetSq;
            if (left < 0f) return 0f;
            if (step * (step + 2f * along) <= left) return step;
            return Math.Max(0f, Math.Min(step, (float)Math.Sqrt(along * along + left) - along));
        }
    }
}
