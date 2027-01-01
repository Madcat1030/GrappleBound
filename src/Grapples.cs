using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace GrappleBound
{
    [HarmonyPatch(typeof(Item_Object), nameof(Item_Object.Start))]
    internal static class ItemOutline
    {
        internal static void Postfix(Item_Object __instance)
        {
            if (!Rules.IsOurs(__instance.itemData?.prefabName)) return;
            Infusion.SetVariant(__instance.itemData, Infusion.Active(ENT_Player.playerObject));
            BoundOutline.Apply(__instance);
        }
    }

    [HarmonyPatch(typeof(HandItem_Shoot_Grapple), "CreateProjectile")]
    internal static class Launch
    {
        internal static void Postfix(HandItem_Shoot_Grapple __instance, Projectile __result)
        {
            if (!(__result is Projectile_Grapple shot)) return;
            Flight.Track(__instance, shot);
            BlinkShot.Launched(__instance, shot);
        }
    }

    [HarmonyPatch(typeof(HandItem_Shoot_Grapple), nameof(HandItem_Shoot_Grapple.Initialize))]
    internal static class InHand
    {
        internal static void Postfix(HandItem_Shoot_Grapple __instance)
        {
            if (!Equipment.Special(__instance)) return;
            Infusion.SetVariant(__instance.item, Infusion.Active(__instance.hand.GetPlayer()));
            // The held controller is a fresh instance. Read the shared prefab only,
            // so equipping the same item again never compounds the reduction.
            if (__instance.item.handItemAsset is HandItem_Shoot_Grapple prefab)
                __instance.maxProjectileRange = prefab.maxProjectileRange * Rules.BoundBaseRangeFactor;
            __instance.canUseWhileHanging = true;
            __instance.inRangeColor = new Color(.06f, .72f, .78f);
            OfflineArt.Capture(__instance);
        }
    }

    // Capture the equipped model before its first animation tick. Only the
    // piton layers are under ItemItems Sprite. Fingers and hand are siblings.
    [DefaultExecutionOrder(200)]
    internal sealed class OfflineArt : MonoBehaviour
    {
        private (SpriteRenderer renderer, Sprite frame)[] layers;

        internal static void Capture(HandItem_Shoot_Grapple gun)
        {
            var art = gun.transform.Find("Root_Placement/Item_Hands_AutoPiton_Sprite/ItemItems Sprite");
            if (art == null) return;
            var still = gun.gameObject.AddComponent<OfflineArt>();
            still.enabled = false;
            still.layers = art.GetComponentsInChildren<SpriteRenderer>(true).Select(r => (r, r.sprite)).ToArray();
        }

        // Leave the animator running for the catch, use reset and buffered pocket.
        private void LateUpdate()
        {
            foreach (var (renderer, frame) in layers)
                if (renderer != null && renderer.sprite != frame) renderer.sprite = frame;
        }
    }

    [HarmonyPatch(typeof(HandItem_Shoot_Grapple), nameof(HandItem_Shoot_Grapple.GetGrappleReach))]
    internal static class BoundReach
    {
        internal static void Postfix(HandItem_Shoot_Grapple __instance, ref float __result)
        {
            if (!Equipment.Special(__instance) ||
                !(__instance.item.handItemAsset is HandItem_Shoot_Grapple prefab)) return;
            var hand = __instance.hand;
            var player = hand.GetPlayer();
            if (player.interactDistance <= 0f) return;

            // Both distances include player size. Measure the extra metres against
            // one normal arm length so smaller hands keep their smaller gains.
            float start = player.GetBaseInteractDistance();
            if (Run.Affects(player)) start *= 1f + Rules.ReachPenalty;
            float gain = player.GetInteractDistance(hand.id) - start;
            if (gain > 0f)
                __result += (prefab.maxProjectileRange - __instance.maxProjectileRange) *
                    (gain / player.interactDistance);
        }
    }

    [HarmonyPatch(typeof(ENT_Player.Hand), nameof(ENT_Player.Hand.GrabHold))]
    internal static class GripPiton
    {
        internal static void Postfix(ENT_Player.Hand __instance) => Flight.Grip(__instance);
    }

    [HarmonyPatch(typeof(Projectile_Grapple), nameof(Projectile_Grapple.Update))]
    internal static class GrappleEndpoint
    {
        internal static void Postfix(Projectile_Grapple __instance) =>
            BlinkShot.AfterMove(Flight.Launcher(__instance), __instance);
    }

    [HarmonyPatch(typeof(HandItem_Shoot_Grapple), nameof(HandItem_Shoot_Grapple.Update))]
    internal static class GrapplePull
    {
        internal static bool Prefix(HandItem_Shoot_Grapple __instance,
            ref Projectile_Grapple ___grappleProjectile, ref bool ___hasHit)
            => BlinkShot.Tick(__instance, ref ___grappleProjectile, ref ___hasHit);

        // Recover an anchored piton just before the other hand is forced off it.
        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var shot = Members.Field(typeof(HandItem_Shoot_Grapple), "grappleProjectile");
            var other = Members.Method(typeof(ENT_Player.Hand), nameof(ENT_Player.Hand.GetOtherHand));
            var drop = Members.Method(typeof(ENT_Player.Hand), nameof(ENT_Player.Hand.DropHand));
            for (int i = 0; i < code.Count; i++)
            {
                yield return code[i];
                if (code[i].Calls(other) && i + 2 < code.Count &&
                    (code[i+1].opcode == OpCodes.Ldc_I4_0 || code[i+1].opcode == OpCodes.Ldc_I4_1) && code[i+2].Calls(drop))
                {
                    // Keep the original hand on the stack for the game's DropHand(bool).
                    // Only the pulling branch of this controller forces this release.
                    yield return new CodeInstruction(OpCodes.Dup);
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldfld, shot);
                    yield return new CodeInstruction(OpCodes.Call, Members.Method(typeof(Flight), nameof(Flight.OnGrapplePull)));
                }
            }
        }
    }
}
