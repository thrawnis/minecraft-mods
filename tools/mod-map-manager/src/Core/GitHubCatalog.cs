using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ModMapManager.Core;

/// <summary>
/// Lists the mods, resource packs and worlds in a GitHub user's public repositories. No sign-in needed.
/// Files are found in <c>&lt;type&gt;/&lt;project&gt;/release/</c> folders and in GitHub Releases.
/// </summary>
public sealed partial class GitHubCatalog(HttpClient http, string cacheFile)
{
    public const string AppTagPrefix = "mod-map-manager-v";
    const string Api = "https://api.github.com";

    sealed record TreeFile(string Path, string Sha, long Size);
    sealed record RepoCache(string PushedAt, List<TreeFile> Files);
    sealed class Cache
    {
        public string User { get; set; } = "";
        public Catalog? Catalog { get; set; }
        public Dictionary<string, RepoCache> Repos { get; set; } = [];
    }

    sealed class RateLimited(DateTimeOffset? until) : Exception { public DateTimeOffset? Until => until; }

    public Catalog? Cached(string user) =>
        Json.Load<Cache>(cacheFile) is { Catalog: not null } c && c.User.Equals(user, StringComparison.OrdinalIgnoreCase) ? c.Catalog : null;

    public static bool ValidUser(string user) => UserName().IsMatch(user);

    public async Task<Catalog> FetchAsync(string user, CancellationToken ct = default)
    {
        if (!ValidUser(user)) throw new UserError("That doesn't look like a GitHub username.");
        var old = Json.Load<Cache>(cacheFile);
        if (old is null || !old.User.Equals(user, StringComparison.OrdinalIgnoreCase)) old = null;
        var cache = new Cache { User = user };
        var projects = new List<Project>();
        AppRelease? app = null;
        string? warning = null;
        try
        {
            var repos = new List<(string Name, string Pushed, bool Likely)>();
            for (var page = 1; page <= 10; page++)
            {
                using var doc = await GetJson($"{Api}/users/{user}/repos?per_page=100&page={page}", ct)
                    ?? throw new UserError($"There's no GitHub profile called \"{user}\".");
                foreach (var r in doc.RootElement.EnumerateArray())
                {
                    if (r.GetProperty("fork").GetBoolean()) continue;
                    var about = r.GetProperty("name").GetString() + " " + (Str(r, "description") ?? "");
                    repos.Add((r.GetProperty("full_name").GetString()!, Str(r, "pushed_at") ?? "", about.Contains("minecraft", StringComparison.OrdinalIgnoreCase)));
                }
                if (doc.RootElement.GetArrayLength() < 100) break;
            }
            // Likely ones first, so a rate limit hits the least interesting repositories.
            foreach (var (repo, pushed, likely) in repos.OrderByDescending(r => r.Likely))
            {
                ct.ThrowIfCancellationRequested();
                if (old?.Repos.GetValueOrDefault(repo) is not { } known || known.PushedAt != pushed)
                    known = new RepoCache(pushed, await ReadTree(repo, ct));
                cache.Repos[repo] = known;
                if (known.Files.Count == 0 && !likely) continue;
                using var releases = await GetJson($"{Api}/repos/{repo}/releases?per_page=100", ct);
                var assets = releases is null ? [] : Assets(releases.RootElement);
                app ??= AppFrom(assets);
                var readme = await GetText($"https://raw.githubusercontent.com/{repo}/HEAD/README.md", ct) ?? "";
                projects.AddRange(BuildProjects(repo, known.Files.Select(f => (f.Path, f.Sha, f.Size)), assets, readme));
            }
        }
        catch (RateLimited e)
        {
            var when = e.Until is { } u ? $" Try again after {u.LocalDateTime:t}." : " Try again in an hour.";
            if (old?.Catalog is { } c) return c with { Warning = $"GitHub is limiting requests, so this is the list from {c.FetchedAt.LocalDateTime:g}.{when}" };
            if (projects.Count == 0) throw new UserError("GitHub is limiting requests from your internet connection." + when);
            warning = "GitHub is limiting requests, so some projects may be missing." + when;
        }
        var catalog = new Catalog(projects.OrderBy(p => p.Kind).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList(), app, DateTimeOffset.Now, warning) { Games = await GamesAsync(ct) ?? old?.Catalog?.Games ?? [] };
        if (warning is null)
        {
            cache.Catalog = catalog;
            Json.Save(cacheFile, cache);
        }
        return catalog;
    }

