using System.Numerics;
using NoorVegetation.Generation;
using NoorVegetation.Geometry;
using NoorVegetation.Model;

namespace NoorVegetation.Species;

/// <summary>Trees, stumps and logs.</summary>
public static class Trees
{
    private static Vector3 Lean(Rng r, float amount) => Vector3.Normalize(new Vector3(r.Range(-amount, amount), 1f, r.Range(-amount, amount)));

    /// <summary>Round-crowned broadleaf. With <paramref name="fruit"/> it is an orchard tree: smaller, with apples to harvest.</summary>
    public static void Oak(Blueprint b, Plan p, bool fruit)
    {
        var H = p.Height;
        var r = p.Structure;
        b.Mat("bark", Palette.BarkOak(p), 0.95f);
        b.Mat("wood_cut", Palette.CutWood(p), 0.9f);
        var leaf = Palette.Leaf(p);
        b.Mat("leaf", leaf, 0.75f);
        b.Mat("fruit", fruit ? Col.Hsv(r.Range(0.0f, 0.04f), 0.8f, 0.82f) : Col.Hsv(0.08f, 0.55f, 0.4f), 0.5f);
        b.Mat("blossom", Palette.Blossom(p.Look), 0.7f);

        var trunkR = H * (fruit ? 0.03f : 0.026f) * p.Girth;
        var L0 = H * (fruit ? 0.3f : 0.34f);
        var spec = new BranchSpec
        {
            Levels = 3, Count = [fruit ? 5 : 6, 4], Len = [0.95f, 0.62f], AngMin = [30, 25], AngMax = [62, 55],
            StartT = 0.45f, EndT = 0.98f, Up = 0.05f, Wobble = 0.1f, TipRadius = 0.35f, ChildRadius = 0.62f, Sides = 8,
            Flare = 0.6f, TopShrink = 0.7f,
        };
        var maxR = H * 0.13f;
        Kit.Grow(b, p, spec, Vector3.Zero, Lean(r, 0.08f), L0, trunkR, 0, br =>
        {
            if (p.Bare || br.Level == 0) return;
            if (br.Level == 2)
            {
                Kit.Clump(b, p, br.Pts[^1], H * 0.105f * p.Foliage.Range(0.9f, 1.2f), maxR, floorY: H * 0.15f);
                Kit.Clump(b, p, br.Pts[br.Pts.Count * 6 / 10], H * 0.075f * p.Foliage.Range(0.9f, 1.2f), maxR, bright: 0.88f, floorY: H * 0.15f);
            }
            else
            {
                Kit.Clump(b, p, br.Pts[^1], H * 0.11f * p.Foliage.Range(0.9f, 1.2f), maxR, floorY: H * 0.15f);
            }
        });
        var crownC = new Vector3(0, L0 + H * 0.3f, 0);
        var crownR = H * 0.4f;
        if (!p.Bare)
        {
            Kit.Crown(b, p, crownC, new Vector3(H * 0.34f, H * 0.2f, H * 0.34f), p.Count(14), H * 0.11f, 0.8f, minY: H * 0.2f);
            if (p.Spring && (fruit || p.Foliage.Chance(0.4)))
                for (var i = 0; i < p.Count(18); i++)
                {
                    var d = Kit.RandUnit(p.Foliage);
                    if (d.Y < -0.1f) d.Y = -d.Y;
                    var pos = crownC + d * new Vector3(H * 0.36f, H * 0.22f, H * 0.36f);
                    b.Blob("flowers", "blossom", pos, new Vector3(H * 0.02f), Quaternion.Identity, 0, 0.1f, (uint)i, Vector3.One, 0.5f, 0);
                }
        }
        if (fruit && !p.Bare && !p.Spring)
        {
            var n = p.Count(p.Autumn ? 14 : 9);
            for (var i = 0; i < n; i++)
            {
                var d = Kit.RandUnit(p.Foliage);
                d.Y = -MathF.Abs(d.Y) * 0.5f + 0.15f;
                var pos = crownC + Vector3.Normalize(d) * new Vector3(H * 0.3f, H * 0.18f, H * 0.3f) * p.Foliage.Range(0.7f, 1f);
                pos.Y = MathF.Max(pos.Y, H * 0.4f);
                b.Blob("fruit", "fruit", pos, new Vector3(H * 0.014f), Quaternion.Identity, 1, 0.05f, (uint)(i + 7), Vector3.One, 0.5f, 1);
                if (i < 4) b.Mark($"fruit_{i}", "harvest_fruit", pos, Vector3.UnitY, H * 0.03f);
            }
        }
        Kit.Roots(b, p, trunkR, "bark", Vector3.One, 5);
        Kit.TreeMarkers(b, trunkR, L0 * 0.9f, crownC, crownR);
    }

