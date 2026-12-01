using System.Numerics;

namespace NoorVegetation.Geometry;

/// <summary>One vertex. <see cref="Tint"/> is a linear multiplier baked into COLOR_0 (variation and ambient occlusion);
/// <see cref="Sway"/> and <see cref="Phase"/> are the wind data written to TEXCOORD_1.</summary>
public struct Vert
{
    public Vector3 P, N;
    public Vector2 Uv;
    public float Sway, Phase;
    public Vector3 Tint;
}

/// <summary>
/// A triangle mesh split into groups by material role. Vertices carry a normal, UV, a baked colour tint and wind data.
/// Faces can be flat (low-poly look) or smooth; winding is fixed up against an "outward" hint so faces never point in.
/// </summary>
public sealed class Mesh
{
    public List<Vector3> Positions { get; } = [];
    public List<Vector3> Normals { get; } = [];
    public List<Vector2> Uvs { get; } = [];
    public List<Vector2> Wind { get; } = [];
    public List<Vector3> Tints { get; } = [];

    /// <summary>Triangle indices per material role, ordered by name so output is deterministic.</summary>
    public SortedDictionary<string, List<int>> Groups { get; } = new(StringComparer.Ordinal);

    public bool IsEmpty => Positions.Count == 0;

    public int TriangleCount
    {
        get
        {
            var n = 0;
            foreach (var g in Groups.Values) n += g.Count;
            return n / 3;
        }
    }

    public Aabb Bounds()
    {
        var b = Aabb.Empty;
        foreach (var p in Positions) b = b.Include(p);
        return b;
    }

    public int Add(in Vert v)
    {
        Positions.Add(v.P);
        Normals.Add(v.N);
        Uvs.Add(v.Uv);
        Wind.Add(new Vector2(v.Sway, v.Phase));
        Tints.Add(v.Tint);
        return Positions.Count - 1;
    }

    public void Tri(string role, int a, int b, int c)
    {
        if (!Groups.TryGetValue(role, out var idx)) Groups[role] = idx = [];
        idx.Add(a);
        idx.Add(b);
        idx.Add(c);
    }

    /// <summary>Adds an indexed triangle, flipping the winding so it agrees with the vertex normals; degenerates are skipped.</summary>
    public void TriOut(string role, int a, int b, int c)
    {
        var n = Vector3.Cross(Positions[b] - Positions[a], Positions[c] - Positions[a]);
        if (n.LengthSquared() < 1e-14f) return;
        if (Vector3.Dot(n, Normals[a] + Normals[b] + Normals[c]) < 0) (b, c) = (c, b);
        Tri(role, a, b, c);
    }

    /// <summary>A card: the front face (winding agrees with the normals) plus a back face reusing the same vertices, so both
    /// sides are lit by the same normals. Pair with a single-sided material.</summary>
    public void TriBoth(string role, int a, int b, int c)
    {
        var n = Vector3.Cross(Positions[b] - Positions[a], Positions[c] - Positions[a]);
        if (n.LengthSquared() < 1e-14f) return;
        if (Vector3.Dot(n, Normals[a] + Normals[b] + Normals[c]) < 0) (b, c) = (c, b);
        Tri(role, a, b, c);
        Tri(role, a, c, b);
    }

    /// <summary>
    /// Adds a triangle. <paramref name="outward"/> (a direction the face should look towards) fixes the winding.
    /// When <paramref name="flat"/> the three vertices get the face normal, otherwise their own normals are kept
    /// (and flipped with the winding).
    /// </summary>
    public void Tri(string role, Vert a, Vert b, Vert c, bool flat, Vector3? outward = null)
    {
        var n = Vector3.Cross(b.P - a.P, c.P - a.P);
        var len = n.Length();
        if (len < 1e-9f) return;
        n /= len;
        if (outward is { } o && Vector3.Dot(n, o) < 0)
        {
            (b, c) = (c, b);
            n = -n;
        }
        if (flat)
        {
            a.N = b.N = c.N = n;
        }
        else
        {
            // Keep smooth normals but make sure they agree with the winding.
            if (Vector3.Dot(a.N, n) < 0 && Vector3.Dot(b.N, n) < 0 && Vector3.Dot(c.N, n) < 0)
            {
                a.N = -a.N;
                b.N = -b.N;
                c.N = -c.N;
            }
        }
        Tri(role, Add(a), Add(b), Add(c));
    }

    public void Append(Mesh other)
    {
        var start = Positions.Count;
        Positions.AddRange(other.Positions);
        Normals.AddRange(other.Normals);
        Uvs.AddRange(other.Uvs);
        Wind.AddRange(other.Wind);
        Tints.AddRange(other.Tints);
        foreach (var (mat, src) in other.Groups)
        {
            if (!Groups.TryGetValue(mat, out var idx)) Groups[mat] = idx = [];
            foreach (var i in src) idx.Add(i + start);
        }
    }
}
