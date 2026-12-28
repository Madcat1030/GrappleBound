using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace GrappleBound
{
    [HarmonyPatch(typeof(ENT_Player), nameof(ENT_Player.GetInteractDistance))]
    internal static class ArmReach
    {
        internal static void Postfix(ENT_Player __instance, ref float __result)
        {
            if (Run.Affects(__instance))
                __result = Rules.Reach(__result, __instance.GetBaseInteractDistance());
        }
    }

    [HarmonyPatch(typeof(ENT_Player), "Hang")]
    internal static class Movement
    {
        // Movement calls Hang for every locomotion state, after the walk/sprint/crouch
        // branch. Hang replaces the incoming speed when attached to a handhold.
        internal static void Postfix(ENT_Player __instance, ref float __1,
            ENT_Player.PlayerState ___playerState, bool ___cutsceneMode)
        {
            if (!Run.Affects(__instance) || ___cutsceneMode || __instance.fly || __instance.noclip) return;
            bool hanging = ___playerState == ENT_Player.PlayerState.hanging;
            if (!hanging)
                foreach (var h in __instance.hands)
                    if (h != null && h.handhold != null) { hanging = true; break; }
            __1 = Rules.Motion(__1, hanging, ___playerState == ENT_Player.PlayerState.grounded, __instance.IsSwimming());
        }

        // The game also adds a smaller directional push directly to velocity.
        // Scale only these three per-axis components, leaving tension, gravity and drag alone.
        internal static float ClimbComponent(float component, ENT_Player player)
            => Run.Affects(player) ? component * Rules.Climb : component;

        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var direction = Members.Field(typeof(ENT_Player), "climbDir");
            var scale = Members.Method(typeof(Movement), nameof(ClimbComponent));
            int hits = 0;
            bool address = false;
            foreach (var ins in instructions)
            {
                yield return ins;
                if (address && ins.opcode == OpCodes.Ldfld &&
                    ins.operand is System.Reflection.FieldInfo f && f.FieldType == typeof(float))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, scale);
                    hits++;
                }
                address = ins.opcode == OpCodes.Ldflda && Equals(ins.operand, direction);
            }
            if (hits != 3) throw new InvalidOperationException("Unexpected climb direction code. Expected three axes.");
        }
    }

    [HarmonyPatch(typeof(ENT_Player), nameof(ENT_Player.Jump))]
    internal static class JumpHeight
    {
        // Allow Jump to run: it dispatches OnPlayerJump to both grips. Skipping it
        // would disable Auto Piton removal. Do not edit the persistent player field.
        internal static void Prefix(ENT_Player __instance, ref bool __0, bool ___cutsceneMode)
        {
            if (!___cutsceneMode && Run.Affects(__instance)) __0 = false;
        }

        internal static float Height(float height, ENT_Player player) => Run.Affects(player) ? 0f : height;

        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var field = Members.Field(typeof(ENT_Player), nameof(ENT_Player.jumpHeight));
            var adjust = Members.Method(typeof(JumpHeight), nameof(Height));
            int hits = 0;
            foreach (var code in instructions)
            {
                yield return code;
                if (!code.LoadsField(field)) continue;
                // The second read is the cutscene override.
                if (++hits == 1)
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, adjust);
                }
            }
            if (hits != 2) throw new InvalidOperationException("Unexpected jump height code.");
        }
    }
}