    /// <summary>Slender white-barked tree with drooping twigs and a light, airy crown.</summary>
    public static void Birch(Blueprint b, Plan p)
    {
        var H = p.Height;
        var r = p.Structure;
        b.Mat("bark", Palette.BarkBirch(p), 0.8f);
        b.Mat("wood_cut", Palette.CutWood(p), 0.9f);
        b.Mat("leaf", Palette.Leaf(p) * new Vector3(1.12f, 1.12f, 0.9f), 0.7f);
        var trunkR = H * 0.016f * p.Girth;
        var L0 = H * 0.72f;
        var spec = new BranchSpec
        {
            Levels = 3, Count = [9, 3], Len = [0.3f, 0.45f], AngMin = [22, 25], AngMax = [48, 50], StartT = 0.22f, EndT = 0.98f,
            Up = 0.1f, Down = 0.28f, Wobble = 0.08f, TrunkWobble = 0.6f, TipRadius = 0.18f, ChildRadius = 0.5f, TopShrink = 0.5f,
            Sides = 7, TrunkSegs = 14, Flare = 0.35f, Bands = true, SegLen = 0.7f,
        };
        var maxR = H * 0.07f;
        Kit.Grow(b, p, spec, Vector3.Zero, Lean(r, 0.05f), L0, trunkR, 0, br =>
        {
            if (p.Bare || br.Level == 0) return;
            if (br.Level == 2 || br.Pts[^1].Y > H * 0.35f)
                Kit.Clump(b, p, br.Pts[^1], H * 0.062f * p.Foliage.Range(0.85f, 1.25f), maxR, flatten: 0.9f, floorY: H * 0.22f);
            if (br.Level == 2)
                Kit.Clump(b, p, br.Pts[br.Pts.Count / 2], H * 0.045f * p.Foliage.Range(0.9f, 1.2f), maxR, bright: 0.9f, flatten: 0.9f, floorY: H * 0.22f);
        });
        var crownC = new Vector3(0, H * 0.7f, 0);
        if (!p.Bare)
            Kit.Crown(b, p, crownC, new Vector3(H * 0.14f, H * 0.2f, H * 0.14f), p.Count(11), H * 0.05f, 0.9f, minY: H * 0.3f);
        Kit.Roots(b, p, trunkR, "bark", Vector3.One, 4);
        Kit.TreeMarkers(b, trunkR, H * 0.4f, crownC, H * 0.22f);
    }

