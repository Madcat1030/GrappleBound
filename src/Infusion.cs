using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using TrinketAndBindingFramework;
using UnityEngine;

namespace GrappleBound
{
    internal static class Infusion
    {
        internal const string Id = "Perk_mks_DeltaPitonInfusion";
        internal const string Enthusiast = "Perk_U_T3_PitonEnthusiast";

        internal static bool Active(ENT_Player player) =>
            player != null && player.perks != null && player.HasPerk(Id);

        internal static bool OwnsPiton()
        {
            var inventory = Inventory.instance;
            return inventory != null && inventory.GetItems().Exists(i =>
                Equipment.IsBoundPiton(i) && !i.HasTag("unpurchased"));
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
            perk.perkWhitelist = new List<string>();
            perk.perkBlacklist = new List<string>();
            perk.unlockProgressionID = "";
            perk.flags = new List<string>();
            perk.playerTag = new List<string>();
            perk.competitive = perk.canStack = perk.removeOnCleanse = false;
            perk.stackMax = perk.stackAmount = 1;
            perk.useBuff = perk.useBaseBuff = false;
            perk.buff = new BuffContainer { buffs = new List<BuffContainer.Buff>() };
            perk.modules = new List<PerkModule>();
            perk.icon = Plugin.InfusionIcon;
            perk.perkCard = Plugin.InfusionCard;
            var delta = db.perkAssets.FirstOrDefault(p => p != null && p.perkType == Perk.PerkType.delta && p.perkFrame != null);
            if (delta != null) { perk.perkFrame = delta.perkFrame; perk.iconMat = delta.iconMat; }
            BlinkFlash.Prepare(db);
            UnityEngine.Object.DontDestroyOnLoad(perk);
            return perk;
        }
    }

    [HarmonyPatch(typeof(Perk), nameof(Perk.CanSpawn))]
    internal static class InfusionOffer
    {
        internal static void Postfix(Perk __instance, ref bool __result)
        {
            if (__result && __instance.id == Infusion.Id) __result = Infusion.OwnsPiton();
        }
    }

    // The machine can keep its original cards after the player drops the last piton.
    [HarmonyPatch(typeof(App_PerkPage_Card), nameof(App_PerkPage_Card.CanAfford))]
    internal static class InfusionPurchase
    {
        internal static void Postfix(App_PerkPage_Card __instance, ref bool __result)
        {
            if (__result && __instance.perk?.id == Infusion.Id) __result = Infusion.OwnsPiton();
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
        private static float Weight(Perk perk)
        {
            float weight = perk.spawnSettings.GetEffectiveSpawnChance();
            float multiplier = perk.id switch
            {
                Infusion.Enthusiast => 8f,
                Infusion.Id => 6f,
                "Perk_ElasticLimbs" or "Perk_U_ArborealProportions" => 1.25f,
                _ => 1f
            };
            if (weight <= 0f || multiplier == 1f) return weight;
            var player = ENT_Player.playerObject;
            if (!Run.Affects(player) || perk.perkBlacklist?.Exists(player.HasPerk) == true ||
                (perk.perkWhitelist?.Count > 0 && !perk.perkWhitelist.Exists(player.HasPerk))) return weight;
            return weight * multiplier;
        }

        // Use the same fractional weights for the pool total and the seeded draw.
        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var settings = Members.Field(typeof(Perk), nameof(Perk.spawnSettings));
            var chance = Members.Method(typeof(SpawnTable.SpawnSettings), nameof(SpawnTable.SpawnSettings.GetEffectiveSpawnChance));
            var weight = Members.Method(typeof(MachineRoll), nameof(Weight));
            for (int i = 0; i + 1 < code.Count; i++)
            {
                if (!code[i].LoadsField(settings) || !code[i + 1].Calls(chance)) continue;
                code[i].opcode = OpCodes.Nop;
                code[i].operand = null;
                code[i + 1].opcode = OpCodes.Call;
                code[i + 1].operand = weight;
            }
            return code;
        }
    }
}
