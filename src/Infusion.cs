using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TrinketAndBindingFramework;
using UnityEngine;

namespace GrappleBound
{
    internal static class Infusion
    {
        internal const string Id = "Perk_mks_DeltaPitonInfusion";
        internal const string Enthusiast = "Perk_U_T3_PitonEnthusiast";

        internal static bool Active(ENT_Player player) => Run.Affects(player) && player.HasPerk(Id);
        internal static void SetVariant(Item item, bool infused)
        {
            item.itemName = Rules.ItemName;
            // Once the trader has marked an offer, keep its discounted price.
            if (!item.HasTag("unpurchased")) item.worth = infused ? 30 : 25;
        }

        internal static Perk Create(WKAssetDatabase db)
        {
            var perk = ScriptableObject.CreateInstance<Perk>();
            perk.name = perk.id = Id;
            perk.title = "Bound Piton Infusion";
            perk.description =
                "(+)Use the Drop button to unhook/rewind your Bound Pitons.\n" +
                "(+)Perform a BlinkShot with your Bound Pitons by relaxing your grip before the hook fully extends/anchors.\n" +
                $"(-)BlinkShot disables Bound Piton for {BlinkShot.LockTime}s, recharges after {BlinkShot.RechargeTime}s.";
            perk.flavorText = "";
            perk.perkType = Perk.PerkType.delta;
            perk.spawnPool = Perk.PerkPool.standard;
            perk.tags = new List<string> { "basic", "standard" };
            perk.cost = 10;
            perk.spawnSettings = new SpawnTable.SpawnSettings { spawnChance = 1f, chanceMultiplier = 1f };
            perk.perkWhitelist = new List<string> { Rules.PerkId };
            perk.perkBlacklist = new List<string>();
            perk.unlockProgressionID = "";
            perk.flags = new List<string>();
            perk.playerTag = new List<string>();
            perk.competitive = perk.canStack = perk.removeOnCleanse = false;
            perk.stackMax = perk.stackAmount = 1;
            perk.useBuff = perk.useBaseBuff = false;
            perk.buff = new BuffContainer { buffs = new List<BuffContainer.Buff>() };
            perk.modules = new List<PerkModule> { new InfusionModule() };
            perk.icon = Plugin.InfusionIcon;
            perk.perkCard = Plugin.InfusionCard;
            var delta = db.perkAssets.FirstOrDefault(p => p != null && p.perkType == Perk.PerkType.delta && p.perkFrame != null);
            if (delta != null) { perk.perkFrame = delta.perkFrame; perk.iconMat = delta.iconMat; }
            BlinkFlash.Prepare(db);
            UnityEngine.Object.DontDestroyOnLoad(perk);
            return perk;
        }
    }

    [Serializable]
    public sealed class InfusionModule : PerkModule
    {
        public override void Initialize(Perk p, bool firstTime)
        {
            base.Initialize(p, firstTime);
            if (Inventory.instance == null || !Infusion.Active(ENT_Player.playerObject)) return;
            foreach (var item in Inventory.instance.GetItems())
                if (Rules.IsOurs(item?.prefabName)) Infusion.SetVariant(item, true);
        }
    }

    // CanSpawn runs before the machine computes total weight. The whitelist alone
    // would leave a dead entry in that total for runs without the binding.
    [HarmonyPatch(typeof(Perk), nameof(Perk.CanSpawn))]
    internal static class InfusionOffer
    {
        internal static void Postfix(Perk __instance, ref bool __result)
        {
            if (__instance.id == Infusion.Id) __result &= Run.Affects(ENT_Player.playerObject);
        }
    }

    // CiCi's optional auto-registration treats an unknown perk as a separate binding.
    [HarmonyPatch(typeof(TrinketRegistry), nameof(TrinketRegistry.RegisterBinding))]
    internal static class InfusionPicker
    {
        internal static bool Prefix(string __0) => __0 != "cici_perk_" + Infusion.Id;
    }

    [HarmonyPatch(typeof(App_PerkPage), nameof(App_PerkPage.GetRandomPerk))]
    internal static class MachineRoll
    {
        internal static void Prefix(App_PerkPage __instance, ref List<Perk> __0)
        {
            var player = ENT_Player.playerObject;
            if (__0 == null || !Run.Affects(player)) return;
            // The machine has already filtered the slot by pool, cost and eligibility.
            // Leave the shared spawn settings alone so other reward sources keep their odds.
            var (id, weight) = __instance.perkPageType == App_PerkPage.PerkPageType.unstable
                ? (Infusion.Enthusiast, 8)
                : (Infusion.Id, 6);
            var perk = __0.Find(p => p != null && p.id == id);
            if (perk == null) return;
            // The machine checks prerequisite perks only after drawing. A blocked
            // ticket at the end of the list can leave it without a result.
            if (perk.perkBlacklist?.Exists(player.HasPerk) == true ||
                (perk.perkWhitelist?.Count > 0 && !perk.perkWhitelist.Exists(player.HasPerk))) return;
            // Only expand this roll's eligible list. The machine still removes the
            // single original from its pool and runs its own weighted RNG once.
            __0 = new List<Perk>(__0);
            for (int i = 1; i < weight; i++) __0.Add(perk);
        }
    }
}