    /// <summary>Weeping willow: a short thick trunk, arching limbs and long hanging strands.</summary>
    public static void Willow(Blueprint b, Plan p)
    {
        var H = p.Height;
        var r = p.Structure;
        b.Mat("bark", Palette.BarkOak(p) * 0.85f, 0.95f);
        b.Mat("wood_cut", Palette.CutWood(p), 0.9f);
        var leaf = Palette.Leaf(p) * new Vector3(1.1f, 1.15f, 0.95f);
        b.Mat("leaf", leaf, 0.7f, doubleSided: true);
        b.Mat("leaf_strand", leaf, 0.7f, doubleSided: true);
        var trunkR = H * 0.034f * p.Girth;
        var L0 = H * 0.3f;
        var spec = new BranchSpec
        {
            Levels = 3, Count = [5, 5], Len = [1.1f, 0.75f], AngMin = [22, 20], AngMax = [48, 45], StartT = 0.55f, EndT = 0.99f,
            Up = 0.28f, Down = 0.6f, Wobble = 0.12f, TipRadius = 0.25f, ChildRadius = 0.55f, TopShrink = 0.85f, Sides = 8, Flare = 0.6f,
        };
        var maxR = H * 0.06f;
        Kit.Grow(b, p, spec, Vector3.Zero, Lean(r, 0.12f), L0, trunkR, 0, br =>
        {
            if (p.Bare || br.Level == 0) return;
            var f = p.Foliage;
            var strands = br.Level == 2 ? 6 : 3;
            for (var i = 0; i < p.Count(strands, 0.6f); i++)
            {
                var t = f.Range(br.Level == 2 ? 0.25f : 0.55f, 1f);
                var idx = Math.Min((int)(t * (br.Pts.Count - 1)), br.Pts.Count - 1);
                var len = H * f.Range(0.28f, 0.5f) * (br.Pts[idx].Y > H * 0.2f ? 1f : 0.5f);
                len = MathF.Min(len, br.Pts[idx].Y - 0.15f);
                if (len < 0.4f) continue;
                b.Blade("foliage", "leaf_strand", br.Pts[idx], f.Range(0, 6.28f), Kit.Rad(f.Range(-88f, -78f)), len, H * 0.01f * f.Range(0.8f, 1.4f) + 0.03f, 0f,
                    Col.Tint(f, 0.12f), f.Range(0, 1), maxLod: 1, wave: 0.05f, waveFreq: f.Range(3f, 6f), wavePhase: f.Range(0, 6f), segs: 5, endWidth: 0.4f);
            }
            if (br.Level == 2)
                Kit.Clump(b, p, br.Pts[^1], H * 0.05f * f.Range(0.9f, 1.2f), maxR, floorY: H * 0.3f);
        });
        var crownC = new Vector3(0, H * 0.55f, 0);
        if (!p.Bare)
            Kit.Crown(b, p, crownC, new Vector3(H * 0.3f, H * 0.14f, H * 0.3f), p.Count(8), H * 0.07f, 0.8f, minY: H * 0.45f);
        Kit.Roots(b, p, trunkR, "bark", Vector3.One, 5);
        Kit.TreeMarkers(b, trunkR, L0 * 0.9f, crownC, H * 0.4f);
    }

    /// <summary>Savanna acacia: twisting trunk and a wide, flat umbrella crown.</summary>
    public static void Acacia(Blueprint b, Plan p)
    {
        var H = p.Height;
        var r = p.Structure;
        b.Mat("bark", Palette.BarkOak(p) * new Vector3(0.9f, 0.85f, 0.8f), 0.95f);
        b.Mat("wood_cut", Palette.CutWood(p), 0.9f);
        b.Mat("leaf", Palette.Leaf(p) * new Vector3(1.1f, 1.05f, 0.8f), 0.8f);
        var trunkR = H * 0.032f * p.Girth;
        var L0 = H * 0.5f;
        var spec = new BranchSpec
        {
            Levels = 3, Count = [3, 6], Len = [0.85f, 0.55f], AngMin = [38, 40], AngMax = [70, 75], StartT = 0.65f, EndT = 0.99f,
            Up = 0.34f, Wobble = 0.16f, TrunkWobble = 1.4f, TipRadius = 0.45f, ChildRadius = 0.6f, TopShrink = 0.9f, Sides = 7, Flare = 0.7f,
        };
        var maxR = H * 0.2f;
        Kit.Grow(b, p, spec, Vector3.Zero, Lean(r, 0.22f), L0, trunkR, 0, br =>
        {
            if (p.Bare || br.Level == 0) return;
            if (br.Level == 2)
                Kit.Clump(b, p, br.Pts[^1], H * 0.12f * p.Foliage.Range(0.9f, 1.2f), maxR, flatten: 0.38f, floorY: H * 0.35f);
            else
                Kit.Clump(b, p, br.Pts[^1], H * 0.17f * p.Foliage.Range(0.9f, 1.2f), maxR, flatten: 0.38f, floorY: H * 0.35f);
        });
        var top = new Vector3(0, H * 0.84f, 0);
        if (!p.Bare)
            Kit.Crown(b, p, top, new Vector3(H * 0.5f, H * 0.07f, H * 0.5f), p.Count(11), H * 0.14f, 0.4f, minY: H * 0.5f);
        Kit.Roots(b, p, trunkR, "bark", Vector3.One, 4);
        Kit.TreeMarkers(b, trunkR, L0 * 0.8f, top, H * 0.5f);
    }

