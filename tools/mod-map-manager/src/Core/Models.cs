using System.Text.Json;
using System.Text.Json.Serialization;

namespace ModMapManager.Core;

public enum Kind { Mod, ResourcePack, World }

/// <summary>One downloadable file on GitHub.</summary>
public sealed record CatalogFile(string FileName, string Url, long Size, string Version, string? GameVersion, string? Variant, string? Sha256, string? GitSha);

/// <summary>One project on GitHub: a mod, resource pack or world, with its current files.</summary>
public sealed record Project(string Id, string Repo, Kind Kind, string Name, string Description, string GameText, string PageUrl, string BaseName, IReadOnlyList<CatalogFile> Files)
{
    /// <summary>Git hashes of datapacks shipped with this world, by version: tells an installed world's version.</summary>
    public IReadOnlyDictionary<string, string> DatapackShas { get; init; } = new Dictionary<string, string>();
    public string Version => Files[0].Version;
    /// <summary>What it says it needs, such as "Fabric" and "Fabric API". Empty: only Minecraft. Null: it doesn't say.</summary>
    public IReadOnlyList<string>? Needs { get; init; }
    /// <summary>Something else to know about that, such as that a server needs it too.</summary>
    public string? NeedsNote { get; init; }

    /// <summary>For a file that isn't made for one Minecraft version: does the project's text ("Any 26.x") include this one?</summary>
    public bool Covers(string game)
    {
        var lines = System.Text.RegularExpressions.Regex.Matches(GameText, @"\b([\d.]+)\.x\b").Select(m => m.Groups[1].Value).ToList();
        return lines.Count == 0 || lines.Any(l => Ver.SameLine(game, l));
    }

    public IReadOnlyList<string> Variants => Files.Select(f => f.Variant).OfType<string>().Distinct().ToList();
}

public sealed record AppRelease(string Version, string Url, long Size, string? Sha256);

public sealed record Catalog(IReadOnlyList<Project> Projects, AppRelease? App, DateTimeOffset FetchedAt, string? Warning = null)
{
    /// <summary>Every Minecraft release Fabric supports, newest first: mods with one file for "any 26.x" don't list them.</summary>
    public IReadOnlyList<string> Games { get; init; } = [];
}

public enum LauncherKind { Official, CurseForge, Modrinth, Prism, Custom }

/// <summary>A folder Minecraft plays from: .minecraft, or one instance/profile of another launcher.</summary>
public sealed record GameFolder(string Name, LauncherKind Launcher, string Path, string? GameVersion, string? Loader)
{
    public string Mods => System.IO.Path.Combine(Path, "mods");
    public string ResourcePacks => System.IO.Path.Combine(Path, "resourcepacks");
    public string Saves => System.IO.Path.Combine(Path, "saves");
    public string Options => System.IO.Path.Combine(Path, "options.txt");
    /// <summary>Where the official launcher keeps versions/ and launcher_profiles.json (a profile can play from another folder).</summary>
    public string? LauncherRoot { get; init; }
    public bool SkipWorlds { get; init; }
}

public sealed record ProvidedMod(string Id, string Version);
public sealed record ModDependency(string Id, IReadOnlyList<string> Rules);

/// <summary>Something found in the game folder.</summary>
public sealed record InstalledItem(Kind Kind, string Path, string Name, string Version, bool Enabled)
{
    public string FileName => System.IO.Path.GetFileName(Path);
    public long Size { get; init; }
    public string? ModId { get; init; }
    public string? Loader { get; init; }
    public IReadOnlyList<ModDependency> Depends { get; init; } = [];
    /// <summary>Mods it refuses to run with.</summary>
    public IReadOnlyList<ModDependency> Breaks { get; init; } = [];
    /// <summary>The mods in this file, its bundled libraries included.</summary>
    public IReadOnlyList<ProvidedMod> Provides { get; init; } = [];
    public string? Error { get; init; }
    public string? GameVersion { get; init; }
    public DateTimeOffset? LastPlayed { get; init; }
    /// <summary>The GitHub project this came from, when it is one of yours.</summary>
    public string? ProjectId { get; init; }
    public string? Variant { get; init; }
}

public sealed class UserError(string message, Exception? inner = null) : Exception(message, inner);

public static class Json
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Writes through a temporary file, so a crash can't leave half a file.</summary>
    public static void WriteFile(string path, string text)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, text);
        File.Move(tmp, path, true);
    }

    public static void Save<T>(string path, T value) => WriteFile(path, JsonSerializer.Serialize(value, Options));

    public static T? Load<T>(string path) where T : class
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) : null; }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { return null; }
    }
}
