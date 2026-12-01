using System.Numerics;
using NoorVegetation.Generation;
using NoorVegetation.Geometry;
using NoorVegetation.Model;

namespace NoorVegetation.Species;

/// <summary>Bushes, shrubs, brambles, heather and ferns.</summary>
public static class Shrubs
{
    private static void Stems(Blueprint b, Plan p, Vector3 bark, int count, float height, float outward, float r0)
    {
        var r = p.Structure;
        for (var i = 0; i < count; i++)
        {
            var az = i * 2.39996f + r.Range(-0.3f, 0.3f);
            var dir = new Vector3(MathF.Cos(az), 0, MathF.Sin(az));
            var start = dir * r.Range(0f, height * 0.08f);
            var top = start + dir * outward * r.Range(0.5f, 1f) + new Vector3(0, height * r.Range(0.4f, 0.65f), 0);
            var mid = Vector3.Lerp(start, top, 0.5f) + new Vector3(0, 0.02f, 0) - dir * outward * 0.1f;
            b.Stem("stems", "bark", [start, mid, top], [r0 * 1.2f, r0, r0 * 0.5f], 5, bark, i % 2 == 0 ? 2 : 1);
        }
    }

    /// <summary>A rounded bush; with <paramref name="berries"/> it carries berries to harvest, and in spring it blossoms.</summary>
    public static void Bush(Blueprint b, Plan p, bool berries)
    {
        var H = p.Height;
        var f = p.Foliage;
        b.Mat("bark", Palette.BarkOak(p) * 0.9f, 0.95f);
        b.Mat("leaf", Palette.Leaf(p), 0.75f);
        b.Mat("berry", berries ? Col.Hsv(f.Pick([0.0f, 0.62f, 0.78f]), 0.8f, f.Range(0.5f, 0.8f)) : Palette.Petal(p.Look), 0.45f);
        b.Mat("blossom", Palette.Blossom(p.Look), 0.7f);
        var R = H * 0.8f * p.Structure.Range(0.9f, 1.15f);
        Stems(b, p, Vector3.One, 7, H, R * 0.3f, H * 0.014f);
        if (!p.Bare)
        {
            Kit.Crown(b, p, new Vector3(0, H * 0.48f, 0), new Vector3(R * 0.85f, H * 0.42f, R * 0.85f), p.Count(20), H * 0.22f, 0.8f, minY: 0f, jitter: 0.24f, floorY: 0f);
            Kit.Clump(b, p, new Vector3(0, H * 0.62f, 0), H * 0.24f, H * 0.3f, flatten: 0.8f, jitter: 0.24f, floorY: 0f);
            var dome = new Vector3(R * 0.72f, H * 0.4f, R * 0.72f);
            var cn = new Vector3(0, H * 0.48f, 0);
            if (berries && !p.Spring && p.Season != "winter")
            {
                for (var i = 0; i < p.Count(22); i++)
                {
                    var d = Kit.RandUnit(f);
                    d.Y = MathF.Abs(d.Y) * 0.8f + 0.05f;
                    var pos = cn + Vector3.Normalize(d) * dome;
                    b.Blob("fruit", "berry", pos, new Vector3(H * 0.022f), Quaternion.Identity, 0, 0f, (uint)i, Vector3.One, 0.5f, 1);
                    if (i < 4) b.Mark($"berry_{i}", "harvest_fruit", pos, Vector3.UnitY, H * 0.05f);
                }
            }
            else if (p.Spring)
            {
                for (var i = 0; i < p.Count(24); i++)
                {
                    var d = Kit.RandUnit(f);
                    d.Y = MathF.Abs(d.Y) * 0.8f + 0.05f;
                    b.Blob("flowers", "blossom", cn + Vector3.Normalize(d) * dome, new Vector3(H * 0.025f), Quaternion.Identity, 0, 0f, (uint)i, Vector3.One, 0.5f, 1);
                }
            }
        }
        b.Collide("body", new Vector3(0, 0, 0), new Vector3(0, H * 0.6f, 0), R * 0.5f, R * 0.35f);
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, R * 0.2f);
        b.Facts["crown_radius"] = R;
    }

    /// <summary>A slender multi-stemmed shrub with airy foliage.</summary>
    public static void Shrub(Blueprint b, Plan p)
    {
        var H = p.Height;
        var r = p.Structure;
        b.Mat("bark", Palette.BarkOak(p) * new Vector3(0.9f, 0.85f, 0.8f), 0.95f);
        b.Mat("wood_cut", Palette.CutWood(p), 0.9f);
        b.Mat("leaf", Palette.Leaf(p) * new Vector3(1.05f, 1.05f, 0.9f), 0.75f);
        var spec = new BranchSpec
        {
            Levels = 2, Count = [3], Len = [0.5f], AngMin = [25], AngMax = [50], StartT = 0.3f, EndT = 0.95f, Up = 0.04f, Wobble = 0.09f,
            TipRadius = 0.3f, ChildRadius = 0.6f, Sides = 5, SegLen = 0.5f, MaxSegs = 5, TrunkSegs = 5, Flare = 0.15f,
        };
        var stems = p.Count(7, 0.6f);
        for (var i = 0; i < stems; i++)
        {
            var az = i * 2.39996f + r.Range(-0.4f, 0.4f);
            var tilt = Kit.Rad(r.Range(8f, 28f));
            var dir = new Vector3(MathF.Sin(tilt) * MathF.Cos(az), MathF.Cos(tilt), MathF.Sin(tilt) * MathF.Sin(az));
            var start = new Vector3(MathF.Cos(az), 0, MathF.Sin(az)) * H * 0.04f;
            Kit.Grow(b, p, spec, start, dir, H * r.Range(0.62f, 0.8f), H * 0.011f, 0, br =>
            {
                if (p.Bare) return;
                Kit.Clump(b, p, br.Pts[^1], H * 0.1f * p.Foliage.Range(0.9f, 1.25f), H * 0.12f, floorY: H * 0.12f);
            });
        }
        if (!p.Bare) Kit.Crown(b, p, new Vector3(0, H * 0.62f, 0), new Vector3(H * 0.3f, H * 0.28f, H * 0.3f), p.Count(7), H * 0.1f, 0.85f, minY: H * 0.15f);
        b.Collide("body", Vector3.Zero, new Vector3(0, H * 0.7f, 0), H * 0.16f, H * 0.12f);
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, H * 0.1f);
        b.Facts["crown_radius"] = H * 0.4f;
    }

    /// <summary>Arching thorny canes with leaves and blackberries.</summary>
    public static void Bramble(Blueprint b, Plan p)
    {
        var H = p.Height;
        var r = p.Structure;
        var f = p.Foliage;
        b.Mat("bark", Col.Hsv(0.02f, 0.55f, 0.3f), 0.85f);
        b.Mat("leaf", Palette.Leaf(p) * new Vector3(0.95f, 1f, 0.9f), 0.75f);
        b.Mat("berry", Col.Hsv(0.8f, 0.6f, 0.2f), 0.35f);
        var canes = p.Count(6, 0.6f);
        for (var i = 0; i < canes; i++)
        {
            var az = i * 2.39996f + r.Range(-0.3f, 0.3f);
            var el = Kit.Rad(r.Range(55f, 80f));
            var len = H * r.Range(1.2f, 1.7f);
            var dir = new Vector3(MathF.Cos(el) * MathF.Cos(az), MathF.Sin(el), MathF.Cos(el) * MathF.Sin(az));
            var droop = r.Range(0.5f, 0.9f);
            var pts = new Vector3[8];
            var radii = new float[8];
            for (var k = 0; k < 8; k++)
            {
                var t = k / 7f;
                pts[k] = dir * len * t + new Vector3(0, -droop * len * t * t, 0);
                if (pts[k].Y < 0.02f) pts[k].Y = 0.02f;
                radii[k] = H * 0.014f * (1f - 0.7f * t);
            }
            b.Stem("stems", "bark", pts, radii, 5, Vector3.One, i % 2 == 0 ? 2 : 1);
            if (p.Bare) continue;
            for (var k = 2; k < 8; k += 2)
            {
                Kit.Clump(b, p, pts[k] + new Vector3(0, H * 0.04f, 0), H * 0.1f * f.Range(0.85f, 1.2f), H * 0.12f, flatten: 0.6f, floorY: 0.02f);
                if (!p.Spring && p.Season != "winter" && f.Chance(0.5))
                {
                    var bp = pts[k] + new Vector3(f.Range(-1, 1), -0.8f, f.Range(-1, 1)) * H * 0.05f;
                    b.Blob("fruit", "berry", bp, new Vector3(H * 0.025f), Quaternion.Identity, 1, 0.06f, (uint)(i * 8 + k), Vector3.One, 0.5f, 1);
                    b.Mark($"berry_{i}_{k}", "harvest_fruit", bp, Vector3.UnitY, H * 0.05f);
                }
            }
        }
        b.Collide("body", Vector3.Zero, new Vector3(0, H * 0.5f, 0), H * 0.55f, H * 0.4f);
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, H * 0.2f);
        b.Facts["crown_radius"] = H * 0.9f;
    }

    /// <summary>A low flowering mound (heather).</summary>
    public static void Heather(Blueprint b, Plan p)
    {
        var H = p.Height;
        var f = p.Foliage;
        b.Mat("bark", Palette.BarkOak(p) * 0.8f, 0.95f);
        b.Mat("leaf", Palette.Leaf(p) * new Vector3(0.75f, 0.85f, 0.8f), 0.8f);
        var flower = Col.Hsv(f.Range(0.82f, 0.94f), f.Range(0.45f, 0.62f), f.Range(0.62f, 0.8f));
        b.Mat("flower", flower, 0.7f);
        Kit.Crown(b, p, new Vector3(0, H * 0.42f, 0), new Vector3(H * 1.0f, H * 0.32f, H * 1.0f), p.Count(18), H * 0.26f, 0.6f, minY: 0f, jitter: 0.24f, floorY: 0f);
        if (p.Season is "summer" or "autumn" or "dry")
            for (var i = 0; i < p.Count(70); i++)
            {
                var a = f.Range(0, 6.28f);
                var rad = MathF.Sqrt(f.Range(0, 1f)) * H * 0.95f;
                var y = H * (0.45f + 0.5f * (1f - rad / (H * 1.0f)));
                b.Blob("flowers", "flower", new Vector3(MathF.Cos(a) * rad, y, MathF.Sin(a) * rad), new Vector3(H * 0.04f, H * 0.07f, H * 0.04f), Quaternion.Identity, 0, 0f, (uint)i, Vector3.One, 0.5f, 0);
            }
        b.Collide("body", Vector3.Zero, new Vector3(0, H * 0.5f, 0), H * 0.7f, H * 0.4f);
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, H * 0.3f);
        b.Facts["crown_radius"] = H;
    }

    /// <summary>A fern: a rosette of arching, feathery fronds.</summary>
    public static void Fern(Blueprint b, Plan p)
    {
        var H = p.Height;
        var r = p.Structure;
        b.Mat("frond", Palette.Leaf(p) * new Vector3(0.85f, 1.05f, 0.8f), 0.7f, doubleSided: true);
        b.Mat("frond_stem", Palette.Leaf(p) * new Vector3(0.8f, 0.9f, 0.6f), 0.75f, doubleSided: true);
        var n = p.Count(11, 0.6f);
        for (var i = 0; i < n; i++)
        {
            var t = (float)i / (n - 1);
            var az = i * 2.39996f;
            var el = Kit.Rad(Kit.Lerp(64f, 20f, MathF.Pow(t, 0.7f)) + r.Range(-5f, 5f));
            var len = H * Kit.Lerp(0.95f, 1.3f, t) * r.Range(0.9f, 1.1f);
            var tint = Col.Tint(p.Foliage, 0.14f);
            var k = i;
            if (p.Cards)
            {
                b.Strip("foliage", "frond", Texture.Atlas.Fern, new Vector3(0, H * 0.04f, 0), az, el, len, len * 0.5f, Kit.Lerp(0.35f, 0.75f, t), tint, 0.1f * (k % 5), 2, segs: 4, fold: 0.15f);
                continue;
            }
            b.Add("foliage", 2, c => Prims.Frond(c, "frond", "frond_stem", new Vector3(0, H * 0.04f, 0), az, el, len, len * 0.2f, Kit.Lerp(0.35f, 0.75f, t), 16, 0.3f, tint, 0.8f, 1f, 0.55f));
        }
        b.Collide("body", Vector3.Zero, new Vector3(0, H * 0.4f, 0), H * 0.3f, H * 0.3f);
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, H * 0.2f);
        b.Facts["crown_radius"] = H * 0.9f;
    }
}