    /// <summary>Scots-pine style: tall bare trunk, a crown of flat needle pads high up.</summary>
    public static void Pine(Blueprint b, Plan p)
    {
        var H = p.Height;
        var r = p.Structure;
        b.Mat("bark", Palette.BarkPine(p), 0.95f);
        b.Mat("wood_cut", Palette.CutWood(p), 0.9f);
        b.Mat("needle", Palette.Needle(p) * new Vector3(1f, 1.05f, 0.9f), 0.8f);
        var trunkR = H * 0.02f * p.Girth;
        var n = 14;
        var pts = new Vector3[n + 1];
        var radii = new float[n + 1];
        var cur = Vector3.Zero;
        var d = Lean(r, 0.04f);
        for (var i = 0; i <= n; i++)
        {
            var t = (float)i / n;
            pts[i] = cur;
            radii[i] = trunkR * (1f - 0.82f * t) * (1f + 0.55f * MathF.Pow(1f - t, 6f));
            d = Vector3.Normalize(d + Kit.RandUnit(r) * 0.07f + new Vector3(0, 0.03f, 0));
            cur += d * (H * 0.96f / n);
        }
        b.Stem("trunk", "bark", pts, radii, 8, Vector3.One, 2);
        Vector3 TrunkAt(float t)
        {
            var fi = t * n;
            var i0 = Math.Min((int)fi, n - 1);
            return Vector3.Lerp(pts[i0], pts[i0 + 1], fi - i0);
        }
        float RadiusAt(float t)
        {
            var fi = t * n;
            var i0 = Math.Min((int)fi, n - 1);
            return Kit.Lerp(radii[i0], radii[i0 + 1], fi - i0);
        }

        var maxR = H * 0.09f;
        var whorls = 6;
        var f = p.Foliage;
        for (var w = 0; w < whorls; w++)
        {
            var t = Kit.Lerp(0.5f, 0.9f, (float)w / (whorls - 1));
            var cnt = r.Int(3, 4);
            for (var k = 0; k < cnt; k++)
            {
                var az = k * 2f * MathF.PI / cnt + w * 1.1f + r.Range(-0.3f, 0.3f);
                var el = Kit.Rad(r.Range(-8f, 22f));
                var len = H * Kit.Lerp(0.2f, 0.09f, (t - 0.5f) / 0.4f) * r.Range(0.85f, 1.15f);
                var dir = new Vector3(MathF.Cos(el) * MathF.Cos(az), MathF.Sin(el), MathF.Cos(el) * MathF.Sin(az));
                var p0 = TrunkAt(t);
                var rr = RadiusAt(t);
                var bp = new Vector3[4];
                var br = new float[4];
                for (var i = 0; i < 4; i++)
                {
                    var s = (float)i / 3;
                    bp[i] = p0 + dir * len * s + new Vector3(0, len * 0.18f * s * s, 0);
                    br[i] = rr * 0.42f * (1f - 0.8f * s);
                }
                b.Stem("branches", "bark", bp, br, 5, Vector3.One, 1);
                Kit.Clump(b, p, bp[3] + dir * len * 0.1f, len * 0.42f, maxR, "needle", 0.5f, floorY: H * 0.3f);
                Kit.Clump(b, p, bp[1] + dir * len * 0.1f + new Vector3(0, len * 0.03f, 0), len * 0.3f, maxR, "needle", 0.5f, bright: 0.85f, floorY: H * 0.3f);
            }
        }
        var topP = TrunkAt(0.97f);
        Kit.Clump(b, p, topP + new Vector3(0, H * 0.012f, 0), H * 0.05f, maxR, "needle", 0.6f);
        var cc = new Vector3(0, H * 0.78f, 0);
        Kit.Roots(b, p, trunkR, "bark", Vector3.One, 4);
        Kit.TreeMarkers(b, trunkR, H * 0.5f, cc, H * 0.17f);
    }

