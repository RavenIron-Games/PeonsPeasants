using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // THE MARK'S OWN PICTURES, drawn with the copied generator's DrawLine, in the runes' own hand (a dim wide glow pass under a full thin stroke):
    // the three symbols the owner kept (a scroll, a tick, an hourglass; round 4, take B, picked 2026-12-13), the ring that lies at a marked
    // person's feet (twelve glyphs in a circle, the mark's symbol at the four quarters, a thin circle of light round them) and the faint dark band
    // under it that gives added light something to stand on over snow and pale stone. All white: the material tints them. Made once per session.
    internal static partial class MarkRuneTexture
    {
        internal const int RingPx = 512;
        /// <summary>The ring picture's half side in metres: the quad it is put on (MarkLook.RingHalf) is this large.</summary>
        internal const float RingHalfMetres = 0.66f;

        // the three objects as straight strokes on the 128 grid (x right, y up), the same lines as the review plates' art/blender/rune_prep.py
        private static readonly int[][] Scroll =
        {
            new[] { 30, 104, 98, 104 }, new[] { 30, 24, 98, 24 }, new[] { 38, 104, 38, 24 }, new[] { 90, 104, 90, 24 }, new[] { 24, 110, 30, 104 }, new[] { 104, 110, 98, 104 },
            new[] { 24, 18, 30, 24 }, new[] { 104, 18, 98, 24 }, new[] { 24, 110, 104, 110 }, new[] { 24, 18, 104, 18 },
        };
        private static readonly int[][] ScrollLines = { new[] { 50, 82, 78, 82 }, new[] { 50, 64, 78, 64 }, new[] { 50, 46, 66, 46 } };
        private static readonly int[][] Tick = { new[] { 26, 60, 52, 30 }, new[] { 52, 30, 104, 100 } };
        private static readonly int[][] Hourglass = { new[] { 32, 108, 96, 108 }, new[] { 32, 20, 96, 20 }, new[] { 38, 108, 90, 20 }, new[] { 90, 108, 38, 20 } };
        private static readonly int[][] HourglassSand = { new[] { 52, 92, 76, 92 }, new[] { 64, 58, 64, 40 } };

        /// <summary>A mark's symbol (1 an offer: the scroll; 2 ready: the tick; 3 in progress: the hourglass), 128 x 128, in the runes' hand.</summary>
        internal static Texture2D GenerateSymbol(Color color, int kind)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var blanks = new Color[Size * Size];
            tex.SetPixels(blanks);
            Color glow = new Color(color.r * 0.6f, color.g * 0.6f, color.b * 0.6f, 0.6f), stroke = new Color(color.r, color.g, color.b, 1f);
            if (kind == MarkRules.Offer) { Strokes(tex, Scroll, glow, stroke, 6, 3); Strokes(tex, ScrollLines, glow, stroke, 4, 2); }
            else if (kind == MarkRules.Ready) Strokes(tex, Tick, glow, stroke, 9, 5);
            else { Strokes(tex, Hourglass, glow, stroke, 6, 3); Strokes(tex, HourglassSand, glow, stroke, 4, 2); }
            tex.Apply(true);
            return tex;
        }

        private static void Strokes(Texture2D tex, int[][] segs, Color glow, Color stroke, int wide, int thin)
        {
            foreach (int[] s in segs) DrawLine(tex, s[0], s[1], s[2], s[3], glow, wide);
            foreach (int[] s in segs) DrawLine(tex, s[0], s[1], s[2], s[3], stroke, thin);
        }

        /// <summary>
        /// The ring of a kind, RingPx square, white on clear: twelve glyphs standing in a circle of 0.50 m with their tops to the middle, every
        /// third one the mark's symbol (half as large again), and a thin circle of light at 0.605 m.
        /// </summary>
        internal static Texture2D GenerateRing(int kind)
        {
            int n = RingPx;
            float perMetre = n * 0.5f / RingHalfMetres;
            var px = new Color32[n * n];
            Color32[] symbol = Pixels(GenerateSymbol(Color.white, kind));
            for (int i = 0; i < 12; i++)
            {
                bool sym = i % 3 == 0;
                Color32[] glyph = sym ? symbol : Pixels(GenerateRune(Color.white, (i * 5 + kind * 3) % 16));
                float a = 2f * Mathf.PI * i / 12f, half = 0.082f * (sym ? 1.55f : 1f) * perMetre;
                Blit(px, n, glyph, Size, n * 0.5f + 0.50f * perMetre * Mathf.Cos(a), n * 0.5f + 0.50f * perMetre * Mathf.Sin(a), half, a + Mathf.PI * 0.5f);
            }
            // the circle of light: a full line 2 px either side of 0.605 m, a dim glow 5 px either side
            float c = (n - 1) * 0.5f, r0 = 0.605f * perMetre;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Abs(Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) - r0);
                    if (d > 5.5f) continue;
                    byte v = (byte)(255f * (d <= 2f ? 1f : 0.6f * Mathf.Clamp01((5.5f - d) / 3.5f)));
                    int k = y * n + x;
                    if (v > px[k].a) px[k] = new Color32(v, v, v, v);
                }
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "PeonsPeasants_MarkRing" + kind, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>The faint dark band under the ring: an annulus from 0.36 to 0.66 m with soft edges, near black, 42% there.</summary>
        internal static Texture2D GenerateBand()
        {
            const int n = 128;
            float perMetre = n * 0.5f / RingHalfMetres, c = (n - 1) * 0.5f;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / perMetre;
                    float a = Mathf.Clamp01((r - 0.34f) / 0.05f) * Mathf.Clamp01((0.655f - r) / 0.04f) * MarkLook.BandDark;
                    px[y * n + x] = new Color32(3, 3, 5, (byte)(a * 255f));
                }
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "PeonsPeasants_MarkBand", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        // a generated picture's pixels; the picture itself is thrown away (it was only the way to the pixels)
        private static Color32[] Pixels(Texture2D tex)
        {
            Color32[] p = tex.GetPixels32();
            Object.Destroy(tex);
            return p;
        }

        // lay a square picture into the ring's, centred at (cx, cy), `half` pixels from its centre to its edge, turned by `angle`; the brighter wins
        private static void Blit(Color32[] dst, int n, Color32[] src, int size, float cx, float cy, float half, float angle)
        {
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle), reach = half * 1.42f;
            int x0 = Mathf.Max(0, (int)(cx - reach)), x1 = Mathf.Min(n - 1, (int)(cx + reach)), y0 = Mathf.Max(0, (int)(cy - reach)), y1 = Mathf.Min(n - 1, (int)(cy + reach));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float u = (dx * cos + dy * sin) / half, v = (-dx * sin + dy * cos) / half;       // the glyph's own right and up, -1 to 1
                    if (u < -1f || u > 1f || v < -1f || v > 1f) continue;
                    int sx = Mathf.Clamp((int)((u * 0.5f + 0.5f) * (size - 1) + 0.5f), 0, size - 1), sy = Mathf.Clamp((int)((v * 0.5f + 0.5f) * (size - 1) + 0.5f), 0, size - 1);
                    Color32 s = src[sy * size + sx];
                    int k = y * n + x;
                    if (s.a > dst[k].a) dst[k] = s;
                }
            }
        }
    }
}
