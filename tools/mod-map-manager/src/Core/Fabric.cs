using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ModMapManager.Core;

/// <summary>Sets up Fabric for the official launcher (the same files the official Fabric installer writes) and finds Fabric API.</summary>
public sealed class Fabric(HttpClient http)
{
    const string Meta = "https://meta.fabricmc.net/v2/versions/loader";
    const string ApiMaven = "https://maven.fabricmc.net/net/fabricmc/fabric-api/fabric-api";

    public static readonly string[] ProfileFileNames = ["launcher_profiles.json", "launcher_profiles_microsoft_store.json"];
    public static IEnumerable<string> ProfileFiles(string root) => ProfileFileNames.Select(n => Path.Combine(root, n)).Where(File.Exists);

    public sealed record Installed(string Loader, string Game);

    public static List<Installed> InstalledVersions(string root)
    {
        var dir = Path.Combine(root, "versions");
        if (!Directory.Exists(dir)) return [];
        return Directory.GetDirectories(dir).Select(d => (Dir: d, M: Regex.Match(Path.GetFileName(d), @"^fabric-loader-(.+?)-(\d+\.\d+(?:\.\d+)?)$")))
            .Where(x => x.M.Success && File.Exists(Path.Combine(x.Dir, Path.GetFileName(x.Dir) + ".json")))
            .Select(x => new Installed(x.M.Groups[1].Value, x.M.Groups[2].Value)).ToList();
    }

    /// <summary>Is there a Fabric that suits this Minecraft version and what the mods ask for?</summary>
    public static bool IsReady(string root, string game, IEnumerable<IReadOnlyList<string>> loaderRules)
    {
        var rules = loaderRules.ToList();
        var ids = ProfileFiles(root).SelectMany(ProfileVersionIds).ToHashSet();
        return InstalledVersions(root).Any(i => i.Game == game && ids.Contains($"fabric-loader-{i.Loader}-{i.Game}") && rules.All(r => Ver.Matches(i.Loader, r) != false));
    }

    static IEnumerable<string> ProfileVersionIds(string file)
    {
        try
        {
            return (JsonNode.Parse(File.ReadAllText(file))?["profiles"] as JsonObject)?.Select(p => p.Value?["lastVersionId"]?.GetValue<string>()).OfType<string>().ToList() ?? [];
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return []; }
    }

    /// <summary>Installs the newest stable Fabric for <paramref name="game"/> and adds it to the launcher's list. Returns the entry's name.</summary>
    public async Task<string> InstallAsync(GameFolder folder, string game, string safetyCopyDir, CancellationToken ct)
    {
        var root = folder.LauncherRoot ?? throw new UserError("This folder isn't managed by the official Minecraft Launcher.");
        var profiles = ProfileFiles(root).ToList();
        if (profiles.Count == 0) throw new UserError("Open the Minecraft Launcher once and close it again, then try again. It hasn't created its settings yet.");
        // Read everything before writing anything.
        var parsed = profiles.Select(f =>
        {
            try { return (File: f, Json: JsonNode.Parse(File.ReadAllText(f)) as JsonObject ?? throw new JsonException()); }
            catch (JsonException e) { throw new UserError("The Minecraft Launcher's settings file can't be read, so Fabric wasn't added.", e); }
        }).ToList();

        using var loaders = JsonDocument.Parse(await Get($"{Meta}/{game}", ct));
        var loader = loaders.RootElement.EnumerateArray().Select(x => x.GetProperty("loader"))
            .Where(l => l.GetProperty("stable").GetBoolean()).Select(l => l.GetProperty("version").GetString()!).FirstOrDefault()
            ?? loaders.RootElement.EnumerateArray().Select(x => x.GetProperty("loader").GetProperty("version").GetString()!).FirstOrDefault()
            ?? throw new UserError($"Fabric isn't available for Minecraft {game}.");
        var id = $"fabric-loader-{loader}-{game}";
        if (!Regex.IsMatch(id, @"^[A-Za-z0-9.+\-]+$")) throw new UserError("Fabric's server sent something unexpected.");
        var profile = await Get($"{Meta}/{game}/{loader}/profile/json", ct);
        if (JsonNode.Parse(profile)?["id"]?.GetValue<string>() != id) throw new UserError("Fabric's server sent something unexpected.");
        Json.WriteFile(Path.Combine(root, "versions", id, id + ".json"), profile);

        var own = GameFolderFinder.PathComparer.Equals(Path.GetFullPath(folder.Path), Path.GetFullPath(root)) ? null : folder;
        var key = own is null ? $"fabric-loader-{game}" : $"fabric-loader-{game}-{own.Name}";
        var name = own is null ? $"Fabric {game}" : $"{own.Name} (Fabric {game})";
        var now = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'");
        foreach (var (file, json) in parsed)
        {
            Directory.CreateDirectory(safetyCopyDir);
            File.Copy(file, Path.Combine(safetyCopyDir, Path.GetFileName(file)), true);
            if (json["profiles"] is not JsonObject list) json["profiles"] = list = [];
            if (list[key] is JsonObject entry) name = entry["name"]?.GetValue<string>() ?? name;
            else
            {
                list[key] = entry = new JsonObject { ["name"] = name, ["type"] = "custom", ["created"] = now, ["icon"] = "Crafting_Table" };
                if (own is not null) entry["gameDir"] = own.Path;
            }
            entry["lastUsed"] = now; // the launcher selects the entry used last
            entry["lastVersionId"] = id;
            Json.WriteFile(file, json.ToJsonString(Json.Options));
        }
        return name;
    }

