using System.Numerics;
using NoorVegetation.Model;

namespace NoorVegetation.Generation;

/// <summary>Colour helpers. All returned colours are linear (what glTF's baseColorFactor wants).</summary>
public static class Col
{
    public static float ToLinear(float s) => s <= 0.04045f ? s / 12.92f : MathF.Pow((s + 0.055f) / 1.055f, 2.4f);

    public static Vector3 Srgb(float r, float g, float b) => new(ToLinear(r), ToLinear(g), ToLinear(b));

    public static Vector3 Hex(string hex)
    {
        var h = hex.TrimStart('#');
        return Srgb(Convert.ToInt32(h[..2], 16) / 255f, Convert.ToInt32(h[2..4], 16) / 255f, Convert.ToInt32(h[4..6], 16) / 255f);
    }

    /// <summary>HSV in sRGB space (h in 0..1) converted to linear.</summary>
    public static Vector3 Hsv(float h, float s, float v)
    {
        h = (h % 1f + 1f) % 1f;
        var i = (int)(h * 6f);
        var f = h * 6f - i;
        var p = v * (1 - s);
        var q = v * (1 - f * s);
        var t = v * (1 - (1 - f) * s);
        var (r, g, b) = (i % 6) switch
        {
            0 => (v, t, p), 1 => (q, v, p), 2 => (p, v, t), 3 => (p, q, v), 4 => (t, p, v), _ => (v, p, q),
        };
        return Srgb(r, g, b);
    }

    /// <summary>A baked per-part brightness variation (multiplied into the material): a touch of warm/cool drift.</summary>
    public static Vector3 Tint(Rng r, float amount = 0.14f)
    {
        var v = 1f + amount * r.Range(-1f, 1f);
        var warm = r.Range(-0.05f, 0.05f);
        return new Vector3(v * (1f + warm), v, v * (1f - warm));
    }
}

/// <summary>Seasonal colour choices per kind of plant material.</summary>
public static class Palette
{
    /// <summary>Broadleaf foliage.</summary>
    public static Vector3 Leaf(Plan p)
    {
        var r = p.Look;
        return p.Season switch
        {
            "spring" => Col.Hsv(r.Range(0.20f, 0.25f), r.Range(0.50f, 0.62f), r.Range(0.62f, 0.74f)),
            "autumn" => Col.Hsv(r.Pick(AutumnHues), r.Range(0.72f, 0.88f), r.Range(0.66f, 0.86f)),
            "dry" => Col.Hsv(r.Range(0.13f, 0.17f), r.Range(0.42f, 0.55f), r.Range(0.46f, 0.58f)),
            "winter" => Col.Hsv(r.Range(0.22f, 0.27f), r.Range(0.30f, 0.40f), r.Range(0.34f, 0.42f)),
            _ => Col.Hsv(r.Range(0.25f, 0.31f), r.Range(0.46f, 0.60f), r.Range(0.40f, 0.54f)),
        };
    }

    private static readonly float[] AutumnHues = [0.02f, 0.05f, 0.08f, 0.12f, 0.15f];

    /// <summary>Evergreen needles.</summary>
    public static Vector3 Needle(Plan p)
    {
        var r = p.Look;
        var spring = p.Season == "spring" ? 0.05f : 0f;
        return Col.Hsv(r.Range(0.34f, 0.40f), r.Range(0.46f, 0.58f) - (p.Season == "winter" ? 0.1f : 0f), r.Range(0.22f, 0.30f) + spring);
    }

    /// <summary>Grass and strap leaves.</summary>
    public static Vector3 Grass(Plan p)
    {
        var r = p.Look;
        return p.Season switch
        {
            "spring" => Col.Hsv(r.Range(0.22f, 0.27f), r.Range(0.55f, 0.68f), r.Range(0.62f, 0.76f)),
            "autumn" => Col.Hsv(r.Range(0.10f, 0.14f), r.Range(0.45f, 0.58f), r.Range(0.58f, 0.70f)),
            "dry" => Col.Hsv(r.Range(0.11f, 0.14f), r.Range(0.40f, 0.52f), r.Range(0.66f, 0.80f)),
            "winter" => Col.Hsv(r.Range(0.10f, 0.14f), r.Range(0.26f, 0.36f), r.Range(0.50f, 0.60f)),
            _ => Col.Hsv(r.Range(0.22f, 0.28f), r.Range(0.52f, 0.64f), r.Range(0.46f, 0.60f)),
        };
    }

    /// <summary>Dry grain/seed heads.</summary>
    public static Vector3 Grain(Plan p)
        => p.Season == "spring" ? Col.Hsv(0.23f, 0.5f, 0.6f) : Col.Hsv(p.Look.Range(0.115f, 0.135f), p.Look.Range(0.55f, 0.68f), p.Look.Range(0.72f, 0.86f));

    public static Vector3 BarkOak(Plan p) => Col.Hsv(p.Look.Range(0.07f, 0.10f), p.Look.Range(0.30f, 0.42f), p.Look.Range(0.22f, 0.30f));
    public static Vector3 BarkBirch(Plan p) => Col.Hsv(0.11f, p.Look.Range(0.03f, 0.08f), p.Look.Range(0.86f, 0.94f));
    public static Vector3 BarkPine(Plan p) => Col.Hsv(p.Look.Range(0.04f, 0.07f), p.Look.Range(0.42f, 0.55f), p.Look.Range(0.30f, 0.38f));
    public static Vector3 BarkDead(Plan p) => Col.Hsv(p.Look.Range(0.08f, 0.11f), p.Look.Range(0.08f, 0.16f), p.Look.Range(0.34f, 0.44f));
    public static Vector3 BarkPalm(Plan p) => Col.Hsv(p.Look.Range(0.09f, 0.11f), p.Look.Range(0.22f, 0.30f), p.Look.Range(0.44f, 0.54f));
    public static Vector3 CutWood(Plan p) => Col.Hsv(0.09f, p.Look.Range(0.30f, 0.42f), p.Look.Range(0.66f, 0.78f));

    /// <summary>Petal / blossom colours: white, yellow, pink, purple, orange, blue, red.</summary>
    public static Vector3 Petal(Rng r) => r.Int(0, 6) switch
    {
        0 => Col.Hsv(0.14f, 0.05f, 0.97f),
        1 => Col.Hsv(0.14f, 0.85f, 0.98f),
        2 => Col.Hsv(0.93f, 0.45f, 0.96f),
        3 => Col.Hsv(0.76f, 0.55f, 0.82f),
        4 => Col.Hsv(0.07f, 0.85f, 0.98f),
        5 => Col.Hsv(0.60f, 0.55f, 0.90f),
        _ => Col.Hsv(0.99f, 0.80f, 0.85f),
    };

    public static Vector3 Blossom(Rng r) => r.Chance(0.5) ? Col.Hsv(0.95f, 0.22f, 0.98f) : Col.Hsv(0.12f, 0.04f, 0.98f);
}
