using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using Grant = HandholdModule_GrantItemOnRelease;

namespace GrappleBound
{
    internal static class Equipment
    {
        private static Item_Object template;
        private static Perk binding;
        private static (Grant pull, Grant jump, float? jumpStrain) autoSettings;
        private static bool building;
        private static bool reported;

        // The launcher's item ID is sufficient. An ordinary grapple should never inherit
        // special behavior merely because its owner selected this binding.
        internal static bool Special(HandItem_Shoot_Grapple launcher)
            => Rules.IsOurs(launcher.item?.prefabName);

        internal static Item_Object Prefab => Ensure() ? template : null;
        internal static Item RegularGrapple { get; private set; }

        internal static List<Item_Object> Pair()
        {
            // Native Trinket.Activate calls GetClone on each entry separately.
            return Ensure() ? new List<Item_Object> { template, template } : new List<Item_Object>();
        }

        internal static void CompletePair(ENT_Player player, Inventory inventory, List<Item> incoming)
        {
            // The game keeps savewithdisk items. Count the incoming bag and the
            // items already loaded from pockets and pouches, once per instance.
            bool infused = Infusion.Active(player);
            int carried = 0;
            foreach (var item in incoming.Union(inventory.GetItems()))
            {
                if (item == null || item.hasBeenDestroyed || !Rules.IsOurs(item.prefabName)) continue;
                Infusion.SetVariant(item, infused);
                carried++;
            }
            if (carried >= 2 || template == null) return;

            // Use the same stored pose convention as the native replacement hammer.
            var facing = Quaternion.LookRotation(-player.transform.forward + Vector3.up * 0.5f);
            for (int i = carried; i < 2; i++)
            {
                var piton = template.itemData.GetClone();
                piton.bagPosition = new Vector3(i == 0 ? -0.25f : 0.25f, 0f, 1f);
                piton.bagRotation = facing * Quaternion.LookRotation(piton.upDirection);
                Infusion.SetVariant(piton, infused);
                incoming.Add(piton);
            }
        }

        internal static List<Perk> Perks() =>
            Ensure() ? new List<Perk> { binding } : new List<Perk>();

        private static Perk CreateBinding()
        {
            var perk = ScriptableObject.CreateInstance<Perk>();
            perk.name = perk.id = Rules.PerkId;
            perk.title = Rules.Title;
            perk.description = BindingText.Inventory;
            perk.flavorText = "";
            perk.icon = Plugin.Icon;
            perk.perkType = Perk.PerkType.binding;
            perk.spawnPool = Perk.PerkPool.never;
            perk.spawnSettings = new SpawnTable.SpawnSettings { spawnChance = 0f };
            perk.competitive = false;
            perk.canStack = false;
            perk.stackAmount = perk.stackMax = 1;
            perk.removeOnCleanse = false;
            // Both hand reach and grapple range read addReach. Let the saved perk
            // own one persistent modifier so other reach bonuses combine normally.
            perk.useBuff = true;
            perk.useBaseBuff = false;
            perk.buff = new BuffContainer
            {
                id = Rules.PerkId,
                loseOverTime = false,
                buffs = new List<BuffContainer.Buff>
                {
                    new BuffContainer.Buff { id = "addReach", maxAmount = Rules.ReachPenalty }
                }
            };
            perk.tags = new List<string>();
            perk.flags = new List<string>();
            perk.playerTag = new List<string>();
            perk.modules = new List<PerkModule>();
            perk.perkWhitelist = new List<string>();
            perk.perkBlacklist = new List<string>();
            perk.unlockProgressionID = "";
            Object.DontDestroyOnLoad(perk);
            return perk;
        }

