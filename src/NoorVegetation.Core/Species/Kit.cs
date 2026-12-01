using System.Numerics;
using NoorVegetation.Generation;
using NoorVegetation.Geometry;
using NoorVegetation.Model;

namespace NoorVegetation.Species;

/// <summary>How a branching skeleton grows: levels, children, lengths, angles and tropisms.</summary>
public sealed class BranchSpec
{
    public int Levels { get; set; } = 3;
    /// <summary>Children per branch, by the parent's level.</summary>
    public int[] Count { get; set; } = [5, 4];
    /// <summary>Child length as a fraction of the parent's, by the parent's level.</summary>
    public float[] Len { get; set; } = [0.7f, 0.6f];
    public float[] AngMin { get; set; } = [35f, 30f];
    public float[] AngMax { get; set; } = [65f, 60f];
    /// <summary>Where along the parent children emerge (0 base .. 1 tip).</summary>
    public float StartT { get; set; } = 0.35f;
    public float EndT { get; set; } = 0.95f;
    /// <summary>Upward drift per step, and gravity that grows along the branch (arching and drooping).</summary>
    public float Up { get; set; } = 0.05f;
    public float Down { get; set; }
    public float Wobble { get; set; } = 0.1f;
    public float TrunkWobble { get; set; } = 0.5f;
    /// <summary>Radius at the tip as a fraction of the base.</summary>
    public float TipRadius { get; set; } = 0.3f;
    /// <summary>A child's base radius relative to the parent's radius where it attaches.</summary>
    public float ChildRadius { get; set; } = 0.6f;
    /// <summary>Children get shorter towards the top of the parent (1 = no change).</summary>
    public float TopShrink { get; set; } = 0.75f;
    public float Flare { get; set; } = 0.5f;
    public float SegLen { get; set; } = 0.9f;
    public int MaxSegs { get; set; } = 6;
    public int TrunkSegs { get; set; } = 8;
    public int Sides { get; set; } = 8;
    public string Role { get; set; } = "bark";
    public Vector3 Tint { get; set; } = Vector3.One;
    /// <summary>Dark horizontal bark marks (birch).</summary>
    public bool Bands { get; set; }
    /// <summary>Chance that a side branch ends in a broken, flat cut (dead trees).</summary>
    public float BrokenChance { get; set; }
}

/// <summary>One grown branch, handed to the species so it can hang foliage on it.</summary>
public sealed record Branch(IReadOnlyList<Vector3> Pts, IReadOnlyList<float> Radii, int Level, float Length, bool IsLast);

public static class Kit
{
    public static Vector3 RandUnit(Rng r)
    {
        for (var i = 0; i < 8; i++)
        {
            var v = new Vector3(r.Range(-1, 1), r.Range(-1, 1), r.Range(-1, 1));
            var l = v.LengthSquared();
            if (l is > 0.01f and <= 1f) return v / MathF.Sqrt(l);
        }
        return Vector3.UnitX;
    }

