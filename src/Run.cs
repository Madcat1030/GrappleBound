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
                flavorText: BindingText.Warning, cost: 1, scoreMultiplierBonus: 0f, scoreBonus: 0f,
                icon: Plugin.Icon, itemsToGrantFactory: Equipment.Pair, perksToGrantFactory: Equipment.Perks);
            TrinketRegistry.SetDisablesLeaderboards(Rules.Binding, true);
        }

        // The currently owned perk drives movement, the HUD and the game's save data.
        internal static bool Affects(ENT_Player player) =>
            player != null && player.perks != null && player.HasPerk(Rules.PerkId);
    }
}
