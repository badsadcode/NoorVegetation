using System.Text.Json;
using NoorVegetation.Generation;
using NoorVegetation.Model;
using NoorVegetation.Species;
using NoorVegetation.Validation;

namespace NoorVegetation.Export;

/// <summary>What the interfaces (the local server and the in-browser WebAssembly build) share: reading a recipe from
/// options or a query string, and the catalog / info JSON the page shows.</summary>
public static class PlantApi
{
    /// <summary>Builds a recipe from named options (the same names as the CLI flags). Throws ArgumentException on bad values.</summary>
    public static Recipe RecipeFrom(Func<string, string?> get, string? species = null, ulong? seed = null)
    {
        var r = new Recipe
        {
            Species = species ?? get("species") ?? "oak",
            Seed = seed ?? (get("seed") is { } sd ? (ulong.TryParse(sd, out var s) ? s : throw new ArgumentException("--seed needs a non-negative whole number.")) : 1),
            Season = get("season") ?? "summer",
            Style = get("style") ?? "lowpoly",
            Mode = get("mode") ?? "cards",
            Height = get("height") is { } h ? (float.TryParse(h, System.Globalization.CultureInfo.InvariantCulture, out var hv) ? hv : throw new ArgumentException("--height needs a number.")) : 0f,
            Age = get("age") ?? "auto",
            Density = get("density") ?? "auto",
            Name = get("name"),
        };
        if (get("stage-seed") is { } ss)
            foreach (var part in ss.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var kv = part.Split('=');
                if (kv.Length != 2 || !PlantGenerator.Stages.Contains(kv[0]) || !ulong.TryParse(kv[1], out var v))
                    throw new ArgumentException($"Bad --stage-seed '{part}'. Use stage=number with stage one of {string.Join(", ", PlantGenerator.Stages)}.");
                r.StageSeeds[kv[0]] = v;
            }
        return r;
    }

    /// <summary>Parses "a=b&amp;c=d" (URL-encoded) into a lookup.</summary>
    public static Func<string, string?> Query(string query)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = pair.Split('=', 2);
            var v = kv.Length > 1 ? Uri.UnescapeDataString(kv[1].Replace('+', ' ')) : "true";
            if (v.Length > 0) d[Uri.UnescapeDataString(kv[0])] = v;
        }
        return k => d.GetValueOrDefault(k);
    }

    public static string CatalogJson() => JsonSerializer.Serialize(new
    {
        version = PlantGenerator.Version,
        seasons = Seasons.All,
        categories = Registry.Categories,
        species = Registry.All.Select(s => new { id = s.Id, category = s.Category, name = s.Display, min = s.MinHeight, max = s.MaxHeight, habitat = s.Habitat, deciduous = s.Deciduous, description = s.Description }),
    }, PlantFiles.Json);

    public static string InfoJson(Plant plant)
    {
        var rep = PlantValidator.Validate(plant);
        return JsonSerializer.Serialize(new
        {
            name = plant.Name,
            recipe = PlantFiles.RecipeObject(plant.Recipe),
            metadata = PlantFiles.Metadata(plant, rep),
            validation = new { status = rep.Status, issues = rep.Issues, metrics = rep.Metrics },
            resolved = new { height = plant.Plan.Height, age = plant.Plan.Age, density = plant.Plan.Density },
        }, PlantFiles.Json);
    }

    /// <summary>All of a plant's files as a zip (GLBs with shared PNG textures, recipe, metadata, validation).</summary>
    public static byte[] ZipFiles(Plant plant)
    {
        var tmp = Path.Combine(Path.GetTempPath(), "noorveg_" + Guid.NewGuid().ToString("N"));
        try
        {
            PlantFiles.Write(plant, tmp, true, externalTextures: true);
            using var ms = new MemoryStream();
            using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, true))
                foreach (var f in Directory.GetFiles(tmp))
                {
                    var entry = zip.CreateEntry(Path.GetFileName(f));
                    using var es = entry.Open();
                    es.Write(File.ReadAllBytes(f));
                }
            return ms.ToArray();
        }
        finally { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); }
    }
}
