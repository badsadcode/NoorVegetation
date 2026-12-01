using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using NoorVegetation.Generation;
using NoorVegetation.Model;
using NoorVegetation.Validation;

namespace NoorVegetation.Export;

/// <summary>Writes a plant's files: the GLB (+ LODs, collision), the recipe, metadata and validation report.</summary>
public static class PlantFiles
{
    public static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static object RecipeObject(Recipe r) => new
    {
        generator_version = PlantGenerator.Version,
        species = r.Species,
        seed = r.Seed,
        season = r.Season,
        style = r.Style,
        mode = r.Mode,
        height = r.Height,
        age = r.Age,
        density = r.Density,
        stage_seeds = r.StageSeeds.Count == 0 ? null : r.StageSeeds,
        name = r.Name,
    };

    public static Recipe ReadRecipe(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var e = doc.RootElement;
        var r = new Recipe();
        if (e.TryGetProperty("species", out var sp)) r.Species = sp.GetString() ?? r.Species;
        if (e.TryGetProperty("seed", out var sd)) r.Seed = sd.GetUInt64();
        if (e.TryGetProperty("season", out var se)) r.Season = se.GetString() ?? r.Season;
        if (e.TryGetProperty("style", out var st)) r.Style = st.GetString() ?? r.Style;
        r.Mode = "mesh"; // recipes from 0.1.0 predate cards mode
        if (e.TryGetProperty("mode", out var mo)) r.Mode = mo.GetString() ?? r.Mode;
        if (e.TryGetProperty("height", out var h)) r.Height = h.GetSingle();
        if (e.TryGetProperty("age", out var ag)) r.Age = ag.GetString() ?? r.Age;
        if (e.TryGetProperty("density", out var de)) r.Density = de.GetString() ?? r.Density;
        if (e.TryGetProperty("name", out var nm) && nm.ValueKind == JsonValueKind.String) r.Name = nm.GetString();
        if (e.TryGetProperty("stage_seeds", out var ss) && ss.ValueKind == JsonValueKind.Object)
            foreach (var p in ss.EnumerateObject()) r.StageSeeds[p.Name] = p.Value.GetUInt64();
        return r;
    }

    public static object Metadata(Plant plant, ValidationReport report)
    {
        var bp = plant.Blueprint;
        var b = plant.Lod0.Bounds();
        static float[] V(Vector3 v) => [MathF.Round(v.X, 3), MathF.Round(v.Y, 3), MathF.Round(v.Z, 3)];
        return new
        {
            generator = "NoorVegetation",
            generator_version = PlantGenerator.Version,
            species = plant.Species.Id,
            display_name = plant.Species.Display,
            category = plant.Species.Category,
            habitat = plant.Species.Habitat,
            deciduous = plant.Species.Deciduous,
            description = plant.Species.Description,
            seed = plant.Recipe.Seed,
            season = plant.Plan.Season,
            style = plant.Recipe.Style,
            mode = plant.Recipe.Mode,
            textures = bp.Materials.Values.Where(m => m.Texture != null).Select(m => m.Texture).Distinct(),
            age = MathF.Round(plant.Plan.Age, 3),
            density = MathF.Round(plant.Plan.Density, 3),
            planned_height = MathF.Round(plant.Plan.Height, 3),
            units = "meters",
            axes = new { up = "+Y", ground = "y = 0 (water surface for aquatic species)" },
            bounds = new { min = V(b.Min), max = V(b.Max), size = V(b.Size) },
            wind = new { uv2 = "TEXCOORD_1: x = sway weight 0..1 (0 at the base), y = per-lump phase 0..1", color0 = "baked brightness tint (multiply into base colour)" },
            lods = plant.Lods.Select(l => new { lod = l.Lod, triangles = l.TriangleCount, vertices = l.VertexCount, file = l.Lod == 0 ? ".glb" : $".lod{l.Lod}.glb" }),
            parts = plant.Lod0.Parts.Select(p => new { name = p.Part, triangles = p.Mesh.TriangleCount, materials = p.Mesh.Groups.Keys }),
            materials = plant.Lod0.Parts.SelectMany(p => p.Mesh.Groups.Keys).Distinct().Where(bp.Materials.ContainsKey).Select(k => new
            {
                role = k,
                color = V(bp.Materials[k].Color),
                roughness = bp.Materials[k].Roughness,
                double_sided = bp.Materials[k].DoubleSided,
            }),
            markers = bp.Markers.Select(m => new { id = m.Id, kind = m.Kind, position = V(m.Position), direction = V(m.Direction), radius = MathF.Round(m.Radius, 3) }),
            colliders = bp.Colliders.Select(c => new { id = c.Id, from = V(c.From), to = V(c.To), radius_from = MathF.Round(c.RadiusFrom, 3), radius_to = MathF.Round(c.RadiusTo, 3) }),
            facts = bp.Facts,
            validation = report.Status,
        };
    }

    public static string Write(Plant plant, string dir, bool lods = true, bool externalTextures = false)
    {
        Directory.CreateDirectory(dir);
        var stem = Path.Combine(dir, plant.Name);
        var report = PlantValidator.Validate(plant);
        var embed = !externalTextures;
        if (externalTextures)
            foreach (var tex in plant.Blueprint.Materials.Values.Select(m => m.Texture).OfType<string>().Distinct())
                File.WriteAllBytes(Path.Combine(dir, GlbWriter.TextureFile(tex)), Texture.Atlas.Png(tex));
        File.WriteAllBytes(stem + ".glb", GlbWriter.WritePlant(plant, 0, embedTextures: embed));
        if (lods)
        {
            File.WriteAllBytes(stem + ".lod1.glb", GlbWriter.WritePlant(plant, 1, markers: false, embedTextures: embed));
            File.WriteAllBytes(stem + ".lod2.glb", GlbWriter.WritePlant(plant, 2, markers: false, embedTextures: embed));
        }
        if (plant.Blueprint.Colliders.Count > 0) File.WriteAllBytes(stem + ".collision.glb", GlbWriter.WriteCollision(plant));
        File.WriteAllText(stem + ".recipe.json", JsonSerializer.Serialize(RecipeObject(plant.Recipe), Json));
        File.WriteAllText(stem + ".metadata.json", JsonSerializer.Serialize(Metadata(plant, report), Json));
        File.WriteAllText(stem + ".validation.json", JsonSerializer.Serialize(new { status = report.Status, issues = report.Issues, metrics = report.Metrics }, Json));
        return stem;
    }
}
