using System;
using HarmonyLib;

namespace GrappleBound
{
    [HarmonyPatch(typeof(Item_Object), nameof(Item_Object.OnHover))]
    internal static class Hover
    {
        internal static bool Prefix(Item_Object __instance)
        {
            if (!Rules.IsOurs(__instance.itemData?.prefabName)) return true;
            CL_UIManager.instance?.SetDescription(BindingText.Dropped);
            return false;
        }
    }

    [HarmonyPatch(typeof(CL_LocalizationManager), nameof(CL_LocalizationManager.GetLocalization),
        new[] { typeof(string), typeof(string) })]
    internal static class ItemText
    {
        internal static bool Prefix(string __0, string __1, ref string __result)
        {
            if (!string.Equals(__0, "items", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(__1, "desc-" + Rules.ItemId, StringComparison.OrdinalIgnoreCase))
                __result = BindingText.Dropped;
            else if (string.Equals(__1, "name-" + Rules.ItemId, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(__1, Rules.ItemId, StringComparison.OrdinalIgnoreCase))
                __result = Rules.ItemName;
            else return true;
            return false;
        }
    }
}
