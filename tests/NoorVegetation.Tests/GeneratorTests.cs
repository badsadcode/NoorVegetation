using NoorVegetation.Export;
using NoorVegetation.Generation;
using NoorVegetation.Model;
using NoorVegetation.Species;
using NoorVegetation.Validation;

namespace NoorVegetation.Tests;

public class GeneratorTests
{
    public static IEnumerable<object[]> AllSpecies() => Registry.All.Select(s => new object[] { s.Id });

    private static byte[] Glb(Recipe r) => GlbWriter.WritePlant(PlantGenerator.Generate(r), 0);

    [Theory]
    [MemberData(nameof(AllSpecies))]
    public void EverySpeciesPassesValidationInEverySeason(string id)
    {
        foreach (var season in Seasons.All)
            for (ulong seed = 1; seed <= 4; seed++)
            {
                var plant = PlantGenerator.Generate(new Recipe { Species = id, Seed = seed, Season = season });
                var rep = PlantValidator.Validate(plant);
                Assert.True(rep.Passed, $"{id} seed {seed} {season}: {string.Join("; ", rep.Issues.Where(i => i.Severity == "error").Select(i => i.Message))}");
            }
    }

    [Theory]
    [MemberData(nameof(AllSpecies))]
    public void SameRecipeGivesIdenticalBytes(string id)
    {
        var r = new Recipe { Species = id, Seed = 99, Season = "autumn" };
        Assert.Equal(Glb(r), Glb(r.Clone()));
    }

    [Fact]
    public void DifferentSeedsGiveDifferentPlants()
        => Assert.NotEqual(Glb(new Recipe { Species = "oak", Seed = 1 }), Glb(new Recipe { Species = "oak", Seed = 2 }));

    [Fact]
    public void RerollingOneStageKeepsTheShape()
    {
        var a = PlantGenerator.Generate(new Recipe { Species = "oak", Seed = 5 });
        var b = PlantGenerator.Generate(new Recipe { Species = "oak", Seed = 5, StageSeeds = { ["look"] = 77 } });
        Assert.Equal(a.Lod0.TriangleCount, b.Lod0.TriangleCount);
        Assert.Equal(a.Lod0.Bounds(), b.Lod0.Bounds());
        Assert.NotEqual(a.Blueprint.Materials["leaf"].Color, b.Blueprint.Materials["leaf"].Color);
    }

    [Fact]
    public void RecipeRoundTripsThroughJson()
    {
        var r = new Recipe { Species = "birch", Seed = 31, Season = "spring", Style = "soft", Height = 9.5f, Age = "old", Density = "high", StageSeeds = { ["foliage"] = 4 } };
        var back = PlantFiles.ReadRecipe(System.Text.Json.JsonSerializer.Serialize(PlantFiles.RecipeObject(r)));
        Assert.Equal(Glb(r), Glb(back));
    }

    [Theory]
    [InlineData("oak")]
    [InlineData("grass_tuft")]
    [InlineData("kelp")]
    public void LodsGetLighter(string id)
    {
        var p = PlantGenerator.Generate(new Recipe { Species = id, Seed = 3 });
        Assert.True(p.Lods[1].TriangleCount < p.Lods[0].TriangleCount);
        Assert.True(p.Lods[2].TriangleCount < p.Lods[1].TriangleCount);
    }

    [Fact]
    public void ExplicitHeightIsRespected()
    {
        var p = PlantGenerator.Generate(new Recipe { Species = "spruce", Seed = 2, Height = 20f });
        Assert.InRange(p.Lod0.Bounds().Size.Y, 18f, 22f);
    }

    [Fact]
    public void WinterStripsDeciduousLeavesButNotConifers()
    {
        var oak = PlantGenerator.Generate(new Recipe { Species = "oak", Seed = 2, Season = "winter" });
        var pine = PlantGenerator.Generate(new Recipe { Species = "pine", Seed = 2, Season = "winter" });
        Assert.DoesNotContain(oak.Lod0.Parts, p => p.Part == "foliage");
        Assert.Contains(pine.Lod0.Parts, p => p.Part == "foliage");
    }

    [Fact]
    public void GlbHasValidHeaderAndWindData()
    {
        var bytes = Glb(new Recipe { Species = "oak", Seed = 1 });
        Assert.Equal(0x46546C67u, BitConverter.ToUInt32(bytes, 0));
        Assert.Equal((uint)bytes.Length, BitConverter.ToUInt32(bytes, 8));
        var p = PlantGenerator.Generate(new Recipe { Species = "oak", Seed = 1 });
        var wind = p.Lod0.Parts.SelectMany(x => x.Mesh.Wind).ToList();
        Assert.True(wind.Max(w => w.X) > 0.5f);
        Assert.True(wind.Min(w => w.X) < 0.05f);
    }

    [Fact]
    public void UnknownSpeciesAndSeasonAreRejected()
    {
        Assert.Throws<ArgumentException>(() => PlantGenerator.Generate(new Recipe { Species = "triffid" }));
        Assert.Throws<ArgumentException>(() => PlantGenerator.Generate(new Recipe { Species = "oak", Season = "monsoon" }));
    }

