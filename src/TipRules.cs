using System;

namespace GrappleBound
{
    internal static class TipRules
    {
        internal static bool Visible(Projectile_Grapple shot, CL_Handhold anchor, Flight.ReturnModule grant)
        {
            if (shot == null || anchor == null || !grant.Available || anchor.GetInUse()) return false;
            // The game clears hitMask when reeling in a miss.
            return shot.HasHitSurface() || shot.hitMask.value != 0;
        }

        internal static byte GlowAlpha(float squaredRadius)
        {
            float t = Math.Max(0f, 1f - squaredRadius);
            float edge = t * t * t;
            return (byte)(255f * edge * (.50f + .5f * edge * edge));
        }
    }
}
