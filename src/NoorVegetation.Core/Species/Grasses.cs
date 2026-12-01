using System.Numerics;
using NoorVegetation.Generation;
using NoorVegetation.Geometry;
using NoorVegetation.Model;

namespace NoorVegetation.Species;

/// <summary>Grasses, grain and flowers. Single blades are the unit: each is a curved, tapering strip.</summary>
public static class Grasses
{
    /// <summary>A clump of grass blades rooted around <paramref name="at"/>.</summary>
    internal static void Tuft(Blueprint b, Plan p, Vector3 at, float h, int blades, float spread, string part = "blades", float width = 1f)
    {
        var f = p.Foliage;
        if (p.Cards)
        {
            // a few crossed cards of the grass-clump tile instead of individual blades
            var cards = Math.Clamp(blades / 8, 3, 6);
            var yaw0 = f.Range(0, 3.14f);
            for (var i = 0; i < cards; i++)
            {
                var az = yaw0 + i * MathF.PI / cards + f.Range(-0.15f, 0.15f);
                var off = new Vector3(f.Range(-1f, 1f), 0, f.Range(-1f, 1f)) * spread * 0.4f;
                var hh = h * f.Range(0.85f, 1.1f);
                b.Strip(part, "grass_card", Texture.Atlas.Grass, at + off, az, Kit.Rad(f.Range(84f, 89f)), hh, hh * 1.05f * width, f.Range(0.04f, 0.18f),
                    Col.Tint(f, 0.14f), f.Range(0, 1), i < 2 ? 2 : i == 2 ? 1 : 0, segs: 4);
            }
            return;
        }
        for (var i = 0; i < blades; i++)
        {
            var az = f.Range(0, 6.28f);
            var dist = MathF.Sqrt(f.Range(0, 1f)) * spread;
            var pos = at + new Vector3(MathF.Cos(az + 1.7f) * dist, 0, MathF.Sin(az + 1.7f) * dist);
            var len = h * f.Range(0.55f, 1f) * (1f - 0.25f * dist / MathF.Max(spread, 0.01f));
            var w = (0.012f + 0.016f * MathF.Sqrt(h / 0.4f)) * f.Range(0.8f, 1.35f) * width;
            var maxLod = i % 3 == 0 ? 2 : i % 3 == 1 ? 1 : 0;
            b.Blade(part, "grass", pos, az, Kit.Rad(f.Range(58f, 88f)), len, w, f.Range(0.1f, 0.85f) * len / h, Col.Tint(f, 0.16f), f.Range(0, 1),
                maxLod, fold: 0.22f);
        }
    }

