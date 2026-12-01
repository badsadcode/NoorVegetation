using System.Numerics;
using NoorVegetation.Texture;

namespace NoorVegetation.Geometry;

/// <summary>What a primitive is being meshed for: which level of detail, which shading style, how tall the plant is
/// (wind sway grows with height).</summary>
public sealed class Ctx
{
    public Mesh Mesh { get; } = new();
    public int Lod { get; init; }

    /// <summary>Drooping parts (blades, fronds) never go below this height: the ground.</summary>
    public float Floor { get; init; } = 0.004f;
    public bool Flat { get; init; } = true;
    public float Height { get; init; } = 1f;

    /// <summary>Wind sway weight by height: 0 at the ground, 1 at the very top.</summary>
    public float SwayAt(float y) => Math.Clamp(MathF.Pow(MathF.Max(y, 0f) / MathF.Max(Height, 0.01f), 1.5f), 0f, 1f);

    /// <summary>Radial segments for this level of detail.</summary>
    public int Sides(int s) => Math.Max(3, s - 2 * Lod);

    public int Detail(int d) => Math.Max(0, d - Lod);
}

public enum Cap { None, Point, Flat }

/// <summary>Deterministic hashing noise, so jitter depends on position and not on mesh index (LODs keep their silhouette).</summary>
public static class Noise
{
    public static float Hash(Vector3 v, uint seed)
    {
        static uint Bits(float f) => (uint)BitConverter.SingleToInt32Bits(MathF.Round(f * 64f) / 64f);
        var h = seed * 747796405u + 2891336453u;
        h ^= Bits(v.X) * 0x9E3779B1u;
        h = (h << 13 | h >> 19) * 5u + 0xE6546B64u;
        h ^= Bits(v.Y) * 0x85EBCA6Bu;
        h = (h << 13 | h >> 19) * 5u + 0xE6546B64u;
        h ^= Bits(v.Z) * 0xC2B2AE35u;
        h ^= h >> 16;
        h *= 0x7FEB352Du;
        h ^= h >> 15;
        h *= 0x846CA68Bu;
        h ^= h >> 16;
        return (h & 0xFFFFFF) / (float)0x1000000;
    }
}

/// <summary>The shapes plants are made of. Each one meshes itself at the context's level of detail.</summary>
public static class Prims
{
    private static readonly (Vector3[] V, int[] T)?[] IcoCache = new (Vector3[], int[])?[4];

