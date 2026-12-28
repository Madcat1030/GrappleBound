using System;
using UnityEngine;

namespace GrappleBound
{
    // The picker accepts one sprite and tints it for hover and selection. Lay out
    // the backing on the same 32-unit grid as the binding icons, once at startup.
    internal static class BindingFrame
    {
        private const int Grid = 32;
        private static readonly Color32 Recess = new Color32(68, 66, 66, 255);
        private static readonly Color32 Lip = new Color32(65, 64, 64, 255);
        private static readonly Color32 Shadow = new Color32(58, 58, 58, 255);
        private static readonly Color32 Mid = new Color32(82, 82, 82, 255);
        private static readonly Color32 Light = new Color32(107, 107, 107, 255);

        // Top-left origin. The outside margin and clipped corners stay clear.
        private static Color32 Panel(int x, int y)
        {
            int dx = Math.Min(x, Grid - 1 - x), dy = Math.Min(y, Grid - 1 - y);
            if (dx < 1 || dy < 1 || dx + dy < 4 || (x == 1 && y == 3)) return default;

            if (y == 1) return x >= 4 && x <= 21 ? Light : Mid;
            if (y == 30) return Shadow;
            if (x == 1) return Shadow;
            if (x == 30) return (y >= 4 && y < 17) || y == 28 ? Light : Mid;
            if (dx == 2 && dy == 2) return y == 2 ? Mid : Shadow;
            if (y == 29 && x >= 4 && x <= 22) return Recess;
            if (dx == 2 || dy == 2) return Lip;

            // Inset bevel with a dark upper edge and a lower highlight.
            if (y == 3) return x == 28 ? Lip : Shadow;
            if (y == 28) return dx == 3 ? Lip : x == 4 ? Recess : Light;
            if (x == 3) return y <= 16 ? Light : Mid;
            if (x == 28) return y == 27 ? Shadow : Light;
            if (y == 4) return Mid;
            if (x == 4 || y == 27) return Shadow;
            return Recess;
        }

        // Fit the existing square artwork within the bevel using point sampling.
        // The original texture is also used by the item and must stay untouched.
        internal static Color32[] Compose(Color32[] art, int side)
        {
            if (side < Grid || art.Length != side * side)
                throw new ArgumentException("Expected a square binding icon at least 32 pixels wide.");
            var pixels = new Color32[art.Length];
            int inset = 3 * side / Grid, span = side - 2 * inset;
            for (int row = 0; row < span; row++)
            for (int col = 0; col < span; col++)
            {
                int x = (2 * col + 1) * side / (2 * span);
                int y = (2 * row + 1) * side / (2 * span);
                pixels[(row + inset) * side + col + inset] = art[y * side + x];
            }
            Underlay(pixels, side);
            return pixels;
        }

        internal static void Underlay(Color32[] pixels, int side)
        {
            // Unity reads scanlines bottom first. Preserve the full artwork
            // resolution, including the original alpha outside the panel.
            if (side <= 0 || pixels == null || pixels.Length != side * side) return;
            for (int row = 0; row < side; row++)
            for (int col = 0; col < side; col++)
            {
                int i = row * side + col;
                var fg = pixels[i];
                if (fg.a == 255) continue;
                var bg = Panel(col * Grid / side, (side - row - 1) * Grid / side);
                if (bg.a == 0) continue;
                pixels[i] = fg.a == 0 ? bg : new Color32(
                    Blend(fg.r, bg.r, fg.a), Blend(fg.g, bg.g, fg.a), Blend(fg.b, bg.b, fg.a), 255);
            }
        }

        private static byte Blend(byte fg, byte bg, int alpha)
            => (byte)((fg * alpha + bg * (255 - alpha) + 127) / 255);
    }
}
