// Owner markers: a small round badge in the top left corner of every player
// block shows which controller steers it ("1" on yellow = controller 1, "2" on
// violet = controller 2). The badge is drawn right after the block's face, so it
// follows the block while it slides, appears on every copy the game draws
// (also inside nested and recursive boxes) and is read from the fixed owner table
// (Ownership.cs) on every draw, so it follows possession, undo and restart.
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Parablox.Mods
{
    internal static class OwnerMarkers
    {
        /// <summary>Controller colours; the HUD legend uses the same colours and names.</summary>
        internal static readonly Color[] Colors =
        {
            new Color(1.00f, 0.82f, 0.15f),   // yellow
            new Color(0.42f, 0.18f, 0.95f),   // violet: far from yellow in hue and brightness
            new Color(0.95f, 0.45f, 0.95f),   // pink
            new Color(0.95f, 0.95f, 0.95f),   // white
        };

        internal static readonly string[] ColorNames = { "yellow", "violet", "pink", "white" };
        internal static readonly string[] ColorNamesDe = { "gelb", "lila", "rosa", "weiß" };

        private const int TexSize = 64;
        private static Texture2D[] badges;

        // 3x5 pixel digits 1-4, top row first
        private static readonly string[][] Digits =
        {
            new[] { ".#.", "##.", ".#.", ".#.", "###" },
            new[] { "##.", "..#", ".#.", "#..", "###" },
            new[] { "##.", "..#", ".#.", "..#", "##." },
            new[] { "#.#", "#.#", "###", "..#", "..#" },
        };

        private static readonly MethodInfo setRect = AccessTools.Method(typeof(Draw), "SetDrawRect",
            new[] { typeof(double), typeof(double), typeof(double), typeof(double) });
        private static readonly MethodInfo drawTex = AccessTools.Method(typeof(Draw), "DrawTexture",
            new[] { typeof(Texture), typeof(Color) });
        // Graphics.DrawTexture with the game's material doubles the colour: grey keeps the texture's colours
        private static readonly Color Neutral = new Color(0.5f, 0.5f, 0.5f, 0.45f);

        internal static Color ColorOf(int controller)
        {
            return Colors[controller % Colors.Length];
        }

        internal static string ColorNameOf(int controller)
        {
            string[] names = CouchCoop.T("en", "de") == "de" ? ColorNamesDe : ColorNames;
            return names[controller % names.Length];
        }

        /// <summary>Badge texture of a controller: coloured disc, dark rim, dark digit.</summary>
        internal static Texture2D Badge(int controller)
        {
            if (badges == null) badges = new Texture2D[Colors.Length];
            int c = controller % Colors.Length;
            if (badges[c] == null) badges[c] = MakeBadge(ColorOf(c), Digits[c % Digits.Length]);
            return badges[c];
        }

        private static Texture2D MakeBadge(Color fill, string[] digit)
        {
            var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var dark = new Color(0.08f, 0.08f, 0.1f);
            // digit: dark on light discs, white on dark ones
            float lum = 0.299f * fill.r + 0.587f * fill.g + 0.114f * fill.b;
            Color ink = lum > 0.5f ? dark : new Color(1f, 1f, 1f);
            float r = TexSize / 2f - 1f, rim = 5f;
            const int cell = 8;                          // digit pixel size
            int dw = 3 * cell, dh = 5 * cell;
            int dx0 = (TexSize - dw) / 2, dy0 = (TexSize - dh) / 2;
            var pixels = new Color[TexSize * TexSize];
            for (int y = 0; y < TexSize; y++)
            {
                for (int x = 0; x < TexSize; x++)
                {
                    float px = x + 0.5f - TexSize / 2f, py = y + 0.5f - TexSize / 2f;
                    float d = Mathf.Sqrt(px * px + py * py);
                    float alpha = Mathf.Clamp01(r - d + 0.5f);   // anti-aliased edge
                    Color col = d > r - rim ? dark : fill;
                    // texture rows go bottom up, the digit pattern top down
                    int gx = x - dx0, gy = dh - 1 - (y - dy0);
                    if (gx >= 0 && gx < dw && gy >= 0 && gy < dh && digit[gy / cell][gx / cell] == '#')
                        col = ink;
                    col.a = alpha;
                    pixels[y * TexSize + x] = col;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Draws the badge of the block's controller in its top left corner (screen coordinates).</summary>
        internal static void DrawOn(Block block, float cx, float cy, float width, float height)
        {
            if (block == null || !CouchCoop.ShowOwnerMarkers.Value || World.State != World.WS.Playing) return;
            if (setRect == null || drawTex == null || !CouchCoop.Active) return;
            if (!World.FindPlayerBlocks().Contains(block)) return;
            int owner = CouchCoop.OwnerOf(block);
            if (owner < 0) return;
            float size = Mathf.Min(Mathf.Min(width, height) * 0.34f, Screen.height / 16f);
            if (size < 7f) return;
            float inset = Mathf.Min(width, height) * 0.04f;
            double x = cx - width / 2f + inset, y = cy - height / 2f + inset;
            setRect.Invoke(null, new object[] { x, y, (double)size, (double)size });
            drawTex.Invoke(null, new object[] { Badge(owner), Neutral });
        }
    }

    /// <summary>Every face the game draws (boxes, wall players, copies in nested boxes) gets its owner badge.</summary>
    [HarmonyPatch(typeof(Draw), "DrawFace")]
    internal static class OwnerMarkerPatch
    {
        private static void Postfix(float cx, float cy, float width, float height, Block block)
        {
            OwnerMarkers.DrawOn(block, cx, cy, width, height);
        }
    }
}
