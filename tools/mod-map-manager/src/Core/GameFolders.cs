using System.Text.Json;
using System.Text.RegularExpressions;

namespace ModMapManager.Core;

/// <summary>Finds the folders Minecraft plays from, for the common launchers.</summary>
public sealed class GameFolderFinder(string appData, string userProfile)
{
    public static GameFolderFinder ForThisPc() => new(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    public List<GameFolder> Find(IEnumerable<string>? custom = null)
    {
        var found = new List<GameFolder>();
        void Try(Action a) { try { a(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException) { } }

        Try(() => Official(found));
        Try(() => CurseForge(found));
        foreach (var root in new[] { "ModrinthApp", "com.modrinth.theseus" })
            Try(() =>
            {
                foreach (var d in Dirs(Path.Combine(appData, root, "profiles")))
                    found.Add(new GameFolder(Path.GetFileName(d), LauncherKind.Modrinth, d, null, null));
            });
        Try(() => Prism(found));
        foreach (var c in custom ?? [])
            if (Directory.Exists(c)) found.Add(Custom(c));
        return found.DistinctBy(f => Path.TrimEndingDirectorySeparator(Path.GetFullPath(f.Path)), PathComparer).ToList();
    }

    public static readonly StringComparer PathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public static GameFolder Custom(string path)
    {
        var hasLauncher = File.Exists(Path.Combine(path, "launcher_profiles.json"));
        return new GameFolder(Path.GetFileName(Path.TrimEndingDirectorySeparator(path)), LauncherKind.Custom, path, null, null)
        { LauncherRoot = hasLauncher ? path : null };
    }

    /// <summary>Does this look like a folder Minecraft plays from?</summary>
    public static bool LooksLikeGameFolder(string path) =>
        new[] { "mods", "saves", "resourcepacks", "versions" }.Any(d => Directory.Exists(Path.Combine(path, d))) || File.Exists(Path.Combine(path, "options.txt"));

    static IEnumerable<string> Dirs(string path) => Directory.Exists(path) ? Directory.GetDirectories(path).Order() : [];

    void Official(List<GameFolder> found)
    {
        var root = Path.Combine(appData, ".minecraft");
        if (!Directory.Exists(root)) return;
        found.Add(new GameFolder("Minecraft Launcher", LauncherKind.Official, root, null, null) { LauncherRoot = root });
        // Installations in the official launcher can play from their own folder.
        foreach (var file in Fabric.ProfileFiles(root))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            if (!doc.RootElement.TryGetProperty("profiles", out var profiles) || profiles.ValueKind != JsonValueKind.Object) continue;
            foreach (var p in profiles.EnumerateObject())
            {
                if (Str(p.Value, "gameDir") is not { Length: > 0 } dir || !Directory.Exists(dir)) continue;
                var version = Str(p.Value, "lastVersionId") is { } id ? Regex.Match(id, @"^(?:fabric-loader-.+-)?(\d+\.\d+(?:\.\d+)?)$") : Match.Empty;
                found.Add(new GameFolder(Str(p.Value, "name") is { Length: > 0 } n ? n : Path.GetFileName(dir), LauncherKind.Official, dir,
                    version.Success ? version.Groups[1].Value : null, null) { LauncherRoot = root });
            }
        }
    }

    void CurseForge(List<GameFolder> found)
    {
        foreach (var d in Dirs(Path.Combine(userProfile, "curseforge", "minecraft", "Instances")))
        {
            var info = Path.Combine(d, "minecraftinstance.json");
            if (!File.Exists(info)) continue;
            using var doc = JsonDocument.Parse(File.ReadAllText(info));
            var loader = doc.RootElement.TryGetProperty("baseModLoader", out var l) && l.ValueKind == JsonValueKind.Object ? Str(l, "name") : null;
            found.Add(new GameFolder(Str(doc.RootElement, "name") ?? Path.GetFileName(d), LauncherKind.CurseForge, d,
                Str(doc.RootElement, "gameVersion"), loader?.Split('-')[0].ToLowerInvariant()));
        }
    }

    void Prism(List<GameFolder> found)
    {
        foreach (var d in Dirs(Path.Combine(appData, "PrismLauncher", "instances")))
        {
            var cfg = Path.Combine(d, "instance.cfg");
            if (!File.Exists(cfg)) continue;
            var game = new[] { ".minecraft", "minecraft" }.Select(x => Path.Combine(d, x)).FirstOrDefault(Directory.Exists);
            if (game is null) continue;
            var name = File.ReadLines(cfg).FirstOrDefault(x => x.StartsWith("name="))?[5..].Trim();
            string? version = null, loader = null;
            var pack = Path.Combine(d, "mmc-pack.json");
            if (File.Exists(pack))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(pack));
                if (doc.RootElement.TryGetProperty("components", out var comps) && comps.ValueKind == JsonValueKind.Array)
                    foreach (var c in comps.EnumerateArray())
                        switch (Str(c, "uid"))
                        {
                            case "net.minecraft": version = Str(c, "version"); break;
                            case "net.fabricmc.fabric-loader": loader = "fabric"; break;
                            case "net.minecraftforge": loader = "forge"; break;
                            case "net.neoforged": loader = "neoforge"; break;
                            case "org.quiltmc.quilt-loader": loader = "quilt"; break;
                        }
            }
            found.Add(new GameFolder(string.IsNullOrEmpty(name) ? Path.GetFileName(d) : name, LauncherKind.Prism, game, version, loader));
        }
    }

    static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
