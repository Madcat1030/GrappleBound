using System.IO;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace GrappleBound
{
    [BepInPlugin(Guid, Rules.Title, Version)]
    [BepInDependency("com.cicismods.trinketandbindingframework", "2.2.6")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal const string Guid = "mks.whiteknuckle.grapplebound";
        internal const string Version = "0.1.23";
        internal static ManualLogSource Log;
        internal static Sprite Icon, ItemIcon, InfusionIcon, InfusionCard;
        private Harmony harmony;

        private void Awake()
        {
            Log = Logger;
            ItemIcon = LoadIcon("GrappleBound.Binding.png", "GrappleBoundItem");
            Icon = LoadIcon("GrappleBound.BindingFrame.png", "GrappleBoundIcon");
            // Match the 32-pixel perk sprites used by Bandolier.
            InfusionIcon = LoadIcon("GrappleBound.Infusion.png", "DeltaPitonInfusion", 100f);
            InfusionCard = LoadIcon("GrappleBound.InfusionCard.png", "DeltaPitonInfusionCard", 100f);
            harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Plugin).Assembly);
            Run.Register();
            Logger.LogInfo("GrappleBound loaded");
        }

        private static Sprite LoadIcon(string resource, string name, float pixelsPerUnit = 256f)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            using (var stream = typeof(Plugin).Assembly.GetManifestResourceStream(resource))
            using (var bytes = new MemoryStream())
            {
                stream.CopyTo(bytes);
                if (!ImageConversion.LoadImage(texture, bytes.ToArray(), true))
                    throw new InvalidDataException(resource);
            }
            texture.name = name;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .5f), pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = texture.name;
            DontDestroyOnLoad(texture);
            DontDestroyOnLoad(sprite);
            return sprite;
        }

        private void OnDestroy() => harmony?.UnpatchSelf();
    }
}
