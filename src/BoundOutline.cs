using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GrappleBound
{
    // Inventory and dropped items share the same Item_Object. Keep all changes
    // local to that object. Never change a shared game material, hand, or tether.
    internal sealed class BoundOutline : MonoBehaviour
    {
        private static readonly Color Cyan = new Color(.07f, .67f, .73f, .72f);
        private static readonly List<Material> references = new List<Material>();
        private static readonly HashSet<string> reported = new HashSet<string>();
        private static Material spritePass, meshPass, hull, silhouette;
        private static bool scanned;
        private SpriteRenderer pending;
        private readonly List<(Renderer source, Renderer edge)> edges = new List<(Renderer, Renderer)>();

        internal static void Apply(Item_Object item)
        {
            if (item == null || item.GetComponent<BoundOutline>() != null) return;
            try
            {
                FindReferences();
                item.gameObject.AddComponent<BoundOutline>().Configure();
            }
            catch (Exception e)
            {
                if (reported.Add("error")) Plugin.Log.LogWarning("Piton outline unavailable. " + e);
            }
        }

        private static void FindReferences()
        {
            var db = CL_AssetManager.baseDatabase;
            if (scanned || db == null || db.itemPrefabs == null) return;
            var matches = db.itemPrefabs.Where(go => go != null).Select(go => go.GetComponent<Item_Object>())
                .Where(obj => obj != null && obj.itemData != null)
                .Select(obj => (obj, rank: OutlineRules.Rank(obj.itemData.handItemAsset is HandItem_Scissors,
                    obj.itemData.prefabName, obj.itemData.itemName)))
                .Where(x => x.rank > 0).OrderByDescending(x => x.rank);
            foreach (var entry in matches)
            {
                var item = entry.obj;
                foreach (var fx in item.GetComponentsInChildren<FX_SpriteOutline>(true))
                    if (spritePass == null && fx.enabled && fx.outlineMaterial != null)
                        spritePass = fx.outlineMaterial;
                foreach (var r in item.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r is MeshRenderer) && !(r is SpriteRenderer)) continue;
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i];
                        if (m == null || m.shader == null) continue;
                        // Only reuse a dedicated outline pass. Never assign the
                        // Scissors or P-Beans surface, texture, or mesh to the piton.
                        if (r is MeshRenderer && meshPass == null &&
                            (i > 0 || r.name.IndexOf("outline",StringComparison.OrdinalIgnoreCase) >= 0) &&
                            m.shader.name.IndexOf("outline",StringComparison.OrdinalIgnoreCase) >= 0)
                            meshPass = m;
                        else if (i == 0 && !references.Contains(m))
                            references.Add(m);
                    }
                }
            }
            scanned = db.itemPrefabs.Count > 0;
        }

        private void Configure()
        {
            // One treatment per item. Prefer a native outline already on the
            // prefab, then the main visible body. Ignore details, scanner copies
            // and children created by the outline itself.
            int scanner = LayerMask.NameToLayer("Scanner");
            var bodies = GetComponentsInChildren<Renderer>(true)
                .Where(r => r != null && r.gameObject.layer != scanner && r.sharedMaterial != null &&
                    !r.name.EndsWith(":OUTLINE", StringComparison.OrdinalIgnoreCase) &&
                    ((r is SpriteRenderer sr && sr.sprite != null) ||
                     (r is MeshRenderer && r.GetComponent<MeshFilter>()?.sharedMesh != null)))
                .OrderByDescending(r => r.enabled && r.gameObject.activeInHierarchy)
                .ThenByDescending(r => r.bounds.size.sqrMagnitude).ToList();
            var existing = GetComponentsInChildren<FX_SpriteOutline>(true);
            foreach (var r in bodies)
            {
                if (r is SpriteRenderer sr && (sr.transform.Find(sr.name + ":OUTLINE") != null ||
                    existing.Any(f => f.enabled && f.renderers != null && f.renderers.Contains(sr))))
                {
                    pending = sr;
                    return;
                }
                if (!(r is MeshRenderer)) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || m.shader == null ||
                        (i == 0 && r.name.IndexOf("outline", StringComparison.OrdinalIgnoreCase) < 0) ||
                        m.shader.name.IndexOf("outline", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    TintPass(r, i);
                    enabled = false;
                    return;
                }
            }

            var body = bodies.FirstOrDefault();
            if (body is SpriteRenderer sprite)
            {
                if (spritePass != null)
                {
                    var fx = gameObject.AddComponent<FX_SpriteOutline>();
                    fx.outlineMaterial = spritePass;
                    fx.renderers = new List<SpriteRenderer> { sprite };
                    pending = sprite;
                }
                else if (!TryMaterialEdge(sprite)) SpriteEdge(sprite);
            }
            else if (body is MeshRenderer mesh)
            {
                if (meshPass != null || !TryMaterialEdge(mesh)) MeshEdge(mesh);
            }
            if (edges.Count == 0 && pending == null) enabled = false;
        }

        private static void Report(string method)
        {
            if (reported.Add(method)) Plugin.Log.LogWarning("Bound piton outline | " + method);
        }

        // Some item shaders implement their edge inside the base pass. Read only
        // edge-related controls from a matching shader. All assignments are local.
        private static bool TryMaterialEdge(Renderer renderer)
        {
            var target = renderer.sharedMaterial;
            var shader = target.shader;
            if (shader == null) return false;
            foreach (var source in references)
            {
                if (source == null || source == target || source.shader != shader) continue;
                foreach (var family in new[] { OutlineRules.Family.Outline, OutlineRules.Family.Edge,
                    OutlineRules.Family.Rim, OutlineRules.Family.Fresnel })
                {
                    var block = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(block);
                    bool color = false, active = false, changed = false;
                    for (int i = 0; i < shader.GetPropertyCount(); i++)
                    {
                        string key = shader.GetPropertyName(i);
                        if (OutlineRules.Group(key) != family) continue;
                        var kind = shader.GetPropertyType(i);
                        if (kind == ShaderPropertyType.Color)
                        {
                            var c = source.GetColor(key);
                            if (c.a <= 0) continue;
                            block.SetColor(key, new Color(Cyan.r, Cyan.g, Cyan.b, Mathf.Clamp01(c.a) * Cyan.a));
                            color = true;
                            changed |= c != target.GetColor(key);
                        }
                        else if (kind == ShaderPropertyType.Range || kind == ShaderPropertyType.Float)
                        {
                            float value = source.GetFloat(key);
                            block.SetFloat(key, value);
                            active |= value > 0f;
                            changed |= !Mathf.Approximately(value, target.GetFloat(key));
                        }
                    }
                    if (!color || !active || !changed) continue;
                    renderer.SetPropertyBlock(block);
                    return true;
                }
            }
            // Some game materials expose a highlight directly on the base shader.
            // Use it only when the named artifact has a stronger effect on that
            // same shader. Nothing here creates a light or adds a radial overlay.
            if (!target.HasProperty("_Shimmer") || !target.HasProperty("_ShimmerColor")) return false;
            foreach (var source in references)
            {
                if (source == null || source.shader != shader ||
                    !OutlineRules.DistinctHighlight(source.GetFloat("_Shimmer"), target.GetFloat("_Shimmer"))) continue;
                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                block.SetFloat("_Shimmer", Mathf.Lerp(target.GetFloat("_Shimmer"), source.GetFloat("_Shimmer"),
                    OutlineRules.HighlightStrength));
                foreach (string key in new[] {"_ShimmerOver", "_ShimmerSpeed",
                    "_ShimmerOffset", "_ShimmerFrequency", "_ShimmerTextureMix"})
                    if (source.HasProperty(key)) block.SetFloat(key, source.GetFloat(key));
                block.SetColor("_ShimmerColor", Cyan);
                renderer.SetPropertyBlock(block);
                return true;
            }
            return false;
        }

        private static void TintPass(Renderer edge, int index = -1)
        {
            var mat = index < 0 ? edge.sharedMaterial : edge.sharedMaterials[index];
            if (mat == null || mat.shader == null) return;
            var block = new MaterialPropertyBlock();
            if (index < 0) edge.GetPropertyBlock(block);
            else edge.GetPropertyBlock(block, index);
            for (int i = 0; i < mat.shader.GetPropertyCount(); i++)
            {
                if (mat.shader.GetPropertyType(i) != ShaderPropertyType.Color) continue;
                string key = mat.shader.GetPropertyName(i);
                if (key == "_Color" || key == "_BaseColor" || OutlineRules.EdgeColor(key))
                    block.SetColor(key, Cyan);
            }
            if (index < 0) edge.SetPropertyBlock(block);
            else edge.SetPropertyBlock(block, index);
        }

        // The game generates the FX_SpriteOutline children in Start. Wait until
        // they exist to tint them, leaving the source sprite and its texture intact.
        private void LateUpdate()
        {
            if (pending != null)
            {
                // A delayed native Start must never leave a fallback underneath
                // the eventual outline. Wait for that one child to appear.
                var child = pending.transform.Find(pending.name + ":OUTLINE");
                var edge = child == null ? null : child.GetComponent<SpriteRenderer>();
                if (edge == null) return;
                TintPass(edge);
                pending = null;
            }
            if (edges.Count == 0) { enabled = false; return; }
            foreach (var pair in edges)
            {
                if (pair.edge == null) continue;
                pair.edge.enabled = pair.source != null && pair.source.enabled;
                if (pair.source == null) continue;
                pair.edge.gameObject.layer = pair.source.gameObject.layer;
                if (pair.edge is SpriteRenderer copy && pair.source is SpriteRenderer sr)
                {
                    copy.sprite = sr.sprite;
                    copy.flipX = sr.flipX;
                    copy.flipY = sr.flipY;
                    copy.sortingLayerID = sr.sortingLayerID;
                    copy.sortingOrder = sr.sortingOrder - 1;
                }
            }
        }

        private static GameObject Child(Renderer parent)
        {
            var go = new GameObject("Bound piton edge");
            go.transform.SetParent(parent.transform, false);
            go.layer = parent.gameObject.layer;
            return go;
        }

        // For a mesh without an artifact pass, draw only the back faces of a
        // slightly larger shell behind the original depth-tested geometry.
        private void MeshEdge(MeshRenderer r)
        {
            var filter = r.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return;
            if (meshPass == null && hull == null)
            {
                var shader = Shader.Find("Hidden/Internal-Colored");
                if (shader == null || !shader.isSupported) { Report("mesh outline shader unavailable"); return; }
                hull = new Material(shader) {name = "Bound piton silhouette", renderQueue = (int)RenderQueue.Transparent};
                if (!hull.HasProperty("_Cull"))
                {
                    Object.Destroy(hull);
                    hull = null;
                    Report("outline skipped because this shader cannot cull its front faces");
                    return;
                }
                hull.SetInt("_Cull", (int)CullMode.Front);
                hull.SetInt("_ZTest", (int)CompareFunction.LessEqual);
                hull.SetInt("_ZWrite", 0);
                hull.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                hull.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                hull.SetColor("_Color", Cyan);
                Object.DontDestroyOnLoad(hull);
            }
            var obj = Child(r);
            var mesh = filter.sharedMesh;
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var edge = obj.AddComponent<MeshRenderer>();
            edge.enabled = r.enabled;
            edge.shadowCastingMode = ShadowCastingMode.Off;
            edge.receiveShadows = false;
            var pass = meshPass != null ? meshPass : hull;
            edge.sharedMaterials = Enumerable.Repeat(pass, Math.Max(1,mesh.subMeshCount)).ToArray();
            if (meshPass != null) TintPass(edge);
            else
            {
                const float expand = OutlineRules.ShellExpansion;
                obj.transform.localScale = Vector3.one * (1f + expand);
                obj.transform.localPosition = mesh.bounds.center * -expand;
            }
            edges.Add((r,edge));
        }

        // Flat item sprites without a native outline use a soft sub-texel border.
        // Offset silhouettes stay behind the item and follow its flips and layer.
        private void SpriteEdge(SpriteRenderer sr)
        {
            if (silhouette == null)
            {
                var shader = Shader.Find("GUI/Text Shader");
                if (shader != null && shader.isSupported)
                {
                    silhouette = new Material(shader) { name = "Bound piton sprite edge" };
                    Object.DontDestroyOnLoad(silhouette);
                }
            }
            float unit = OutlineRules.SpriteOffset / Mathf.Max(1f, sr.sprite.pixelsPerUnit);
            for (int i = 0; i < 4; i++)
            {
                var obj = Child(sr);
                float angle = Mathf.PI * .5f * i;
                obj.transform.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * unit;
                var edge = obj.AddComponent<SpriteRenderer>();
                if (silhouette != null) edge.sharedMaterial = silhouette;
                edge.enabled = sr.enabled;
                // Four samples form a single contour. Cap their combined
                // opacity even where the silhouettes overlap.
                edge.color = new Color(Cyan.r, Cyan.g, Cyan.b, .24f);
                edge.sprite = sr.sprite;
                edge.sortingLayerID = sr.sortingLayerID;
                edge.sortingOrder = sr.sortingOrder - 1;
                edges.Add((sr,edge));
            }
        }
    }
}
