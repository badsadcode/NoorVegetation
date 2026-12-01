using System.Numerics;
using NoorVegetation.Generation;
using NoorVegetation.Geometry;

namespace NoorVegetation.Validation;

public sealed record Issue(string Severity, string Code, string Message);

public sealed class ValidationReport
{
    public List<Issue> Issues { get; } = [];
    public Dictionary<string, object> Metrics { get; } = [];
    public string Status => Issues.Any(i => i.Severity == "error") ? "error" : Issues.Any(i => i.Severity == "warn") ? "warn" : "pass";
    public bool Passed => Status != "error";

    public void Error(string code, string msg) => Issues.Add(new Issue("error", code, msg));
    public void Warn(string code, string msg) => Issues.Add(new Issue("warn", code, msg));
}

/// <summary>Checks a plant is game ready: finite and sane geometry, grounded, materials present, LOD budgets, wind data in range.</summary>
public static class PlantValidator
{
    /// <summary>Triangle budgets for LOD0 by category (warnings only).</summary>
    public static readonly Dictionary<string, int> Budgets = new()
    {
        ["tree"] = 9000, ["bush"] = 5000, ["grass"] = 3000, ["flower"] = 2800, ["aquatic"] = 3000, ["desert"] = 4500, ["other"] = 4500,
    };

    public static ValidationReport Validate(Plant plant)
    {
        var rep = new ValidationReport();
        var bp = plant.Blueprint;
        var cat = plant.Species.Category;
        var lodTris = new List<int>();

        foreach (var lod in plant.Lods)
        {
            var tris = lod.TriangleCount;
            lodTris.Add(tris);
            rep.Metrics[$"lod{lod.Lod}_triangles"] = tris;
            rep.Metrics[$"lod{lod.Lod}_vertices"] = lod.VertexCount;
            if (tris == 0) { rep.Error("empty_mesh", $"LOD{lod.Lod} has no triangles."); continue; }
            var degenerate = 0;
            foreach (var (part, m) in lod.Parts)
            {
                for (var i = 0; i < m.Positions.Count; i++)
                {
                    if (!IsFinite(m.Positions[i]) || !IsFinite(m.Normals[i]) || !IsFinite(m.Uvs[i]) || !IsFinite(m.Tints[i]))
                    {
                        rep.Error("non_finite", $"LOD{lod.Lod} part '{part}' has a non-finite vertex attribute at {i}.");
                        break;
                    }
                    var nl = m.Normals[i].Length();
                    if (MathF.Abs(nl - 1f) > 0.02f) { rep.Error("bad_normal", $"LOD{lod.Lod} part '{part}' has a non-unit normal ({nl:0.###}) at vertex {i}."); break; }
                    var w = m.Wind[i];
                    if (w.X < -0.001f || w.X > 1.001f) { rep.Error("wind_range", $"LOD{lod.Lod} part '{part}' has wind sway {w.X:0.###} outside 0..1."); break; }
                }
                foreach (var (role, idx) in m.Groups)
                {
                    if (!bp.Materials.ContainsKey(role)) rep.Error("missing_material", $"Part '{part}' uses material '{role}' that the species did not define.");
                    for (var t = 0; t + 2 < idx.Count; t += 3)
                    {
                        if (idx[t] >= m.Positions.Count || idx[t + 1] >= m.Positions.Count || idx[t + 2] >= m.Positions.Count) { rep.Error("bad_index", $"Part '{part}' has an out of range index."); break; }
                        var a = m.Positions[idx[t]];
                        var cr = Vector3.Cross(m.Positions[idx[t + 1]] - a, m.Positions[idx[t + 2]] - a).LengthSquared();
                        if (cr < 1e-14f) degenerate++;
                    }
                }
            }
            if (degenerate > tris * 0.01 + 2) rep.Warn("degenerate_triangles", $"LOD{lod.Lod} has {degenerate} zero-area triangles.");
        }

        for (var l = 1; l < lodTris.Count; l++)
            if (lodTris[l] > lodTris[l - 1] * 0.9 && lodTris[l - 1] > 60)
                rep.Warn("lod_not_lighter", $"LOD{l} ({lodTris[l]} tris) is not meaningfully lighter than LOD{l - 1} ({lodTris[l - 1]}).");
        if (lodTris.Count > 0 && Budgets.TryGetValue(cat, out var budget) && lodTris[0] > budget)
            rep.Warn("over_budget", $"LOD0 has {lodTris[0]} triangles, over the {budget} budget for {cat}s.");

        var b = plant.Lod0.Bounds();
        if (!b.IsEmpty)
        {
            rep.Metrics["bounds_min"] = b.MinArray();
            rep.Metrics["bounds_max"] = b.MaxArray();
            rep.Metrics["height"] = MathF.Round(b.Size.Y, 3);
            rep.Metrics["width"] = MathF.Round(MathF.Max(b.Size.X, b.Size.Z), 3);
            var water = bp.Facts.TryGetValue("water_mode", out var wm) ? wm as string : null;
            if (water != "submerged" && b.Min.Y < -0.12f) rep.Error("below_ground", $"The plant reaches {b.Min.Y:0.###} m below its base; it should start at y = 0.");
            if (b.Min.Y > 0.15f) rep.Error("floating", $"The plant's lowest point is {b.Min.Y:0.###} m above its base; it should touch y = 0.");
            var want = plant.Plan.Height;
            if (water == null && plant.Species.Id != "log" && b.Size.Y < want * 0.5f) rep.Warn("short", $"Built {b.Size.Y:0.##} m tall, well under the planned {want:0.##} m.");
            if (b.Size.Y > want * 1.6f && water != "floating" && plant.Species.Id != "log") rep.Warn("tall", $"Built {b.Size.Y:0.##} m tall, well over the planned {want:0.##} m.");
        }

        var needsCollision = cat is "tree" or "desert" || plant.Species.Id is "bush" or "berry_bush" or "bamboo" or "shrub" or "bramble" or "heather" or "agave";
        if (needsCollision && bp.Colliders.Count == 0) rep.Warn("no_collision", "No collision pieces were defined.");
        foreach (var c in bp.Colliders)
            if (!IsFinite(c.From) || !IsFinite(c.To) || c.RadiusFrom <= 0 || c.RadiusTo <= 0) rep.Error("bad_collider", $"Collider '{c.Id}' is invalid.");
        foreach (var mk in bp.Markers)
            if (!IsFinite(mk.Position)) rep.Error("bad_marker", $"Marker '{mk.Id}' is not finite.");
        if (!bp.Markers.Any(m => m.Kind == "base")) rep.Warn("no_base_marker", "No base marker.");

        rep.Metrics["materials"] = plant.Lod0.Parts.SelectMany(p => p.Mesh.Groups.Keys).Distinct().Count();
        rep.Metrics["parts"] = plant.Lod0.Parts.Count;
        return rep;
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
    private static bool IsFinite(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);
}