        internal static bool Ensure()
        {
            if (template != null && binding != null) return true;
            var db = CL_AssetManager.baseDatabase;
            if (building || db == null || db.itemPrefabs == null || db.itemPrefabs.Count == 0) return false;
            building = true;
            GameObject root = null;
            Perk perk = null;
            WKAssetDatabase assets = null;
            try
            {
                var items = db.itemPrefabs.Where(o => o != null).Select(o => o.GetComponent<Item_Object>())
                    .Where(o => o != null && o.itemData != null).ToList();
                var candidates = items.Where(o => o.itemData.handItemAsset is HandItem_Shoot_Grapple)
                    .OrderByDescending(o => Score(o.itemData)).ToList();
                if (candidates.Count == 0)
                    throw new InvalidOperationException("Missing Grapple Piton.");
                var source = candidates[0];
                RegularGrapple = source.itemData;
                var gun = (HandItem_Shoot_Grapple)source.itemData.handItemAsset;
                if (gun.projectile == null || gun.projectile.GetComponent<Projectile_Grapple>() == null ||
                    gun.projectile.GetComponent<CL_Handhold>() == null)
                    throw new InvalidOperationException("Missing grapple handhold.");
                autoSettings = FindAutoSettings(items);
                RechargeFeedback.Prepare(db, items);

                // Instantiate under an inactive parent so the template never runs pickup or physics.
                // Use an independent item ID to survive native save, pouch and drop round-trips.
                root = new GameObject("Grapple Bound templates");
                root.SetActive(false);
                Object.DontDestroyOnLoad(root);
                var bound = Object.Instantiate(source, root.transform, false);
                bound.gameObject.name = Rules.ItemId;
                var data = bound.itemData;
                if (ReferenceEquals(data, source.itemData) || data == null)
                    throw new InvalidOperationException("Invalid piton clone.");
                data.prefabName = Rules.ItemId;
                Infusion.SetVariant(data, false);
                data.itemAsset = bound;
                data.allowCosmetics = false;
                data.used = false;
                data.executionModules = new List<ItemExecutionModule>(data.executionModules) { new RechargeFeedback() };
                data.itemTags = data.itemTags == null ? new List<string>() : new List<string>(data.itemTags);
                if (!data.itemTags.Contains("savewithdisk")) data.itemTags.Add("savewithdisk");
                // Auto Piton checks the return template's object and item tags before cloning it.
                if (!data.itemTags.Contains("artifact")) data.itemTags.Add("artifact");
                var tags = bound.GetTagger();
                tags?.AddTag("Artifact");
                data.normalSprite = Plugin.ItemIcon;
                var entity = bound.GetComponent<GameEntity>();
                if (entity != null)
                {
                    entity.entityPrefabID = Rules.ItemId;
                    // The starter has already been specialized. Exclude it from further
                    // random item swaps, both at trinket activation and on a later drop.
                    tags?.AddTag("Replaced");
                }
                bound.gameObject.SetActive(true);
                perk = CreateBinding();
                assets = ScriptableObject.CreateInstance<WKAssetDatabase>();
                assets.id = Plugin.Guid;
                assets.itemPrefabs.Add(bound.gameObject);
                assets.perkAssets.Add(perk);
                assets.perkAssets.Add(Infusion.Create(db));
                assets.spriteAssets.Add(Plugin.InfusionIcon);
                assets.spriteAssets.Add(Plugin.InfusionCard);
                assets.spriteAssets.Add(Plugin.Icon);
                assets.spriteAssets.Add(Plugin.ItemIcon);
                Object.DontDestroyOnLoad(assets);
                CL_AssetManager.AddNewDatabase(Plugin.Guid, assets);
                template = bound;
                binding = perk;
                return true;
            }
            catch (Exception ex)
            {
                if (root != null) Object.Destroy(root);
                if (perk != null) Object.Destroy(perk);
                if (assets != null) Object.Destroy(assets);
                if (!reported) Plugin.Log.LogError("Grapple Bound registration failed. " + ex.Message);
                reported = true;
                return false;
            }
            finally { building = false; }
        }

        private static int Score(Item data)
        {
            string id = (data.prefabName ?? "").Replace("_", "").ToLowerInvariant();
            if (id == "itemgrapplepiton" || id == "itempitongrapple") return 3;
            if (string.Equals(data.itemName, "Grapple Piton", StringComparison.OrdinalIgnoreCase)) return 2;
            return id.Contains("piton") ? 1 : 0;
        }

        private static (Grant, Grant, float?) FindAutoSettings(List<Item_Object> items)
        {
            var auto = items.FirstOrDefault(o => IsAuto(o));
            var piton = auto?.itemData.handItemAsset as HandItem_Piton;
            var hold = piton?.pitonWorldObject?.GetComponent<CL_Handhold>();
            var pull = FindGrant(hold?.modules, false);
            if (pull == null)
            {
                // Some placement controllers reference the wall through an animation event.
                foreach (var candidate in Resources.FindObjectsOfTypeAll<CL_Handhold>())
                {
                    pull = FindGrant(candidate.modules, true);
                    if (pull == null) continue;
                    hold = candidate;
                    break;
                }
            }

            // A perk modifier can override jump strain, supply a different return
            // grant, or do both. The ordinary pull keeps the original grant.
            var enthusiast = hold?.modules?.OfType<HandholdModule_PerkModifier>()
                .FirstOrDefault(m => m.enabled && m.perkId == Infusion.Enthusiast);
            var jump = FindGrant(enthusiast?.submodules, false) ?? pull;
            return (pull, jump, enthusiast?.jumpStrainMult ?? hold?.jumpStrainMult);
        }

        internal static void ChargeRecovery(ENT_Player.Hand hand, bool byJump)
        {
            // ENT_Player.Jump reads this after OnPlayerJump and applies grip buffs
            // and the two-hand discount itself. Only the fixed fee is charged here.
            if (byJump && autoSettings.jumpStrain is float strain && hand.handhold != null)
                hand.handhold.jumpStrainMult = strain;
            var grant = byJump ? autoSettings.jump : autoSettings.pull;
            if (grant?.staminaDrain > 0f) hand.AddGripStrength(-grant.staminaDrain);
        }

        private static bool IsAuto(Item_Object item) => item != null &&
            (string.Equals(item.itemData?.prefabName, "Item_AutoPiton", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(item.itemData?.itemName, "Auto Piton", StringComparison.OrdinalIgnoreCase));

        private static Grant FindGrant(List<HandholdModule> modules, bool verifyItem)
        {
            if (modules == null) return null;
            foreach (var m in modules)
            {
                if (m is Grant g && g.releaseCondition == Grant.ReleaseCondition.OnJump &&
                    (!verifyItem || IsAuto(g.itemAsset))) return g;
                if (m is HandholdModule_PerkModifier perk)
                {
                    var nested = FindGrant(perk.submodules, verifyItem);
                    if (nested != null) return nested;
                }
            }
            return null;
        }

        internal static Flight.ReturnModule MakeReturn()
        {
            // Grip attaches this once the tether is spent. Jump drops the hand even
            // when an Auto Piton's time or stamina check would refuse the item.
            var g = new Flight.ReturnModule {
                id = Rules.Binding, enabled = true, releaseCondition = Grant.ReleaseCondition.OnJump,
                itemAsset = template, onlyOneHand = true, destroyOnRelease = true,
                minimumStamina = -1f
            };
            if (autoSettings.pull != null)
                g.resetHandImmediatlyOnGive = autoSettings.pull.resetHandImmediatlyOnGive;
            return g;
        }
    }
}
