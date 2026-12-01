using System.Diagnostics;
using System.Text.Json;
using NoorVegetation.Export;
using NoorVegetation.Generation;
using NoorVegetation.Model;
using NoorVegetation.Species;
using NoorVegetation.Validation;

namespace NoorVegetation.Cli;

internal static class Program
{
    private const string Usage = """
        noorveg: procedural vegetation generator (trees, bushes, grass, flowers, aquatic and desert plants)

        Commands
          list                                   all species, by category
          generate --species oak --seed 42       one plant -> out/<species>_<seed>.glb (+ lod1, lod2, collision, recipe, metadata, validation)
          gallery  --count 4                     every species (or --category / --species a,b), several seeds each
          recipe   <file.recipe.json>            rebuild a plant from its recipe
          textures --out dir                     write the foliage atlas and bark tile as PNGs (greyscale + alpha; tinted by material colour)
          serve    --port 5173                   local web interface: 3D viewer with every option, wind, LODs, collision, downloads
          stress   --count 500                   generate and validate lots of random plants, report failures and timings

        Options
          --species <id>        see `list`                    --seed <n>              (default 1)
          --season spring|summer|autumn|winter|dry            --style lowpoly|soft    (default lowpoly)
          --mode cards|mesh     cards = alpha-textured planes for foliage (light, default); mesh = modelled foliage geometry
          --height <metres>     (default: from species range, seed and age)
          --age young|mature|old|auto                         --density low|medium|high|auto
          --stage-seed plan=3,structure=5,foliage=2,look=9    reroll one stage only
          --name <name>         file and node name            --out <dir>             (default out)
          --external-textures   (generate) share foliage_atlas.png / bark_tile.png next to the GLBs instead of embedding them
          --embed-textures      (gallery) embed textures in every GLB (gallery shares them by default)
          --no-lods             skip the LOD and extra files  --category tree|bush|grass|flower|aquatic|desert|other
        """;

