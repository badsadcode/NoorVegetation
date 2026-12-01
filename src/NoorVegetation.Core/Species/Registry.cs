using NoorVegetation.Model;

namespace NoorVegetation.Species;

/// <summary>Every species the generator knows, with its size range and category.</summary>
public static class Registry
{
    public static readonly string[] Categories = ["tree", "bush", "grass", "flower", "aquatic", "desert", "other"];

    public static IReadOnlyList<SpeciesInfo> All { get; } =
    [
        // trees
        new("oak", "tree", "Oak", 8f, 14f, "temperate", true, "Broad round-crowned broadleaf with a thick trunk and spreading limbs.", (b, p) => Trees.Oak(b, p, false)),
        new("apple", "tree", "Apple tree", 3.5f, 5.5f, "temperate", true, "Small orchard tree: blossom in spring, harvestable apples later.", (b, p) => Trees.Oak(b, p, true)),
        new("birch", "tree", "Birch", 7f, 13f, "boreal", true, "Slender white-barked tree with drooping twigs and an airy crown.", Trees.Birch),
        new("willow", "tree", "Weeping willow", 7f, 12f, "wetland", true, "Short thick trunk, arching limbs and long hanging leaf strands.", Trees.Willow),
        new("acacia", "tree", "Acacia", 5f, 9f, "savanna", false, "Twisting trunk under a wide flat umbrella crown.", Trees.Acacia),
        new("pine", "tree", "Pine", 12f, 22f, "boreal", false, "Tall straight trunk with a high crown of flat needle pads.", Trees.Pine),
        new("spruce", "tree", "Spruce", 9f, 18f, "boreal", false, "Classic conical conifer built from stacked drooping tiers.", (b, p) => Trees.Spruce(b, p, false)),
        new("fir", "tree", "Fir", 8f, 16f, "alpine", false, "A slimmer, spikier conifer than the spruce.", (b, p) => Trees.Spruce(b, p, true)),
        new("palm", "tree", "Coconut palm", 5f, 11f, "tropical", false, "Leaning ringed trunk crowned with arching feathery fronds and coconuts.", Trees.Palm),
        new("dead_tree", "tree", "Dead tree", 4f, 9f, "any", false, "Bare, gnarled and broken: for wastelands and burnt forests.", Trees.DeadTree),
        new("stump", "tree", "Tree stump", 0.35f, 0.7f, "forest", false, "A felled stump with a flat cut top, roots and moss.", Trees.Stump),
        new("log", "tree", "Fallen log", 1.5f, 3.5f, "forest", false, "A fallen log with moss and branch stubs, lying along +X.", Trees.Log),

        // bushes and shrubs
        new("bush", "bush", "Bush", 0.8f, 1.6f, "temperate", true, "A rounded leafy bush; blossoms in spring.", (b, p) => Shrubs.Bush(b, p, false)),
        new("berry_bush", "bush", "Berry bush", 0.8f, 1.4f, "temperate", true, "A bush with berries to harvest in summer and autumn.", (b, p) => Shrubs.Bush(b, p, true)),
        new("shrub", "bush", "Shrub", 1.1f, 2.2f, "temperate", true, "A slender multi-stemmed shrub with airy foliage.", Shrubs.Shrub),
        new("bramble", "bush", "Bramble", 0.9f, 1.5f, "temperate", true, "Arching thorny canes with leaves and blackberries.", Shrubs.Bramble),
        new("heather", "bush", "Heather", 0.3f, 0.55f, "moorland", false, "A low flowering mound for moors and hillsides.", Shrubs.Heather),
        new("fern", "bush", "Fern", 0.5f, 1.1f, "forest", false, "A rosette of arching, feathery fronds.", Shrubs.Fern),

        // grass
        new("grass_tuft", "grass", "Grass tuft", 0.25f, 0.55f, "any", false, "A clump of curved grass blades.", Grasses.GrassTuft),
        new("tall_grass", "grass", "Tall grass", 0.8f, 1.5f, "meadow", false, "Long grass with seed heads in the dry months.", Grasses.TallGrass),
        new("grass_patch", "grass", "Grass patch", 0.2f, 0.4f, "any", false, "Several tufts over about a metre: a cheap ground-cover tile.", Grasses.GrassPatch),
        new("wheat", "grass", "Wheat", 0.7f, 1.1f, "farmland", false, "A small stand of wheat with grain ears to harvest.", Grasses.Wheat),

        // flowers
        new("daisy", "flower", "Daisy", 0.25f, 0.45f, "meadow", false, "A single daisy-style flower.", (b, p) => Grasses.FlowerSingle(b, p, false)),
        new("tulip", "flower", "Tulip", 0.25f, 0.4f, "garden", false, "A single tulip.", (b, p) => Grasses.FlowerSingle(b, p, true)),
        new("wildflowers", "flower", "Wildflowers", 0.25f, 0.45f, "meadow", false, "A meadow patch of mixed flowers among grass.", Grasses.Wildflowers),

        // aquatic (water surface is y = 0)
        new("lily_pads", "aquatic", "Lily pads", 0.6f, 1.4f, "pond", false, "Floating pads and flowers on the water surface. Size is the patch radius.", Aquatic.LilyPads),
        new("lotus", "aquatic", "Lotus", 0.9f, 1.5f, "pond", false, "Tall stalks lifting funnel leaves and a large flower out of the water.", Aquatic.Lotus),
        new("cattail", "aquatic", "Cattail", 1.3f, 2.2f, "shore", false, "Strap leaves and tall stalks with brown seed heads.", Aquatic.Cattail),
        new("reeds", "aquatic", "Reeds", 1.6f, 2.8f, "shore", false, "Stiff tall blades with feathery plumes.", Aquatic.Reeds),
        new("kelp", "aquatic", "Kelp", 2.5f, 7f, "sea", false, "Long wavy ribbons from a holdfast; submerged.", Aquatic.Kelp),
        new("seagrass", "aquatic", "Seagrass", 0.4f, 1f, "sea", false, "A dense tuft of long thin wavy blades; submerged.", Aquatic.Seagrass),

        // desert
        new("saguaro", "desert", "Saguaro", 3f, 7f, "desert", false, "A ribbed column cactus with up-curving arms.", Desert.Saguaro),
        new("barrel_cactus", "desert", "Barrel cactus", 0.4f, 0.9f, "desert", false, "A squat ribbed cactus with a ring of flowers.", Desert.BarrelCactus),
        new("prickly_pear", "desert", "Prickly pear", 0.5f, 1.1f, "desert", false, "Stacked flat pads with red fruit.", Desert.PricklyPear),
        new("agave", "desert", "Agave", 0.6f, 1.3f, "desert", false, "A stiff rosette of thick pointed blades.", Desert.Agave),

        // other
        new("mushroom", "other", "Mushroom", 0.1f, 0.3f, "forest", false, "One to three toadstools, spotted red or plain brown.", Desert.Mushroom),
        new("bamboo", "other", "Bamboo", 3f, 7f, "tropical", false, "A clump of jointed culms with drooping leaf sprays.", Desert.Bamboo),
    ];

    public static SpeciesInfo Get(string id)
        => All.FirstOrDefault(s => s.Id.Equals(id, StringComparison.OrdinalIgnoreCase))
           ?? throw new ArgumentException($"Unknown species '{id}'. Known: {string.Join(", ", All.Select(s => s.Id))}");

    public static bool TryGet(string id, out SpeciesInfo info)
    {
        info = All.FirstOrDefault(s => s.Id.Equals(id, StringComparison.OrdinalIgnoreCase))!;
        return info != null;
    }
}
