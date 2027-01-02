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
        internal const string Version = "0.1.31";
        internal static ManualLogSource Log;
        internal static Sprite Icon, InfusionIcon, InfusionCard;
        private Harmony harmony;

        private void Awake()
        {
            Log = Logger;
            Icon = LoadIcon("GrappleBound.BindingFrame.png", "GrappleBoundIcon");
            InfusionIcon = LoadIcon("GrappleBound.Infusion.png", "DeltaPitonInfusion");
            InfusionCard = LoadIcon("GrappleBound.InfusionCard.png", "DeltaPitonInfusionCard");
            harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Plugin).Assembly);
            Run.Register();
            Logger.LogInfo("GrappleBound loaded");
        }

        private static Sprite LoadIcon(string resource, string name)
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
                new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = texture.name;
            DontDestroyOnLoad(texture);
            DontDestroyOnLoad(sprite);
            return sprite;
        }

        private void OnDestroy() => harmony?.UnpatchSelf();
    }
}
