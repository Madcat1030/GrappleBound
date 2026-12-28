using System;

namespace GrappleBound
{
    internal static class TipRules
    {
        internal static bool Visible(Projectile_Grapple shot, CL_Handhold anchor, Flight.ReturnModule grant)
        {
            // This is local to the exact anchor, even after Flight.Grip removes
            // its range tracker. GetInUse stays true until the last hand leaves.
            if (shot == null || anchor == null || !grant.Available || anchor.GetInUse()) return false;
            // On a missed shot the game clears the collision mask while reeling
            // the head back. An embedded head no longer needs collision checks.
            return shot.HasHitSurface() || shot.hitMask.value != 0;
        }

        // Fade the tip sprite to transparent at its outer edge.
        internal static byte GlowAlpha(float squaredRadius)
        {
            float t = Math.Max(0f, 1f - squaredRadius);
            float edge = t * t * t;
            return (byte)(255f * edge * (.50f + .5f * edge * edge));
        }
    }
}