    /// <summary>
    /// The launcher's Fabric entry that plays this folder with this Minecraft version. Marks it as used just now, so the
    /// launcher puts it first, unless the launcher is open: it would overwrite that. Null when there's no such entry.
    /// </summary>
    public static string? PickEntry(GameFolder folder, string game, bool launcherOpen)
    {
        if (folder.LauncherRoot is not { } root) return null;
        string? name = null;
        foreach (var file in ProfileFiles(root))
            try
            {
                var json = JsonNode.Parse(File.ReadAllText(file));
                var entry = (json?["profiles"] as JsonObject)?.Select(p => p.Value).OfType<JsonObject>()
                    .Where(p => Text(p, "lastVersionId") is { } id && id.StartsWith("fabric-loader-") && id.EndsWith("-" + game)
                        && SamePath(Text(p, "gameDir") is { Length: > 0 } dir ? dir : root, folder.Path))
                    .MaxBy(p => Text(p, "lastUsed") ?? "", StringComparer.Ordinal);
                if (entry is null) continue;
                name ??= Text(entry, "name") is { Length: > 0 } n ? n : Text(entry, "lastVersionId");
                if (launcherOpen) continue;
                entry["lastUsed"] = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'");
                Json.WriteFile(file, json!.ToJsonString(Json.Options));
            }
            catch (Exception e) when (e is JsonException or InvalidOperationException or IOException or UnauthorizedAccessException) { } // only a convenience
        return name;
    }

    static string? Text(JsonObject o, string key) => o[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
    static bool SamePath(string a, string b) => GameFolderFinder.PathComparer.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)));

    public sealed record ApiFile(string FileName, string Url, string Sha256);

    /// <summary>Fabric API builds for a Minecraft version, newest first.</summary>
    public async Task<ApiFile> FindApiAsync(string game, CancellationToken ct)
    {
        var xml = XDocument.Parse(await Get($"{ApiMaven}/maven-metadata.xml", ct));
        var line = Ver.TryParse(game) is { } g ? $"{g.Part(0)}.{g.Part(1)}" : game;
        var all = xml.Descendants("version").Select(v => v.Value).Where(v => v.Contains('+')).Select(v => (Version: v, Game: v[(v.IndexOf('+') + 1)..]))
            .OrderByDescending(v => Ver.TryParse(v.Version)).ToList();
        var pick = all.FirstOrDefault(v => v.Game == game).Version ?? all.FirstOrDefault(v => v.Game == line).Version
            ?? throw new UserError($"Fabric API isn't available for Minecraft {game} yet.");
        var file = $"fabric-api-{pick}.jar";
        var url = $"{ApiMaven}/{Uri.EscapeDataString(pick)}/{Uri.EscapeDataString(file)}";
        return new ApiFile(file, url, (await Get(url + ".sha256", ct)).Trim());
    }

    async Task<string> Get(string url, CancellationToken ct)
    {
        try
        {
            using var res = await http.GetPatientlyAsync(url, HttpCompletionOption.ResponseContentRead, ct);
            if (!res.IsSuccessStatusCode) throw new UserError($"Fabric's server answered with an error ({(int)res.StatusCode}). Try again later.");
            return await res.Content.ReadAsStringAsync(ct);
        }
        catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new UserError("Couldn't reach Fabric's server. Check your internet connection.", e);
        }
    }
}