    /// <summary>Null when Fabric's server can't be reached: that shouldn't stop anyone from seeing their projects.</summary>
    async Task<List<string>?> GamesAsync(CancellationToken ct)
    {
        try
        {
            using var doc = await GetJson("https://meta.fabricmc.net/v2/versions/game", ct);
            return doc?.RootElement.EnumerateArray().Where(g => g.GetProperty("stable").GetBoolean()).Select(g => Str(g, "version")!).ToList();
        }
        catch (Exception e) when (e is UserError or RateLimited or HttpRequestException or JsonException) { return null; }
    }

    async Task<List<TreeFile>> ReadTree(string repo, CancellationToken ct)
    {
        using var doc = await GetJson($"{Api}/repos/{repo}/git/trees/HEAD?recursive=1", ct);
        if (doc is null) return []; // an empty repository has no tree
        return doc.RootElement.GetProperty("tree").EnumerateArray()
            .Where(t => Str(t, "type") == "blob" && ReleasePath().IsMatch(Str(t, "path")!))
            .Select(t => new TreeFile(Str(t, "path")!, Str(t, "sha")!, t.GetProperty("size").GetInt64())).ToList();
    }

    public sealed record Asset(string Tag, string Name, string Url, long Size, string? Sha256);

    static List<Asset> Assets(JsonElement releases) =>
        (from r in releases.EnumerateArray()
         where !r.GetProperty("draft").GetBoolean() && !r.GetProperty("prerelease").GetBoolean()
         from a in r.GetProperty("assets").EnumerateArray()
         let digest = Str(a, "digest")
         select new Asset(Str(r, "tag_name")!, Str(a, "name")!, Str(a, "browser_download_url")!, a.GetProperty("size").GetInt64(),
             digest?.StartsWith("sha256:") == true ? digest[7..] : null)).ToList();

