using TrinketAndBindingFramework;

namespace GrappleBound
{
    internal static class Run
    {
        internal static void Register()
        {
            // The picker may build both lists many times. Nothing is equipped until the
            // game actually grants the contents of the selected binding to the player.
            TrinketRegistry.RegisterBinding(Rules.Binding, Rules.Title, BindingText.Picker,
                flavorText: "", cost: 1, scoreMultiplierBonus: 0f, scoreBonus: 0f,
                icon: Plugin.Icon, itemsToGrantFactory: Equipment.Pair, perksToGrantFactory: Equipment.Perks);
            TrinketRegistry.SetDisablesLeaderboards(Rules.Binding, true);
        }

        // The currently owned perk drives movement, the HUD and the game's save data.
        // No cached session list, runtime trinket identity or inventory scan in the hot path.
        internal static bool Affects(ENT_Player player) =>
            player != null && player.perks != null && player.HasPerk(Rules.PerkId);

        internal static void Reconcile(ENT_Player player, bool loading, bool inventoryLoaded = true)
        {
            if (player == null || player.perks == null || player != ENT_Player.playerObject) return;
            string phase = loading ? "save load" : "start";
            if (Affects(player)) return;

            // Repair interrupted grants using the current run only. Never use an ordinary
            // grapple, a menu selection, a previous player or an un-restored bag as evidence.
            bool flagged = loading && CL_GameManager.gMan != null &&
                CL_GameManager.gMan.sessionFlags?.Exists(f => f != null && f.name == Rules.BindingFlag && f.state) == true;
            bool starter = inventoryLoaded && Inventory.instance != null &&
                Inventory.instance.GetItems().Exists(i => Rules.IsOurs(i?.prefabName));
            if (!starter && !flagged) return;

            var perk = Equipment.BindingPerk;
            if (perk == null)
            {
                Plugin.Log.LogError("Found Grapple Bound run data but could not prepare the binding perk.");
                return;
            }
            player.AddPerk(perk, 1, !loading);
            if (Affects(player))
                Plugin.Log.LogInfo("Restored Grapple Bound perk after " + phase +
                    (starter ? " from a Bound Grapple Piton." : " from the binding flag.") + " No extra items granted.");
            else
                Plugin.Log.LogError("The game did not retain the Grapple Bound perk after " + phase + ".");
        }
    }
}
