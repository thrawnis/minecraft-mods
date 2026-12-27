using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ModMapManager.Core;

/// <summary>Reads what is installed in a game folder. Never changes anything.</summary>
public static partial class Scanner
{
    public const string Disabled = ".disabled";
    public const string WorldMarker = "mod-map-manager.json";

    public sealed record Marker(string Project, string Version);

    public static List<InstalledItem> Scan(GameFolder folder, Catalog? catalog)
    {
        var items = new List<InstalledItem>();
        if (Directory.Exists(folder.Mods))
            foreach (var f in Directory.GetFiles(folder.Mods).Where(f => IsMod(f)).Order())
                items.Add(LinkMod(ReadMod(f), catalog));
        if (Directory.Exists(folder.ResourcePacks))
        {
            var on = PackOptions.Read(folder);
            foreach (var p in Directory.GetFileSystemEntries(folder.ResourcePacks).Order())
                if (ReadPack(p, on, catalog) is { } pack) items.Add(pack);
        }
        if (!folder.SkipWorlds && Directory.Exists(folder.Saves))
            foreach (var d in Directory.GetDirectories(folder.Saves).Order())
                if (File.Exists(Path.Combine(d, "level.dat")) || File.Exists(Path.Combine(d, "level.dat_old"))) items.Add(ReadWorld(d, catalog));
        return items;
    }

    static bool IsMod(string f) => f.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jar" + Disabled, StringComparison.OrdinalIgnoreCase);

    // ---- Mods ----