    [Fact]
    public void FilesAreWritten()
    {
        var dir = Path.Combine(Path.GetTempPath(), "noorveg_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var stem = PlantFiles.Write(PlantGenerator.Generate(new Recipe { Species = "pine", Seed = 1 }), dir);
            foreach (var ext in new[] { ".glb", ".lod1.glb", ".lod2.glb", ".collision.glb", ".recipe.json", ".metadata.json", ".validation.json" })
                Assert.True(File.Exists(stem + ext), ext);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData("oak")]
    [InlineData("birch")]
    [InlineData("pine")]
    [InlineData("bush")]
    [InlineData("fern")]
    [InlineData("grass_tuft")]
    // (conifers like the spruce cost about the same either way: their modelled tiers were already cheap)
    public void CardsAreLighterThanModelledFoliage(string id)
    {
        var cards = PlantGenerator.Generate(new Recipe { Species = id, Seed = 4, Mode = "cards" });
        var mesh = PlantGenerator.Generate(new Recipe { Species = id, Seed = 4, Mode = "mesh" });
        Assert.True(cards.Lod0.TriangleCount < mesh.Lod0.TriangleCount * 0.8, $"{id}: cards {cards.Lod0.TriangleCount} vs mesh {mesh.Lod0.TriangleCount}");
    }

    [Fact]
    public void CardMaterialsAreTexturedCutoutAndSingleSided()
    {
        var p = PlantGenerator.Generate(new Recipe { Species = "oak", Seed = 1 });
        var leaf = p.Blueprint.Materials["leaf"];
        Assert.Equal("atlas", leaf.Texture);
        Assert.True(leaf.Cutout);
        Assert.False(leaf.DoubleSided); // cards carry their own back faces
        Assert.Equal("bark", p.Blueprint.Materials["bark"].Texture);
        var meshMode = PlantGenerator.Generate(new Recipe { Species = "oak", Seed = 1, Mode = "mesh" });
        Assert.Null(meshMode.Blueprint.Materials["leaf"].Texture);
    }

    [Fact]
    public void CardUvsStayInsideTheAtlas()
    {
        foreach (var id in new[] { "oak", "spruce", "palm", "fern", "grass_tuft", "wildflowers", "willow" })
        {
            var p = PlantGenerator.Generate(new Recipe { Species = id, Seed = 2 });
            foreach (var (_, m) in p.Lod0.Parts)
                foreach (var (role, idx) in m.Groups)
                    if (p.Blueprint.Materials[role].Texture == "atlas")
                        foreach (var i in idx)
                            Assert.InRange(m.Uvs[i].X, 0f, 1f);
        }
    }

    [Fact]
    public void GlbEmbedsOrReferencesTextures()
    {
        var p = PlantGenerator.Generate(new Recipe { Species = "oak", Seed = 1 });
        var embedded = GlbWriter.WritePlant(p, 0);
        var external = GlbWriter.WritePlant(p, 0, embedTextures: false);
        Assert.Contains("image/png", System.Text.Encoding.UTF8.GetString(embedded));
        Assert.Contains("foliage_atlas.png", System.Text.Encoding.UTF8.GetString(external));
        Assert.True(external.Length < embedded.Length - 50_000);
        Assert.Contains("MASK", System.Text.Encoding.UTF8.GetString(embedded));
    }

    [Fact]
    public void AtlasIsDeterministicValidPngWithAlpha()
    {
        var a = Texture.Atlas.AtlasPng;
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, a[..4]);
        Assert.Equal(a, Texture.Atlas.EncodePng(Texture.Atlas.Width, Texture.Atlas.Height, Decode(a)));
    }

    // minimal inverse of EncodePng for the test: inflate the IDAT and strip the filter bytes
    private static byte[] Decode(byte[] png)
    {
        using var ms = new MemoryStream();
        var i = 8;
        while (i < png.Length)
        {
            var len = (png[i] << 24) | (png[i + 1] << 16) | (png[i + 2] << 8) | png[i + 3];
            if (System.Text.Encoding.ASCII.GetString(png, i + 4, 4) == "IDAT") ms.Write(png, i + 8, len);
            i += 12 + len;
        }
        ms.Position = 0;
        using var z = new System.IO.Compression.ZLibStream(ms, System.IO.Compression.CompressionMode.Decompress);
        using var raw = new MemoryStream();
        z.CopyTo(raw);
        var bytes = raw.ToArray();
        var w = Texture.Atlas.Width;
        var h = Texture.Atlas.Height;
        var rgba = new byte[w * h * 4];
        for (var y = 0; y < h; y++) Buffer.BlockCopy(bytes, y * (w * 4 + 1) + 1, rgba, y * w * 4, w * 4);
        Assert.Contains(rgba.Where((_, k) => k % 4 == 3), a => a == 0);   // transparent areas
        Assert.Contains(rgba.Where((_, k) => k % 4 == 3), a => a == 255); // opaque areas
        return rgba;
    }

    [Fact]
    public void RecipesWithoutModeAreOldMeshRecipes()
    {
        var r = PlantFiles.ReadRecipe("{\"species\":\"oak\",\"seed\":3}");
        Assert.Equal("mesh", r.Mode);
        Assert.Equal("cards", new Recipe().Mode);
    }
}
