using System.Runtime.InteropServices.JavaScript;
using NoorVegetation.Export;
using NoorVegetation.Generation;

namespace NoorVegetation.Web;

/// <summary>The generator as the page sees it. Options are passed as a URL query string ("species=oak&amp;seed=3&amp;...").</summary>
public static partial class Api
{
    [JSExport]
    public static string Catalog() => PlantApi.CatalogJson();

    /// <summary>The info JSON for a plant (recipe, metadata, validation).</summary>
    [JSExport]
    public static string Info(string query) => PlantApi.InfoJson(Make(query));

    /// <summary>The plant as a GLB (textures embedded) at a level of detail.</summary>
    [JSExport]
    public static byte[] Glb(string query, int lod)
        => GlbWriter.WritePlant(Make(query), Math.Clamp(lod, 0, PlantGenerator.LodCount - 1), markers: false);

    /// <summary>Collision pieces as a GLB; empty when the plant has none.</summary>
    [JSExport]
    public static byte[] Collision(string query)
    {
        var plant = Make(query);
        return plant.Blueprint.Colliders.Count == 0 ? [] : GlbWriter.WriteCollision(plant);
    }

    /// <summary>Every file the CLI would write, zipped.</summary>
    [JSExport]
    public static byte[] Zip(string query) => PlantApi.ZipFiles(Make(query));

    private static Plant Make(string query) => PlantGenerator.Generate(PlantApi.RecipeFrom(PlantApi.Query(query)));
}
