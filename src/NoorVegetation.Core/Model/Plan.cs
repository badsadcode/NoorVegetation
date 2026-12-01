using System.Numerics;
using NoorVegetation.Generation;

namespace NoorVegetation.Model;

public static class Seasons
{
    public static readonly string[] All = ["spring", "summer", "autumn", "winter", "dry"];
}

/// <summary>The inputs that define a plant. The same recipe on the same generator version gives the same plant.</summary>
public sealed class Recipe
{
    public string Species { get; set; } = "oak";
    public ulong Seed { get; set; } = 1;

    /// <summary>spring | summer | autumn | winter | dry. Colours, bare branches, blossom.</summary>
    public string Season { get; set; } = "summer";

    /// <summary>lowpoly (faceted foliage) | soft (smooth normals everywhere).</summary>
    public string Style { get; set; } = "lowpoly";

    /// <summary>cards (alpha-textured planes for foliage: light) | mesh (modelled foliage geometry: no textures).</summary>
    public string Mode { get; set; } = "cards";

    /// <summary>Height in metres; 0 = chosen from the species range and the seed.</summary>
    public float Height { get; set; }

    /// <summary>young | mature | old | auto. Changes girth, gnarl and size within the species range.</summary>
    public string Age { get; set; } = "auto";

    /// <summary>low | medium | high | auto: foliage and blade counts.</summary>
    public string Density { get; set; } = "auto";

    /// <summary>Replaces the seed for one stage only (plan | structure | foliage | look), so a plant you like keeps its shape
    /// while another stage is rerolled.</summary>
    public Dictionary<string, ulong> StageSeeds { get; set; } = [];

    public string? Name { get; set; }

    public Recipe Clone() => new()
    {
        Species = Species, Seed = Seed, Season = Season, Style = Style, Height = Height, Age = Age,
        Density = Density, StageSeeds = new(StageSeeds), Name = Name, Mode = Mode,
    };
}

/// <summary>Everything a species builder needs, resolved from the recipe: measurements, season, and the random streams.</summary>
public sealed class Plan
{
    public required SpeciesInfo Species { get; init; }
    public required Recipe Recipe { get; init; }

    public float Height { get; init; }
    /// <summary>0 young .. 1 old.</summary>
    public float Age { get; init; }
    /// <summary>Girth multiplier from age and a little seed variation.</summary>
    public float Girth => 0.75f + 0.55f * Age;
    public float Density { get; init; } = 1f;
    public string Season { get; init; } = "summer";
    public bool Flat { get; init; } = true;
    /// <summary>Foliage is alpha-textured planes (cards) rather than modelled lumps.</summary>
    public bool Cards { get; init; } = true;

    /// <summary>Deciduous plants are bare in winter.</summary>
    public bool Bare => Species.Deciduous && Season == "winter";
    public bool Spring => Season == "spring";
    public bool Autumn => Season == "autumn";

    /// <summary>Stream for shape and layout.</summary>
    public required Rng Structure { get; init; }
    /// <summary>Stream for foliage placement.</summary>
    public required Rng Foliage { get; init; }
    /// <summary>Stream for colours.</summary>
    public required Rng Look { get; init; }

    public int Count(int baseCount, float minFactor = 0.5f) => Math.Max(1, (int)MathF.Round(baseCount * Math.Max(Density, minFactor)));
}

public delegate void SpeciesBuilder(Blueprint b, Plan p);

/// <summary>A species in the registry.</summary>
public sealed record SpeciesInfo(
    string Id, string Category, string Display, float MinHeight, float MaxHeight, string Habitat, bool Deciduous,
    string Description, SpeciesBuilder Build);
