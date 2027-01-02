using System.Collections.Generic;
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

        [System.NonSerialized] private Item owner;
        private float readyAt;
        private BlinkShot.Phase phase;

        public override ItemExecutionModule GetCopy() => new RechargeFeedback();

        public override void Initialize(Item item)
        {
            base.Initialize(item);
            owner = item;
            Schedule(BlinkShot.ReadCharge(item));
        }

        internal void Schedule(float deadline)
        {
            readyAt = deadline;
            phase = deadline > 0f ? BlinkShot.PhaseAt(deadline, CL_GameManager.gMan.GetGameTime())
                : BlinkShot.Phase.Ready;
        }

        // Inventory executes the same item in both the bag and the hands.
        public override void Execute()
        {
            if (phase == BlinkShot.Phase.Ready || owner == null) return;
            var game = CL_GameManager.gMan;
            if (game == null || game.isPaused) return;
            var next = BlinkShot.PhaseAt(readyAt, game.GetGameTime());
            if (next == phase) return;
            var previous = phase;
            phase = next;

            var player = ENT_Player.playerObject;
            if (next < previous || owner.hasBeenDestroyed || !Infusion.Active(player) ||
                player.dead || game.IsReviving()) return;
            bool ready = next == BlinkShot.Phase.Ready;
            if (owner.InBag()) Play(player.transform, ready);
            else if (owner.GetHandItem() is HandItem_Shoot_Grapple gun && gun != null &&
                     ReferenceEquals(gun.hand.inventoryHand.currentItem, owner))
                Play(gun.tetherPosition ?? gun.transform, ready);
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

        internal static void Play(Transform tip, bool ready)
        {
            if (!ready)
            {
                if (click != null) AudioManager.PlaySound(click, tip, clickVolume, clickPitch);
                return;
            }
            ReadySound(tip);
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
