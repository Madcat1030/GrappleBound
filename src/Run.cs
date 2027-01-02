using TrinketAndBindingFramework;

namespace GrappleBound
{
    internal static class Run
    {
        internal static void Register()
        {
            // The picker calls both factories during previews.
            TrinketRegistry.RegisterBinding(Rules.Binding, Rules.Title, BindingText.Picker,
                flavorText: BindingText.Warning, cost: 1, scoreMultiplierBonus: 0f, scoreBonus: 0f,
                icon: Plugin.Icon, itemsToGrantFactory: Equipment.Pair, perksToGrantFactory: Equipment.Perks);
            TrinketRegistry.SetDisablesLeaderboards(Rules.Binding, true);
        }

        internal static bool Affects(ENT_Player player) =>
            player != null && player.perks != null && player.HasPerk(Rules.PerkId);
    }
}
