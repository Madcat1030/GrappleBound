using System;
using System.Collections.Generic;
using HarmonyLib;

namespace GrappleBound
{
    // A save may be loaded without a picker visit. Wait for the outer initializer:
    // InitializeDatabases re-enters while the first (base) database is still pending.
    [HarmonyPatch(typeof(CL_AssetManager), nameof(CL_AssetManager.InitializeAssetManager))]
    internal static class RegisterAssets
    {
        internal static void Postfix() => Equipment.Ensure();
    }

    // Disk recovery loads pouches first, then passes the surviving loose items
    // to this method. Let the game restore the bag, perk, player and level.
    [HarmonyPatch(typeof(Inventory), "LoadItemsIntoBag")]
    internal static class DiskInventory
    {
        internal static void Prefix(Inventory __instance, List<Item> __0)
        {
            if (CL_GameManager.gMan?.IsReviving() != true) return;
            try
            {
                var player = ENT_Player.playerObject;
                if (!Run.Affects(player)) return;
                Flight.EndPreviousLife();
                Equipment.CompletePair(player, __instance, __0);
            }
            catch (Exception e)
            {
                // Never cancel the native load if the optional replacements fail.
                Plugin.Log.LogWarning("Could not replace missing bound pitons. " + e);
            }
        }
    }
}