    private static int Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            Console.WriteLine(Usage);
            return 0;
        }
        try
        {
            var cmd = args[0];
            var opts = Options.Parse(args.Skip(1).ToArray());
            return cmd switch
            {
                "list" => List(),
                "generate" => Generate(opts),
                "gallery" => Gallery(opts),
                "recipe" => FromRecipe(opts),
                "stress" => Stress(opts),
                "textures" => Textures(opts),
                "serve" => Server.Run(opts),
                _ => Fail($"Unknown command '{cmd}'.\n\n{Usage}"),
            };
        }
        catch (ArgumentException e)
        {
            return Fail(e.Message);
        }
    }

    private static int Textures(Options o)
    {
        var dir = o.Get("out") ?? "out/textures";
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, "foliage_atlas.png"), Texture.Atlas.AtlasPng);
        File.WriteAllBytes(Path.Combine(dir, "bark_tile.png"), Texture.Atlas.BarkPng);
        Console.WriteLine($"wrote foliage_atlas.png ({Texture.Atlas.Width}x{Texture.Atlas.Height}, tiles: {string.Join(", ", Texture.Atlas.TileNames)}) and bark_tile.png to {dir}");
        return 0;
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine(message);
        return 2;
    }

    private static int List()
    {
        foreach (var cat in Registry.Categories)
        {
            Console.WriteLine($"{cat.ToUpperInvariant()}");
            foreach (var s in Registry.All.Where(s => s.Category == cat))
                Console.WriteLine($"  {s.Id,-14} {s.MinHeight,5:0.##}-{s.MaxHeight,-5:0.##} m  {s.Habitat,-9} {s.Description}");
        }
        Console.WriteLine($"\n{Registry.All.Count} species. Seasons: {string.Join(", ", Seasons.All)}.");
        return 0;
    }

    internal static Recipe RecipeFrom(Options o, string? species = null, ulong? seed = null)
    {
        var r = new Recipe
        {
            Species = species ?? o.Get("species") ?? "oak",
            Seed = seed ?? o.GetU64("seed", 1),
            Season = o.Get("season") ?? "summer",
            Style = o.Get("style") ?? "lowpoly",
            Mode = o.Get("mode") ?? "cards",
            Height = o.GetF("height", 0f),
            Age = o.Get("age") ?? "auto",
            Density = o.Get("density") ?? "auto",
            Name = o.Get("name"),
        };
        if (o.Get("stage-seed") is { } ss)
            foreach (var part in ss.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var kv = part.Split('=');
                if (kv.Length != 2 || !PlantGenerator.Stages.Contains(kv[0]) || !ulong.TryParse(kv[1], out var v))
                    throw new ArgumentException($"Bad --stage-seed '{part}'. Use stage=number with stage one of {string.Join(", ", PlantGenerator.Stages)}.");
                r.StageSeeds[kv[0]] = v;
            }
        return r;
    }

    private static string Summary(Plant p, ValidationReport rep)
    {
        var b = p.Lod0.Bounds().Size;
        return $"{p.Name,-22} {p.Plan.Season,-6} {b.Y,6:0.##} m tall, {Math.Max(b.X, b.Z),6:0.##} m wide  tris {p.Lods[0].TriangleCount}/{p.Lods[1].TriangleCount}/{p.Lods[2].TriangleCount}  [{rep.Status}]";
    }

    private static int Generate(Options o)
    {
        var recipe = RecipeFrom(o);
        var plant = PlantGenerator.Generate(recipe);
        var dir = o.Get("out") ?? "out";
        var stem = PlantFiles.Write(plant, dir, !o.Has("no-lods"), o.Has("external-textures"));
        var rep = PlantValidator.Validate(plant);
        Console.WriteLine(Summary(plant, rep));
        foreach (var i in rep.Issues) Console.WriteLine($"  {i.Severity}: {i.Message}");
        Console.WriteLine($"wrote {stem}.*");
        return rep.Passed ? 0 : 1;
    }

    private static int FromRecipe(Options o)
    {
        var file = o.Positional.FirstOrDefault() ?? throw new ArgumentException("recipe needs a .recipe.json file.");
        var recipe = PlantFiles.ReadRecipe(File.ReadAllText(file));
        if (o.Get("name") is { } n) recipe.Name = n;
        var plant = PlantGenerator.Generate(recipe);
        var stem = PlantFiles.Write(plant, o.Get("out") ?? "out", !o.Has("no-lods"), o.Has("external-textures"));
        var rep = PlantValidator.Validate(plant);
        Console.WriteLine(Summary(plant, rep));
        Console.WriteLine($"wrote {stem}.*");
        return rep.Passed ? 0 : 1;
    }

    private static IEnumerable<SpeciesInfo> Select(Options o)
    {
        IEnumerable<SpeciesInfo> all = Registry.All;
        if (o.Get("category") is { } cat) all = all.Where(s => s.Category.Equals(cat, StringComparison.OrdinalIgnoreCase));
        if (o.Get("species") is { } sp)
        {
            var ids = sp.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            all = ids.Select(Registry.Get);
        }
        return all.ToList();
    }

    private static int Gallery(Options o)
    {
        var count = o.GetInt("count", 3);
        var seed0 = o.GetU64("seed", 1);
        var dir = o.Get("out") ?? "out/gallery";
        var failures = 0;
        var index = new List<object>();
        foreach (var s in Select(o))
            for (var i = 0; i < count; i++)
            {
                var recipe = RecipeFrom(o, s.Id, seed0 + (ulong)i);
                recipe.Name = $"{s.Id}_{recipe.Seed:0000}";
                var plant = PlantGenerator.Generate(recipe);
                PlantFiles.Write(plant, dir, !o.Has("no-lods"), !o.Has("embed-textures"));
                var rep = PlantValidator.Validate(plant);
                Console.WriteLine(Summary(plant, rep));
                foreach (var issue in rep.Issues) Console.WriteLine($"    {issue.Severity}: {issue.Message}");
                if (!rep.Passed) failures++;
                var b = plant.Lod0.Bounds().Size;
                index.Add(new { name = plant.Name, species = s.Id, category = s.Category, seed = recipe.Seed, season = plant.Plan.Season, height = MathF.Round(b.Y, 2), width = MathF.Round(MathF.Max(b.X, b.Z), 2), status = rep.Status });
            }
        File.WriteAllText(Path.Combine(dir, "gallery.json"), JsonSerializer.Serialize(index, PlantFiles.Json));
        Console.WriteLine($"{index.Count} plants in {dir}, {failures} failed validation.");
        return failures == 0 ? 0 : 1;
    }

    private static int Stress(Options o)
    {
        var count = o.GetInt("count", 300);
        var seed0 = o.GetU64("seed", 1000);
        var species = Select(o).ToList();
        var rng = new Rng(seed0);
        var failures = 0;
        var warns = 0;
        var worst = new Dictionary<string, (double ms, int tris)>();
        var sw = Stopwatch.StartNew();
        string[] ages = ["young", "mature", "old", "auto"];
        string[] densities = ["low", "medium", "high", "auto"];
        for (var i = 0; i < count; i++)
        {
            var s = rng.Pick(species);
            var recipe = new Recipe
            {
                Species = s.Id,
                Seed = rng.NextU64() % 1_000_000,
                Season = rng.Pick(Seasons.All),
                Style = rng.Chance(0.8) ? "lowpoly" : "soft",
                Mode = rng.Chance(0.75) ? "cards" : "mesh",
                Age = rng.Pick(ages),
                Density = rng.Pick(densities),
            };
            var t0 = sw.Elapsed.TotalMilliseconds;
            Plant plant;
            try
            {
                plant = PlantGenerator.Generate(recipe);
            }
            catch (Exception e)
            {
                failures++;
                Console.WriteLine($"CRASH {s.Id} seed {recipe.Seed} {recipe.Season}: {e.GetType().Name}: {e.Message}");
                continue;
            }
            var ms = sw.Elapsed.TotalMilliseconds - t0;
            var rep = PlantValidator.Validate(plant);
            var tris = plant.Lods[0].TriangleCount;
            if (!worst.TryGetValue(s.Id, out var w) || tris > w.tris) worst[s.Id] = (Math.Max(ms, w.ms), tris);
            if (!rep.Passed)
            {
                failures++;
                Console.WriteLine($"FAIL {s.Id} seed {recipe.Seed} {recipe.Season}/{recipe.Style}: {string.Join("; ", rep.Issues.Where(x => x.Severity == "error").Select(x => x.Message))}");
            }
            else if (rep.Status == "warn")
            {
                warns++;
                if (o.Has("verbose")) Console.WriteLine($"warn {s.Id} seed {recipe.Seed} {recipe.Season}: {string.Join("; ", rep.Issues.Select(x => x.Message))}");
            }
        }
        Console.WriteLine($"{count} plants in {sw.Elapsed.TotalSeconds:0.0}s ({sw.Elapsed.TotalMilliseconds / count:0.#} ms each): {failures} failed, {warns} with warnings.");
        foreach (var (id, (ms, tris)) in worst.OrderBy(k => k.Key))
            Console.WriteLine($"  {id,-14} max LOD0 tris {tris,6}");
        return failures == 0 ? 0 : 1;
    }
}

