using System.Linq;
using UnityEngine;

namespace GrappleBound
{
    internal static class BlinkFlash
    {
        private static FXManager.FXData flash;
        private static float duration;

        internal static void Prepare(WKAssetDatabase db)
        {
            // Partial Awakening uses the Blink Eye cast and supplies the teleport screen effect.
            var blink = db.perkAssets.Where(p => p != null && p.modules != null)
                .SelectMany(p => p.modules).OfType<PerkModule_HoldDrop_Teleport>()
                .FirstOrDefault(m => m.teleportFX != null && m.teleportFXDecay > 0f);
            flash = null;
            if (blink == null) return;

            // Copy once. The original warp, blur and fade belong to the game.
            flash = JsonUtility.FromJson<FXManager.FXData>(JsonUtility.ToJson(blink.teleportFX));
            flash.affectColor = true;
            flash.worldTint = Tint(Color.white);
            flash.brightCol = Tint(flash.brightCol);
            flash.minCol = Tint(flash.minCol);
            // The module subtracts decay per second. FlashFXData takes seconds.
            duration = 1f / blink.teleportFXDecay;
        }

        private static Color Tint(Color color)
        {
            float peak = color.maxColorComponent;
            return new Color(.16f * peak, peak, .9f * peak, color.a);
        }

        internal static void Play()
        {
            if (flash != null && FXManager.fxMan != null)
                FXManager.FlashFXData(flash, duration);
        }
    }
}
