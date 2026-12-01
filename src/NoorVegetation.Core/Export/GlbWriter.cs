using System.Numerics;
using System.Text.Json;
using NoorVegetation.Generation;
using NoorVegetation.Geometry;
using NoorVegetation.Model;

namespace NoorVegetation.Export;

/// <summary>A node to write: optional mesh, optional transform, optional extras, children.</summary>
public sealed class GlbNode
{
    public required string Name { get; init; }
    public Mesh? Mesh { get; init; }
    public Vector3 Translation { get; init; }
    public Quaternion Rotation { get; init; } = Quaternion.Identity;
    public Dictionary<string, object?>? Extras { get; init; }
    public List<GlbNode> Children { get; } = [];
}

/// <summary>
/// glTF 2.0 binary (.glb), written by hand like the rest of the family. One node per plant part; one primitive per material
/// role; COLOR_0 carries the baked brightness variation, TEXCOORD_1 the wind data (x = sway weight, y = phase).
/// Y up, metres, the plant's base at the origin. Checked with the Khronos glTF validator.
/// </summary>
public static class GlbWriter
{
    private const int ArrayBuffer = 34962, ElementArrayBuffer = 34963;
    private const int Float = 5126, UnsignedInt = 5125, UnsignedShort = 5123;

    /// <summary>The shared texture files written next to the GLBs when textures are not embedded.</summary>
    public static string TextureFile(string name) => name == "bark" ? "bark_tile.png" : "foliage_atlas.png";

    public static byte[] WritePlant(Plant plant, int lod = 0, bool markers = true, bool embedTextures = true)
    {
        var mesh = plant.Lods[lod];
        var root = new GlbNode
        {
            Name = plant.Name,
            Extras = new Dictionary<string, object?>
            {
                ["generator"] = "NoorVegetation",
                ["generator_version"] = PlantGenerator.Version,
                ["species"] = plant.Species.Id,
                ["category"] = plant.Species.Category,
                ["seed"] = plant.Recipe.Seed,
                ["season"] = plant.Plan.Season,
                ["lod"] = lod,
                ["height"] = MathF.Round(mesh.Bounds().Size.Y, 3),
                ["units"] = "meters",
                ["up"] = "+Y",
                ["uv2"] = "x = wind sway weight (0 base .. 1 tips), y = per-lump phase",
                ["color0"] = "baked brightness variation / ambient occlusion, multiplied into base colour",
            },
        };
        foreach (var (part, m) in mesh.Parts)
            root.Children.Add(new GlbNode { Name = part, Mesh = m, Extras = new Dictionary<string, object?> { ["part"] = part } });
        if (markers && plant.Blueprint.Markers.Count > 0)
        {
            var holder = new GlbNode { Name = "markers" };
            foreach (var mk in plant.Blueprint.Markers)
                holder.Children.Add(new GlbNode
                {
                    Name = $"marker.{mk.Id}",
                    Translation = mk.Position,
                    Rotation = RotationFromZ(mk.Direction),
                    Extras = new Dictionary<string, object?> { ["kind"] = mk.Kind, ["radius"] = mk.Radius, ["direction"] = new[] { mk.Direction.X, mk.Direction.Y, mk.Direction.Z } },
                });
            root.Children.Add(holder);
        }
        return Write(root, plant.Blueprint.Materials, $"NoorVegetation {PlantGenerator.Version}", plant.Name, embedTextures);
    }

    /// <summary>Collision as convex prisms, one node each.</summary>
    public static byte[] WriteCollision(Plant plant)
    {
        var root = new GlbNode { Name = plant.Name + "_collision", Extras = new Dictionary<string, object?> { ["generator"] = "NoorVegetation", ["units"] = "meters" } };
        foreach (var c in plant.Blueprint.Colliders)
            root.Children.Add(new GlbNode { Name = $"col_{c.Id}", Mesh = Prism(c), Extras = new Dictionary<string, object?> { ["shape"] = "convex", ["id"] = c.Id } });
        var mats = new Dictionary<string, MaterialDef> { ["collision"] = new(new Vector3(0.1f, 0.8f, 0.3f), 1f) };
        return Write(root, mats, $"NoorVegetation {PlantGenerator.Version}", plant.Name + "_collision");
    }

