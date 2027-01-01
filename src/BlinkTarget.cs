using UnityEngine;

namespace GrappleBound
{
    internal static class BlinkTarget
    {
        // The projectile already cleared the route. Only the landing has to fit the player.
        internal static bool TryFind(ENT_Player player, Vector3 end, RaycastHit impact, int shotMask,
            out Vector3 position, out Vector3 normal)
        {
            var body = player.cCon;
            var t = player.transform;
            var center = t.TransformPoint(body.center);
            var scale = t.lossyScale;
            float radius = body.radius * Mathf.Max(scale.x, scale.z);
            var axis = t.up * Mathf.Max(0f, body.height * scale.y * .5f - radius);
            normal = impact.normal;
            if (impact.distance > 0f)
            {
                // Project the capsule onto the surface normal. A ceiling needs more
                // clearance than a wall. Count any gap left by the range clamp.
                float clearance = radius + Mathf.Abs(Vector3.Dot(axis, normal)) + .04f;
                float gap = Vector3.Dot(end - impact.point, normal);
                if (gap < clearance) end += normal * (clearance - gap);
                else normal = Vector3.zero;
            }

            int mask = shotMask | player.jumpMask.value;
            if (player.gameObject.layer != 0) mask &= ~(1 << player.gameObject.layer);
            var offset = end - center;
            position = t.position + offset;
            return offset.sqrMagnitude > .0025f && !Physics.CheckCapsule(end + axis, end - axis,
                radius, mask, QueryTriggerInteraction.Ignore);
        }
    }
}