    /// <summary>Spruce / fir: stacked drooping tiers on a straight trunk. <paramref name="narrow"/> gives the slim fir.</summary>
    public static void Spruce(Blueprint b, Plan p, bool narrow)
    {
        var H = p.Height;
        var r = p.Structure;
        b.Mat("bark", Palette.BarkPine(p) * 0.85f, 0.95f);
        b.Mat("wood_cut", Palette.CutWood(p), 0.9f);
        b.Mat("needle", Palette.Needle(p), 0.8f);
        var trunkR = H * 0.018f * p.Girth;
        var pts = new Vector3[8];
        var radii = new float[8];
        for (var i = 0; i < 8; i++)
        {
            var t = i / 7f;
            pts[i] = new Vector3(0, H * 0.97f * t, 0);
            radii[i] = trunkR * (1f - 0.9f * t) * (1f + 0.45f * MathF.Pow(1f - t, 6f));
        }
        b.Stem("trunk", "bark", pts, radii, 7, Vector3.One, 2);
        var tiers = Math.Clamp((int)(H * 0.75f) + 5, 7, 14);
        var rmax = H * (narrow ? 0.15f : 0.24f) * r.Range(0.9f, 1.1f);
        var y0 = H * 0.13f;
        var y1 = H * 0.94f;
        var spacing = (y1 - y0) / tiers;
        var seed = (uint)(r.NextU64() & 0xFFFF);
        for (var i = 0; i < tiers; i++)
        {
            var t = (float)i / (tiers - 1);
            var y = y0 + (y1 - y0) * MathF.Pow(t, 0.95f);
            var rad = (rmax * MathF.Pow(1f - t, 0.85f) + H * 0.035f) * r.Range(0.92f, 1.08f);
            var h = spacing * (narrow ? 2.4f : 2.1f) + H * 0.02f;
            var tint = Col.Tint(p.Foliage, 0.1f) * Kit.Lerp(0.85f, 1.05f, t);
            var rot = i * 0.7f + r.Range(0, 0.3f);
            var droop = rad * 0.16f;
            var rr = rad;
            var ii = i;
            if (p.Cards)
            {
                b.Tier("foliage", "needle", Texture.Atlas.Needle, new Vector3(0, y, 0), rr * 1.05f, h, droop, 7, rot, seed + (uint)ii, tint, 0.3f + 0.05f * ii);
                if (i < tiers - 1)
                    b.Tier("foliage", "needle", Texture.Atlas.Needle, new Vector3(0, y + spacing * 0.5f, 0), rr * 0.72f, h * 0.9f, droop * 0.7f, 5, rot + 0.5f, seed + 99u + (uint)ii, tint * 0.92f, 0.6f, maxLod: 0);
                continue;
            }
            b.Add("foliage", 2, c => Prims.Skirt(c, "needle", new Vector3(0, y, 0), rr, h, droop, 12, 0.1f, rot, seed + (uint)ii, tint, 0.3f + 0.05f * ii));
            if (i < tiers - 1)
            {
                var r2 = rad * 0.72f;
                var y2 = y + spacing * 0.5f;
                var rot2 = rot + 0.5f;
                b.Add("foliage", 0, c => Prims.Skirt(c, "needle", new Vector3(0, y2, 0), r2, h * 0.9f, droop * 0.7f, 10, 0.12f, rot2, seed + 99u + (uint)ii, tint * 0.92f, 0.6f));
            }
        }
        var cc = new Vector3(0, H * 0.5f, 0);
        Kit.Roots(b, p, trunkR, "bark", Vector3.One, 4);
        Kit.TreeMarkers(b, trunkR, H * 0.14f, cc, rmax);
        b.Colliders[0] = new Collider("trunk", Vector3.Zero, new Vector3(0, H * 0.6f, 0), trunkR * 0.95f, trunkR * 0.45f);
    }

