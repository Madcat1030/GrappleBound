using System;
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
        internal const string Version = "0.1.0";
        internal static ManualLogSource Log;
        internal static Sprite Icon, ItemIcon;
        private Harmony harmony;

        private void Awake()
        {
            Log = Logger;
            harmony = new Harmony(Guid);
            try
            {
                Icon = LoadIcon();
                harmony.PatchAll(typeof(Plugin).Assembly);
                Run.Register();
                Log.LogInfo("Registered Grapple Bound " + Version + ".");
            }
            catch (Exception e)
            {
                harmony.UnpatchSelf();
                Log.LogError("Initialization failed. Grapple Bound patches removed. " + e);
                enabled = false;
            }
        }

        private static Sprite LoadIcon()
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            using (var stream = typeof(Plugin).Assembly.GetManifestResourceStream("GrappleBound.Binding.png"))
            using (var bytes = new MemoryStream())
            {
                if (stream == null) throw new InvalidDataException("Missing binding icon.");
                stream.CopyTo(bytes);
                if (!ImageConversion.LoadImage(texture, bytes.ToArray()))
                    throw new InvalidDataException("Cannot decode binding icon.");
            }
            // Keep the item artwork transparent. Only the picker and the
            // inventory perk share the framed binding sprite.
            ItemIcon = MakeSprite(texture, "GrappleBoundItem");
            var pixels = BindingFrame.Compose(texture.GetPixels32(), texture.width);
            var framed = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            framed.SetPixels32(pixels);
            framed.Apply(false, false);
            return MakeSprite(framed, "GrappleBoundIcon");
        }

        private static Sprite MakeSprite(Texture2D texture, string name)
        {
            texture.name = name;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .5f), texture.width * 4f, 0, SpriteMeshType.FullRect);
            sprite.name = texture.name;
            DontDestroyOnLoad(texture);
            DontDestroyOnLoad(sprite);
            return sprite;
        }

        private void OnDestroy() => harmony?.UnpatchSelf();
    }
}
