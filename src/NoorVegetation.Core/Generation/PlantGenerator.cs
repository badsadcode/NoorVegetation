using NoorVegetation.Geometry;
using NoorVegetation.Model;
using NoorVegetation.Species;

namespace NoorVegetation.Generation;

/// <summary>One plant meshed at one level of detail: its parts in order.</summary>
public sealed class PlantMesh
{
    public int Lod { get; init; }
    public List<(string Part, Mesh Mesh)> Parts { get; } = [];

    public int TriangleCount => Parts.Sum(p => p.Mesh.TriangleCount);
    public int VertexCount => Parts.Sum(p => p.Mesh.Positions.Count);

    public Aabb Bounds()
    {
        var b = Aabb.Empty;
        foreach (var (_, m) in Parts) b = b.Union(m.Bounds());
        return b;
    }

    public Mesh Merged()
    {
        var m = new Mesh();
        foreach (var (_, part) in Parts) m.Append(part);
        return m;
    }
}

/// <summary>A generated plant: the recipe, the resolved plan, the species blueprint and the meshes for each LOD.</summary>
public sealed class Plant
{
    public required Recipe Recipe { get; init; }
    public required Plan Plan { get; init; }
    public required Blueprint Blueprint { get; init; }
    public required PlantMesh[] Lods { get; init; }

    public SpeciesInfo Species => Plan.Species;
    public PlantMesh Lod0 => Lods[0];
    public string Name => Recipe.Name is { Length: > 0 } n ? n : $"{Species.Id}_{Recipe.Seed}";
}

/// <summary>Resolves a recipe into a plan, runs the species builder and meshes the result at three levels of detail.</summary>
public static class PlantGenerator
{
    /// <summary>Bump whenever the same recipe would give a different plant.</summary>
    public const string Version = "0.2.0";
    public const int LodCount = 3;

    public static readonly string[] Stages = ["plan", "structure", "foliage", "look"];

    public static Plan Resolve(Recipe recipe)
    {
        var species = Registry.Get(recipe.Species);
        var season = recipe.Season.ToLowerInvariant();
        if (!Seasons.All.Contains(season)) throw new ArgumentException($"Unknown season '{recipe.Season}'. Known: {string.Join(", ", Seasons.All)}");
        var style = recipe.Style.ToLowerInvariant();
        if (style is not ("lowpoly" or "soft")) throw new ArgumentException($"Unknown style '{recipe.Style}'. Known: lowpoly, soft");
        var mode = recipe.Mode.ToLowerInvariant();
        if (mode is not ("cards" or "mesh")) throw new ArgumentException($"Unknown mode '{recipe.Mode}'. Known: cards, mesh");
        ulong SeedFor(string stage) => recipe.StageSeeds.TryGetValue(stage, out var s) ? s : recipe.Seed;

        var pr = Rng.Stream(SeedFor("plan"), "plan");
        var age = recipe.Age.ToLowerInvariant() switch
        {
            "young" => 0.15f,
            "mature" => 0.55f,
            "old" => 0.95f,
            "auto" => pr.Range(0.1f, 1f),
            var other => throw new ArgumentException($"Unknown age '{other}'. Known: young, mature, old, auto"),
        };
        var density = recipe.Density.ToLowerInvariant() switch
        {
            "low" => 0.65f,
            "medium" => 1f,
            "high" => 1.35f,
            "auto" => pr.Range(0.85f, 1.2f),
            var other => throw new ArgumentException($"Unknown density '{other}'. Known: low, medium, high, auto"),
        };
        var jitter = pr.Range(-0.18f, 0.18f);
        var height = recipe.Height > 0
            ? recipe.Height
            : species.MinHeight + (species.MaxHeight - species.MinHeight) * Math.Clamp(0.2f + 0.6f * age + jitter, 0f, 1f);
        return new Plan
        {
            Species = species,
            Recipe = recipe,
            Height = height,
            Age = age,
            Density = density,
            Season = season,
            Flat = style == "lowpoly",
            Cards = mode == "cards",
            Structure = Rng.Stream(SeedFor("structure"), "structure"),
            Foliage = Rng.Stream(SeedFor("foliage"), "foliage"),
            Look = Rng.Stream(SeedFor("look"), "look"),
        };
    }

    public static Plant Generate(Recipe recipe)
    {
        var plan = Resolve(recipe);
        var bp = new Blueprint();
        plan.Species.Build(bp, plan);
        bp.Finish();
        var lods = new PlantMesh[LodCount];
        for (var l = 0; l < LodCount; l++) lods[l] = MeshAt(bp, plan, l);
        return new Plant { Recipe = recipe, Plan = plan, Blueprint = bp, Lods = lods };
    }

    public static PlantMesh MeshAt(Blueprint bp, Plan plan, int lod)
    {
        var result = new PlantMesh { Lod = lod };
        var ctxs = new Dictionary<string, Ctx>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var item in bp.Items)
        {
            if (item.MaxLod < lod) continue;
            if (!ctxs.TryGetValue(item.Part, out var ctx))
            {
                ctxs[item.Part] = ctx = new Ctx { Lod = lod, Flat = plan.Flat, Height = plan.Height };
                order.Add(item.Part);
            }
            item.Build(ctx);
        }
        foreach (var part in order)
            if (!ctxs[part].Mesh.IsEmpty) result.Parts.Add((part, ctxs[part].Mesh));
        return result;
    }
}