    /// <summary>Coconut-style palm: leaning ringed trunk and a crown of arching fronds.</summary>
    public static void Palm(Blueprint b, Plan p)
    {
        var H = p.Height;
        var r = p.Structure;
        b.Mat("bark", Palette.BarkPalm(p), 0.9f);
        b.Mat("frond", Palette.Leaf(p) * new Vector3(1f, 1.1f, 0.85f), 0.65f, doubleSided: true);
        b.Mat("frond_stem", Palette.Leaf(p) * new Vector3(1.1f, 1.1f, 0.6f), 0.7f, doubleSided: true);
        b.Mat("fruit", Col.Hsv(0.1f, 0.5f, 0.38f), 0.6f);
        var trunkR = H * 0.022f * p.Girth;
        var n = Math.Clamp((int)(H / 0.22f), 12, 44);
        var lean = new Vector2(r.Range(-1f, 1f), r.Range(-1f, 1f));
        lean = lean.LengthSquared() < 1e-3f ? Vector2.UnitX : Vector2.Normalize(lean);
        var curve = r.Range(0.05f, 0.2f) * H;
        var pts = new Vector3[n + 1];
        var radii = new float[n + 1];
        for (var i = 0; i <= n; i++)
        {
            var t = (float)i / n;
            var off = curve * t * t;
            pts[i] = new Vector3(lean.X * off, H * t * 0.96f, lean.Y * off);
            radii[i] = trunkR * (1f - 0.38f * t) * (1f + 0.9f * MathF.Pow(1f - t, 8f)) * (1f + (i % 2 == 0 ? 0.05f : -0.03f));
        }
        b.Stem("trunk", "bark", pts, radii, 8, Vector3.One, 2, vScale: 1.2f, top: Cap.Point);
        var top = pts[^1];
        var fronds = p.Count(13, 0.6f);
        var flen = Math.Max(1.4f, H * 0.3f);
        for (var i = 0; i < fronds; i++)
        {
            var t = (float)i / (fronds - 1);
            var az = i * 2.39996f;
            var el = Kit.Rad(Kit.Lerp(78f, -18f, MathF.Pow(t, 0.8f)) + r.Range(-6f, 6f));
            var len = flen * Kit.Lerp(0.75f, 1.05f, MathF.Sin(t * MathF.PI * 0.8f)) * r.Range(0.9f, 1.1f);
            var droop = Kit.Lerp(0.25f, 0.9f, t);
            var tint = Col.Tint(p.Foliage, 0.12f);
            var seg = i;
            if (p.Cards)
            {
                b.Strip("foliage", "frond", Texture.Atlas.Palm, top, az, el, len, len * 0.62f, droop, tint, 0.2f * (seg % 3), 2, segs: 5, fold: 0.18f);
                continue;
            }
            b.Add("foliage", 2, c => Prims.Frond(c, "frond", "frond_stem", top, az, el, len, len * 0.3f, droop, 18, 0.55f, tint, 0.85f, 0.2f * (seg % 3)));
        }
        var cc = top + new Vector3(0, -flen * 0.1f, 0);
        for (var i = 0; i < 4; i++)
        {
            var az = i * 1.7f;
            var pos = top + new Vector3(MathF.Cos(az) * trunkR * 0.9f, -trunkR * 1.3f, MathF.Sin(az) * trunkR * 0.9f);
            b.Blob("fruit", "fruit", pos, new Vector3(trunkR * 0.55f), Quaternion.Identity, 1, 0.05f, (uint)i, Vector3.One, 0.5f, 1);
            if (i < 3) b.Mark($"fruit_{i}", "harvest_fruit", pos, Vector3.UnitY, trunkR * 0.7f);
        }
        Kit.TreeMarkers(b, trunkR, H * 0.9f, cc, flen);
        b.Colliders[0] = new Collider("trunk", Vector3.Zero, new Vector3(pts[^3].X, pts[^3].Y, pts[^3].Z), trunkR * 0.95f, trunkR * 0.7f);
    }

    /// <summary>A dead, bare tree: gnarled, with broken limbs.</summary>
    public static void DeadTree(Blueprint b, Plan p)
    {
        var H = p.Height;
        var r = p.Structure;
        b.Mat("bark", Palette.BarkDead(p), 0.95f);
        b.Mat("wood_cut", Palette.CutWood(p) * 0.85f, 0.95f);
        var trunkR = H * 0.03f * p.Girth;
        var L0 = H * 0.78f;
        var spec = new BranchSpec
        {
            Levels = 3, Count = [6, 3], Len = [0.55f, 0.55f], AngMin = [30, 30], AngMax = [65, 65], StartT = 0.3f, EndT = 0.99f,
            Up = 0.02f, Down = 0.04f, Wobble = 0.22f, TrunkWobble = 0.8f, TipRadius = 0.2f, ChildRadius = 0.5f, TopShrink = 0.5f,
            Sides = 7, Flare = 0.7f, BrokenChance = 0.4f,
        };
        Kit.Grow(b, p, spec, Vector3.Zero, Lean(r, 0.12f), L0, trunkR, 0, null);
        Kit.Roots(b, p, trunkR, "bark", Vector3.One, 5);
        Kit.TreeMarkers(b, trunkR, L0 * 0.6f, new Vector3(0, H * 0.6f, 0), H * 0.3f);
    }

