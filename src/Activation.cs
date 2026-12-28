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

    [HarmonyPatch(typeof(M_Gamemode), nameof(M_Gamemode.StartFreshGamemode))]
    internal static class CheckStarterGrant
    {
        internal static void Postfix() => Run.Reconcile(ENT_Player.playerObject, false);
    }

    [HarmonyPatch(typeof(ENT_Player.SaveData), nameof(ENT_Player.SaveData.LoadDataIntoPlayer))]
    internal static class RestoreBinding
    {
        internal static void Prefix() => Equipment.Ensure();

        // Wait for the game to replace the temporary starting inventory and perks.
        internal static void Postfix(ENT_Player __0, bool __1, bool __2)
        {
            if (!__1 && !__2) return;
            Run.Reconcile(__0, true, __1);
            // LoadDataIntoPlayer also calls Revive on ordinary loads. Only the disk
            // death sequence sets the game manager's reviving state around this call.
            if (__1 && __0 == ENT_Player.playerObject && CL_GameManager.gMan != null &&
                CL_GameManager.gMan.IsReviving() && Run.Affects(__0))
                Equipment.RestorePair();
        }
    }
}
