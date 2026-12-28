using System;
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
            if (Rules.IsOurs(__instance.itemData?.prefabName)) BoundOutline.Apply(__instance);
        }
    }

    [HarmonyPatch(typeof(HandItem_Shoot_Grapple), "CreateProjectile")]
    internal static class Launch
    {
        internal static void Postfix(HandItem_Shoot_Grapple __instance, Projectile __result)
            => Flight.Track(__instance, __result as Projectile_Grapple);
    }

    [HarmonyPatch(typeof(HandItem_Shoot_Grapple), nameof(HandItem_Shoot_Grapple.Initialize))]
    internal static class InHand
    {
        internal static void Postfix(HandItem_Shoot_Grapple __instance)
        {
            if (!Equipment.Special(__instance)) return;
            __instance.canUseWhileHanging = true;
            __instance.inRangeColor = new Color(.06f, .72f, .78f);
        }
    }

    [HarmonyPatch(typeof(ENT_Player.Hand), nameof(ENT_Player.Hand.GrabHold))]
    internal static class GripPiton
    {
        internal static void Postfix(ENT_Player.Hand __instance) => Flight.Grip(__instance);
    }

    [HarmonyPatch(typeof(HandItem_Shoot_Grapple), nameof(HandItem_Shoot_Grapple.Update))]
    internal static class AimAndPull
    {
        // Match operations, never instruction offsets or private local numbers.
        // A change to any required hook fails registration before a run can be selected.
        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var range = Members.Field(typeof(HandItem_Shoot_Grapple), "maxProjectileRange");
            var shot = Members.Field(typeof(HandItem_Shoot_Grapple), "grappleProjectile");
            var other = Members.Method(typeof(ENT_Player.Hand), nameof(ENT_Player.Hand.GetOtherHand));
            var drop = Members.Method(typeof(ENT_Player.Hand), nameof(ENT_Player.Hand.DropHand));
            int ranges = 0, safeguards = 0, pulls = 0;
            for (int i = 0; i < code.Count; i++)
            {
                yield return code[i];
                if (code[i].LoadsField(range) && i + 2 < code.Count && code[i + 2].opcode == OpCodes.Mul)
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldfld, shot);
                    yield return new CodeInstruction(OpCodes.Call, Members.Method(typeof(Flight), nameof(Flight.TetherLimit)));
                    safeguards++;
                }
                else if (i >= 2 && code[i].opcode == OpCodes.Add && code[i - 2].LoadsField(range))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    if (++ranges == 1)
                        yield return new CodeInstruction(OpCodes.Call, Members.Method(typeof(Flight), nameof(Flight.Preview)));
                    else
                    {
                        yield return new CodeInstruction(OpCodes.Ldfld, shot);
                        yield return new CodeInstruction(OpCodes.Call, Members.Method(typeof(Flight), nameof(Flight.ShotLimit)));
                    }
                }
                else if (code[i].Calls(other) && i + 2 < code.Count &&
                    (code[i+1].opcode == OpCodes.Ldc_I4_0 || code[i+1].opcode == OpCodes.Ldc_I4_1) && code[i+2].Calls(drop))
                {
                    // Keep the original hand on the stack for the game's DropHand(bool).
                    // Only the pulling branch of this controller forces this release.
                    yield return new CodeInstruction(OpCodes.Dup);
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldfld, shot);
                    yield return new CodeInstruction(OpCodes.Call, Members.Method(typeof(Flight), nameof(Flight.OnGrapplePull)));
                    pulls++;
                }
            }
            if (pulls != 1)
                Plugin.Log?.LogWarning("Expected one forced release in the grapple pull. Found " + pulls + ".");
            if (ranges != 2 || safeguards != 2 || shot == null)
                throw new InvalidOperationException($"Grapple code changed. Found {ranges} ranges, {safeguards} safety limits.");
        }
    }

    [HarmonyPatch(typeof(Projectile), "CollisionCheck")]
    internal static class Sweep
    {
        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var distance = typeof(Vector3).GetMethod(nameof(Vector3.Distance), new[] { typeof(Vector3), typeof(Vector3) })
                ?? throw new MissingMethodException("Vector3.Distance(Vector3, Vector3)");
            int found = 0;
            foreach (var c in instructions)
            {
                yield return c;
                if (!c.Calls(distance)) continue;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, Members.Method(typeof(Flight), nameof(Flight.ClipSweep)));
                found++;
            }
            if (found != 1) throw new InvalidOperationException("Projectile sweep changed.");
        }
    }
}
