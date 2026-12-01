# NoorVegetation

A standalone, engine-agnostic **procedural vegetation generator** from Bad Ideas Works: trees, bushes, shrubs, grass,
flowers, aquatic plants, cacti and a few oddities, all built from a seed and exported as game-ready glTF.

It follows the family conventions (BadShip and friends): C# (.NET 10), no dependencies beyond the base library, Y up,
metres, recipe + seed, hand-written GLB, checked with the Khronos validator.

![Gallery](docs/images/gallery.png)

**37 species** in 7 categories (`dotnet run --project src/NoorVegetation.Cli -- list`):

| Category | Species |
|---|---|
| tree | oak, apple, birch, willow, acacia, pine, spruce, fir, palm, dead_tree, stump, log |
| bush | bush, berry_bush, shrub, bramble, heather, fern |
| grass | grass_tuft, tall_grass, grass_patch, wheat |
| flower | daisy, tulip, wildflowers |
| aquatic | lily_pads, lotus, cattail, reeds, kelp, seagrass |
| desert | saguaro, barrel_cactus, prickly_pear, agave |
| other | mushroom, bamboo |

**Seasons** change colours and structure: spring blossom, autumn colours, bare winter branches on deciduous plants,
dry-season straw.

![Seasons](docs/images/seasons.png)

## Quick start

```bash
dotnet run --project src/NoorVegetation.Cli -- generate --species oak --seed 42 --out out
dotnet run --project src/NoorVegetation.Cli -- generate --species birch --seed 7 --season autumn --age old --height 11
dotnet run --project src/NoorVegetation.Cli -- generate --species oak --seed 7 --stage-seed look=3    # same shape, new colours
dotnet run --project src/NoorVegetation.Cli -- gallery --count 4 --category tree --out out/trees
dotnet run --project src/NoorVegetation.Cli -- recipe out/oak_42.recipe.json --out out/again
dotnet run --project src/NoorVegetation.Cli -- stress --count 1000
dotnet test
```

Options: `--season spring|summer|autumn|winter|dry`, `--style lowpoly|soft` (faceted or smooth foliage),
`--height <m>`, `--age young|mature|old`, `--density low|medium|high`, `--stage-seed plan|structure|foliage|look=<n>`,
`--name`. Anything left out is chosen from the seed.

## What you get

Each plant writes:

| File | Contents |
|---|---|
| `x.glb` | LOD0. One node per part (`trunk`, `branches`, `foliage`, `flowers`, ...), one primitive per material role, markers as empty nodes |
| `x.lod1.glb`, `x.lod2.glb` | Same plant, coarser: fewer sides, simpler lumps, thin branches and some blades dropped |
| `x.collision.glb` | Convex prisms, one node each (trunk, stump, body). Grass and flowers have none |
| `x.recipe.json` | Species, seed, season, ...: rebuilds the identical plant with the same generator version |
| `x.metadata.json` | Bounds, per-LOD triangle counts, parts, materials, markers, colliders, species facts (crown radius, trunk height, water mode) |
| `x.validation.json` | pass / warn / error with metrics |

**Vertex data (for shaders).** `COLOR_0` is a baked brightness variation / ambient occlusion that multiplies the base
colour. `TEXCOORD_1` carries wind: `x` = sway weight (0 at the base, 1 at the tips), `y` = a per-lump phase, so one
vertex shader can bend whole trees and flutter blades. `TEXCOORD_0` is a plain per-primitive UV.

**Markers** (empty nodes, +Z along the direction): `base`, `canopy`, `shelter`, `harvest_wood`, `harvest_fruit`
(apples, berries, coconuts, cattail heads, mushrooms), `waterline`.

**Water.** For aquatic species the water surface is `y = 0`. `facts.water_mode` is `floating` (lily pads), `emergent`
(lotus, cattail, reeds: roots below, plant above) or `submerged` (kelp, seagrass: the base is meant to sit on the bed,
`water_depth_min` says how deep).

**Budgets.** Typical LOD0 triangle counts: conifers 750–4.7k, broadleaf trees 3.5–7.9k, bushes 1–5k, grass tufts about
500, flowers 100–300. The validator warns above a per-category budget and when a LOD is not meaningfully lighter.

## How it works

```text
recipe + seed
  → plan        species, height, age, density, season, four independent random streams
  → blueprint   the species builds meshing instructions: tubes, lumps, tiers, blades, leaves, fronds, lathes,
                plus materials, markers and colliders
  → mesh × 3    the same blueprint meshed at LOD0/1/2, so shape and layout never change between LODs
  → validate    finite geometry, unit normals, wind range, grounded, materials defined, LOD and triangle budgets
  → export      GLB, LODs, collision, recipe, metadata, validation
```

The random streams (`plan`, `structure`, `foliage`, `look`) are independent, so `--stage-seed look=3` recolours a plant
without moving a branch. Branching trees share one skeleton grower (`Species/Kit.cs`): levels, child counts, angles,
upward drift and gravity, with species-specific foliage hung on the tips.

## Looking at the plants

```bash
cd tools/render && npm install
node render.mjs ../../out/gallery --cols 7 --tile 260          # contact_sheet.png (three.js in headless Chromium)
node render.mjs ../../out/gallery --lod 2 --match oak          # inspect a LOD
cd ../glb-validate && npm install && node validate.mjs ../../out/gallery   # Khronos glTF validator
```

## Adding a species

Write `static void Build(Blueprint b, Plan p)` in `Species/`, register it in `Species/Registry.cs`, bump
`PlantGenerator.Version` if existing recipes change. `dotnet test` then runs it through all seasons automatically.

## Roadmap ideas

Leaf-card and bark textures with an atlas, billboard impostors for far LODs, a scatter / forest command that places
instances with spacing and slope rules, a browser generator (WASM) like the Shipyard, a Godot import test, snow caps.

*Studio motto #001: Code shall remain understandable to whichever AI inherits this mess.*