    /// <summary>A closed, convex prism (a tapering cylinder, possibly lying down) for a collider.</summary>
    public static Mesh Prism(Collider c)
    {
        var m = new Mesh();
        var axis = c.To - c.From;
        var len = axis.Length();
        var dir = len < 1e-6f ? Vector3.UnitY : axis / len;
        var (u, v) = Species.Kit.Perp(dir);
        var n = Math.Max(3, c.Sides);
        Vector3 Ring(int k, bool top)
        {
            var a = k * 2f * MathF.PI / n;
            var r = top ? c.RadiusTo : c.RadiusFrom;
            return (top ? c.To : c.From) + (u * MathF.Cos(a) + v * MathF.Sin(a)) * r;
        }
        void Tri(Vector3 a, Vector3 b, Vector3 d, Vector3 outward)
        {
            var nrm = Vector3.Cross(b - a, d - a);
            if (nrm.LengthSquared() < 1e-14f) return;
            if (Vector3.Dot(nrm, outward) < 0) (b, d) = (d, b);
            nrm = Vector3.Normalize(Vector3.Cross(b - a, d - a));
            var i0 = m.Add(new Vert { P = a, N = nrm, Tint = Vector3.One });
            var i1 = m.Add(new Vert { P = b, N = nrm, Tint = Vector3.One });
            var i2 = m.Add(new Vert { P = d, N = nrm, Tint = Vector3.One });
            m.Tri("collision", i0, i1, i2);
        }
        var mid = (c.From + c.To) * 0.5f;
        for (var k = 0; k < n; k++)
        {
            var a0 = Ring(k, false);
            var a1 = Ring((k + 1) % n, false);
            var b0 = Ring(k, true);
            var b1 = Ring((k + 1) % n, true);
            var outw = (a0 + a1 + b0 + b1) * 0.25f - mid;
            Tri(a0, a1, b1, outw);
            Tri(a0, b1, b0, outw);
            Tri(c.From, a0, a1, -dir);
            Tri(c.To, b0, b1, dir);
        }
        return m;
    }

