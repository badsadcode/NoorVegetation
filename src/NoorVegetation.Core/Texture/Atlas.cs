using System.IO.Compression;
using System.Numerics;
using NoorVegetation.Generation;

namespace NoorVegetation.Texture;

/// <summary>
/// The procedural textures. The foliage atlas is greyscale with alpha: the material colour (season, species) tints it,
/// so one atlas serves every plant. Each tile is a spray with its base at the bottom centre and its tip at the top.
/// Painting is fully deterministic (fixed seeds), so the files are identical on every run.
/// </summary>
public static class Atlas
{
    public const int Tile = 256, Cols = 4, Rows = 2;
    public const int Width = Tile * Cols, Height = Tile * Rows;

    public const int Leaf = 0, Needle = 1, Grass = 2, Palm = 3, Fern = 4;
    public static readonly string[] TileNames = ["leaf_spray", "needle_spray", "grass_clump", "palm_frond", "fern_frond"];

    /// <summary>UV of a point on a tile: u across (0..1), t along the spray (0 base .. 1 tip).</summary>
    public static Vector2 Uv(int tile, float u, float t)
    {
        const float inset = 3f;
        var x0 = tile % Cols * Tile + inset;
        var y0 = tile / Cols * Tile + inset;
        var s = Tile - 2f * inset;
        return new Vector2((x0 + u * s) / Width, (y0 + (1f - t) * s) / Height);
    }

    private static byte[]? _atlas, _bark;
    public static byte[] AtlasPng => _atlas ??= PaintAtlas();
    public static byte[] BarkPng => _bark ??= PaintBark();

    public static byte[] Png(string name) => name switch
    {
        "atlas" => AtlasPng,
        "bark" => BarkPng,
        _ => throw new ArgumentException($"Unknown texture '{name}'."),
    };

    // ── painting ─────────────────────────────────────────────────────────────────────────────────────

    private sealed class Canvas(int w, int h)
    {
        public readonly int W = w, H = h;
        public readonly float[] L = Enumerable.Repeat(0.8f, w * h).ToArray(); // luminance (also the bleed colour under alpha 0)
        public readonly float[] A = new float[w * h];

        public void Over(int x, int y, float cov, float lum)
        {
            if (cov <= 0f || x < 0 || y < 0 || x >= W || y >= H) return;
            var i = y * W + x;
            var a0 = A[i];
            var a = cov + a0 * (1f - cov);
            L[i] = a0 <= 0f ? lum : (lum * cov + L[i] * a0 * (1f - cov)) / a;
            A[i] = a;
        }

        /// <summary>A soft disc (stamp), the brush for lines, needles and blades.</summary>
        public void Disc(float cx, float cy, float r, float lum)
        {
            var x0 = (int)MathF.Floor(cx - r - 1);
            var x1 = (int)MathF.Ceiling(cx + r + 1);
            var y0 = (int)MathF.Floor(cy - r - 1);
            var y1 = (int)MathF.Ceiling(cy + r + 1);
            for (var y = y0; y <= y1; y++)
                for (var x = x0; x <= x1; x++)
                {
                    var d = MathF.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    Over(x, y, Math.Clamp(r - d + 0.5f, 0f, 1f), lum);
                }
        }

        /// <summary>A tapered curved stroke (quadratic bezier) from <paramref name="a"/> through <paramref name="c"/> to <paramref name="b"/>.</summary>
        public void Stroke(Vector2 a, Vector2 c, Vector2 b, float w0, float w1, float lum0, float lum1)
        {
            var len = (a - c).Length() + (c - b).Length();
            var steps = Math.Max(4, (int)(len * 1.5f));
            for (var i = 0; i <= steps; i++)
            {
                var t = (float)i / steps;
                var p = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * c + t * t * b;
                Disc(p.X, p.Y, MathF.Max(0.35f, (w0 + (w1 - w0) * t) * 0.5f), lum0 + (lum1 - lum0) * t);
            }
        }

