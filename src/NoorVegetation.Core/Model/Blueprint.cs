using System.Numerics;
using NoorVegetation.Generation;
using NoorVegetation.Geometry;

namespace NoorVegetation.Model;

/// <summary>One replaceable glTF material.</summary>
public sealed record MaterialDef(Vector3 Color, float Roughness = 0.85f, float Metallic = 0f, bool DoubleSided = false, float Alpha = 1f,
    string? Texture = null, bool Cutout = false);

/// <summary>A functional marker (empty node): harvest points, shelter, waterline, ...</summary>
public sealed record Marker(string Id, string Kind, Vector3 Position, Vector3 Direction, float Radius);

/// <summary>A convex collision piece: a (possibly tapering) prism from <see cref="From"/> to <see cref="To"/>.</summary>
public sealed record Collider(string Id, Vector3 From, Vector3 To, float RadiusFrom, float RadiusTo, int Sides = 8);

/// <summary>
/// What a species produces: a list of meshing instructions grouped into named parts, plus materials, markers and
/// colliders. It does not depend on the level of detail: LODs are the same blueprint meshed more coarsely, so a
/// plant keeps its shape and layout in every LOD.
/// </summary>
public sealed class Blueprint
{
    public sealed record Item(string Part, int MaxLod, Action<Ctx> Build);

    public List<Item> Items { get; } = [];
    public Dictionary<string, MaterialDef> Materials { get; } = new(StringComparer.Ordinal);
    public List<Marker> Markers { get; } = [];
    public List<Collider> Colliders { get; } = [];

    /// <summary>Extra facts a species wants in the metadata (crown radius, trunk height, ...).</summary>
    public Dictionary<string, object> Facts { get; } = new(StringComparer.Ordinal);

    /// <summary>Added by a species when it has no mesh at all in some season (a bare winter stalk still has a mesh).</summary>
    public void Add(string part, int maxLod, Action<Ctx> build) => Items.Add(new Item(part, maxLod, build));

    /// <summary>Roles drawn with alpha-cut atlas cards (their materials get the foliage atlas, cut-out and double-sided).</summary>
    public HashSet<string> CardRoles { get; } = [];

    public void Mat(string role, Vector3 color, float roughness = 0.85f, bool doubleSided = false, float metallic = 0f)
        => Materials[role] = new MaterialDef(color, roughness, metallic, doubleSided);

    private void Textured(string role) => CardRoles.Add(role);

    /// <summary>Called once after the species has built: gives card materials the atlas and bark materials the bark tile.</summary>
    public void Finish()
    {
        foreach (var role in CardRoles.ToList())
        {
            // a card role like "grass_card" borrows the colour of its plain role ("grass") so blades and cards can share a plant
            if (!Materials.ContainsKey(role) && role.EndsWith("_card") && Materials.TryGetValue(role[..^5], out var baseMat)) Materials[role] = baseMat;
            if (!Materials.TryGetValue(role, out var m)) continue;
            // the atlas is a mid grey so detail shows: lift the colour. Cards carry their own back faces, so the material is single sided
            Materials[role] = m with { Color = Vector3.Min(m.Color * 1.6f, Vector3.One), Texture = "atlas", Cutout = true, DoubleSided = false, Roughness = MathF.Max(m.Roughness, 0.8f) };
        }
        if (Materials.TryGetValue("bark", out var bark)) Materials["bark"] = bark with { Texture = "bark" };
    }

    public void Cards(string part, string role, int tile, Vector3 center, Vector3 radii, Quaternion rot, int count, uint seed, Vector3 tint,
        float phase, int maxLod = 2, float floorY = float.NegativeInfinity, float swayMul = 1f, float size = 1.9f, float ao = 0.3f)
    {
        Textured(role);
        Add(part, maxLod, c => Prims.Cards(c, role, tile, center, radii, rot, count, seed, tint, phase, floorY, swayMul, size, ao));
    }

    public void Strip(string part, string role, int tile, Vector3 baseP, float azimuth, float elevation, float length, float width, float droop,
        Vector3 tint, float phase, int maxLod = 2, float swayMul = 1f, int segs = 5, float fold = 0f)
    {
        Textured(role);
        Add(part, maxLod, c => Prims.Strip(c, role, tile, baseP, azimuth, elevation, length, width, droop, tint, phase, swayMul, segs, fold));
    }

    public void Tier(string part, string role, int tile, Vector3 rimCenter, float radius, float height, float droop, int count, float rotate,
        uint seed, Vector3 tint, float phase, int maxLod = 2, float swayMul = 1f)
    {
        Textured(role);
        Add(part, maxLod, c => Prims.Tier(c, role, tile, rimCenter, radius, height, droop, count, rotate, seed, tint, phase, swayMul));
    }

    public void Mark(string id, string kind, Vector3 pos, Vector3? dir = null, float radius = 0.1f)
        => Markers.Add(new Marker(id, kind, pos, dir ?? Vector3.UnitY, radius));

    public void Collide(string id, Vector3 from, Vector3 to, float r0, float r1, int sides = 8)
        => Colliders.Add(new Collider(id, from, to, r0, r1, sides));

    public void Stem(string part, string role, IReadOnlyList<Vector3> pts, IReadOnlyList<float> radii, int sides, Vector3 tint,
        int maxLod = 2, Func<int, float>? ringVar = null, Cap top = Cap.Point, Cap bottom = Cap.None, string? capRole = null,
        float swayMul = 1f, float phase = 0f, float vScale = 0.5f)
    {
        var p = pts.ToArray();
        var r = radii.ToArray();
        Add(part, maxLod, c => Prims.Tube(c, role, p, r, sides, tint, ringVar, top, bottom, capRole, swayMul, phase, vScale));
    }

    public void Blob(string part, string role, Vector3 center, Vector3 radii, Quaternion rot, int detail, float jitter, uint seed,
        Vector3 tint, float phase, int maxLod = 1, float floorY = float.NegativeInfinity, float swayMul = 1f, float ao = 0.3f)
        => Add(part, maxLod, c => Prims.Blob(c, role, center, radii, rot, detail, jitter, seed, tint, phase, floorY, swayMul, ao));

    public void Blade(string part, string role, Vector3 baseP, float azimuth, float elevation, float length, float width, float droop,
        Vector3 tint, float phase, int maxLod = 2, float swayMul = 1f, float wave = 0f, float waveFreq = 3f, float wavePhase = 0f,
        float twist = 0f, float fold = 0f, int segs = 4, float endWidth = 0f)
        => Add(part, maxLod, c => Prims.Blade(c, role, baseP, azimuth, elevation, length, width, droop, tint, phase, swayMul,
            wave, waveFreq, wavePhase, twist, fold, segs, endWidth));

    public void Leaf(string part, string role, Vector3 center, Vector3 forward, Vector3 up, float length, float width, int sides,
        float cup, float notch, Vector3 tint, float phase, int maxLod = 2, float swayMul = 1f, bool baseAtCenter = false, float edgeTint = 1f)
        => Add(part, maxLod, c => Prims.Leaf(c, role, center, forward, up, length, width, sides, cup, notch, tint, phase, swayMul, baseAtCenter, edgeTint));

    public void Lathe(string part, string role, Vector3 origin, Quaternion rot, IReadOnlyList<Vector2> profile, int sides,
        Vector3 tint, float phase, int maxLod = 2, float swayMul = 1f, int ribs = 0, float ribDepth = 0f)
    {
        var pr = profile.ToArray();
        Add(part, maxLod, c => Prims.Lathe(c, role, origin, rot, pr, sides, tint, phase, swayMul, ribs, ribDepth));
    }
}