    /// <summary>A felled stump with a flat cut top and roots.</summary>
    public static void Stump(Blueprint b, Plan p)
    {
        var H = p.Height;
        var r = p.Structure;
        b.Mat("bark", Palette.BarkOak(p), 0.95f);
        b.Mat("wood_cut", Palette.CutWood(p), 0.85f);
        b.Mat("leaf", Col.Hsv(0.27f, 0.5f, 0.35f), 0.9f);
        var rad = H * r.Range(0.55f, 0.85f) * p.Girth;
        var n = 5;
        var pts = new Vector3[n + 1];
        var radii = new float[n + 1];
        for (var i = 0; i <= n; i++)
        {
            var t = (float)i / n;
            pts[i] = new Vector3(0, H * t, 0);
            radii[i] = rad * (1f + 0.35f * MathF.Pow(1f - t, 3f)) * r.Range(0.97f, 1.03f);
        }
        b.Stem("trunk", "bark", pts, radii, 10, Vector3.One, 2, top: Cap.Flat, capRole: "wood_cut");
        Kit.Roots(b, p, rad * 0.55f, "bark", Vector3.One, 5);
        var f = p.Foliage;
        for (var i = 0; i < 3; i++)
        {
            var az = f.Range(0, 6.28f);
            b.Blob("moss", "leaf", Kit.PolarY(az, rad * 1.05f, H * f.Range(0.1f, 0.5f)), new Vector3(rad * 0.28f, rad * 0.18f, rad * 0.28f), Quaternion.Identity, 1, 0.2f, (uint)i, Vector3.One, 0.2f, 1, floorY: 0f);
        }
        b.Collide("stump", Vector3.Zero, new Vector3(0, H, 0), rad * 1.1f, rad);
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, rad);
        b.Mark("harvest_wood", "harvest_wood", new Vector3(rad, H * 0.5f, 0), Vector3.UnitX, rad * 0.5f);
        b.Facts["trunk_radius"] = rad;
    }

    /// <summary>A fallen log lying along +X, with moss and branch stubs.</summary>
    public static void Log(Blueprint b, Plan p)
    {
        var L = p.Height;
        var r = p.Structure;
        b.Mat("bark", Palette.BarkOak(p) * 0.9f, 0.95f);
        b.Mat("wood_cut", Palette.CutWood(p), 0.85f);
        b.Mat("leaf", Col.Hsv(0.27f, 0.5f, 0.35f), 0.9f);
        var rad = L * r.Range(0.09f, 0.14f) * p.Girth;
        var n = 8;
        var pts = new Vector3[n + 1];
        var radii = new float[n + 1];
        for (var i = 0; i <= n; i++)
        {
            var t = (float)i / n;
            pts[i] = new Vector3(L * (t - 0.5f), rad * 0.95f + MathF.Sin(t * 3f) * 0.01f * L, MathF.Sin(t * 5f) * 0.015f * L);
            radii[i] = rad * (1.1f - 0.25f * t) * r.Range(0.97f, 1.03f);
        }
        b.Stem("trunk", "bark", pts, radii, 9, Vector3.One, 2, top: Cap.Flat, bottom: Cap.Flat, capRole: "wood_cut");
        var f = p.Foliage;
        for (var i = 0; i < 4; i++)
        {
            var t = f.Range(0.1f, 0.9f);
            var pos = pts[(int)(t * n)] + new Vector3(0, rad * 0.9f, 0);
            b.Blob("moss", "leaf", pos, new Vector3(L * 0.07f, rad * 0.25f, rad * 0.8f), Quaternion.Identity, 1, 0.2f, (uint)i, Vector3.One, 0.2f, 1);
        }
        for (var i = 0; i < 2; i++)
        {
            var t = f.Range(0.2f, 0.8f);
            var az = f.Range(0.4f, 2.4f);
            var s0 = pts[(int)(t * n)] + new Vector3(0, rad * 0.4f, 0);
            Vector3[] sp = [s0, s0 + new Vector3(MathF.Cos(az) * rad * 0.5f, rad * 0.5f, MathF.Sin(az) * rad * 0.5f), s0 + new Vector3(MathF.Cos(az) * rad * 1.2f, rad * 1.1f, MathF.Sin(az) * rad * 1.2f)];
            b.Stem("branches", "bark", sp, [rad * 0.22f, rad * 0.18f, rad * 0.12f], 5, Vector3.One, 1, top: Cap.Flat, capRole: "wood_cut");
        }
        b.Collide("log", pts[0], pts[n], rad * 1.05f, rad * 0.9f, 8);
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, rad);
        b.Mark("harvest_wood", "harvest_wood", pts[n / 2] + new Vector3(0, rad, 0), Vector3.UnitY, rad * 0.5f);
    }
}