    public static byte[] Write(GlbNode root, IReadOnlyDictionary<string, MaterialDef> materialDefs, string generator, string sceneName, bool embedTextures = true)
    {
        var bin = new MemoryStream();
        var bufferViews = new List<object>();
        var accessors = new List<object>();
        var meshes = new List<object>();
        var nodes = new List<Dictionary<string, object>>();
        var children = new List<List<int>>();
        var materials = new List<object>();
        var materialIndex = new Dictionary<string, int>();
        var images = new List<object>();
        var textures = new List<object>();
        var textureIndex = new Dictionary<string, int>();

        int Texture(string name)
        {
            if (textureIndex.TryGetValue(name, out var t)) return t;
            images.Add(embedTextures
                ? new Dictionary<string, object> { ["bufferView"] = View(NoorVegetation.Texture.Atlas.Png(name), null), ["mimeType"] = "image/png", ["name"] = name }
                : new Dictionary<string, object> { ["uri"] = TextureFile(name), ["name"] = name });
            // sampler 0 clamps (the atlas), sampler 1 repeats (the bark tile)
            textures.Add(new Dictionary<string, object> { ["sampler"] = name == "bark" ? 1 : 0, ["source"] = images.Count - 1 });
            return textureIndex[name] = textures.Count - 1;
        }

        int View(byte[] data, int? target)
        {
            while (bin.Length % 4 != 0) bin.WriteByte(0);
            var offset = (int)bin.Length;
            bin.Write(data);
            var v = new Dictionary<string, object> { ["buffer"] = 0, ["byteOffset"] = offset, ["byteLength"] = data.Length };
            if (target != null) v["target"] = target.Value;
            bufferViews.Add(v);
            return bufferViews.Count - 1;
        }

        int Accessor(int view, int componentType, int count, string type, float[]? min = null, float[]? max = null)
        {
            var a = new Dictionary<string, object> { ["bufferView"] = view, ["componentType"] = componentType, ["count"] = count, ["type"] = type };
            if (min != null) a["min"] = min;
            if (max != null) a["max"] = max;
            accessors.Add(a);
            return accessors.Count - 1;
        }

        int Material(string role)
        {
            if (materialIndex.TryGetValue(role, out var i)) return i;
            var d = materialDefs.TryGetValue(role, out var def) ? def : new MaterialDef(new Vector3(1, 0, 1));
            var mat = new Dictionary<string, object>
            {
                ["name"] = role,
                ["pbrMetallicRoughness"] = new Dictionary<string, object>
                {
                    ["baseColorFactor"] = new[] { d.Color.X, d.Color.Y, d.Color.Z, d.Alpha },
                    ["metallicFactor"] = d.Metallic,
                    ["roughnessFactor"] = d.Roughness,
                },
            };
            if (d.Texture is { } tex)
                ((Dictionary<string, object>)mat["pbrMetallicRoughness"])["baseColorTexture"] = new Dictionary<string, object> { ["index"] = Texture(tex) };
            if (d.Cutout)
            {
                mat["alphaMode"] = "MASK";
                mat["alphaCutoff"] = 0.45f;
            }
            else if (d.Alpha < 1f) mat["alphaMode"] = "BLEND";
            if (d.DoubleSided) mat["doubleSided"] = true;
            materials.Add(mat);
            return materialIndex[role] = materials.Count - 1;
        }

        int WriteMesh(Mesh mesh, string name)
        {
            var n = mesh.Positions.Count;
            var pos = new float[n * 3];
            var nor = new float[n * 3];
            var uv = new float[n * 2];
            var uv2 = new float[n * 2];
            var col = new float[n * 3];
            var min = new[] { float.MaxValue, float.MaxValue, float.MaxValue };
            var max = new[] { float.MinValue, float.MinValue, float.MinValue };
            for (var i = 0; i < n; i++)
            {
                var p = mesh.Positions[i];
                pos[i * 3] = p.X; pos[i * 3 + 1] = p.Y; pos[i * 3 + 2] = p.Z;
                for (var k = 0; k < 3; k++)
                {
                    min[k] = MathF.Min(min[k], pos[i * 3 + k]);
                    max[k] = MathF.Max(max[k], pos[i * 3 + k]);
                }
                var q = Vector3.Normalize(mesh.Normals[i]);
                nor[i * 3] = q.X; nor[i * 3 + 1] = q.Y; nor[i * 3 + 2] = q.Z;
                uv[i * 2] = mesh.Uvs[i].X; uv[i * 2 + 1] = mesh.Uvs[i].Y;
                uv2[i * 2] = mesh.Wind[i].X; uv2[i * 2 + 1] = mesh.Wind[i].Y;
                var t = mesh.Tints[i];
                col[i * 3] = Math.Clamp(t.X, 0f, 1f); col[i * 3 + 1] = Math.Clamp(t.Y, 0f, 1f); col[i * 3 + 2] = Math.Clamp(t.Z, 0f, 1f); // COLOR_0 must stay in 0..1
            }
            var attrs = new Dictionary<string, int>
            {
                ["POSITION"] = Accessor(View(Bytes(pos), ArrayBuffer), Float, n, "VEC3", min, max),
                ["NORMAL"] = Accessor(View(Bytes(nor), ArrayBuffer), Float, n, "VEC3"),
                ["TEXCOORD_0"] = Accessor(View(Bytes(uv), ArrayBuffer), Float, n, "VEC2"),
                ["TEXCOORD_1"] = Accessor(View(Bytes(uv2), ArrayBuffer), Float, n, "VEC2"),
                ["COLOR_0"] = Accessor(View(Bytes(col), ArrayBuffer), Float, n, "VEC3"),
            };
            var prims = new List<object>();
            foreach (var (role, idx) in mesh.Groups)
            {
                if (idx.Count == 0) continue;
                int idxAcc;
                if (n < 65536)
                {
                    var data = new byte[idx.Count * 2];
                    for (var i = 0; i < idx.Count; i++) BitConverter.TryWriteBytes(data.AsSpan(i * 2), (ushort)idx[i]);
                    idxAcc = Accessor(View(data, ElementArrayBuffer), UnsignedShort, idx.Count, "SCALAR");
                }
                else
                {
                    var data = new byte[idx.Count * 4];
                    for (var i = 0; i < idx.Count; i++) BitConverter.TryWriteBytes(data.AsSpan(i * 4), (uint)idx[i]);
                    idxAcc = Accessor(View(data, ElementArrayBuffer), UnsignedInt, idx.Count, "SCALAR");
                }
                prims.Add(new Dictionary<string, object> { ["attributes"] = attrs, ["indices"] = idxAcc, ["material"] = Material(role) });
            }
            meshes.Add(new Dictionary<string, object> { ["name"] = name, ["primitives"] = prims });
            return meshes.Count - 1;
        }

        int AddNode(GlbNode g)
        {
            var node = new Dictionary<string, object> { ["name"] = g.Name };
            if (g.Extras != null) node["extras"] = g.Extras;
            if (g.Translation != Vector3.Zero) node["translation"] = new[] { g.Translation.X, g.Translation.Y, g.Translation.Z };
            if (g.Rotation != Quaternion.Identity) node["rotation"] = new[] { g.Rotation.X, g.Rotation.Y, g.Rotation.Z, g.Rotation.W };
            if (g.Mesh is { IsEmpty: false } m) node["mesh"] = WriteMesh(m, g.Name);
            nodes.Add(node);
            children.Add([]);
            var me = nodes.Count - 1;
            foreach (var c in g.Children) children[me].Add(AddNode(c));
            return me;
        }

        var rootIdx = AddNode(root);
        for (var i = 0; i < nodes.Count; i++)
            if (children[i].Count > 0) nodes[i]["children"] = children[i];

        while (bin.Length % 4 != 0) bin.WriteByte(0);
        var gltf = new Dictionary<string, object>
        {
            ["asset"] = new { version = "2.0", generator },
            ["scene"] = 0,
            ["scenes"] = new[] { new { name = sceneName, nodes = new[] { rootIdx } } },
            ["nodes"] = nodes,
            ["meshes"] = meshes,
            ["materials"] = materials,
            ["accessors"] = accessors,
            ["bufferViews"] = bufferViews,
            ["buffers"] = new[] { new { byteLength = (int)bin.Length } },
        };
        if (images.Count > 0)
        {
            gltf["images"] = images;
            gltf["textures"] = textures;
            gltf["samplers"] = new[]
            {
                new Dictionary<string, object> { ["magFilter"] = 9729, ["minFilter"] = 9987, ["wrapS"] = 33071, ["wrapT"] = 33071 },
                new Dictionary<string, object> { ["magFilter"] = 9729, ["minFilter"] = 9987, ["wrapS"] = 10497, ["wrapT"] = 10497 },
            };
        }
        if (meshes.Count == 0) { gltf.Remove("meshes"); gltf.Remove("materials"); gltf.Remove("accessors"); gltf.Remove("bufferViews"); gltf.Remove("buffers"); }

        var json = JsonSerializer.SerializeToUtf8Bytes(gltf);
        var jsonPad = (4 - json.Length % 4) % 4;
        var binBytes = bin.ToArray();
        var hasBin = meshes.Count > 0;
        var total = 12 + 8 + json.Length + jsonPad + (hasBin ? 8 + binBytes.Length : 0);
        using var outStream = new MemoryStream(total);
        using var w = new BinaryWriter(outStream);
        w.Write(0x46546C67u); // "glTF"
        w.Write(2u);
        w.Write((uint)total);
        w.Write((uint)(json.Length + jsonPad));
        w.Write(0x4E4F534Au); // "JSON"
        w.Write(json);
        for (var i = 0; i < jsonPad; i++) w.Write((byte)' ');
        if (hasBin)
        {
            w.Write((uint)binBytes.Length);
            w.Write(0x004E4942u); // "BIN\0"
            w.Write(binBytes);
        }
        w.Flush();
        return outStream.ToArray();
    }

    /// <summary>The rotation that turns +Z onto <paramref name="dir"/>.</summary>
    internal static Quaternion RotationFromZ(Vector3 dir)
    {
        var d = Vector3.Normalize(dir);
        var dot = Vector3.Dot(Vector3.UnitZ, d);
        if (dot > 0.99999f) return Quaternion.Identity;
        if (dot < -0.99999f) return new Quaternion(0, 1, 0, 0);
        var axis = Vector3.Cross(Vector3.UnitZ, d);
        return Quaternion.Normalize(new Quaternion(axis, 1 + dot));
    }

    private static byte[] Bytes(float[] values)
    {
        var bytes = new byte[values.Length * 4];
        Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
        return bytes;
    }
}
