using System.Numerics;
using NoorVegetation.Generation;
using NoorVegetation.Geometry;
using NoorVegetation.Model;

namespace NoorVegetation.Species;

/// <summary>
/// Plants of ponds, banks and the sea floor. The water surface is y = 0: floating plants sit on it, emergent plants
/// rise out of it, submerged plants grow up from a root that is meant to sit at the bottom (the metadata says which).
/// </summary>
public static class Aquatic
{
    private static void WaterMarkers(Blueprint b, string mode, float radius, float height)
    {
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, radius * 0.2f);
        b.Mark("waterline", "waterline", Vector3.Zero, Vector3.UnitY, radius);
        b.Facts["water_mode"] = mode;
        b.Facts["crown_radius"] = radius;
        b.Facts["water_depth_min"] = mode == "submerged" ? height : 0f;
    }

    private static void PetalRing(Blueprint b, Plan p, Vector3 at, float scale, string role, int outer, Vector3 up)
    {
        var f = p.Foliage;
        for (var ring = 0; ring < 2; ring++)
        {
            var n = ring == 0 ? outer : outer * 3 / 4;
            for (var i = 0; i < n; i++)
            {
                var a = i * 2f * MathF.PI / n + ring * 0.3f;
                var lift = ring == 0 ? 0.55f : 1.1f;
                var fwd = new Vector3(MathF.Cos(a), lift, MathF.Sin(a));
                b.Leaf("flowers", role, at + up * scale * 0.01f * ring, fwd, Vector3.Normalize(up + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * -0.35f),
                    scale * (ring == 0 ? 0.9f : 0.7f), scale * 0.38f, 8, 0.35f, 0f, Vector3.One * f.Range(0.94f, 1.04f), 0.4f, 1, 0.5f, baseAtCenter: true);
            }
        }
        b.Blob("flowers", "flower_center", at + up * scale * 0.12f, new Vector3(scale * 0.2f, scale * 0.14f, scale * 0.2f), Quaternion.Identity, 1, 0.05f, 5, Vector3.One, 0.4f, 2, ao: 0f);
    }

    private static void Mats(Blueprint b, Plan p)
    {
        b.Mat("water_leaf", Col.Hsv(p.Look.Range(0.28f, 0.34f), 0.55f, 0.4f), 0.35f, doubleSided: true);
        b.Mat("petal", p.Look.Chance(0.5) ? Col.Hsv(0.14f, 0.04f, 0.97f) : Col.Hsv(0.93f, 0.4f, 0.95f), 0.55f, doubleSided: true);
        b.Mat("flower_center", Col.Hsv(0.12f, 0.9f, 0.9f), 0.6f);
        b.Mat("stem", Col.Hsv(0.28f, 0.45f, 0.42f), 0.7f);
    }

    /// <summary>Floating lily pads with a flower or two. Height is the patch radius.</summary>
    public static void LilyPads(Blueprint b, Plan p)
    {
        var R = p.Height;
        var f = p.Foliage;
        Mats(b, p);
        var placed = new List<(Vector2 pos, float r)>();
        var want = p.Count(7, 0.5f);
        for (var tries = 0; tries < 200 && placed.Count < want; tries++)
        {
            var a = f.Range(0, 6.28f);
            var d = MathF.Sqrt(f.Range(0, 1f)) * R * 0.85f;
            var pos = new Vector2(MathF.Cos(a) * d, MathF.Sin(a) * d);
            var rad = f.Range(0.5f, 1f) * R * 0.3f + 0.06f;
            if (placed.Any(q => Vector2.Distance(q.pos, pos) < (q.r + rad) * 0.95f)) continue;
            placed.Add((pos, rad));
        }
        for (var i = 0; i < placed.Count; i++)
        {
            var (pos, rad) = placed[i];
            var yaw = f.Range(0, 6.28f);
            var tilt = new Vector3(f.Range(-0.08f, 0.08f), 1f, f.Range(-0.08f, 0.08f));
            b.Leaf("pads", "water_leaf", new Vector3(pos.X, 0.012f, pos.Y), new Vector3(MathF.Cos(yaw), 0, MathF.Sin(yaw)), tilt, rad * 2f, rad * 2f, 22,
                0.12f, 0.5f, Col.Tint(f, 0.14f), f.Range(0, 1), 2, 0.25f, edgeTint: 1.12f);
        }
        var flowers = p.Season is "winter" ? 0 : Math.Min(placed.Count, 1 + (int)(R * 1.2f));
        for (var i = 0; i < flowers; i++)
        {
            var (pos, rad) = placed[(i * 3 + 1) % placed.Count];
            PetalRing(b, p, new Vector3(pos.X + rad * 0.3f, 0.03f, pos.Y), MathF.Max(0.07f, rad * 0.4f), "petal", 10, Vector3.UnitY);
            b.Mark($"flower_{i}", "harvest_fruit", new Vector3(pos.X + rad * 0.3f, 0.06f, pos.Y), Vector3.UnitY, 0.08f);
        }
        WaterMarkers(b, "floating", R, 0f);
    }

    /// <summary>Lotus: tall stalks lifting big funnel leaves and a large flower out of the water.</summary>
    public static void Lotus(Blueprint b, Plan p)
    {
        var H = p.Height;
        var f = p.Foliage;
        Mats(b, p);
        var n = p.Count(4, 0.6f);
        for (var i = 0; i < n; i++)
        {
            var a = i * 2.39996f;
            var d = MathF.Sqrt((i + 0.5f) / n) * H * 0.55f;
            var at = new Vector3(MathF.Cos(a) * d, 0, MathF.Sin(a) * d);
            var h = H * f.Range(0.65f, 1f);
            var lean = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * H * f.Range(0.05f, 0.18f);
            var top = at + lean + new Vector3(0, h, 0);
            Vector3[] pts = [at, at + lean * 0.2f + new Vector3(0, h * 0.35f, 0), at + lean * 0.6f + new Vector3(0, h * 0.7f, 0), top];
            b.Stem("stalks", "stem", pts, [0.012f, 0.011f, 0.01f, 0.009f], 5, Col.Tint(f, 0.1f), 1);
            if (i == 0 && p.Season != "winter")
            {
                PetalRing(b, p, top, H * 0.18f, "petal", 12, Vector3.UnitY);
                b.Mark("flower", "harvest_fruit", top + new Vector3(0, H * 0.05f, 0), Vector3.UnitY, 0.1f);
            }
            else
            {
                var up = Vector3.Normalize(new Vector3(f.Range(-0.15f, 0.15f), 1f, f.Range(-0.15f, 0.15f)));
                b.Leaf("leaves", "water_leaf", top, new Vector3(1, 0, 0), up, H * 0.5f, H * 0.5f, 18, 0.4f, 0f, Col.Tint(f, 0.12f), f.Range(0, 1), 2, 0.6f, edgeTint: 1.1f);
            }
        }
        for (var i = 0; i < 3; i++)
        {
            var a = i * 2.1f + 0.4f;
            var rad = H * f.Range(0.12f, 0.2f);
            var c = new Vector3(MathF.Cos(a) * H * 0.9f, 0.012f, MathF.Sin(a) * H * 0.9f);
            b.Leaf("pads", "water_leaf", c, new Vector3(MathF.Cos(a), 0, MathF.Sin(a)), Vector3.UnitY, rad * 2, rad * 2, 20, 0.1f, 0.45f, Col.Tint(f, 0.1f), 0.3f, 1, 0.2f);
        }
        WaterMarkers(b, "emergent", H, 0f);
    }

    /// <summary>Cattails: strap leaves, tall stalks and brown seed heads.</summary>
    public static void Cattail(Blueprint b, Plan p)
    {
        var H = p.Height;
        var f = p.Foliage;
        b.Mat("grass", Palette.Grass(p) * new Vector3(0.9f, 1f, 0.85f), 0.75f, doubleSided: true);
        b.Mat("stem", Palette.Grass(p) * new Vector3(0.9f, 1f, 0.8f), 0.75f);
        b.Mat("cattail_head", Col.Hsv(0.07f, 0.65f, 0.26f), 0.9f);
        var n = p.Count(8, 0.5f);
        for (var i = 0; i < n; i++)
        {
            var a = i * 2.39996f;
            var d = MathF.Sqrt((i + 0.5f) / n) * H * 0.18f;
            var at = new Vector3(MathF.Cos(a) * d, 0, MathF.Sin(a) * d);
            var h = H * f.Range(0.72f, 1f);
            var lean = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * h * f.Range(0.02f, 0.1f);
            var top = at + lean + new Vector3(0, h, 0);
            b.Stem("stalks", "stem", [at, Vector3.Lerp(at, top, 0.5f) + lean * 0.1f, top], [0.008f, 0.0075f, 0.006f], 4, Col.Tint(f, 0.1f), 1);
            var headH = H * 0.1f;
            var dir = Vector3.Normalize(top - Vector3.Lerp(at, top, 0.5f));
            var rot = Quaternion.CreateFromAxisAngle(Vector3.Normalize(Vector3.Cross(Vector3.UnitY, dir) + new Vector3(1e-4f)), MathF.Acos(Math.Clamp(dir.Y, -1f, 1f)));
            Vector2[] prof = [new(0, 0), new(headH * 0.12f, headH * 0.03f), new(headH * 0.15f, headH * 0.3f), new(headH * 0.15f, headH * 0.8f), new(headH * 0.09f, headH * 0.97f), new(0, headH)];
            b.Lathe("heads", "cattail_head", top - dir * headH * 0.4f, rot, prof, 6, Col.Tint(f, 0.08f), 0.5f, 1);
            if (i < 3) b.Mark($"head_{i}", "harvest_fruit", top, Vector3.UnitY, headH);
        }
        for (var i = 0; i < p.Count(8, 0.5f); i++)
        {
            var a = f.Range(0, 6.28f);
            var d = f.Range(0, H * 0.2f);
            b.Blade("blades", "grass", new Vector3(MathF.Cos(a) * d, 0, MathF.Sin(a) * d), a, Kit.Rad(f.Range(66f, 84f)), H * f.Range(0.6f, 0.95f), H * 0.028f, f.Range(0.2f, 0.55f), Col.Tint(f, 0.14f), f.Range(0, 1), i % 2 == 0 ? 2 : 1, fold: 0.25f);
        }
        WaterMarkers(b, "emergent", H * 0.5f, 0f);
    }

    /// <summary>Reeds: stiff, tall blades with feathery plumes.</summary>
    public static void Reeds(Blueprint b, Plan p)
    {
        var H = p.Height;
        var f = p.Foliage;
        b.Mat("grass", Palette.Grass(p) * new Vector3(1.05f, 1.05f, 0.85f), 0.75f, doubleSided: true);
        b.Mat("plume", Col.Hsv(0.1f, 0.35f, 0.6f), 0.8f);
        b.Mat("stem", Palette.Grass(p), 0.8f);
        var n = p.Count(18, 0.5f);
        for (var i = 0; i < n; i++)
        {
            var a = f.Range(0, 6.28f);
            var d = MathF.Sqrt(f.Range(0, 1f)) * H * 0.2f;
            var at = new Vector3(MathF.Cos(a) * d, 0, MathF.Sin(a) * d);
            var len = H * f.Range(0.7f, 1f);
            b.Blade("blades", "grass", at, a + 0.4f, Kit.Rad(f.Range(76f, 88f)), len, 0.022f + H * 0.006f, f.Range(0.12f, 0.5f), Col.Tint(f, 0.15f), f.Range(0, 1), i % 3 == 0 ? 2 : i % 3 == 1 ? 1 : 0, fold: 0.2f);
        }
        if (p.Season is "summer" or "autumn" or "dry")
            for (var i = 0; i < p.Count(5); i++)
            {
                var a = f.Range(0, 6.28f);
                var d = f.Range(0, H * 0.15f);
                var at = new Vector3(MathF.Cos(a) * d, 0, MathF.Sin(a) * d);
                var h = H * f.Range(0.85f, 1.05f);
                var lean = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * h * 0.06f;
                var top = at + lean + new Vector3(0, h, 0);
                b.Stem("stalks", "stem", [at, Vector3.Lerp(at, top, 0.5f), top], [0.006f, 0.0055f, 0.004f], 4, Vector3.One, 1);
                b.Blob("plumes", "plume", top + new Vector3(0, H * 0.06f, 0), new Vector3(H * 0.022f, H * 0.085f, H * 0.022f), Quaternion.Identity, 1, 0.12f, (uint)i, Col.Tint(f, 0.1f), 0.5f, 1, ao: 0f);
            }
        WaterMarkers(b, "emergent", H * 0.5f, 0f);
    }

    /// <summary>Kelp: long wavy ribbons from a holdfast. Submerged; the root sits on the sea floor.</summary>
    public static void Kelp(Blueprint b, Plan p)
    {
        var H = p.Height;
        var f = p.Foliage;
        b.Mat("kelp", Col.Hsv(f.Range(0.12f, 0.17f), 0.6f, f.Range(0.34f, 0.46f)), 0.5f, doubleSided: true);
        b.Mat("holdfast", Col.Hsv(0.08f, 0.5f, 0.28f), 0.9f);
        b.Mat("bladder", Col.Hsv(0.14f, 0.55f, 0.55f), 0.4f);
        b.Blob("holdfast", "holdfast", new Vector3(0, H * 0.012f, 0), new Vector3(H * 0.04f, H * 0.02f, H * 0.04f), Quaternion.Identity, 1, 0.25f, 3, Vector3.One, 0.5f, 2, floorY: 0f);
        var n = p.Count(4, 0.5f);
        for (var i = 0; i < n; i++)
        {
            var a = i * 2.39996f;
            var d = H * 0.012f;
            var at = new Vector3(MathF.Cos(a) * d, 0.01f, MathF.Sin(a) * d);
            b.Blade("fronds", "kelp", at, a, Kit.Rad(f.Range(80f, 89f)), H * f.Range(0.75f, 1f), 0.13f + H * 0.02f, 0.04f, Col.Tint(f, 0.12f), f.Range(0, 1), 2,
                swayMul: 1f, wave: 0.07f, waveFreq: f.Range(5f, 8f), wavePhase: f.Range(0, 6f), twist: f.Range(-1.4f, 1.4f), segs: 9, endWidth: 0.5f);
            if (i < 3)
                b.Blob("bladders", "bladder", at + new Vector3(0, H * 0.78f, 0), new Vector3(0.035f), Quaternion.Identity, 1, 0.1f, (uint)i, Vector3.One, 0.5f, 1);
        }
        WaterMarkers(b, "submerged", H * 0.3f, H);
    }

    /// <summary>Seagrass / pond weed: a dense tuft of long thin wavy blades.</summary>
    public static void Seagrass(Blueprint b, Plan p)
    {
        var H = p.Height;
        var f = p.Foliage;
        b.Mat("seagrass", Col.Hsv(f.Range(0.23f, 0.3f), 0.6f, f.Range(0.42f, 0.55f)), 0.45f, doubleSided: true);
        var n = p.Count(34, 0.5f);
        for (var i = 0; i < n; i++)
        {
            var a = f.Range(0, 6.28f);
            var d = MathF.Sqrt(f.Range(0, 1f)) * H * 0.25f;
            b.Blade("blades", "seagrass", new Vector3(MathF.Cos(a) * d, 0, MathF.Sin(a) * d), a, Kit.Rad(f.Range(76f, 89f)), H * f.Range(0.5f, 1f), 0.014f + H * 0.012f, f.Range(0.05f, 0.4f),
                Col.Tint(f, 0.14f), f.Range(0, 1), i % 3 == 0 ? 2 : i % 3 == 1 ? 1 : 0, wave: 0.1f, waveFreq: f.Range(3f, 6f), wavePhase: f.Range(0, 6f), segs: 5);
        }
        WaterMarkers(b, "submerged", H * 0.4f, H);
    }
}