internal sealed class Options
{
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Positional { get; } = [];

    public static Options Parse(string[] args)
    {
        var o = new Options();
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith("--"))
            {
                var key = args[i][2..];
                if (key.Contains('='))
                {
                    var kv = key.Split('=', 2);
                    o._values[kv[0]] = kv[1];
                }
                else if (i + 1 < args.Length && !args[i + 1].StartsWith("--")) o._values[key] = args[++i];
                else o._values[key] = "true";
            }
            else o.Positional.Add(args[i]);
        }
        return o;
    }

    public static Options FromQuery(System.Collections.Specialized.NameValueCollection q)
    {
        var o = new Options();
        foreach (var k in q.AllKeys.OfType<string>())
            if (!string.IsNullOrWhiteSpace(q[k])) o._values[k] = q[k]!;
        return o;
    }

    public string? Get(string key) => _values.TryGetValue(key, out var v) ? v : null;
    public bool Has(string key) => _values.ContainsKey(key);
    public int GetInt(string key, int dflt) => Get(key) is { } v ? (int.TryParse(v, out var r) ? r : throw new ArgumentException($"--{key} needs a whole number.")) : dflt;
    public ulong GetU64(string key, ulong dflt) => Get(key) is { } v ? (ulong.TryParse(v, out var r) ? r : throw new ArgumentException($"--{key} needs a non-negative whole number.")) : dflt;
    public float GetF(string key, float dflt) => Get(key) is { } v ? (float.TryParse(v, System.Globalization.CultureInfo.InvariantCulture, out var r) ? r : throw new ArgumentException($"--{key} needs a number.")) : dflt;
}