    public static InstalledItem ReadMod(string path)
    {
        var enabled = !path.EndsWith(Disabled, StringComparison.OrdinalIgnoreCase);
        var name = Path.GetFileNameWithoutExtension(enabled ? path : path[..^Disabled.Length]);
        var item = new InstalledItem(Kind.Mod, path, name, "", enabled) { Size = new FileInfo(path).Length };
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return ReadJar(file, item, 0);
        }
        catch (Exception e) when (e is InvalidDataException or JsonException or IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            return item with { Error = e is IOException or UnauthorizedAccessException && e is not InvalidDataException ? "This file can't be opened." : "This file is damaged." };
        }
    }

    static InstalledItem ReadJar(Stream stream, InstalledItem item, int depth)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        if (zip.GetEntry("fabric.mod.json") is { } fabric)
        {
            using var doc = JsonDocument.Parse(Lenient(ReadText(fabric)), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            var root = doc.RootElement;
            var id = Str(root, "id");
            var own = Str(root, "version") ?? "";
            var provides = new List<ProvidedMod>();
            if (id is not null) provides.Add(new(id, own));
            if (root.TryGetProperty("provides", out var pr) && pr.ValueKind == JsonValueKind.Array)
                provides.AddRange(pr.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => new ProvidedMod(x.GetString()!, own)));
            if (depth < 4 && root.TryGetProperty("jars", out var jars) && jars.ValueKind == JsonValueKind.Array)
                foreach (var j in jars.EnumerateArray())
                    if (Str(j, "file") is { } nested && zip.GetEntry(nested) is { Length: < 128 << 20 } entry)
                    {
                        using var ms = new MemoryStream();
                        using (var s = entry.Open()) s.CopyTo(ms);
                        ms.Position = 0;
                        try { provides.AddRange(ReadJar(ms, new InstalledItem(Kind.Mod, "", "", "", true), depth + 1).Provides); }
                        catch (Exception e) when (e is InvalidDataException or JsonException) { }
                    }
            List<ModDependency> Rules(string key) => !root.TryGetProperty(key, out var o) || o.ValueKind != JsonValueKind.Object ? [] :
                o.EnumerateObject().Select(d => new ModDependency(d.Name, d.Value.ValueKind switch
                {
                    JsonValueKind.String => [d.Value.GetString()!],
                    JsonValueKind.Array => d.Value.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList(),
                    _ => [],
                })).ToList();
            return item with { Loader = "fabric", ModId = id, Name = Str(root, "name") ?? id ?? item.Name, Version = own, Depends = Rules("depends"), Breaks = Rules("breaks"), Provides = provides.Distinct().ToList() };
        }
        if (zip.GetEntry("quilt.mod.json") is not null) return item with { Loader = "quilt" };
        foreach (var (entry, loader) in new[] { ("META-INF/neoforge.mods.toml", "neoforge"), ("META-INF/mods.toml", "forge") })
            if (zip.GetEntry(entry) is { } toml)
            {
                var text = ReadText(toml);
                string? Get(string key) => Regex.Match(text, $@"^\s*{key}\s*=\s*[""']([^""']+)", RegexOptions.Multiline) is { Success: true } m ? m.Groups[1].Value : null;
                var version = Get("version");
                return item with { Loader = loader, ModId = Get("modId"), Name = Get("displayName") ?? item.Name, Version = version?.StartsWith('$') == true ? "" : version ?? "" };
            }
        return zip.GetEntry("mcmod.info") is not null ? item with { Loader = "forge" } : item; // a plain library or an unknown kind of mod
    }

    /// <summary>Fabric accepts raw line breaks inside JSON text; .NET doesn't.</summary>
    static string Lenient(string json)
    {
        var sb = new System.Text.StringBuilder(json.Length);
        bool text = false, esc = false;
        foreach (var c in json.TrimStart('\uFEFF'))
        {
            if (text && c < ' ') { sb.Append(c == '\n' ? "\\n" : " "); esc = false; continue; }
            if (c == '"' && !esc) text = !text;
            esc = c == '\\' && !esc;
            sb.Append(c);
        }
        return sb.ToString();
    }

    static InstalledItem LinkMod(InstalledItem item, Catalog? catalog)
    {
        var parsed = GitHubCatalog.ParseName(item.FileName.Replace(Disabled, "", StringComparison.OrdinalIgnoreCase));
        var project = catalog?.Projects.FirstOrDefault(p => p.Kind == Kind.Mod && (parsed?.Base == p.BaseName || item.ModId is { } id && Squash(id) == Squash(p.BaseName)));
        return project is null ? item : item with { ProjectId = project.Id, Name = project.Name, GameVersion = parsed?.Game, Version = item.Version is "" ? parsed?.Version ?? "" : item.Version };
    }

    static string Squash(string s) => s.Replace("-", "").Replace("_", "").ToLowerInvariant();

    // ---- Resource packs ----

    static InstalledItem? ReadPack(string path, IReadOnlyList<string> on, Catalog? catalog)
    {
        var file = Path.GetFileName(path);
        var isDir = Directory.Exists(path);
        if (isDir ? !File.Exists(Path.Combine(path, "pack.mcmeta")) : !file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) return null;
        string? error = null;
        if (!isDir)
            try
            {
                using var zip = ZipFile.OpenRead(path);
                if (zip.GetEntry("pack.mcmeta") is null) error = "This isn't a resource pack Minecraft can read.";
            }
            catch (Exception e) when (e is InvalidDataException) { error = "This file is damaged."; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { error = "This file can't be opened."; }
        var item = new InstalledItem(Kind.ResourcePack, path, isDir ? file : Path.GetFileNameWithoutExtension(file), "", on.Contains("file/" + file))
        { Size = isDir ? FileOps.SizeOf(path) : new FileInfo(path).Length, Error = error };
        // "name (1).zip" is what a browser calls a second download.
        var parsed = GitHubCatalog.ParseName(CopyNumber().Replace(isDir ? file + ".zip" : file, ".zip"));
        if (parsed is null) return item;
        var project = catalog?.Projects.FirstOrDefault(p => p.Kind == Kind.ResourcePack && (parsed.Base == p.BaseName || p.Variants.Any(v => parsed.Base == p.BaseName + "-" + v)));
        return project is null ? item : item with
        {
            ProjectId = project.Id, Name = project.Name, Version = parsed.Version,
            Variant = parsed.Base.Length > project.BaseName.Length ? parsed.Base[(project.BaseName.Length + 1)..] : null,
        };
    }

    // ---- Worlds ----

    static InstalledItem ReadWorld(string dir, Catalog? catalog)
    {
        var item = new InstalledItem(Kind.World, dir, Path.GetFileName(dir), "", true) { Size = FileOps.SizeOf(dir) };
        try
        {
            if (Nbt.ReadLevelDat(Path.Combine(dir, "level.dat")).GetValueOrDefault("Data") is Dictionary<string, object?> data)
                item = item with
                {
                    Name = data.GetValueOrDefault("LevelName") as string is { Length: > 0 } n ? n : item.Name,
                    GameVersion = (data.GetValueOrDefault("Version") as Dictionary<string, object?>)?.GetValueOrDefault("Name") as string,
                    LastPlayed = data.GetValueOrDefault("LastPlayed") is long and > 0 and var ms ? DateTimeOffset.FromUnixTimeMilliseconds(ms) : null,
                };
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or OverflowException or ArgumentOutOfRangeException)
        {
            item = item with { Error = "This world's main file (level.dat) can't be read." };
        }
        if (catalog is null) return item;
        var worlds = catalog.Projects.Where(p => p.Kind == Kind.World).ToList();
        if (Json.Load<Marker>(Path.Combine(dir, WorldMarker)) is { Project: not null } marker && worlds.Find(p => p.BaseName == marker.Project) is { } known)
            return item with { ProjectId = known.Id, Version = marker.Version };
        // Installed by hand: the datapack inside the world says what it is.
        var packs = Path.Combine(dir, "datapacks");
        if (Directory.Exists(packs))
            foreach (var zip in Directory.GetFiles(packs, "*.zip"))
            {
                var name = Path.GetFileName(zip);
                foreach (var p in worlds)
                {
                    if (!Regex.IsMatch(name, "^" + Regex.Escape(p.BaseName) + @"-(?:datapack|teleport)(?:-\d|\.zip$)")) continue;
                    var version = GitHubCatalog.ParseName(name)?.Version;
                    if (version is null)
                    {
                        using var s = File.OpenRead(zip);
                        var sha = Hash.Git(s, s.Length).GetAwaiter().GetResult();
                        version = p.DatapackShas.FirstOrDefault(d => d.Value == sha).Key ?? "";
                    }
                    return item with { ProjectId = p.Id, Version = version };
                }
            }
        return item;
    }

    static string ReadText(ZipArchiveEntry e)
    {
        if (e.Length > 4 << 20) throw new InvalidDataException();
        using var r = new StreamReader(e.Open());
        return r.ReadToEnd();
    }

    static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    [GeneratedRegex(@" ?\(\d+\)\.zip$", RegexOptions.IgnoreCase)] private static partial Regex CopyNumber();
}

