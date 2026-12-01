using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using NoorVegetation.Export;
using NoorVegetation.Generation;
using NoorVegetation.Model;
using NoorVegetation.Species;
using NoorVegetation.Validation;

namespace NoorVegetation.Cli;

/// <summary>
/// A small local web server for trying the generator: serves the viewer page (wwwroot) and a few endpoints that take the same
/// options as the CLI as query parameters. Plain HttpListener, no dependencies; it only listens on localhost.
/// </summary>
internal static class Server
{
    public static int Run(Options o)
    {
        var port = o.GetInt("port", 5173);
        var root = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        if (!Directory.Exists(root)) throw new ArgumentException($"wwwroot not found next to the executable ({root}).");
        var listener = new HttpListener();
        listener.Prefixes.Add($"http://localhost:{port}/");
        try { listener.Start(); }
        catch (HttpListenerException e) { throw new ArgumentException($"Could not listen on port {port}: {e.Message}. Try --port <other>."); }
        var url = $"http://localhost:{port}/";
        Console.WriteLine($"NoorVegetation viewer: {url}   (Ctrl+C to stop)");
        if (!o.Has("no-open"))
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { /* no browser to open: the URL is printed */ }
        }
        while (true)
        {
            var ctx = listener.GetContext();
            Task.Run(() => Handle(ctx, root));
        }
    }

    private static void Handle(HttpListenerContext ctx, string root)
    {
        try
        {
            var path = ctx.Request.Url!.AbsolutePath;
            if (path.StartsWith("/api/")) Api(ctx, path[5..]);
            else Static(ctx, root, path);
        }
        catch (ArgumentException e)
        {
            Send(ctx, 400, "application/json", JsonSerializer.SerializeToUtf8Bytes(new { error = e.Message }));
        }
        catch (Exception e)
        {
            Send(ctx, 500, "application/json", JsonSerializer.SerializeToUtf8Bytes(new { error = e.GetType().Name + ": " + e.Message }));
        }
        finally
        {
            try { ctx.Response.Close(); } catch { /* client went away */ }
        }
    }

    private static void Api(HttpListenerContext ctx, string route)
    {
        var opts = Options.FromQuery(ctx.Request.QueryString);
        switch (route)
        {
            case "species":
                Json(ctx, new
                {
                    version = PlantGenerator.Version,
                    seasons = Seasons.All,
                    categories = Registry.Categories,
                    species = Registry.All.Select(s => new { id = s.Id, category = s.Category, name = s.Display, min = s.MinHeight, max = s.MaxHeight, habitat = s.Habitat, deciduous = s.Deciduous, description = s.Description }),
                });
                break;
            case "glb":
            {
                var plant = Make(opts);
                var lod = Math.Clamp(opts.GetInt("lod", 0), 0, PlantGenerator.LodCount - 1);
                Send(ctx, 200, "model/gltf-binary", GlbWriter.WritePlant(plant, lod, markers: false));
                break;
            }
            case "collision":
            {
                var plant = Make(opts);
                Send(ctx, 200, "model/gltf-binary", plant.Blueprint.Colliders.Count == 0 ? [] : GlbWriter.WriteCollision(plant), plant.Blueprint.Colliders.Count == 0 ? 204 : 200);
                break;
            }
            case "info":
            {
                var plant = Make(opts);
                var rep = PlantValidator.Validate(plant);
                Json(ctx, new
                {
                    name = plant.Name,
                    recipe = PlantFiles.RecipeObject(plant.Recipe),
                    metadata = PlantFiles.Metadata(plant, rep),
                    validation = new { status = rep.Status, issues = rep.Issues, metrics = rep.Metrics },
                    resolved = new { height = plant.Plan.Height, age = plant.Plan.Age, density = plant.Plan.Density },
                });
                break;
            }
            case "zip":
            {
                var plant = Make(opts);
                var tmp = Path.Combine(Path.GetTempPath(), "noorveg_" + Guid.NewGuid().ToString("N"));
                try
                {
                    PlantFiles.Write(plant, tmp, true, externalTextures: opts.Has("external"));
                    using var ms = new MemoryStream();
                    using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
                        foreach (var f in Directory.GetFiles(tmp))
                            zip.CreateEntryFromFile(f, Path.GetFileName(f));
                    ctx.Response.AddHeader("Content-Disposition", $"attachment; filename=\"{plant.Name}.zip\"");
                    Send(ctx, 200, "application/zip", ms.ToArray());
                }
                finally { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); }
                break;
            }
            default:
                Send(ctx, 404, "application/json", JsonSerializer.SerializeToUtf8Bytes(new { error = "unknown endpoint" }));
                break;
        }
    }

    private static Plant Make(Options o) => PlantGenerator.Generate(Program.RecipeFrom(o));

    private static void Json(HttpListenerContext ctx, object value)
        => Send(ctx, 200, "application/json", JsonSerializer.SerializeToUtf8Bytes(value, PlantFiles.Json));

    private static readonly Dictionary<string, string> Mime = new(StringComparer.OrdinalIgnoreCase)
    {
        [".html"] = "text/html; charset=utf-8", [".js"] = "text/javascript", [".css"] = "text/css", [".png"] = "image/png",
        [".json"] = "application/json", [".glb"] = "model/gltf-binary", [".svg"] = "image/svg+xml",
    };

    private static void Static(HttpListenerContext ctx, string root, string path)
    {
        if (path == "/") path = "/index.html";
        var full = Path.GetFullPath(Path.Combine(root, path.TrimStart('/')));
        if (!full.StartsWith(Path.GetFullPath(root), StringComparison.Ordinal) || !File.Exists(full))
        {
            Send(ctx, 404, "text/plain", Encoding.UTF8.GetBytes("not found"));
            return;
        }
        Send(ctx, 200, Mime.GetValueOrDefault(Path.GetExtension(full), "application/octet-stream"), File.ReadAllBytes(full));
    }

    private static void Send(HttpListenerContext ctx, int status, string type, byte[] body, int? actualStatus = null)
    {
        var r = ctx.Response;
        r.StatusCode = actualStatus ?? status;
        r.ContentType = type;
        r.AddHeader("Cache-Control", "no-store");
        r.ContentLength64 = body.Length;
        r.OutputStream.Write(body);
    }
}