    static AppRelease? AppFrom(IEnumerable<Asset> assets) =>
        assets.Where(a => a.Tag.StartsWith(AppTagPrefix) && a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(a => Ver.TryParse(a.Tag[AppTagPrefix.Length..]))
            .Select(a => new AppRelease(a.Tag[AppTagPrefix.Length..], a.Url, a.Size, a.Sha256)).FirstOrDefault();

    /// <summary>Turns file names into projects. Public so it can be tested without a network.</summary>
    public static List<Project> BuildProjects(string repo, IEnumerable<(string Path, string Sha, long Size)> tree, IReadOnlyList<Asset> assets, string readme)
    {
        var rows = ReadmeRows(readme);
        var result = new List<Project>();
        var usedAssets = new HashSet<string>();
        var folders = tree.Select(f => (File: f, Match: ReleasePath().Match(f.Path))).Where(x => x.Match.Success)
            .GroupBy(x => x.Match.Groups["dir"].Value);
        foreach (var folder in folders)
        {
            var first = folder.First().Match;
            var kind = KindOf(first.Groups["type"].Value);
            var slug = first.Groups["name"].Value;
            var parsed = folder.Select(x => (x.File, Name: ParseName(System.IO.Path.GetFileName(x.File.Path)))).Where(x => x.Name is not null)
                .Select(x => (x.File, Name: x.Name!)).ToList();
            if (parsed.Count == 0) continue;
            var files = new List<CatalogFile>();
            var packs = new Dictionary<string, string>();
            var baseName = slug;
            if (kind == Kind.World)
            {
                baseName = WorldBase(parsed[0].Name.Base);
                foreach (var x in parsed.Where(x => !x.Name.Base.EndsWith("-world"))) packs.TryAdd(x.Name.Version, x.File.Sha);
                parsed.RemoveAll(x => !x.Name.Base.EndsWith("-world"));
            }
            foreach (var (file, name) in parsed)
                files.Add(new CatalogFile(System.IO.Path.GetFileName(file.Path), Raw(repo, file.Path), file.Size, name.Version, name.Game,
                    kind == Kind.ResourcePack && name.Base.StartsWith(slug + "-") ? name.Base[(slug.Length + 1)..] : null, null, file.Sha));
            foreach (var a in assets)
            {
                if (ParseName(a.Name) is not { } n) continue;
                var mine = kind == Kind.World ? WorldBase(n.Base) == baseName : n.Base == slug || files.Any(f => f.FileName == a.Name);
                if (!mine) continue;
                usedAssets.Add(a.Url);
                if (kind == Kind.World && !n.Base.EndsWith("-world")) continue;
                files.RemoveAll(f => f.FileName == a.Name); // the release copy has a stronger checksum
                files.Add(new CatalogFile(a.Name, a.Url, a.Size, n.Version, n.Game, null, a.Sha256, null));
            }
            var dir = folder.Key;
            var row = rows.GetValueOrDefault(dir);
            Add(dir, kind, row?.Name ?? Title(slug), row?.Description ?? "", row?.Game, baseName, files, packs, row?.Needs);
        }
        // Releases that don't belong to a folder: how most other repositories publish mods and maps.
        foreach (var g in assets.Where(a => !usedAssets.Contains(a.Url)).Select(a => (Asset: a, Name: ParseName(a.Name), Kind: GuessKind(a.Name)))
                     .Where(x => x.Name is not null && x.Kind is not null).GroupBy(x => (Base: x.Kind == Kind.World ? WorldBase(x.Name!.Base) : x.Name!.Base, Kind: x.Kind!.Value)))
            Add("releases/" + g.Key.Base, g.Key.Kind, Title(g.Key.Base), "", null, g.Key.Base,
                g.Select(x => new CatalogFile(x.Asset.Name, x.Asset.Url, x.Asset.Size, x.Name!.Version, x.Name.Game, null, x.Asset.Sha256, null)).ToList(), []);
        return result;

        void Add(string dir, Kind kind, string name, string description, string? game, string baseName, List<CatalogFile> files, Dictionary<string, string> packs, string? needs = null)
        {
            if (files.Count == 0) return;
            // Keep the newest version of each flavour (Minecraft version or variant).
            var newest = files.GroupBy(f => (f.GameVersion, f.Variant)).Select(g => g.OrderByDescending(f => Ver.TryParse(f.Version)).First())
                .OrderByDescending(f => Ver.TryParse(f.GameVersion)).ThenBy(f => f.Variant).ToList();
            var page = dir.StartsWith("releases/") ? $"https://github.com/{repo}/releases" : $"https://github.com/{repo}/tree/HEAD/{dir}#readme";
            var games = newest.Select(f => f.GameVersion).OfType<string>().Reverse().Distinct().ToList();
            var (list, note) = ParseNeeds(needs);
            result.Add(new Project(repo + "/" + dir, repo, kind, name, description, game ?? string.Join(", ", games), page, baseName, newest) { DatapackShas = packs, Needs = list, NeedsNote = note });
        }
    }

    static string Raw(string repo, string path) =>
        $"https://raw.githubusercontent.com/{repo}/HEAD/" + string.Join('/', path.Split('/').Select(Uri.EscapeDataString));

    static Kind KindOf(string folder) => folder switch { "mods" => Kind.Mod, "worlds" or "maps" => Kind.World, _ => Kind.ResourcePack };

    static Kind? GuessKind(string file)
    {
        var f = file.ToLowerInvariant();
        if (f.EndsWith(".jar")) return f.Contains("-sources") || f.Contains("-dev") || f.Contains("-javadoc") ? null : Kind.Mod;
        if (f.Contains("-world-") || f.Contains("-map-")) return Kind.World;
        return f.Contains("resource") || f.Contains("texture") ? Kind.ResourcePack : null;
    }

    public sealed record FileNameParts(string Base, string Version, string? Game);

    /// <summary>name-1.0.0+mc26.1.jar, name-variant-1.0.0.zip, name-world-1.0.0.zip</summary>
    public static FileNameParts? ParseName(string file)
    {
        var m = FileNamePattern().Match(file);
        return m.Success ? new FileNameParts(m.Groups["base"].Value, m.Groups["ver"].Value, m.Groups["mc"].Success ? m.Groups["mc"].Value : null) : null;
    }

    static string WorldBase(string name) => WorldSuffix().Replace(name, "");

    static string Title(string slug) => string.Join(' ', slug.Split('-', '_').Where(w => w.Length > 0).Select(w => char.ToUpperInvariant(w[0]) + w[1..]));

    /// <summary>"Fabric, Fabric API; a note" or "Nothing else".</summary>
    static (List<string>? Needs, string? Note) ParseNeeds(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return (null, null);
        var parts = text.Split(';', 2, StringSplitOptions.TrimEntries);
        var needs = parts[0].StartsWith("Nothing", StringComparison.OrdinalIgnoreCase) || parts[0].Equals("None", StringComparison.OrdinalIgnoreCase) ? []
            : parts[0].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        return (needs, parts.Length > 1 && parts[1] is not "" ? parts[1] : null);
    }

    sealed record Row(string Name, string Description, string? Game, string? Needs);

    /// <summary>Reads names and descriptions from a table in the README whose rows link to the project folders.</summary>
    static Dictionary<string, Row> ReadmeRows(string readme)
    {
        var rows = new Dictionary<string, Row>();
        string[]? head = null;
        foreach (var line in readme.Split('\n').Select(l => l.Trim()))
        {
            if (!line.StartsWith('|')) { head = null; continue; }
            var cells = line.Trim('|').Split('|').Select(c => c.Trim()).ToArray();
            if (head is null) { head = cells.Select(c => c.ToLowerInvariant()).ToArray(); continue; }
            var link = FolderLink().Match(line);
            if (!link.Success) continue;
            string? Cell(string name) => Array.IndexOf(head, name) is >= 0 and var i && i < cells.Length ? Plain(cells[i]) : null;
            if (Cell("name") is { } n) rows[link.Groups[1].Value.Trim('/')] = new Row(n, Cell("description") ?? "", Cell("minecraft"), Cell("needs"));
        }
        return rows;
    }

    static string Plain(string md) => Regex.Replace(md, @"\[([^\]]*)\]\([^)]*\)", "$1").Replace("**", "").Replace("`", "");

    async Task<JsonDocument?> GetJson(string url, CancellationToken ct)
    {
        using var res = await Send(url, ct);
        if (res.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Conflict) return null;
        if (res.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
        {
            var reset = res.Headers.TryGetValues("x-ratelimit-reset", out var v) && long.TryParse(v.First(), out var s) ? DateTimeOffset.FromUnixTimeSeconds(s) : (DateTimeOffset?)null;
            throw new RateLimited(reset);
        }
        if (!res.IsSuccessStatusCode) throw new UserError($"GitHub answered with an error ({(int)res.StatusCode}). Try again in a few minutes.");
        return await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
    }

    async Task<string?> GetText(string url, CancellationToken ct)
    {
        using var res = await Send(url, ct);
        return res.IsSuccessStatusCode ? await res.Content.ReadAsStringAsync(ct) : null;
    }

    async Task<HttpResponseMessage> Send(string url, CancellationToken ct)
    {
        try { return await http.GetPatientlyAsync(url, HttpCompletionOption.ResponseContentRead, ct); }
        catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new UserError("Couldn't reach GitHub. Check your internet connection.", e);
        }
    }

    static string? Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    [GeneratedRegex(@"^[A-Za-z0-9](?:[A-Za-z0-9\-]{0,38})$")] private static partial Regex UserName();
    [GeneratedRegex(@"^(?<dir>(?:[^/]+/)*?(?<type>mods|texture-packs|resource-packs|resourcepacks|worlds|maps)/(?<name>[^/]+))/release/[^/]+\.(?:jar|zip)$")] private static partial Regex ReleasePath();
    [GeneratedRegex(@"^(?<base>.+?)-v?(?<ver>\d+(?:\.\d+)+)(?:\+mc(?<mc>\d+(?:\.\d+)*))?\.(?:jar|zip)$")] private static partial Regex FileNamePattern();
    [GeneratedRegex(@"-(?:world|map|datapack|teleport)$")] private static partial Regex WorldSuffix();
    [GeneratedRegex(@"\]\(((?!https?:)[^)#]+)\)")] private static partial Regex FolderLink();
}