    private static (Vector3[] V, int[] T) Ico(int sub)
    {
        sub = Math.Clamp(sub, 0, 3);
        if (IcoCache[sub] is { } cached) return cached;
        var t = (1f + MathF.Sqrt(5f)) / 2f;
        var v = new List<Vector3>
        {
            new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0),
            new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t),
            new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
        };
        for (var i = 0; i < v.Count; i++) v[i] = Vector3.Normalize(v[i]);
        var f = new List<int>
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
            1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
            4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };
        for (var s = 0; s < sub; s++)
        {
            var mid = new Dictionary<(int, int), int>();
            int Mid(int a, int b)
            {
                var key = a < b ? (a, b) : (b, a);
                if (mid.TryGetValue(key, out var m)) return m;
                v.Add(Vector3.Normalize((v[a] + v[b]) * 0.5f));
                return mid[key] = v.Count - 1;
            }
            var nf = new List<int>();
            for (var i = 0; i < f.Count; i += 3)
            {
                int a = f[i], b = f[i + 1], c = f[i + 2];
                int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                nf.AddRange([a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca]);
            }
            f = nf;
        }
        var result = (v.ToArray(), f.ToArray());
        IcoCache[sub] = result;
        return result;
    }

    /// <summary>
    /// A lumpy ellipsoid: the leaf mass, fruit, berry and rock-like building block. Faceted or smooth, with hash-noise
    /// jitter, shaded darker towards its underside, and optionally clamped so nothing goes below <paramref name="floorY"/>.
    /// </summary>
    public static void Blob(Ctx c, string role, Vector3 center, Vector3 radii, Quaternion rot, int detail, float jitter,
        uint seed, Vector3 tint, float phase, float floorY = float.NegativeInfinity, float swayMul = 1f, float ao = 0.3f)
    {
        if (c.Lod >= 2) radii *= 1.3f; // fewer, bigger lumps in the lowest LOD
        var (dirs, tris) = Ico(c.Detail(detail));
        var verts = new Vert[dirs.Length];
        for (var i = 0; i < dirs.Length; i++)
        {
            var d = dirs[i];
            var j = 1f + jitter * (Noise.Hash(d, seed) * 2f - 1f);
            var local = d * radii * j;
            var p = center + Vector3.Transform(local, rot);
            if (p.Y < floorY) p.Y = floorY;
            var nrm = Vector3.Normalize(Vector3.Transform(d / Vector3.Max(radii, new Vector3(1e-4f)), rot));
            var up = Vector3.Normalize(Vector3.Transform(d, rot)).Y;
            verts[i] = new Vert
            {
                P = p,
                N = nrm,
                Uv = new Vector2(MathF.Atan2(d.Z, d.X) / (2f * MathF.PI) + 0.5f, d.Y * 0.5f + 0.5f),
                Sway = c.SwayAt(p.Y) * swayMul,
                Phase = phase,
                Tint = tint * (1f - ao + ao * (up * 0.5f + 0.5f)),
            };
        }
        for (var i = 0; i < tris.Length; i += 3)
        {
            var a = verts[tris[i]];
            var b = verts[tris[i + 1]];
            var cc = verts[tris[i + 2]];
            var outward = (a.P + b.P + cc.P) / 3f - center;
            c.Mesh.Tri(role, a, b, cc, c.Flat, outward);
        }
    }

    /// <summary>A tube along a polyline with a radius at every point. Smooth normals, parallel-transport frames,
    /// optional per-ring brightness (bark bands), pointed or flat end caps.</summary>
    public static void Tube(Ctx c, string role, IReadOnlyList<Vector3> pts, IReadOnlyList<float> radii, int sides,
        Vector3 tint, Func<int, float>? ringVar = null, Cap top = Cap.Point, Cap bottom = Cap.None, string? capRole = null,
        float swayMul = 1f, float phase = 0f, float vScale = 0.5f, float groundAo = 0.35f)
    {
        var n = pts.Count;
        if (n < 2) return;
        sides = c.Sides(sides);
        var m = c.Mesh;
        var tangents = new Vector3[n];
        for (var i = 0; i < n; i++)
        {
            var a = pts[Math.Max(i - 1, 0)];
            var b = pts[Math.Min(i + 1, n - 1)];
            var t = b - a;
            tangents[i] = t.LengthSquared() < 1e-12f ? Vector3.UnitY : Vector3.Normalize(t);
        }
        var refAxis = MathF.Abs(tangents[0].Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY;
        var nrm = Vector3.Normalize(Vector3.Cross(tangents[0], refAxis));
        var ring = new int[n][];
        var arc = 0f;
        var maxR = radii.Max();
        // bark texture tiles around the tube a whole number of times so texels stay roughly square
        var uTiles = Math.Max(1, (int)MathF.Round(2f * MathF.PI * maxR / 0.45f));
        var vPerMetre = uTiles / (2f * MathF.PI * MathF.Max(maxR, 0.002f));
        for (var i = 0; i < n; i++)
        {
            if (i > 0) arc += Vector3.Distance(pts[i], pts[i - 1]);
            nrm = nrm - tangents[i] * Vector3.Dot(nrm, tangents[i]);
            nrm = nrm.LengthSquared() < 1e-12f ? Vector3.Normalize(Vector3.Cross(tangents[i], Vector3.UnitX)) : Vector3.Normalize(nrm);
            var bin = Vector3.Cross(tangents[i], nrm);
            var r = MathF.Max(radii[i], 0.0005f);
            var var = ringVar?.Invoke(i) ?? 1f;
            var ao = 1f - groundAo + groundAo * Math.Clamp(pts[i].Y / MathF.Max(0.35f * c.Height, 0.2f), 0f, 1f);
            ring[i] = new int[sides + 1];
            for (var k = 0; k <= sides; k++)
            {
                var ang = k % sides * 2f * MathF.PI / sides;
                var radial = nrm * MathF.Cos(ang) + bin * MathF.Sin(ang);
                var vp = pts[i] + radial * r;
                if (vp.Y < c.Floor && pts[i].Y < r * 2f + 0.05f) vp.Y = c.Floor; // a leaning trunk is planted, not sunk into the ground
                ring[i][k] = m.Add(new Vert
                {
                    P = vp,
                    N = radial,
                    Uv = new Vector2((float)k / sides * uTiles, arc * vPerMetre),
                    Sway = c.SwayAt(pts[i].Y) * swayMul,
                    Phase = phase,
                    Tint = tint * var * ao,
                });
            }
        }
        for (var i = 0; i + 1 < n; i++)
            for (var k = 0; k < sides; k++)
            {
                m.TriOut(role, ring[i][k], ring[i][k + 1], ring[i + 1][k + 1]);
                m.TriOut(role, ring[i][k], ring[i + 1][k + 1], ring[i + 1][k]);
            }
        EndCap(c, role, capRole ?? role, pts, tangents, radii, ring, sides, tint, swayMul, phase, top, true);
        EndCap(c, role, capRole ?? role, pts, tangents, radii, ring, sides, tint, swayMul, phase, bottom, false);
    }

    private static void EndCap(Ctx c, string role, string capRole, IReadOnlyList<Vector3> pts, Vector3[] tangents,
        IReadOnlyList<float> radii, int[][] ring, int sides, Vector3 tint, float swayMul, float phase, Cap cap, bool isTop)
    {
        if (cap == Cap.None) return;
        var m = c.Mesh;
        var i = isTop ? pts.Count - 1 : 0;
        var dir = isTop ? tangents[i] : -tangents[i];
        var r = MathF.Max(radii[i], 0.0005f);
        if (cap == Cap.Point)
        {
            var apex = m.Add(new Vert { P = pts[i] + dir * r * 0.7f, N = dir, Uv = new Vector2(0.5f, 1f), Sway = c.SwayAt(pts[i].Y) * swayMul, Phase = phase, Tint = tint });
            for (var k = 0; k < sides; k++) m.TriOut(role, ring[i][k], ring[i][k + 1], apex);
            return;
        }
        // Flat cut: its own vertices so the face is shaded as a flat disc, in the cap's own material.
        var centre = m.Add(new Vert { P = pts[i], N = dir, Uv = new Vector2(0.5f, 0.5f), Sway = c.SwayAt(pts[i].Y) * swayMul, Phase = phase, Tint = tint });
        var edge = new int[sides + 1];
        for (var k = 0; k <= sides; k++)
        {
            var src = ring[i][k];
            var rel = m.Positions[src] - pts[i];
            edge[k] = m.Add(new Vert
            {
                P = m.Positions[src],
                N = dir,
                Uv = new Vector2(0.5f + rel.X / (2f * r), 0.5f + rel.Z / (2f * r)),
                Sway = c.SwayAt(pts[i].Y) * swayMul,
                Phase = phase,
                Tint = tint,
            });
        }
        for (var k = 0; k < sides; k++)
        {
            var (a, b) = isTop ? (edge[k], edge[k + 1]) : (edge[k + 1], edge[k]);
            var n = Vector3.Cross(m.Positions[a] - m.Positions[centre], m.Positions[b] - m.Positions[centre]);
            if (n.LengthSquared() < 1e-14f) continue;
            if (Vector3.Dot(n, dir) < 0) (a, b) = (b, a);
            m.Tri(capRole, centre, a, b);
        }
    }

    /// <summary>A conifer tier: a jagged, drooping cone with a darker underside.</summary>
    public static void Skirt(Ctx c, string role, Vector3 rimCenter, float radius, float height, float droop, int segs,
        float jitter, float rotate, uint seed, Vector3 tint, float phase, float swayMul = 1f)
    {
        segs = Math.Max(5, segs - 2 * c.Lod);
        if ((segs & 1) == 1) segs++;
        var apexP = rimCenter + new Vector3(0, height, 0);
        var under = rimCenter + new Vector3(0, height * 0.12f, 0);
        var rim = new Vert[segs];
        for (var k = 0; k < segs; k++)
        {
            var ang = rotate + k * 2f * MathF.PI / segs;
            var odd = (k & 1) == 1;
            var dirv = new Vector3(MathF.Cos(ang), 0, MathF.Sin(ang));
            var r = radius * (odd ? 0.74f : 1f) * (1f + jitter * (Noise.Hash(dirv, seed) * 2f - 1f));
            var p = rimCenter + dirv * r + new Vector3(0, odd ? -droop : 0f, 0);
            rim[k] = new Vert { P = p, N = dirv, Uv = new Vector2((float)k / segs, 0f), Sway = c.SwayAt(p.Y) * swayMul, Phase = phase, Tint = tint * 0.78f };
        }
        var apex = new Vert { P = apexP, N = Vector3.UnitY, Uv = new Vector2(0.5f, 1f), Sway = c.SwayAt(apexP.Y) * swayMul, Phase = phase, Tint = tint * 1.08f };
        var underV = new Vert { P = under, N = -Vector3.UnitY, Uv = new Vector2(0.5f, 0.5f), Sway = c.SwayAt(under.Y) * swayMul, Phase = phase, Tint = tint * 0.5f };
        for (var k = 0; k < segs; k++)
        {
            var a = rim[k];
            var b = rim[(k + 1) % segs];
            var mid = (a.P + b.P) * 0.5f - rimCenter;
            c.Mesh.Tri(role, apex, a, b, c.Flat, new Vector3(mid.X, radius * 0.6f, mid.Z));
            var ua = a;
            var ub = b;
            ua.Tint = tint * 0.5f;
            ub.Tint = tint * 0.5f;
            c.Mesh.Tri(role, underV, ua, ub, c.Flat, new Vector3(0, -1, 0));
        }
    }

    /// <summary>A curved strip: grass blade, strap leaf, kelp ribbon or hanging willow leaf. Arcs under its own
    /// weight (<paramref name="droop"/>), can wave sideways, twist, and fold along its midrib.</summary>
    public static void Blade(Ctx c, string role, Vector3 baseP, float azimuth, float elevation, float length, float width,
        float droop, Vector3 tint, float phase, float swayMul = 1f, float wave = 0f, float waveFreq = 3f, float wavePhase = 0f,
        float twist = 0f, float fold = 0f, int segs = 4, float endWidth = 0f)
    {
        segs = Math.Max(c.Lod >= 2 ? 1 : 2, segs - c.Lod);
        width *= 1f + 0.45f * c.Lod; // thinner LODs lose blades, so the rest get a little wider
        var useFold = fold > 0f && c.Lod == 0;
        var dir = new Vector3(MathF.Cos(elevation) * MathF.Cos(azimuth), MathF.Sin(elevation), MathF.Cos(elevation) * MathF.Sin(azimuth));
        var side0 = new Vector3(-MathF.Sin(azimuth), 0, MathF.Cos(azimuth));
        var m = c.Mesh;
        Vector3 Pt(float t)
        {
            var q = baseP + dir * length * t + new Vector3(0, -1, 0) * droop * length * t * t
                    + side0 * wave * length * MathF.Sin(wavePhase + waveFreq * t) * t;
            if (q.Y < c.Floor && baseP.Y >= c.Floor - 0.001f) q.Y = c.Floor;
            return q;
        }
        var rows = new List<int[]>();
        for (var i = 0; i <= segs; i++)
        {
            var t = (float)i / segs;
            var p = Pt(t);
            var tan = Pt(MathF.Min(t + 0.02f, 1f)) - Pt(MathF.Max(t - 0.02f, 0f));
            tan = Vector3.Normalize(tan);
            var s = side0 - tan * Vector3.Dot(side0, tan);
            s = s.LengthSquared() < 1e-9f ? Vector3.UnitX : Vector3.Normalize(s);
            if (twist != 0f) s = Vector3.Transform(s, Quaternion.CreateFromAxisAngle(tan, twist * t));
            var face = Vector3.Normalize(Vector3.Cross(tan, s));
            if (face.Y < 0 && elevation > 0.2f) { } // faces may point either way; the materials are double sided
            var w = width * (1f - t * (1f - endWidth));
            if (i == segs && endWidth <= 0f) w = 0f;
            var tintHere = tint * (0.62f + 0.43f * t);
            var sway = MathF.Pow(t, 1.6f) * swayMul;
            Vert V(Vector3 pos, Vector3 nrm, float u) => new() { P = pos, N = nrm, Uv = new Vector2(u, t), Sway = sway, Phase = phase, Tint = tintHere };
            if (useFold)
            {
                var nl = Vector3.Normalize(face - s * fold * 2.5f);
                var nr = Vector3.Normalize(face + s * fold * 2.5f);
                rows.Add([m.Add(V(p - s * w * 0.5f, nl, 0f)), m.Add(V(p + face * w * fold, face, 0.5f)), m.Add(V(p + s * w * 0.5f, nr, 1f))]);
            }
            else
            {
                rows.Add([m.Add(V(p - s * w * 0.5f, face, 0f)), m.Add(V(p + s * w * 0.5f, face, 1f))]);
            }
        }
        for (var i = 0; i < segs; i++)
        {
            var a = rows[i];
            var b = rows[i + 1];
            for (var k = 0; k + 1 < a.Length; k++)
            {
                m.TriOut(role, a[k], a[k + 1], b[k + 1]);
                m.TriOut(role, a[k], b[k + 1], b[k]);
            }
        }
    }

    /// <summary>A flat, optionally cupped ellipse: lily pad (with a notch), petal, broad leaf. The base sits at
    /// <paramref name="center"/> when <paramref name="baseAtCenter"/>, otherwise the middle does.</summary>
    public static void Leaf(Ctx c, string role, Vector3 center, Vector3 forward, Vector3 up, float length, float width,
        int sides, float cup, float notch, Vector3 tint, float phase, float swayMul = 1f, bool baseAtCenter = false, float edgeTint = 1f)
    {
        sides = Math.Max(6, sides - 3 * c.Lod);
        var u = Vector3.Normalize(up);
        var f = forward - u * Vector3.Dot(forward, u);
        f = f.LengthSquared() < 1e-9f ? Vector3.Normalize(Vector3.Cross(u, Vector3.UnitX)) : Vector3.Normalize(f);
        var s = Vector3.Cross(u, f);
        var offset = baseAtCenter ? length * 0.5f : 0f;
        var span = 2f * MathF.PI - notch;
        var start = notch * 0.5f;
        var m = c.Mesh;
        var big = MathF.Max(length, width) * 0.5f;
        Vert V(Vector3 local, float rn, float uu, float vv)
        {
            var p = center + f * (local.X + offset) + s * local.Z + u * (cup * rn * rn * big);
            var n = Vector3.Normalize(u - (f * local.X / MathF.Max(length * 0.5f, 1e-4f) + s * local.Z / MathF.Max(width * 0.5f, 1e-4f)) * cup * 1.5f * rn);
            return new Vert { P = p, N = n, Uv = new Vector2(uu, vv), Sway = c.SwayAt(p.Y) * swayMul, Phase = phase, Tint = tint * (rn < 0.01f ? 1f : edgeTint) };
        }
        var centerV = V(Vector3.Zero, 0f, 0.5f, 0.5f);
        var ringIdx = new int[sides + 1];
        var centreIdx = m.Add(centerV);
        for (var k = 0; k <= sides; k++)
        {
            var a = start + span * k / sides;
            var local = new Vector3(MathF.Cos(a) * length * 0.5f, 0, MathF.Sin(a) * width * 0.5f);
            ringIdx[k] = m.Add(V(local, 1f, 0.5f + MathF.Cos(a) * 0.5f, 0.5f + MathF.Sin(a) * 0.5f));
        }
        for (var k = 0; k < sides; k++)
        {
            m.Tri(role, centreIdx, ringIdx[k], ringIdx[k + 1]);
            // Wind the fan so it faces up.
            var idx = m.Groups[role];
            var n = Vector3.Cross(m.Positions[idx[^2]] - m.Positions[idx[^3]], m.Positions[idx[^1]] - m.Positions[idx[^3]]);
            if (Vector3.Dot(n, u) < 0) (idx[^2], idx[^1]) = (idx[^1], idx[^2]);
        }
    }

    /// <summary>A palm or fern frond: an arching rachis with leaflets either side.</summary>
    public static void Frond(Ctx c, string leafRole, string rachisRole, Vector3 baseP, float azimuth, float elevation,
        float length, float leafletLen, float droop, int pairs, float leafletDroop, Vector3 tint, float rachisTint,
        float phase, float swayMul = 1f, float leafletForward = 0.45f)
    {
        pairs = Math.Max(c.Lod >= 2 ? 3 : 4, pairs - c.Lod * pairs / 3);
        var dir = new Vector3(MathF.Cos(elevation) * MathF.Cos(azimuth), MathF.Sin(elevation), MathF.Cos(elevation) * MathF.Sin(azimuth));
        var side0 = new Vector3(-MathF.Sin(azimuth), 0, MathF.Cos(azimuth));
        Vector3 Pt(float t)
        {
            var q = baseP + dir * length * t + new Vector3(0, -1, 0) * droop * length * t * t;
            if (q.Y < c.Floor && baseP.Y >= c.Floor - 0.001f) q.Y = c.Floor;
            return q;
        }
        if (c.Lod < 2)
            Blade(c, rachisRole, baseP, azimuth, elevation, length, length * 0.03f, droop, tint * rachisTint, phase, swayMul, segs: Math.Max(3, pairs / 2));
        var dt = 1f / pairs;
        for (var j = 0; j < pairs; j++)
        {
            var t = (j + 0.5f) * dt;
            var prof = 0.3f + 0.7f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Min(t * 0.9f + 0.05f, 1f)), 0.7f);
            var ll = leafletLen * prof;
            var tan = Vector3.Normalize(Pt(MathF.Min(t + 0.02f, 1f)) - Pt(MathF.Max(t - 0.02f, 0f)));
            var s = Vector3.Normalize(side0 - tan * Vector3.Dot(side0, tan));
            var p0 = Pt(t - dt * 0.5f);
            var p1 = Pt(t + dt * 0.5f);
            var pm = Pt(t);
            var tintHere = tint * (0.7f + 0.35f * t);
            foreach (var sign in new[] { -1f, 1f })
            {
                var tip = pm + s * sign * ll + tan * ll * leafletForward + new Vector3(0, -1, 0) * ll * leafletDroop;
                if (tip.Y < c.Floor && baseP.Y >= c.Floor - 0.001f) tip.Y = c.Floor;
                Vert V(Vector3 p, float u, float v) => new() { P = p, N = Vector3.UnitY, Uv = new Vector2(u, v), Sway = MathF.Pow(t, 1.3f) * swayMul, Phase = phase, Tint = tintHere };
                c.Mesh.Tri(leafRole, V(p0, 0, 0), V(p1, 0, 1), V(tip, 1, 0.5f), c.Flat, Vector3.UnitY);
            }
        }
    }

    private static float Hash(uint seed, int i, int k) => Noise.Hash(new Vector3(i, k, seed & 0xFFFF), seed);

    /// <summary>
    /// Alpha-textured planes standing in for a lump of foliage: sprigs radiating outwards from the lump's middle, each a
    /// quad of the atlas tile. Normals point away from the lump's centre (soft, rounded lighting even though the
    /// geometry is flat). Fewer, bigger cards at lower LODs.
    /// </summary>
    public static void Cards(Ctx c, string role, int tile, Vector3 center, Vector3 radii, Quaternion rot, int count, uint seed,
        Vector3 tint, float phase, float floorY = float.NegativeInfinity, float swayMul = 1f, float size = 1.9f, float ao = 0.3f)
    {
        var n = c.Lod == 0 ? count : c.Lod == 1 ? Math.Max(3, (int)MathF.Ceiling(count * 0.5f)) : Math.Max(2, (int)MathF.Ceiling(count * 0.3f));
        var s = (radii.X + radii.Z) * 0.5f * size * (1f + 0.3f * c.Lod);
        var m = c.Mesh;
        var safe = Vector3.Max(radii, new Vector3(1e-3f));
        for (var i = 0; i < n; i++)
        {
            var y = 1f - 2f * (i + 0.5f) / n;
            var rad = MathF.Sqrt(MathF.Max(0f, 1f - y * y));
            var th = i * 2.39996f + Hash(seed, i, 0) * 1.5f;
            var d = new Vector3(MathF.Cos(th) * rad, y, MathF.Sin(th) * rad);
            var pos = center + Vector3.Transform(d * radii * 0.5f, rot);
            var up = Vector3.Normalize(Vector3.Transform(d, rot));
            var side0 = Vector3.Cross(up, Vector3.UnitY);
            if (side0.LengthSquared() < 0.05f) side0 = Vector3.Cross(up, Vector3.UnitX);
            side0 = Vector3.Normalize(side0);
            var side = Vector3.Transform(side0, Quaternion.CreateFromAxisAngle(up, Hash(seed, i, 1) * 6.2832f));
            up = Vector3.Normalize(Vector3.Transform(up, Quaternion.CreateFromAxisAngle(side, (Hash(seed, i, 2) - 0.5f) * 0.9f)));
            var half = s * 0.5f;
            var baseP = pos - up * half * 0.45f;
            Span<Vector3> corner = [baseP - side * half, baseP + side * half, baseP + side * half + up * s, baseP - side * half + up * s];
            Span<Vector2> uv = [Atlas.Uv(tile, 0, 0), Atlas.Uv(tile, 1, 0), Atlas.Uv(tile, 1, 1), Atlas.Uv(tile, 0, 1)];
            Span<int> idx = stackalloc int[4];
            for (var k = 0; k < 4; k++)
            {
                var p = corner[k];
                if (p.Y < floorY) p.Y = floorY;
                var nrm = Vector3.Normalize(Vector3.Normalize((p - center) / safe) + new Vector3(0, 0.35f, 0));
                idx[k] = m.Add(new Vert
                {
                    P = p, N = nrm, Uv = uv[k], Sway = c.SwayAt(p.Y) * swayMul, Phase = phase,
                    Tint = tint * (1f - ao + ao * (nrm.Y * 0.5f + 0.5f)) * (k < 2 ? 0.9f : 1f),
                });
            }
            m.TriBoth(role, idx[0], idx[1], idx[2]);
            m.TriBoth(role, idx[0], idx[2], idx[3]);
        }
    }

    /// <summary>A curved strip of atlas tile (palm or fern frond, grass clump card): base at <paramref name="baseP"/>,
    /// arching under <paramref name="droop"/>, the tile's base at the strip's start and its tip at the end.</summary>
    public static void Strip(Ctx c, string role, int tile, Vector3 baseP, float azimuth, float elevation, float length, float width,
        float droop, Vector3 tint, float phase, float swayMul = 1f, int segs = 5, float fold = 0f)
    {
        segs = Math.Max(c.Lod >= 2 ? 2 : 3, segs - c.Lod);
        var useFold = fold > 0f && c.Lod < 2;
        var dir = new Vector3(MathF.Cos(elevation) * MathF.Cos(azimuth), MathF.Sin(elevation), MathF.Cos(elevation) * MathF.Sin(azimuth));
        var side0 = new Vector3(-MathF.Sin(azimuth), 0, MathF.Cos(azimuth));
        var m = c.Mesh;
        Vector3 Pt(float t)
        {
            var q = baseP + dir * length * t + new Vector3(0, -1, 0) * droop * length * t * t;
            if (q.Y < c.Floor && baseP.Y >= c.Floor - 0.001f) q.Y = c.Floor;
            return q;
        }
        var rows = new List<int[]>();
        for (var i = 0; i <= segs; i++)
        {
            var t = (float)i / segs;
            var p = Pt(t);
            var tan = Vector3.Normalize(Pt(MathF.Min(t + 0.02f, 1f)) - Pt(MathF.Max(t - 0.02f, 0f)));
            var s = side0 - tan * Vector3.Dot(side0, tan);
            s = s.LengthSquared() < 1e-9f ? Vector3.UnitX : Vector3.Normalize(s);
            var face = Vector3.Cross(tan, s);
            if (face.Y < 0) face = -face;
            var nrm = Vector3.Normalize(face * 0.4f + Vector3.UnitY * 0.9f);
            var tt = tint * (0.7f + 0.3f * t);
            var sway = MathF.Pow(t, 1.5f) * swayMul;
            Vert V(Vector3 pos, float u) => new() { P = pos, N = nrm, Uv = Atlas.Uv(tile, u, t), Sway = sway, Phase = phase, Tint = tt };
            if (useFold)
            {
                // an inverted V (ridge along the midrib) so the frond stays visible from every side
                rows.Add([m.Add(V(p - s * width * 0.5f, 0)), m.Add(V(p + face * width * fold, 0.5f)), m.Add(V(p + s * width * 0.5f, 1))]);
            }
            else rows.Add([m.Add(V(p - s * width * 0.5f, 0)), m.Add(V(p + s * width * 0.5f, 1))]);
        }
        for (var i = 0; i < segs; i++)
            for (var k = 0; k + 1 < rows[i].Length; k++)
            {
                m.TriBoth(role, rows[i][k], rows[i][k + 1], rows[i + 1][k + 1]);
                m.TriBoth(role, rows[i][k], rows[i + 1][k + 1], rows[i + 1][k]);
            }
    }

    /// <summary>A conifer tier made of needle-spray cards radiating from the trunk and drooping outwards.</summary>
    public static void Tier(Ctx c, string role, int tile, Vector3 rimCenter, float radius, float height, float droop, int count,
        float rotate, uint seed, Vector3 tint, float phase, float swayMul = 1f)
    {
        var k = c.Lod == 0 ? count : c.Lod == 1 ? Math.Max(5, count - 3) : Math.Max(4, count - 5);
        var m = c.Mesh;
        var w = MathF.Max(2f * MathF.PI * radius / k * 1.6f, radius * 0.5f) * (1f + 0.1f * c.Lod);
        for (var i = 0; i < k; i++)
        {
            var ang = rotate + i * 2f * MathF.PI / k + (Hash(seed, i, 0) - 0.5f) * 0.3f;
            var radial = new Vector3(MathF.Cos(ang), 0, MathF.Sin(ang));
            var side = new Vector3(-MathF.Sin(ang), 0, MathF.Cos(ang));
            var len = radius * (0.95f + 0.2f * Hash(seed, i, 1));
            var inner = rimCenter + radial * radius * 0.04f + new Vector3(0, height * 0.55f, 0);
                        var outer = rimCenter + radial * len + new Vector3(0, -droop, 0);
            Vector3[] centres = [inner, outer];
            var nrm = Vector3.Normalize(Vector3.UnitY * 0.9f + radial * 0.45f);
            var rows = new List<(int l, int r)>();
            for (var j = 0; j < 2; j++)
            {
                var t = j;
                var tt = tint * (0.62f + 0.43f * t);
                var sway = c.SwayAt(centres[j].Y) * swayMul;
                var l = m.Add(new Vert { P = centres[j] - side * w * 0.5f, N = nrm, Uv = Atlas.Uv(tile, 0, t), Sway = sway, Phase = phase, Tint = tt });
                var r = m.Add(new Vert { P = centres[j] + side * w * 0.5f, N = nrm, Uv = Atlas.Uv(tile, 1, t), Sway = sway, Phase = phase, Tint = tt });
                rows.Add((l, r));
            }
            for (var j = 0; j < 1; j++)
            {
                m.TriBoth(role, rows[j].l, rows[j].r, rows[j + 1].r);
                m.TriBoth(role, rows[j].l, rows[j + 1].r, rows[j + 1].l);
            }
        }
    }

    /// <summary>A solid of revolution around the local Y axis from a (radius, height) profile; ribs optional (cactus).</summary>
    public static void Lathe(Ctx c, string role, Vector3 origin, Quaternion rot, IReadOnlyList<Vector2> profile, int sides,
        Vector3 tint, float phase, float swayMul = 1f, int ribs = 0, float ribDepth = 0f, float groundAo = 0.3f)
    {
        sides = ribs > 0 ? ribs * Math.Max(1, 3 - c.Lod) : c.Sides(sides);
        var m = c.Mesh;
        var rows = new int[profile.Count][];
        for (var i = 0; i < profile.Count; i++)
        {
            var (r, y) = (profile[i].X, profile[i].Y);
            var prev = profile[Math.Max(i - 1, 0)];
            var next = profile[Math.Min(i + 1, profile.Count - 1)];
            var tan = new Vector2(next.X - prev.X, next.Y - prev.Y);
            var nrm2 = Vector2.Normalize(new Vector2(tan.Y, -tan.X)); // outward in (radius, height)
            if (float.IsNaN(nrm2.X)) nrm2 = new Vector2(1, 0);
            rows[i] = new int[sides + 1];
            for (var k = 0; k <= sides; k++)
            {
                var ang = k % sides * 2f * MathF.PI / sides;
                var rib = ribs > 0 ? 1f + ribDepth * MathF.Cos(ribs * ang) : 1f;
                var radial = new Vector3(MathF.Cos(ang), 0, MathF.Sin(ang));
                var local = radial * (r * rib) + new Vector3(0, y, 0);
                var p = origin + Vector3.Transform(local, rot);
                var tangent = new Vector3(-MathF.Sin(ang), 0, MathF.Cos(ang));
                // d(radius)/d(angle) of the rib modulation tilts the normal sideways, so ribs catch light.
                var ribSlope = ribs > 0 ? -ribDepth * ribs * MathF.Sin(ribs * ang) / rib : 0f;
                var n = Vector3.Normalize(Vector3.Transform(radial * nrm2.X + new Vector3(0, nrm2.Y, 0) - tangent * ribSlope * nrm2.X, rot));
                var ao = 1f - groundAo + groundAo * Math.Clamp(p.Y / MathF.Max(0.4f * c.Height, 0.1f), 0f, 1f);
                rows[i][k] = m.Add(new Vert
                {
                    P = p,
                    N = n,
                    Uv = new Vector2((float)k / sides, (float)i / MathF.Max(profile.Count - 1, 1)),
                    Sway = c.SwayAt(p.Y) * swayMul,
                    Phase = phase,
                    Tint = tint * ao,
                });
            }
        }
        for (var i = 0; i + 1 < profile.Count; i++)
            for (var k = 0; k < sides; k++)
            {
                m.TriOut(role, rows[i][k], rows[i][k + 1], rows[i + 1][k + 1]);
                m.TriOut(role, rows[i][k], rows[i + 1][k + 1], rows[i + 1][k]);
            }
    }
}