    public static void GrassTuft(Blueprint b, Plan p)
    {
        var H = p.Height;
        b.Mat("grass", Palette.Grass(p), 0.8f, doubleSided: true);
        Tuft(b, p, Vector3.Zero, H, p.Count(30), H * 0.22f);
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, H * 0.2f);
        b.Facts["crown_radius"] = H * 0.4f;
    }

    /// <summary>Taller, sparser grass with seed heads in the dry months.</summary>
    public static void TallGrass(Blueprint b, Plan p)
    {
        var H = p.Height;
        var f = p.Foliage;
        b.Mat("grass", Palette.Grass(p), 0.8f, doubleSided: true);
        b.Mat("grain", Palette.Grain(p), 0.7f);
        var n = p.Count(18, 0.6f);
        Tuft(b, p, Vector3.Zero, H, n, H * 0.18f);
        if (p.Season is "summer" or "autumn" or "dry")
            for (var i = 0; i < p.Count(7); i++)
            {
                var az = f.Range(0, 6.28f);
                var d = f.Range(0, H * 0.18f);
                var tilt = f.Range(0.05f, 0.3f);
                var baseP = new Vector3(MathF.Cos(az) * d, 0, MathF.Sin(az) * d);
                var top = baseP + new Vector3(MathF.Cos(az) * tilt * H, H * f.Range(0.85f, 1.1f), MathF.Sin(az) * tilt * H);
                Vector3[] pts = [baseP, Vector3.Lerp(baseP, top, 0.5f) + new Vector3(0, 0.01f, 0), top];
                b.Stem("blades", "grain_stem", pts, [0.004f, 0.0035f, 0.0025f], 3, Vector3.One, i % 2 == 0 ? 1 : 0, swayMul: 1f);
                var dir = Vector3.Normalize(top - baseP);
                var rot = Quaternion.CreateFromAxisAngle(Vector3.Normalize(Vector3.Cross(Vector3.UnitY, dir) + new Vector3(1e-4f)), MathF.Acos(Math.Clamp(dir.Y, -1f, 1f)));
                b.Blob("seeds", "grain", top + dir * H * 0.05f, new Vector3(H * 0.014f, H * 0.07f, H * 0.014f), rot, 0, 0.05f, (uint)i, Col.Tint(f, 0.1f), 0.5f, i % 2 == 0 ? 1 : 0, swayMul: 1f, ao: 0f);
            }
        b.Mat("grain_stem", Palette.Grass(p) * new Vector3(1.2f, 1.1f, 0.8f), 0.8f);
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, H * 0.2f);
        b.Facts["crown_radius"] = H * 0.3f;
    }

    /// <summary>A ground-cover patch: several tufts spread over about a metre. Cheap lawn tile.</summary>
    public static void GrassPatch(Blueprint b, Plan p)
    {
        var H = p.Height;
        var f = p.Foliage;
        b.Mat("grass", Palette.Grass(p), 0.8f, doubleSided: true);
        var R = H * 2.4f;
        var tufts = p.Count(7, 0.6f);
        for (var i = 0; i < tufts; i++)
        {
            var a = i * 2.39996f;
            var d = MathF.Sqrt((i + 0.5f) / tufts) * R;
            Tuft(b, p, new Vector3(MathF.Cos(a) * d, 0, MathF.Sin(a) * d), H * f.Range(0.7f, 1.1f), p.Count(14), H * 0.35f);
        }
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, R);
        b.Facts["crown_radius"] = R;
    }

    /// <summary>A stand of wheat: straight stalks, long leaves and heavy grain ears.</summary>
    public static void Wheat(Blueprint b, Plan p)
    {
        var H = p.Height;
        var f = p.Foliage;
        var r = p.Structure;
        b.Mat("grass", Palette.Grass(p), 0.8f, doubleSided: true);
        b.Mat("stalk", Palette.Grain(p) * new Vector3(0.95f, 0.95f, 0.8f), 0.8f);
        b.Mat("grain", Palette.Grain(p), 0.7f);
        var n = p.Count(15, 0.6f);
        for (var i = 0; i < n; i++)
        {
            var a = i * 2.39996f;
            var d = MathF.Sqrt((i + 0.5f) / n) * H * 0.22f;
            var baseP = new Vector3(MathF.Cos(a) * d, 0, MathF.Sin(a) * d);
            var lean = r.Range(0.02f, 0.2f);
            var az = r.Range(0, 6.28f);
            var top = baseP + new Vector3(MathF.Cos(az) * lean * H, H * r.Range(0.88f, 1f), MathF.Sin(az) * lean * H);
            var mid = Vector3.Lerp(baseP, top, 0.5f) + new Vector3(MathF.Cos(az), 0, MathF.Sin(az)) * 0.01f;
            b.Stem("stalks", "stalk", [baseP, mid, top], [0.005f, 0.0042f, 0.003f], 4, Col.Tint(f, 0.1f), i % 3 == 0 ? 2 : 1);
            var dir = Vector3.Normalize(top - baseP);
            var rot = Quaternion.CreateFromAxisAngle(Vector3.Normalize(Vector3.Cross(Vector3.UnitY, dir) + new Vector3(1e-4f)), MathF.Acos(Math.Clamp(dir.Y, -1f, 1f)));
            b.Blob("ears", "grain", top + dir * H * 0.045f, new Vector3(H * 0.017f, H * 0.075f, H * 0.017f), rot, 1, 0.07f, (uint)i, Col.Tint(f, 0.1f), 0.5f, i % 3 == 0 ? 2 : 1, ao: 0f);
            if (i % 2 == 0)
                b.Blade("leaves", "grass", baseP + new Vector3(0, H * 0.25f, 0), az + 1.2f, Kit.Rad(55f), H * 0.4f, H * 0.04f, 0.7f, Col.Tint(f, 0.12f), 0.5f, 1, fold: 0.2f);
        }
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, H * 0.2f);
        b.Mark("harvest_grain", "harvest_fruit", new Vector3(0, H * 0.95f, 0), Vector3.UnitY, H * 0.2f);
        b.Facts["crown_radius"] = H * 0.3f;
    }

    // ── flowers ──────────────────────────────────────────────────────────────────────────────────────

    /// <summary>One daisy-style flower with a stem, base leaves, a ring of petals and a centre.</summary>
    internal static void Daisy(Blueprint b, Plan p, Vector3 at, float h, string petalRole)
    {
        var f = p.Foliage;
        var az = f.Range(0, 6.28f);
        var lean = f.Range(0.02f, 0.14f);
        var top = at + new Vector3(MathF.Cos(az) * lean * h, h, MathF.Sin(az) * lean * h);
        var mid = Vector3.Lerp(at, top, 0.55f) + new Vector3(MathF.Cos(az), 0, MathF.Sin(az)) * lean * h * 0.15f;
        b.Stem("stems", "stem", [at, mid, top], [h * 0.012f, h * 0.01f, h * 0.008f], 4, Col.Tint(f, 0.1f), 1);
        for (var i = 0; i < 3; i++)
            b.Blade("leaves", "grass", at + new Vector3(0, h * 0.04f, 0), az + i * 2.1f + f.Range(-0.3f, 0.3f), Kit.Rad(f.Range(25f, 50f)), h * 0.45f, h * 0.08f, 0.5f, Col.Tint(f, 0.12f), 0.5f, 1, fold: 0.2f);
        var facing = Vector3.Normalize(new Vector3(MathF.Cos(az) * 0.25f, 1f, MathF.Sin(az) * 0.25f));
        var petals = 12;
        for (var i = 0; i < petals; i++)
        {
            var a = i * 2f * MathF.PI / petals;
            var fwd = new Vector3(MathF.Cos(a), 0.12f, MathF.Sin(a));
            b.Leaf("flowers", petalRole, top, fwd, facing, h * 0.17f, h * 0.075f, 8, 0.3f, 0f, Vector3.One * f.Range(0.92f, 1.04f), 0.4f, 1, 0.6f, baseAtCenter: true);
        }
        b.Blob("flowers", "flower_center", top + facing * h * 0.012f, new Vector3(h * 0.05f, h * 0.035f, h * 0.05f), Quaternion.Identity, 1, 0.05f, 11, Vector3.One, 0.4f, 2, ao: 0f);
    }

    /// <summary>One tulip: a cup of petals on a stem with two broad leaves.</summary>
    internal static void Tulip(Blueprint b, Plan p, Vector3 at, float h, string petalRole)
    {
        var f = p.Foliage;
        var az = f.Range(0, 6.28f);
        var cupH = h * 0.32f;
        var top = at + new Vector3(MathF.Cos(az) * 0.01f, h - cupH, MathF.Sin(az) * 0.01f);
        b.Stem("stems", "stem", [at, Vector3.Lerp(at, top, 0.5f), top], [h * 0.012f, h * 0.01f, h * 0.009f], 4, Col.Tint(f, 0.1f), 1);
        Vector2[] prof =
        [
            new(0f, 0f), new(0.05f * h, cupH * 0.1f), new(0.1f * h, cupH * 0.4f), new(0.11f * h, cupH * 0.65f),
            new(0.09f * h, cupH * 0.88f), new(0.06f * h, cupH * 1.0f), new(0.025f * h, cupH * 0.95f), new(0f, cupH * 0.9f),
        ];
        b.Lathe("flowers", petalRole, top, Quaternion.Identity, prof, 6, Col.Tint(f, 0.06f), 0.4f, 2);
        for (var i = 0; i < 2; i++)
            b.Blade("leaves", "grass", at + new Vector3(0, h * 0.03f, 0), az + i * 3.14f + 1.5f, Kit.Rad(f.Range(62f, 78f)), h * 0.75f, h * 0.12f, 0.45f, Col.Tint(f, 0.1f), 0.5f, 1, fold: 0.25f, endWidth: 0f);
    }

    public static void FlowerSingle(Blueprint b, Plan p, bool tulip)
    {
        var f = p.Look;
        b.Mat("grass", Palette.Grass(p), 0.75f, doubleSided: true);
        b.Mat("stem", Palette.Grass(p) * new Vector3(0.9f, 1f, 0.8f), 0.75f);
        b.Mat("petal", Palette.Petal(f), 0.6f, doubleSided: true);
        b.Mat("flower_center", Col.Hsv(0.11f, 0.9f, 0.9f), 0.6f);
        if (tulip) Tulip(b, p, Vector3.Zero, p.Height, "petal"); else Daisy(b, p, Vector3.Zero, p.Height, "petal");
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, p.Height * 0.15f);
        b.Mark("harvest_flower", "harvest_fruit", new Vector3(0, p.Height * 0.95f, 0), Vector3.UnitY, p.Height * 0.1f);
        b.Facts["crown_radius"] = p.Height * 0.2f;
    }

    /// <summary>A meadow patch of mixed flowers in up to three colours among grass tufts.</summary>
    public static void Wildflowers(Blueprint b, Plan p)
    {
        var H = p.Height;
        var f = p.Foliage;
        b.Mat("grass", Palette.Grass(p), 0.75f, doubleSided: true);
        b.Mat("stem", Palette.Grass(p) * new Vector3(0.9f, 1f, 0.8f), 0.75f);
        b.Mat("flower_center", Col.Hsv(0.11f, 0.9f, 0.9f), 0.6f);
        string[] roles = ["petal_a", "petal_b", "petal_c"];
        foreach (var r in roles) b.Mat(r, Palette.Petal(p.Look), 0.6f, doubleSided: true);
        var R = H * 1.1f;
        var n = p.Count(8, 0.5f);
        for (var i = 0; i < n; i++)
        {
            var a = i * 2.39996f;
            var d = MathF.Sqrt((i + 0.5f) / n) * R;
            var at = new Vector3(MathF.Cos(a) * d, 0, MathF.Sin(a) * d);
            var role = roles[i % 3];
            var hh = H * f.Range(0.7f, 1f);
            if (i % 2 == 0) Daisy(b, p, at, hh, role); else Tulip(b, p, at, hh, role);
        }
        for (var i = 0; i < 4; i++)
        {
            var a = i * 1.7f + 0.5f;
            Tuft(b, p, new Vector3(MathF.Cos(a) * R * 0.6f, 0, MathF.Sin(a) * R * 0.6f), H * 0.7f, p.Count(8), H * 0.2f, "leaves");
        }
        b.Mark("base", "base", Vector3.Zero, Vector3.UnitY, R);
        b.Facts["crown_radius"] = R;
    }
}