/// <summary>Which resource packs are turned on, from Minecraft's options.txt.</summary>
public static class PackOptions
{
    const string Key = "resourcePacks:";

    public static List<string> Read(GameFolder folder)
    {
        try
        {
            var line = File.Exists(folder.Options) ? File.ReadLines(folder.Options).FirstOrDefault(l => l.StartsWith(Key)) : null;
            return line is null ? [] : JsonSerializer.Deserialize<List<string>>(line[Key.Length..]) ?? [];
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { return []; }
    }

    /// <summary>Turns packs on and off by file name. False when Minecraft hasn't written its options yet.</summary>
    public static bool Change(GameFolder folder, IReadOnlyCollection<string> on, IReadOnlyCollection<string> off)
    {
        if (on.Count + off.Count == 0) return true;
        if (!File.Exists(folder.Options)) return false;
        var lines = File.ReadAllLines(folder.Options).ToList();
        var i = lines.FindIndex(l => l.StartsWith(Key));
        List<string> packs;
        try { packs = i < 0 ? ["vanilla"] : JsonSerializer.Deserialize<List<string>>(lines[i][Key.Length..]) ?? []; }
        catch (JsonException) { return false; } // not a format we know: leave it alone
        // An updated pack takes its old version's place, so the order of packs stays the same.
        var at = packs.FindIndex(p => off.Any(o => p == "file/" + o));
        packs.RemoveAll(p => off.Any(o => p == "file/" + o) || on.Any(o => p == "file/" + o));
        packs.InsertRange(at < 0 || at > packs.Count ? packs.Count : at, on.Select(o => "file/" + o));
        var line = Key + JsonSerializer.Serialize(packs, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        if (i < 0) lines.Add(line); else lines[i] = line;
        Json.WriteFile(folder.Options, string.Join('\n', lines) + "\n");
        return true;
    }
}