    public static (Vector3 U, Vector3 V) Perp(Vector3 d)
    {
        var a = MathF.Abs(d.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY;
        var u = Vector3.Normalize(Vector3.Cross(d, a));
        return (u, Vector3.Cross(d, u));
    }

    public static float Rad(float deg) => deg * MathF.PI / 180f;

    /// <summary>Grows a branch and, recursively, its children; each branch becomes a tapered tube and is reported to
    /// <paramref name="on"/> so foliage can be placed. Deterministic: only the plan's structure stream is used.</summary>
    public static void Grow(Blueprint b, Plan p, BranchSpec s, Vector3 p0, Vector3 dir, float len, float r0, int level, Action<Branch>? on)
    {
        var r = p.Structure;
        var n = Math.Clamp((int)(len / s.SegLen) + 2, 3, s.MaxSegs);
        if (level == 0) n = Math.Max(n, s.TrunkSegs);
        var pts = new Vector3[n + 1];
        var radii = new float[n + 1];
        var step = len / n;
        var cur = p0;
        var d = Vector3.Normalize(dir);
        var wob = s.Wobble * (0.8f + 0.5f * p.Age) * (level == 0 ? s.TrunkWobble : 1f);
        for (var i = 0; i <= n; i++)
        {
            var t = (float)i / n;
            pts[i] = cur;
            var flare = level == 0 ? s.Flare * MathF.Pow(1f - t, 6f) : 0f;
            radii[i] = r0 * (1f - t * (1f - s.TipRadius)) * (1f + flare);
            d = Vector3.Normalize(d + RandUnit(r) * wob + new Vector3(0, s.Up - s.Down * t, 0));
            cur += d * step;
            if (level > 0)
            {
                var floor = 0.02f + r0 * (1f - MathF.Min(1f, t + 1f / n) * (1f - s.TipRadius)); // centre line stays a radius above ground
                if (cur.Y < floor) { cur.Y = floor; d.Y = MathF.Max(d.Y, 0f); }
            } // a low limb rests on the ground, it does not dig in
        }

        var lvl = Math.Min(level, s.Count.Length - 1);
        if (level < s.Levels - 1)
        {
            var cnt = s.Count[lvl];
            for (var k = 0; k < cnt; k++)
            {
                var t = Lerp(s.StartT, s.EndT, (k + r.Range(0.2f, 0.8f)) / cnt);
                var fi = t * n;
                var i0 = Math.Min((int)fi, n - 1);
                var f = fi - i0;
                var pos = Vector3.Lerp(pts[i0], pts[i0 + 1], f);
                var tan = Vector3.Normalize(pts[i0 + 1] - pts[i0]);
                var rAt = Lerp(radii[i0], radii[i0 + 1], f);
                var az = k * 2.39996f + level * 1.3f + r.Range(-0.4f, 0.4f);
                var ang = Rad(r.Range(s.AngMin[lvl], s.AngMax[lvl]));
                var (u, v) = Perp(tan);
                var child = Vector3.Normalize(tan * MathF.Cos(ang) + (u * MathF.Cos(az) + v * MathF.Sin(az)) * MathF.Sin(ang));
                var cl = len * s.Len[lvl] * Lerp(1f, s.TopShrink, t) * r.Range(0.85f, 1.15f);
                Grow(b, p, s, pos, child, cl, rAt * s.ChildRadius, level + 1, on);
            }
        }

        var broken = level >= 1 && s.BrokenChance > 0 && r.Chance(s.BrokenChance);
        var seed = (uint)(r.NextU64() & 0xFFFF);
        Func<int, float>? ringVar = s.Bands && level <= 1
            ? i => Noise.Hash(new Vector3(i * 0.37f, level, 1f), seed) < 0.22f ? 0.28f : 1f
            : null;
        var maxLod = level <= 1 ? 2 : level == 2 ? 1 : 0;
        b.Stem(level == 0 ? "trunk" : "branches", s.Role, pts, radii, Math.Max(4, s.Sides - level * 2), s.Tint, maxLod, ringVar,
            broken ? Cap.Flat : Cap.Point, Cap.None, broken ? "wood_cut" : null, vScale: 0.5f);
        on?.Invoke(new Branch(pts, radii, level, len, level == s.Levels - 1));
    }

    public static float Lerp(float a, float b, float t) => a + (b - a) * t;

    /// <summary>A lump of leaves, needles or fruit. Which LODs keep it depends on its size relative to the biggest lump.</summary>
    public static void Clump(Blueprint b, Plan p, Vector3 pos, float r, float maxR, string role = "leaf", float flatten = 0.8f,
        int detail = 1, float jitter = 0.16f, float bright = 1f, string part = "foliage", float floorY = float.NegativeInfinity, float ao = 0.3f)
    {
        var f = p.Foliage;
        var radii = new Vector3(r * f.Range(0.9f, 1.15f), r * flatten * f.Range(0.9f, 1.1f), r * f.Range(0.9f, 1.15f));
        var rot = Quaternion.CreateFromYawPitchRoll(f.Range(0, 6.28f), f.Range(-0.25f, 0.25f), f.Range(-0.25f, 0.25f));
        var seed = (uint)(f.NextU64() & 0xFFFFFF);
        var phase = f.Range(0, 1);
        var maxLod = r >= maxR * 0.6f ? 2 : r >= maxR * 0.3f ? 1 : 0;
        if (maxLod == 2 && (seed & 3) == 0) maxLod = 1; // a quarter of the big lumps drop out at LOD2 (the rest grow to cover)
        if (p.Cards && role is "leaf" or "needle")
        {
            var cnt = Math.Clamp((int)MathF.Round(6f + 5f * r / MathF.Max(maxR, 1e-3f)), 6, 11);
            b.Cards(part, role, role == "leaf" ? Texture.Atlas.Leaf : Texture.Atlas.Needle, pos, radii, rot, cnt, seed,
                Col.Tint(f, 0.1f) * bright, phase, maxLod, floorY, size: role == "leaf" ? 2.0f : 1.8f, ao: ao);
            return;
        }
        b.Blob(part, role, pos, radii, rot, detail, jitter, seed, Col.Tint(f, 0.1f) * bright, phase, maxLod, floorY, ao: ao);
    }

    /// <summary>Fills an ellipsoid (a crown, a bush dome) with lumps, biased towards its shell so the middle stays dark.</summary>
    public static void Crown(Blueprint b, Plan p, Vector3 center, Vector3 radii, int count, float clumpR, float flatten = 0.8f,
        string role = "leaf", float minY = 0f, int detail = 1, float jitter = 0.16f, float floorY = float.NegativeInfinity)
    {
        var f = p.Foliage;
        for (var i = 0; i < count; i++)
        {
            var y = 1f - 2f * (i + 0.5f) / count;
            var rad = MathF.Sqrt(MathF.Max(0f, 1f - y * y));
            var th = i * 2.39996f + f.Range(-0.3f, 0.3f);
            var dir = new Vector3(MathF.Cos(th) * rad, y, MathF.Sin(th) * rad);
            var pos = center + dir * radii * f.Range(0.55f, 1f);
            var cr = clumpR * f.Range(0.8f, 1.2f);
            if (pos.Y - cr * flatten < minY) pos.Y = minY + cr * flatten;
            Clump(b, p, pos, cr, clumpR * 1.2f, role, flatten, detail, jitter, 0.82f + 0.22f * (dir.Y * 0.5f + 0.5f), floorY: floorY);
        }
    }

    /// <summary>Buttress roots splaying from the foot of a trunk.</summary>
    public static void Roots(Blueprint b, Plan p, float trunkR, string role, Vector3 tint, int count)
    {
        var r = p.Structure;
        for (var i = 0; i < count; i++)
        {
            var az = i * 2f * MathF.PI / count + r.Range(-0.3f, 0.3f);
            var d = new Vector3(MathF.Cos(az), 0, MathF.Sin(az));
            var reach = r.Range(2.2f, 3.2f);
            Vector3[] pts =
            [
                d * trunkR * 0.4f + new Vector3(0, trunkR * 1.7f, 0),
                d * trunkR * 1.2f + new Vector3(0, trunkR * 0.75f, 0),
                d * trunkR * (1.2f + reach) * 0.55f + new Vector3(0, trunkR * 0.18f, 0),
                d * trunkR * reach + new Vector3(0, trunkR * 0.03f, 0),
            ];
            float[] radii = [trunkR * 0.46f, trunkR * 0.38f, trunkR * 0.22f, trunkR * 0.08f];
            b.Stem("roots", role, pts, radii, 5, tint, 1);
        }
    }

    /// <summary>The standard tree collision (trunk only) and markers.</summary>
    public static void TreeMarkers(Blueprint b, float trunkR, float trunkH, Vector3 crownCenter, float crownR)
    {
        b.Collide("trunk", Vector3.Zero, new Vector3(0, trunkH, 0), trunkR * 0.95f, trunkR * 0.75f);
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, trunkR);
        b.Mark("harvest_wood", "harvest_wood", new Vector3(trunkR * 1.05f, trunkR * 1.5f, 0), Vector3.UnitX, trunkR * 0.6f);
        b.Mark("canopy", "canopy", crownCenter, Vector3.UnitY, crownR);
        b.Mark("shelter", "shelter", new Vector3(0, 0, 0), Vector3.UnitY, crownR * 0.8f);
        b.Facts["trunk_height"] = trunkH;
        b.Facts["trunk_radius"] = trunkR;
        b.Facts["crown_radius"] = crownR;
        b.Facts["crown_center"] = new[] { crownCenter.X, crownCenter.Y, crownCenter.Z };
    }

    public static Vector3 PolarY(float angle, float radius, float y) => new(MathF.Cos(angle) * radius, y, MathF.Sin(angle) * radius);
}
