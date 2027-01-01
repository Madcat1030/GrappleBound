using HarmonyLib;

namespace GrappleBound
{
    [HarmonyPatch(typeof(Item_Object), nameof(Item_Object.OnHover))]
    internal static class Hover
    {
        internal static bool Prefix(Item_Object __instance)
        {
            if (!Rules.IsOurs(__instance.itemData?.prefabName)) return true;
            if (__instance.itemData.HasTag("unpurchased"))
                CL_UIManager.instance?.SetDescription(BindingText.ForSale);
            return false;
        }
    }
}
