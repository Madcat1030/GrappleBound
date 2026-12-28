using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GrappleBound
{
    // One camera-facing sprite per bound projectile. Inventory items, the held
    // launcher and the moving cable never receive a sprite or a material change.
    internal sealed class TipGlow : MonoBehaviour
    {
        private static Sprite bloom;
        private static Material unlit;
        private static bool warned;
        private SpriteRenderer halo;
        private Projectile_Grapple shot;
        private CL_Handhold anchor;
        private Flight.ReturnModule grant;

        internal static void Attach(Projectile_Grapple shot, CL_Handhold anchor, Flight.ReturnModule grant)
        {
            try
            {
                if (anchor == null || shot.GetComponent<TipGlow>() != null) return;
                PrepareBloom();
                var light = shot.gameObject.AddComponent<TipGlow>();
                light.shot = shot;
                light.anchor = anchor;
                light.grant = grant;
                var child = new GameObject("Bound piton tip glow");
                child.transform.SetParent(shot.transform, false);
                child.layer = shot.gameObject.layer;
                var sprite = light.halo = child.AddComponent<SpriteRenderer>();
                sprite.enabled = false;
                sprite.sprite = bloom;
                if (unlit != null) sprite.sharedMaterial = unlit;
                sprite.shadowCastingMode = ShadowCastingMode.Off;
                sprite.receiveShadows = false;
                sprite.sortingOrder = -1;
                light.LateUpdate();
            }
            catch (Exception e)
            {
                // A visual failure must never interrupt a launched shot or retrieval.
                if (!warned) Plugin.Log.LogWarning("Bound piton tip glow unavailable. " + e.Message);
                warned = true;
            }
        }

        private static void PrepareBloom()
        {
            if (bloom != null) return;
            const int n = 96;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) {
                name = "Grapple Bound falloff", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (2f * x + 1f - n) / n, v = (2f * y + 1f - n) / n;
                pixels[y * n + x] = new Color32(38, 246, 255, TipRules.GlowAlpha(u*u + v*v));
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            bloom = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n, 0, SpriteMeshType.FullRect);
            var shader = Shader.Find("Sprites/Default");
            if (shader != null && shader.isSupported)
            {
                unlit = new Material(shader) { name = "Grapple Bound cyan tip" };
                Object.DontDestroyOnLoad(unlit);
            }
            Object.DontDestroyOnLoad(bloom);
            Object.DontDestroyOnLoad(tex);
        }

        private void LateUpdate()
        {
            if (halo == null) return;
            bool visible = TipRules.Visible(shot, anchor, grant);
            halo.enabled = visible;
            if (!visible)
            {
                if (!grant.Available || shot == null || anchor == null) enabled = false;
                return;
            }

            // The projectile root is the impact point. The tether stretches to
            // the launcher, and the handle slides along it after release.
            var t = halo.transform;
            var cam = Camera.main;
            var tip = shot.transform.position;
            t.rotation = cam != null ? cam.transform.rotation : transform.rotation;
            // Move slightly towards the eye on impact to avoid wall clipping.
            t.position = cam != null && shot.HasHitSurface()
                ? tip + (cam.transform.position - tip).normalized * .045f : tip;
            const float width = .42f;
            float sx = transform.TransformVector(t.localRotation * Vector3.right).magnitude;
            float sy = transform.TransformVector(t.localRotation * Vector3.up).magnitude;
            t.localScale = new Vector3(width / Mathf.Max(.0001f, sx), width / Mathf.Max(.0001f, sy), 1f);
            float pulse = .94f + .06f * Mathf.Sin(Time.unscaledTime * 3f);
            halo.color = new Color(1f, 1f, 1f, pulse * .87f);
        }
    }
}