        /// <summary>A leaf: pointed ellipse with a midrib, edge darkening and faint veins, curving by <paramref name="bend"/>.</summary>
        public void LeafShape(float cx, float cy, float angle, float len, float wid, float lum, float bend)
        {
            var ca = MathF.Cos(angle);
            var sa = MathF.Sin(angle);
            var reach = len * 1.1f + wid;
            var x0 = (int)(cx - reach);
            var x1 = (int)(cx + reach) + 1;
            var y0 = (int)(cy - reach);
            var y1 = (int)(cy + reach) + 1;
            for (var y = y0; y <= y1; y++)
                for (var x = x0; x <= x1; x++)
                {
                    var hits = 0;
                    for (var sy = 0; sy < 2; sy++)
                        for (var sx = 0; sx < 2; sx++)
                        {
                            Local(x + 0.25f + sx * 0.5f, y + 0.25f + sy * 0.5f, out var u, out var v);
                            if (Inside(u, v)) hits++;
                        }
                    if (hits == 0) continue;
                    Local(x + 0.5f, y + 0.5f, out var uu, out var vv);
                    var t = Math.Clamp(uu / len, 0f, 1f);
                    var hw = Half(t);
                    var edge = hw > 0.01f ? MathF.Min(1f, MathF.Abs(vv) / hw) : 1f;
                    var l = lum * (1f - 0.2f * edge * edge);
                    if (MathF.Abs(vv) < 0.9f) l *= 0.8f;
                    var vein = ((uu - MathF.Abs(vv) * 1.1f) / MathF.Max(len * 0.14f, 2f)) % 1f;
                    if (vein < 0.1f && edge < 0.9f) l *= 0.93f;
                    Over(x, y, hits / 4f, l);
                }

            void Local(float px, float py, out float u, out float v)
            {
                var dx = px - cx;
                var dy = py - cy;
                u = dx * ca + dy * sa;
                v = -dx * sa + dy * ca;
                var t = Math.Clamp(u / len, 0f, 1f);
                v -= bend * len * t * t;
            }

            bool Inside(float u, float v) => u >= 0f && u <= len && MathF.Abs(v) < Half(u / len);
            float Half(float t) => wid * 0.5f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(Math.Clamp(t, 0f, 1f), 0.7f)), 0.85f);
        }
    }

    private static Vector2 P(float x, float y) => new(x, y);

    private static void PaintLeafSpray(Canvas c, int ox, int oy)
    {
        var r = new Rng(11);
        Vector2 O(float x, float y) => P(ox + x, oy + y);
        // three twigs fanning from the base, leaves alternating along each; the back ones are darker
        (float bend, float len, float lum)[] twigs = [(-0.55f, 150f, 0.72f), (0.55f, 150f, 0.76f), (0f, 200f, 0.86f)];
        foreach (var (bend, len, lum) in twigs)
        {
            var ang = -MathF.PI / 2 + bend * 0.5f;
            var baseP = O(128 + bend * 14, 246);
            var tip = baseP + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * len;
            var ctrl = (baseP + tip) * 0.5f + new Vector2(bend * 18f, 0);
            c.Stroke(baseP, ctrl, tip, 3.2f, 1.2f, 0.34f, 0.42f);
            var leaves = 15;
            for (var i = 0; i < leaves; i++)
            {
                var s = 0.18f + 0.82f * i / (leaves - 1);
                var p = (1 - s) * (1 - s) * baseP + 2 * (1 - s) * s * ctrl + s * s * tip;
                var side = i % 2 == 0 ? 1f : -1f;
                var a = ang + side * r.Range(0.6f, 1.0f) + r.Range(-0.12f, 0.12f);
                var size = (1.05f - 0.45f * s) * r.Range(0.85f, 1.1f);
                c.LeafShape(p.X, p.Y, a, 62f * size, 27f * size, lum * r.Range(0.9f, 1.08f), side * 0.12f);
            }
            c.LeafShape(tip.X, tip.Y, ang + r.Range(-0.1f, 0.1f), 50f, 22f, lum * 1.05f, 0f);
        }
    }

    private static void PaintNeedleSpray(Canvas c, int ox, int oy)
    {
        var r = new Rng(23);
        var baseP = P(ox + 128, oy + 248);
        var tip = P(ox + 128, oy + 14);
        var ctrl = P(ox + 140, oy + 120);
        c.Stroke(baseP, ctrl, tip, 3.4f, 1.6f, 0.38f, 0.45f);
        var count = 44;
        for (var i = 0; i < count; i++)
        {
            var s = 0.06f + 0.94f * i / (count - 1);
            var p = (1 - s) * (1 - s) * baseP + 2 * (1 - s) * s * ctrl + s * s * tip;
            var len = (118f - 70f * s) * r.Range(0.85f, 1.1f);
            foreach (var side in new[] { -1f, 1f })
            {
                var a = -MathF.PI / 2 + side * r.Range(0.95f, 1.25f) * (1f - 0.35f * s);
                var d = new Vector2(MathF.Cos(a), MathF.Sin(a));
                var q = p + d * len;
                var cc = p + d * len * 0.55f + new Vector2(0, -len * 0.12f);
                c.Stroke(p, cc, q, 3.6f, 0.9f, 0.62f + 0.12f * r.Range(-1, 1), 0.95f);
            }
        }
        // sub-branches
        foreach (var s in new[] { 0.3f, 0.5f, 0.7f })
            foreach (var side in new[] { -1f, 1f })
            {
                var p = (1 - s) * (1 - s) * baseP + 2 * (1 - s) * s * ctrl + s * s * tip;
                var a = -MathF.PI / 2 + side * 0.9f;
                var q = p + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 80f * (1f - 0.4f * s);
                c.Stroke(p, (p + q) * 0.5f + new Vector2(0, -8), q, 2.2f, 1f, 0.4f, 0.5f);
            }
    }

    private static void PaintGrassClump(Canvas c, int ox, int oy)
    {
        var r = new Rng(37);
        var blades = Enumerable.Range(0, 17).Select(i => (i, h: r.Range(110f, 238f))).OrderByDescending(b => b.h).ToList();
        foreach (var (i, h) in blades)
        {
            var bx = 128 + (i / 16f - 0.5f) * 150f + r.Range(-10f, 10f);
            var lean = r.Range(-60f, 60f) + (bx - 128f) * 0.5f;
            var baseP = P(ox + bx, oy + 250);
            var tip = P(ox + bx + lean, oy + 250 - h);
            var ctrl = P(ox + bx + lean * 0.15f, oy + 250 - h * 0.62f);
            c.Stroke(baseP, ctrl, tip, r.Range(10f, 16f), 0.6f, 0.58f + r.Range(-0.05f, 0.05f), 1f);
            // a lighter midrib
            c.Stroke(baseP, ctrl, tip, 1.2f, 0.4f, 0.5f, 0.85f);
        }
    }

    private static void PaintPalmFrond(Canvas c, int ox, int oy)
    {
        var r = new Rng(41);
        var baseP = P(ox + 128, oy + 252);
        var tip = P(ox + 128, oy + 4);
        c.Stroke(baseP, P(ox + 128, oy + 130), tip, 4.6f, 1.2f, 0.5f, 0.6f);
        var pairs = 22;
        for (var i = 0; i < pairs; i++)
        {
            var s = 0.12f + 0.88f * i / (pairs - 1);
            var y = 252 - s * 246f;
            var len = 124f * MathF.Pow(MathF.Sin(MathF.PI * (0.2f + 0.8f * s)), 0.55f) * r.Range(0.92f, 1.06f);
            foreach (var side in new[] { -1f, 1f })
            {
                // leaflets leave the rachis nearly square, then hang and curve back towards the base
                var p = P(ox + 128, oy + y);
                var cc = p + new Vector2(side * len * 0.62f, -len * 0.2f);
                var q = p + new Vector2(side * len * 0.95f, len * 0.34f);
                c.Stroke(p, cc, q, 7f, 0.8f, 0.78f + r.Range(-0.08f, 0.08f), 1f);
            }
        }
    }

    private static void PaintFernFrond(Canvas c, int ox, int oy)
    {
        var r = new Rng(53);
        var baseP = P(ox + 128, oy + 252);
        var tip = P(ox + 128, oy + 8);
        c.Stroke(baseP, P(ox + 130, oy + 130), tip, 3.8f, 1.2f, 0.4f, 0.5f);
        var pairs = 17;
        for (var i = 0; i < pairs; i++)
        {
            var s = 0.1f + 0.9f * i / (pairs - 1);
            var y = 252 - s * 242f;
            var len = 100f * MathF.Pow(MathF.Max(0.05f, 1f - s * 0.92f), 0.6f) + 12f;
            foreach (var side in new[] { -1f, 1f })
            {
                var a = -MathF.PI / 2 + side * (1.25f - 0.3f * s);
                c.LeafShape(ox + 128, oy + y, a, len * r.Range(0.92f, 1.05f), 15f * (0.55f + 0.45f * (1f - s)), 0.8f + r.Range(-0.08f, 0.1f), side * 0.1f);
            }
        }
        c.LeafShape(tip.X, tip.Y, -MathF.PI / 2, 26f, 11f, 0.9f, 0f);
    }

    private static byte[] PaintAtlas()
    {
        var c = new Canvas(Width, Height);
        PaintLeafSpray(c, Leaf % Cols * Tile, Leaf / Cols * Tile);
        PaintNeedleSpray(c, Needle % Cols * Tile, Needle / Cols * Tile);
        PaintGrassClump(c, Grass % Cols * Tile, Grass / Cols * Tile);
        PaintPalmFrond(c, Palm % Cols * Tile, Palm / Cols * Tile);
        PaintFernFrond(c, Fern % Cols * Tile, Fern / Cols * Tile);
        var rgba = new byte[Width * Height * 4];
        for (var i = 0; i < Width * Height; i++)
        {
            // a hard-ish alpha edge so MASK cutoff keeps the shapes crisp at distance
            var l = (byte)Math.Clamp((int)(c.L[i] * 255f + 0.5f), 0, 255);
            rgba[i * 4] = rgba[i * 4 + 1] = rgba[i * 4 + 2] = l;
            rgba[i * 4 + 3] = (byte)Math.Clamp((int)(c.A[i] * 255f + 0.5f), 0, 255);
        }
        return EncodePng(Width, Height, rgba);
    }

    // ── bark: tileable vertical streaks ─────────────────────────────────────────────────────────────

    private static float Lattice(int x, int y, int period, uint seed)
    {
        x = (x % period + period) % period;
        y = (y % period + period) % period;
        var h = (uint)(x * 374761393 + y * 668265263) ^ seed;
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    /// <summary>Value noise that wraps with periods <paramref name="px"/> and <paramref name="py"/> (so the texture tiles).</summary>
    private static float TileNoise(float x, float y, int px, int py, uint seed)
    {
        var xi = (int)MathF.Floor(x);
        var yi = (int)MathF.Floor(y);
        var fx = Smooth(x - xi);
        var fy = Smooth(y - yi);
        float V(int dx, int dy) => Lattice(((xi + dx) % px + px) % px, ((yi + dy) % py + py) % py, 4096, seed);
        return (V(0, 0) * (1 - fx) + V(1, 0) * fx) * (1 - fy) + (V(0, 1) * (1 - fx) + V(1, 1) * fx) * fy;
    }

    private static byte[] PaintBark()
    {
        const int n = 128;
        var rgba = new byte[n * n * 4];
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                float v = 0, amp = 0.5f, norm = 0;
                for (var o = 0; o < 3; o++)
                {
                    var fx = 6 << o;
                    var fy = 1 << o;
                    v += amp * TileNoise((float)x / n * fx, (float)y / n * fy, fx, fy, 101u + (uint)o * 7u);
                    norm += amp;
                    amp *= 0.55f;
                }
                v /= norm;
                var crack = TileNoise((float)x / n * 12f, (float)y / n * 2f, 12, 2, 977u);
                var l = 0.86f + 0.42f * (v - 0.5f);
                if (crack < 0.2f) l *= 0.55f + 2.2f * crack;
                var b = (byte)Math.Clamp((int)(l * 255f), 0, 255);
                var i = (y * n + x) * 4;
                rgba[i] = rgba[i + 1] = rgba[i + 2] = b;
                rgba[i + 3] = 255;
            }
        return EncodePng(n, n, rgba);
    }

    // ── PNG ──────────────────────────────────────────────────────────────────────────────────────────

    private static uint[]? _crc;

    private static uint Crc(ReadOnlySpan<byte> data)
    {
        _crc ??= Enumerable.Range(0, 256).Select(n =>
        {
            var c = (uint)n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            return c;
        }).ToArray();
        var crc = 0xFFFFFFFFu;
        foreach (var b in data) crc = _crc[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    public static byte[] EncodePng(int w, int h, byte[] rgba)
    {
        var raw = new byte[(w * 4 + 1) * h];
        for (var y = 0; y < h; y++) Buffer.BlockCopy(rgba, y * w * 4, raw, y * (w * 4 + 1) + 1, w * 4);
        using var idat = new MemoryStream();
        using (var z = new ZLibStream(idat, CompressionLevel.Optimal, true)) z.Write(raw);
        using var ms = new MemoryStream();
        ms.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        void Chunk(string type, byte[] data)
        {
            var len = BitConverter.GetBytes((uint)data.Length);
            if (BitConverter.IsLittleEndian) Array.Reverse(len);
            ms.Write(len);
            var td = new byte[4 + data.Length];
            System.Text.Encoding.ASCII.GetBytes(type).CopyTo(td, 0);
            data.CopyTo(td, 4);
            ms.Write(td);
            var crc = BitConverter.GetBytes(Crc(td));
            if (BitConverter.IsLittleEndian) Array.Reverse(crc);
            ms.Write(crc);
        }
        var ihdr = new byte[13];
        var wb = BitConverter.GetBytes((uint)w);
        var hb = BitConverter.GetBytes((uint)h);
        if (BitConverter.IsLittleEndian) { Array.Reverse(wb); Array.Reverse(hb); }
        wb.CopyTo(ihdr, 0);
        hb.CopyTo(ihdr, 4);
        ihdr[8] = 8; ihdr[9] = 6; // 8-bit RGBA
        Chunk("IHDR", ihdr);
        Chunk("IDAT", idat.ToArray());
        Chunk("IEND", []);
        return ms.ToArray();
    }
}
