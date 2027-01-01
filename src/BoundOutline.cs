using System;
using System.Linq;
using UnityEngine;

namespace GrappleBound
{
    internal static class BoundOutline
    {
        private static readonly Color Cyan = new Color(.07f, .67f, .73f, .72f);

        // Use only the piton's existing outline. Keep the base and shared materials intact.
        internal static void Apply(Item_Object item)
        {
            int scanner = LayerMask.NameToLayer("Scanner");
            var meshes = item.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.gameObject.layer != scanner && r.GetComponent<MeshFilter>()?.sharedMesh != null)
                .OrderByDescending(r => r.enabled && r.gameObject.activeInHierarchy)
                .ThenByDescending(r => r.bounds.size.sqrMagnitude);
            foreach (var mesh in meshes)
            {
                var slots = mesh.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var material = slots[i];
                    if (material == null || material.shader == null ||
                        (i == 0 && mesh.name.IndexOf("outline", StringComparison.OrdinalIgnoreCase) < 0) ||
                        material.shader.name.IndexOf("outline", StringComparison.OrdinalIgnoreCase) < 0) continue;

                    var tint = new MaterialPropertyBlock();
                    mesh.GetPropertyBlock(tint, i);
                    tint.SetColor("_Color", Cyan);
                    tint.SetColor("_BaseColor", Cyan);
                    tint.SetColor("_OutlineColor", Cyan);
                    mesh.SetPropertyBlock(tint, i);
                    return;
                }
            }
        }
    }
}
