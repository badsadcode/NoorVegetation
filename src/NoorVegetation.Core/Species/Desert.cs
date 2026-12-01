using System.Numerics;
using NoorVegetation.Generation;
using NoorVegetation.Geometry;
using NoorVegetation.Model;

namespace NoorVegetation.Species;

/// <summary>Cacti and succulents, plus mushrooms and bamboo.</summary>
public static class Desert
{
    private static Vector3 CactusGreen(Plan p) => Col.Hsv(p.Look.Range(0.30f, 0.37f), p.Look.Range(0.38f, 0.5f), p.Look.Range(0.38f, 0.5f));

    /// <summary>Saguaro: a ribbed column with up-curving arms.</summary>
    public static void Saguaro(Blueprint b, Plan p)
    {
        var H = p.Height;
        var r = p.Structure;
        b.Mat("cactus", CactusGreen(p), 0.65f);
        b.Mat("flower", Col.Hsv(0.14f, 0.05f, 0.97f), 0.6f);
        var R = H * 0.065f * p.Girth;
        var ribs = 10;
        var prof = new List<Vector2>();
        for (var i = 0; i <= 14; i++)
        {
            var t = i / 14f;
            var rad = t < 0.04f ? R * (0.7f + 7.5f * t) : t > 0.88f ? R * MathF.Sqrt(MathF.Max(0f, 1f - MathF.Pow((t - 0.88f) / 0.12f, 2f)) + 0.0004f) : R;
            prof.Add(new Vector2(rad, H * t));
        }
        b.Lathe("body", "cactus", Vector3.Zero, Quaternion.Identity, prof, ribs, Vector3.One, 0.2f, 2, 0.5f, ribs, 0.09f);
        var arms = r.Int(1, 4);
        for (var i = 0; i < arms; i++)
        {
            var az = i * 2.39996f + r.Range(-0.4f, 0.4f);
            var dir = new Vector3(MathF.Cos(az), 0, MathF.Sin(az));
            var h0 = H * r.Range(0.3f, 0.6f);
            var reach = R * r.Range(3.2f, 4.5f);
            var up = H * r.Range(0.25f, 0.4f);
            var rad = R * r.Range(0.5f, 0.62f);
            var pts = new List<Vector3>();
            var radii = new List<float>();
            for (var k = 0; k <= 8; k++)
            {
                var t = k / 8f;
                var outT = MathF.Min(1f, t * 2f);
                var upT = MathF.Max(0f, t * 2f - 1f);
                var horizontal = MathF.Sin(outT * MathF.PI * 0.5f);
                pts.Add(dir * (R * 0.5f + reach * horizontal) + new Vector3(0, h0 + R * 0.3f * outT + up * upT * upT * 0.5f + up * upT * 0.5f, 0));
                radii.Add(rad);
            }
            b.Stem("arms", "cactus", pts, radii, 8, Vector3.One, 2, ringVar: null, top: Cap.Point);
        }
        if (p.Season is "spring" or "summer")
            for (var i = 0; i < 3; i++)
                b.Blob("flowers", "flower", new Vector3(MathF.Cos(i * 2.1f) * R * 0.4f, H * 1.0f, MathF.Sin(i * 2.1f) * R * 0.4f), new Vector3(R * 0.22f, R * 0.12f, R * 0.22f), Quaternion.Identity, 1, 0.1f, (uint)i, Vector3.One, 0.5f, 1, ao: 0f);
        b.Collide("trunk", Vector3.Zero, new Vector3(0, H * 0.96f, 0), R * 1.05f, R * 0.9f);
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, R);
        b.Mark("harvest_water", "harvest_fruit", new Vector3(R * 1.1f, H * 0.5f, 0), Vector3.UnitX, R * 0.5f);
        b.Facts["crown_radius"] = R * 5f;
        b.Facts["trunk_radius"] = R;
    }

    /// <summary>A squat ribbed barrel cactus with a ring of flowers.</summary>
    public static void BarrelCactus(Blueprint b, Plan p)
    {
        var H = p.Height;
        var f = p.Foliage;
        b.Mat("cactus", CactusGreen(p) * new Vector3(0.95f, 1.05f, 0.9f), 0.65f);
        b.Mat("flower", Col.Hsv(f.Pick([0.0f, 0.12f, 0.9f]), 0.8f, 0.95f), 0.6f);
        var R = H * 0.55f;
        var prof = new List<Vector2>();
        for (var i = 0; i <= 12; i++)
        {
            var t = i / 12f;
            var y = H * t;
            var e = (t - 0.5f) * 2f;
            prof.Add(new Vector2(R * MathF.Sqrt(MathF.Max(1f - e * e, 0.0004f)), y));
        }
        b.Lathe("body", "cactus", Vector3.Zero, Quaternion.Identity, prof, 14, Vector3.One, 0.2f, 2, 0.4f, 14, 0.11f);
        if (p.Season is "spring" or "summer")
            for (var i = 0; i < 6; i++)
            {
                var a = i * 2f * MathF.PI / 6f;
                b.Blob("flowers", "flower", new Vector3(MathF.Cos(a) * R * 0.38f, H * 0.97f, MathF.Sin(a) * R * 0.38f), new Vector3(R * 0.13f, R * 0.07f, R * 0.13f), Quaternion.Identity, 1, 0.1f, (uint)i, Vector3.One, 0.5f, 1, ao: 0f);
            }
        b.Collide("body", Vector3.Zero, new Vector3(0, H * 0.9f, 0), R * 0.8f, R * 0.5f);
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, R);
        b.Facts["crown_radius"] = R;
    }

    /// <summary>Prickly pear: stacked flat pads with red fruit.</summary>
    public static void PricklyPear(Blueprint b, Plan p)
    {
        var H = p.Height;
        var r = p.Structure;
        b.Mat("cactus", CactusGreen(p) * new Vector3(0.85f, 1.1f, 0.95f), 0.6f);
        b.Mat("fruit", Col.Hsv(0.97f, 0.75f, 0.7f), 0.5f);
        var padW = H * 0.3f;
        var count = 0;
        void Pad(Vector3 at, float yaw, float tilt, float scale, int depth)
        {
            // A pad is a flat ellipsoid: x wide, y tall, z thin; it leans sideways by rolling about z.
            var rot = Quaternion.CreateFromYawPitchRoll(yaw, 0f, 0f) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, tilt);
            var radii = new Vector3(padW * 0.5f * scale, padW * 0.65f * scale, padW * 0.09f * scale);
            var c = at + Vector3.Transform(new Vector3(0, radii.Y * 0.8f, 0), rot);
            var id = count++;
            b.Blob("pads", "cactus", c, radii, rot, 1, 0.06f, (uint)id, Col.Tint(p.Foliage, 0.1f), 0.5f, depth <= 1 ? 2 : 1, floorY: depth == 0 ? 0f : float.NegativeInfinity);
            if (depth >= 3) return;
            var kids = depth == 0 ? 3 : 2;
            for (var k = 0; k < kids; k++)
            {
                var a = r.Range(-0.9f, 0.9f);
                var top = c + Vector3.Transform(new Vector3(0, radii.Y * 0.85f, 0), rot);
                var edge = Vector3.Transform(new Vector3(a * radii.X * 0.9f, 0, 0), rot);
                Pad(top + edge - Vector3.Transform(new Vector3(0, radii.Y * 0.25f * scale, 0), rot), yaw + r.Range(-1.2f, 1.2f), a * 0.8f + tilt * 0.3f, scale * r.Range(0.82f, 0.95f), depth + 1);
                if (p.Season is "summer" or "autumn" && depth >= 1 && r.Chance(0.6))
                {
                    var fp = top + new Vector3(r.Range(-1, 1), 0.2f, r.Range(-1, 1)) * padW * 0.18f;
                    b.Blob("fruit", "fruit", fp, new Vector3(padW * 0.09f, padW * 0.13f, padW * 0.09f), Quaternion.Identity, 1, 0.06f, (uint)(id * 7 + k), Vector3.One, 0.5f, 1);
                    b.Mark($"fruit_{id}_{k}", "harvest_fruit", fp, Vector3.UnitY, padW * 0.1f);
                }
            }
        }
        Pad(Vector3.Zero, r.Range(0, 6.28f), r.Range(-0.1f, 0.1f), 1f, 0);
        b.Collide("body", Vector3.Zero, new Vector3(0, H * 0.5f, 0), padW * 0.55f, padW * 0.45f);
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, padW * 0.5f);
        b.Facts["crown_radius"] = H * 0.7f;
    }

    /// <summary>Agave: a stiff rosette of thick, pointed blades.</summary>
    public static void Agave(Blueprint b, Plan p)
    {
        var H = p.Height;
        var r = p.Structure;
        b.Mat("agave", Col.Hsv(r.Range(0.40f, 0.46f), r.Range(0.25f, 0.38f), r.Range(0.46f, 0.58f)), 0.55f, doubleSided: true);
        var n = p.Count(26, 0.6f);
        for (var i = 0; i < n; i++)
        {
            var t = (float)i / (n - 1);
            var az = i * 2.39996f;
            var el = Kit.Rad(Kit.Lerp(88f, 22f, MathF.Pow(t, 0.9f)) + r.Range(-4f, 4f));
            var len = H * Kit.Lerp(0.7f, 1.15f, MathF.Sin(t * MathF.PI * 0.6f)) * r.Range(0.9f, 1.05f);
            b.Blade("blades", "agave", new Vector3(0, H * 0.04f, 0), az, el, len, H * 0.19f, Kit.Lerp(0.04f, 0.28f, t), Col.Tint(p.Foliage, 0.1f), 0.2f,
                maxLod: t < 0.5f ? 2 : 1, swayMul: 0.15f, fold: 0.3f, segs: 5);
        }
        b.Collide("body", Vector3.Zero, new Vector3(0, H * 0.5f, 0), H * 0.45f, H * 0.3f);
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, H * 0.3f);
        b.Facts["crown_radius"] = H * 0.9f;
    }

    /// <summary>One to three toadstools: a stem and a domed cap, red with white spots or plain brown.</summary>
    public static void Mushroom(Blueprint b, Plan p)
    {
        var H = p.Height;
        var f = p.Foliage;
        var spotted = p.Look.Chance(0.55);
        b.Mat("mushroom_stem", Col.Hsv(0.11f, 0.08f, 0.9f), 0.7f);
        b.Mat("mushroom_cap", spotted ? Col.Hsv(0.0f, 0.82f, 0.78f) : Col.Hsv(0.07f, 0.55f, 0.42f), 0.4f);
        b.Mat("mushroom_spot", Col.Hsv(0.13f, 0.06f, 0.97f), 0.6f);
        b.Mat("mushroom_gill", Col.Hsv(0.1f, 0.2f, 0.78f), 0.8f);
        var n = p.Count(3, 0.4f);
        n = Math.Max(1, Math.Min(n, 1 + (int)(p.Structure.Range(0f, 2.99f))));
        for (var i = 0; i < n; i++)
        {
            var a = i * 2.39996f;
            var d = i == 0 ? 0f : H * 0.55f;
            var at = new Vector3(MathF.Cos(a) * d, 0, MathF.Sin(a) * d);
            var s = i == 0 ? 1f : f.Range(0.5f, 0.75f);
            var h = H * s;
            var capR = h * 0.5f;
            var tilt = Quaternion.CreateFromYawPitchRoll(0, f.Range(-0.12f, 0.12f), f.Range(-0.12f, 0.12f));
            Vector2[] stem = [new(h * 0.1f, 0), new(h * 0.085f, h * 0.3f), new(h * 0.07f, h * 0.65f), new(h * 0.075f, h * 0.7f), new(0f, h * 0.7f)];
            b.Lathe("stems", "mushroom_stem", at, tilt, stem, 8, Vector3.One, 0.5f, 2);
            var capBase = h * 0.66f;
            Vector2[] cap =
            [
                new(capR * 0.2f, 0f), new(capR * 0.75f, capBase * 0.0f + h * 0.01f), new(capR * 1.0f, h * 0.06f), new(capR * 0.95f, h * 0.15f),
                new(capR * 0.75f, h * 0.24f), new(capR * 0.45f, h * 0.3f), new(capR * 0.15f, h * 0.33f), new(0f, h * 0.34f),
            ];
            b.Lathe("caps", "mushroom_cap", at + Vector3.Transform(new Vector3(0, capBase, 0), tilt), tilt, cap, 10, Col.Tint(f, 0.08f), 0.5f, 2);
            Vector2[] gill = [new(capR * 0.2f, h * 0.0f), new(capR * 0.95f, h * 0.06f)];
            b.Lathe("caps", "mushroom_gill", at + Vector3.Transform(new Vector3(0, capBase - 0.002f, 0), tilt), tilt, [new(0f, 0f), new(capR * 0.97f, h * 0.045f)], 10, Vector3.One * 0.8f, 0.5f, 1);
            if (spotted)
                for (var k = 0; k < 6; k++)
                {
                    var ang = k * 2.39996f;
                    var rr = capR * f.Range(0.25f, 0.75f);
                    var y = h * 0.33f * (1f - MathF.Pow(rr / capR, 2f)) + h * 0.1f;
                    var pos = at + Vector3.Transform(new Vector3(MathF.Cos(ang) * rr, capBase + y, MathF.Sin(ang) * rr), tilt);
                    b.Blob("caps", "mushroom_spot", pos, new Vector3(capR * 0.09f, capR * 0.04f, capR * 0.09f), tilt, 0, 0f, (uint)k, Vector3.One, 0.5f, 1, ao: 0f);
                }
            b.Mark($"mushroom_{i}", "harvest_fruit", at + new Vector3(0, h * 0.5f, 0), Vector3.UnitY, h * 0.3f);
        }
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, H * 0.3f);
        b.Facts["crown_radius"] = H * 0.8f;
    }

    /// <summary>A clump of bamboo culms with jointed nodes and drooping leaf sprays near the top.</summary>
    public static void Bamboo(Blueprint b, Plan p)
    {
        var H = p.Height;
        var r = p.Structure;
        var f = p.Foliage;
        b.Mat("culm", Col.Hsv(r.Range(0.19f, 0.25f), r.Range(0.45f, 0.58f), r.Range(0.5f, 0.62f)), 0.5f);
        b.Mat("leaf", Palette.Leaf(p) * new Vector3(1.05f, 1.1f, 0.85f), 0.65f, doubleSided: true);
        var culms = p.Count(6, 0.5f);
        var maxTop = 0f;
        for (var i = 0; i < culms; i++)
        {
            var a = i * 2.39996f;
            var d = MathF.Sqrt((i + 0.5f) / culms) * H * 0.12f;
            var at = new Vector3(MathF.Cos(a) * d, 0, MathF.Sin(a) * d);
            var h = H * r.Range(0.7f, 1f);
            var rad = H * 0.0065f * r.Range(0.85f, 1.2f) * p.Girth;
            var nodes = Math.Max(5, (int)(h / 0.42f));
            var lean = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * h * r.Range(0.03f, 0.12f);
            var pts = new List<Vector3>();
            var radii = new List<float>();
            for (var k = 0; k <= nodes; k++)
            {
                var t = (float)k / nodes;
                var pos = at + lean * t * t + new Vector3(0, h * t, 0);
                pts.Add(pos);
                radii.Add(rad * (1f - 0.4f * t) * 1.0f);
                if (k < nodes)
                {
                    // the swollen joint just above each node
                    var t2 = (k + 0.9f) / nodes;
                    pts.Add(at + lean * t2 * t2 + new Vector3(0, h * t2, 0));
                    radii.Add(rad * (1f - 0.4f * t2) * 1.14f);
                }
            }
            b.Stem("culms", "culm", pts, radii, 7, Col.Tint(f, 0.1f), 2, ringVar: k => k % 2 == 1 ? 0.78f : 1f, top: Cap.Point);
            maxTop = MathF.Max(maxTop, h);
            if (p.Bare) continue;
            for (var k = (int)(nodes * 0.55f); k <= nodes; k++)
            {
                var t = (float)k / nodes;
                var pos = at + lean * t * t + new Vector3(0, h * t, 0);
                var sprays = k == nodes ? 3 : 2;
                for (var s = 0; s < sprays; s++)
                {
                    var az = f.Range(0, 6.28f);
                    for (var l = 0; l < 3; l++)
                        b.Blade("foliage", "leaf", pos, az + l * 0.5f - 0.5f, Kit.Rad(f.Range(-10f, 25f)), H * 0.05f * f.Range(0.8f, 1.3f), H * 0.011f, 0.9f, Col.Tint(f, 0.12f), f.Range(0, 1),
                            k % 2 == 0 ? 1 : 0, swayMul: 1f, segs: 3);
                }
            }
        }
        b.Collide("culms", Vector3.Zero, new Vector3(0, H * 0.7f, 0), H * 0.06f, H * 0.05f);
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, H * 0.1f);
        b.Mark("harvest_wood", "harvest_wood", new Vector3(H * 0.05f, H * 0.2f, 0), Vector3.UnitX, H * 0.05f);
        b.Facts["crown_radius"] = H * 0.3f;
    }
}
