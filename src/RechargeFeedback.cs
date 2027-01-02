using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace GrappleBound
{
    [System.Serializable]
    internal sealed class RechargeFeedback : ItemExecutionModule
    {
        private static AudioClip click;
        private static float clickVolume, clickPitch;
        private static UT_AudioClipHandler.AudioSet warp;
        private static PerkModule_PlayerStates overwhelm;

        private const string OnlineKey = "mksPitonOnline", ChargeKey = "mksDeltaReady";
        [System.NonSerialized] private Item owner;
        internal float OnlineAt { get; private set; }
        internal float ReadyAt { get; private set; }

        internal static RechargeFeedback For(Item item) =>
            item.executionModules.Find(m => m is RechargeFeedback) as RechargeFeedback;

        public override ItemExecutionModule GetCopy() => new RechargeFeedback();

        public override void Initialize(Item item)
        {
            base.Initialize(item);
            owner = item;
            OnlineAt = ReadDeadline(OnlineKey);
            ReadyAt = ReadDeadline(ChargeKey);
        }

        private float ReadDeadline(string key)
        {
            if (!float.TryParse(owner.GetFirstDataStringByType(key).ToString(), NumberStyles.Float,
                CultureInfo.InvariantCulture, out float deadline) || deadline <= 0f) return 0f;
            if (deadline > CL_GameManager.gMan.GetGameTime()) return deadline;
            owner.SetFirstDataStringsofType(key, "0");
            return 0f;
        }

        // Retrieving a piton can overlap the last second of its BlinkShot recharge.
        internal void SetDeadlines(float onlineAt, float readyAt)
        {
            if (OnlineAt != onlineAt)
            {
                OnlineAt = onlineAt;
                owner.SetFirstDataStringsofType(OnlineKey, onlineAt.ToString("R", CultureInfo.InvariantCulture));
            }
            if (ReadyAt == readyAt) return;
            ReadyAt = readyAt;
            owner.SetFirstDataStringsofType(ChargeKey, readyAt.ToString("R", CultureInfo.InvariantCulture));
        }

        public override void Execute()
        {
            if (OnlineAt == 0f && ReadyAt == 0f) return;
            var game = CL_GameManager.gMan;
            if (game == null || game.isPaused) return;
            float now = game.GetGameTime();
            bool online = OnlineAt > 0f && now >= OnlineAt;
            bool ready = ReadyAt > 0f && now >= ReadyAt;
            if (!online && !ready) return;
            SetDeadlines(online ? 0f : OnlineAt, ready ? 0f : ReadyAt);

            var player = ENT_Player.playerObject;
            if (player == null || player.dead || game.IsReviving()) return;
            var gun = owner.GetHandItem() as HandItem_Shoot_Grapple;
            bool held = gun != null && ReferenceEquals(gun.hand.inventoryHand.currentItem, owner);
            var tip = held ? gun.tetherPosition ?? gun.transform : player.transform;
            if (online && held && click != null) AudioManager.PlaySound(click, tip, clickVolume, clickPitch);
            if (ready && Infusion.Active(player)) ReadySound(tip);
        }

        internal static void Prepare(WKAssetDatabase db, List<Item_Object> items)
        {
            // StartShoot plays item:noAmmo before setting the throw trigger.
            // Read the prefab's clip directly, without initializing its audio handler.
            click = null;
            foreach (var item in items)
            {
                if (!(item.itemData.handItemAsset is HandItem_Shoot gun) || !gun.useAmmo ||
                    !gun.throwWhenEmpty || gun.fireMode != HandItem_Shoot.FireMode.FullAuto) continue;

                var empty = gun.clipHandler?.groups?.FirstOrDefault(g => g.name == "item")?
                    .audioSets?.FirstOrDefault(s => s.name == "noAmmo");
                click = empty?.clips?.FirstOrDefault(c => c != null);
                if (click == null) continue;
                clickVolume = Mathf.Min(.25f, empty.maxVolume * .5f);
                clickPitch = (empty.minPitch + empty.maxPitch) * .5f;
                break;
            }

            var eye = items.Select(i => i.itemData.handItemAsset).OfType<HandItem_BlinkEye>().FirstOrDefault();
            warp = eye?.GetComponent<UT_AudioClipHandler>()?.groups?.FirstOrDefault(g => g.name == "eye")?
                .audioSets?.FirstOrDefault(s => s.name == "warp");

            overwhelm = db.perkAssets.FirstOrDefault(p => p != null && p.id == "Perk_Rho_Blessing_Overwhelm")?
                .modules?.OfType<PerkModule_PlayerStates>().FirstOrDefault(m => m.buffMaxSound != null);
        }

        internal static void Blink(Transform player)
        {
            if (warp?.clips?.Count > 0)
                AudioManager.PlaySound(warp.GetClip(), player, Random.Range(warp.minVolume, warp.maxVolume) * .85f,
                    warp.GetPitch(), warp.spatialBlend, reverbMix: warp.reverbZoneMix,
                    mixerGroup: warp.useCustomMixerGroup ? warp.customMixerGroup : null);
            ReadySound(player, .45f);
        }

        internal static void ReadySound(Transform tip, float volume = .75f)
        {
            if (overwhelm?.buffMaxSound != null)
                AudioManager.PlaySound(overwhelm.buffMaxSound, tip, overwhelm.buffMaxSoundVolume * volume);
        }
    }
}
