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
        private static Grant autoSettings;
        private static bool building;
        private static bool reported;

        internal static Perk BindingPerk => Ensure() ? binding : null;

        // The launcher's item ID is sufficient. An ordinary grapple should never inherit
        // special behavior merely because its owner selected this binding.
        internal static bool Special(HandItem_Shoot_Grapple launcher)
            => Rules.IsOurs(launcher.item?.prefabName);

        internal static List<Item_Object> Pair()
        {
            // Native Trinket.Activate calls GetClone on each entry separately.
            return Ensure() ? new List<Item_Object> { template, template } : new List<Item_Object>();
        }

        internal static void RestorePair()
        {
            Flight.EndPreviousLife();
            var inventory = Inventory.instance;
            if (inventory == null || !Ensure())
            {
                Plugin.Log.LogError("Cannot restore the pair. Missing inventory or Bound Grapple Piton template.");
                return;
            }
            try
            {
                // GetItems includes hands, bag, pockets and extra pouches. An item
                // can appear through more than one path, so count distinct copies.
                var retained = new HashSet<Item>();
                foreach (var item in inventory.GetItems())
                    if (item != null && !item.hasBeenDestroyed && Rules.IsOurs(item.prefabName))
                        retained.Add(item);
                int missing = Math.Max(0, 2 - retained.Count);
                for (int i = 0; i < missing; i++)
                    inventory.AddItemToInventoryCenter(template.itemData.GetClone());
            }
            catch (Exception e)
            {
                // Inventory errors must not abort the game's level reload.
                Plugin.Log.LogError("Could not finish restoring the Bound Grapple Pitons. " + e);
            }
        }

        internal static List<Perk> Perks() =>
            Ensure() ? new List<Perk> { binding } : new List<Perk>();

        private static Perk CreateBinding(WKAssetDatabase db)
        {
            var perk = ScriptableObject.CreateInstance<Perk>();
            perk.name = perk.id = Rules.PerkId;
            perk.title = Rules.Title;
            perk.description = BindingText.Inventory(db);
            perk.flavorText = "";
            perk.icon = Plugin.Icon;
            perk.perkType = Perk.PerkType.binding;
            perk.spawnPool = Perk.PerkPool.never;
            perk.spawnSettings = new SpawnTable.SpawnSettings { spawnChance = 0f };
            perk.competitive = false;
            perk.canStack = false;
            perk.stackAmount = perk.stackMax = 1;
            perk.removeOnCleanse = false;
            // Stat hooks read ownership directly. A second native buff would stack.
            perk.useBuff = perk.useBaseBuff = false;
            perk.buff = new BuffContainer { buffs = new List<BuffContainer.Buff>() };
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
                    throw new InvalidOperationException("No grapple piton controller in the base item database.");
                var source = candidates[0];
                var gun = (HandItem_Shoot_Grapple)source.itemData.handItemAsset;
                if (gun.projectile == null || gun.projectile.GetComponent<Projectile_Grapple>() == null ||
                    gun.projectile.GetComponent<CL_Handhold>() == null)
                    throw new InvalidOperationException("The grapple projectile no longer exposes a handhold.");
                autoSettings = FindAutoSettings(items);

                // Instantiate under an inactive parent so the template never runs pickup or physics.
                // Use an independent item ID to survive native save, pouch and drop round-trips.
                root = new GameObject("Grapple Bound templates");
                root.SetActive(false);
                Object.DontDestroyOnLoad(root);
                var bound = Object.Instantiate(source, root.transform, false);
                bound.gameObject.name = Rules.ItemId;
                var data = bound.itemData;
                if (ReferenceEquals(data, source.itemData) || data == null)
                    throw new InvalidOperationException("Cannot isolate the bound item from the vanilla prefab.");
                data.prefabName = Rules.ItemId;
                data.itemName = Rules.ItemName;
                data.itemAsset = bound;
                data.allowCosmetics = false;
                data.used = false;
                data.itemTags = data.itemTags == null ? new List<string>() : new List<string>(data.itemTags);
                if (!data.itemTags.Contains("savewithdisk")) data.itemTags.Add("savewithdisk");
                data.normalSprite = Plugin.ItemIcon;
                var entity = bound.GetComponent<GameEntity>();
                if (entity != null)
                {
                    entity.entityPrefabID = Rules.ItemId;
                    // The starter has already been specialized. Exclude it from further
                    // random item swaps, both at trinket activation and on a later drop.
                    var tags = bound.GetComponent<ObjectTagger>();
                    if (tags != null) tags.AddTag("Replaced");
                }
                bound.gameObject.SetActive(true);
                perk = CreateBinding(db);
                assets = ScriptableObject.CreateInstance<WKAssetDatabase>();
                assets.id = Plugin.Guid;
                assets.itemPrefabs.Add(bound.gameObject);
                assets.perkAssets.Add(perk);
                assets.spriteAssets.Add(Plugin.Icon);
                assets.spriteAssets.Add(Plugin.ItemIcon);
                Object.DontDestroyOnLoad(assets);
                CL_AssetManager.AddNewDatabase(Plugin.Guid, assets);
                template = bound;
                binding = perk;
                if (autoSettings == null)
                    Plugin.Log.LogWarning("Auto Piton timing unavailable. Using the game's default on-jump grant settings.");
                return true;
            }
            catch (Exception ex)
            {
                if (root != null) Object.Destroy(root);
                if (perk != null) Object.Destroy(perk);
                if (assets != null) Object.Destroy(assets);
                if (!reported) Plugin.Log.LogError("Cannot prepare the starter pair. " + ex);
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

        private static Grant FindAutoSettings(List<Item_Object> items)
        {
            var auto = items.FirstOrDefault(o => IsAuto(o));
            if (auto != null && auto.itemData.handItemAsset is HandItem_Piton piton && piton.pitonWorldObject != null)
            {
                var settings = FindGrant(piton.pitonWorldObject.GetComponent<CL_Handhold>()?.modules, false);
                if (settings != null) return settings;
            }
            // A placement controller can reference the wall prefab through an animation event.
            foreach (var hold in Resources.FindObjectsOfTypeAll<CL_Handhold>())
            {
                var settings = FindGrant(hold.modules, true);
                if (settings != null) return settings;
            }
            return null;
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
            // A new native module per anchor gives it independent one-use and destruction state.
            var g = new Flight.ReturnModule {
                id = Rules.Binding, enabled = true, releaseCondition = Grant.ReleaseCondition.OnJump,
                itemAsset = template, onlyOneHand = true, destroyOnRelease = true
            };
            if (autoSettings != null)
            {
                g.minimumTime = autoSettings.minimumTime;
                g.minimumStamina = autoSettings.minimumStamina;
                g.staminaDrain = autoSettings.staminaDrain;
                g.resetHandImmediatlyOnGive = autoSettings.resetHandImmediatlyOnGive;
            }
            return g;
        }
    }
}
