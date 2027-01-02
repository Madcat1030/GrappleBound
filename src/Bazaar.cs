using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using Group = ENV_RoachTrader.RoachTradeGroup;

namespace GrappleBound
{
    [HarmonyPatch(typeof(ENV_Recycler), "Update")]
    internal static class Recycling
    {
        internal static int Payout(Item item, float ratio)
        {
            if (!Rules.IsOurs(item.prefabName)) return Mathf.CeilToInt(item.worth * ratio);
            int regular = Mathf.CeilToInt(Equipment.RegularGrapple.worth * ratio);
            return regular + 2;
        }

        // Replace only CeilToInt(item.worth * recycleRatio). The currency, disk
        // and delayed deposit multiplier paths still belong to the recycler.
        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new CodeMatcher(instructions);
            if (code.MatchExactly(nameof(Recycling), 1,
                new CodeMatch(OpCodes.Ldfld, Members.Field(typeof(Item), "worth")),
                new CodeMatch(OpCodes.Conv_R4), new CodeMatch(OpCodes.Ldarg_0),
                new CodeMatch(OpCodes.Ldfld, Members.Field(typeof(ENV_Recycler), "recycleRatio")),
                new CodeMatch(OpCodes.Mul),
                new CodeMatch(OpCodes.Call, Members.Method(typeof(Mathf), nameof(Mathf.CeilToInt)))))
                code.RemoveInstructions(2).Advance(2).RemoveInstruction()
                    .SetInstruction(new CodeInstruction(OpCodes.Call, Members.Method(typeof(Recycling), nameof(Payout))));
            return code.InstructionEnumeration();
        }
    }

    [HarmonyPatch(typeof(ENV_RoachTrader), "Start")]
    internal static class Bazaar
    {
        private static bool HasPair()
        {
            var inventory = Inventory.instance;
            if (inventory == null) return false;
            // GetItems includes hands, loose items, pockets and extra pouches.
            int carried = inventory.GetItems().Distinct().Count(Equipment.IsBoundPiton);
            if (carried >= 2) return true;

            // Count distinct wall anchors held in hands (items leave the hand when latched).
            var hands = ENT_Player.playerObject?.hands;
            return hands != null && carried + hands.Select(Flight.HeldAnchor)
                .Where(anchor => anchor != null).Distinct().Count() >= 2;
        }

        internal static void Prefix(ENV_RoachTrader __instance)
        {
            var groups = __instance.roachTradeGroups;
            var piton = Equipment.Prefab;
            if (groups == null || piton == null || HasPair() || groups.Any(g => g.trades.Any(t => t.item == piton))) return;

            // One candidate alongside regular grapples, or with the other tools if absent.
            var pool = groups.Where(g => g.spawnLocations.Count > 0 && g.trades.Count > 0)
                .OrderByDescending(g => g.trades.Any(t => t.item?.itemData?.handItemAsset is HandItem_Shoot_Grapple))
                .ThenByDescending(g => g.trades.Count(t => t.item?.itemData?.handItemAsset is HandItem_Shoot or HandItem_Piton))
                .ThenByDescending(g => g.trades.Count).FirstOrDefault();
            if (pool == null) return;

            // Clone the trade group so we don't mutate the shared template.
            var local = new Group {
                spawnLocations = pool.spawnLocations,
                trades = new List<Group.Trade>(pool.trades) {
                    new Group.Trade { item = piton, spawnSettings = new SpawnTable.SpawnSettings() }
                }
            };
            __instance.roachTradeGroups = new List<Group>(groups) { [groups.IndexOf(pool)] = local };
        }
    }
}
