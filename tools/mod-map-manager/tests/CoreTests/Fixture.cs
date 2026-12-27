using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ModMapManager.Core;

namespace CoreTests;

public sealed class FakeWeb : HttpMessageHandler
{
    public readonly Dictionary<string, (HttpStatusCode Code, byte[] Body)> Pages = new(StringComparer.OrdinalIgnoreCase);
    public readonly List<string> Asked = [];
    public Action<string>? OnRequest;
    public void Text(string url, string body, HttpStatusCode code = HttpStatusCode.OK) => Pages[url] = (code, Encoding.UTF8.GetBytes(body));
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
    {
        var url = r.RequestUri!.AbsoluteUri;
        Asked.Add(url);
        OnRequest?.Invoke(url);
        return Task.FromResult(Pages.TryGetValue(url, out var p)
            ? new HttpResponseMessage(p.Code) { Content = new ByteArrayContent(p.Body) }
            : new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("") });
    }
}

public sealed class FakeWatcher : IGameWatcher
{
    public bool Game, Launcher;
    public bool GameRunning(GameFolder folder) => Game;
    public bool LauncherRunning() => Launcher;
}

/// <summary>A pretend PC: a .minecraft folder, a backup folder and a fake internet with one GitHub user.</summary>
public sealed class Pc : IDisposable
{
    public readonly string Root = Directory.CreateTempSubdirectory("mmm-test").FullName;
    public readonly FakeWeb Web = new();
    public readonly FakeWatcher Watcher = new();
    public readonly HttpClient Http;
    public readonly BackupStore Backups;
    public readonly Manager Manager;
    public readonly GameFolder Game;
    public string AppData => Path.Combine(Root, "AppData");
    public const string Repo = "someone/minecraft-stuff";

    public Pc()
    {
        Http = new HttpClient(Web);
        ModMapManager.Core.Web.Waits = [TimeSpan.Zero, TimeSpan.Zero];
        Backups = new BackupStore(Path.Combine(Root, "backups"));
        Manager = new Manager(Http, Backups, Watcher);
        var mc = Path.Combine(AppData, ".minecraft");
        Directory.CreateDirectory(mc);
        File.WriteAllText(Path.Combine(mc, "launcher_profiles.json"), """{"profiles":{"abc":{"name":"Mine","lastVersionId":"26.4.1","type":"custom","icon":"Bookshelf","keep":[1,2]}},"settings":{"x":true},"version":3}""");
        File.WriteAllText(Path.Combine(mc, "options.txt"), "version:4500\nfov:0.5\nresourcePacks:[\"vanilla\",\"file/Other.zip\"]\nlang:en_us\n");
        Game = new GameFolderFinder(AppData, Root).Find().Single();
        SetUpFabricServer();
    }

    public void Dispose() => Directory.Delete(Root, true);

    void SetUpFabricServer()
    {
        foreach (var g in new[] { "26.1", "26.3" })
        {
            Web.Text($"https://meta.fabricmc.net/v2/versions/loader/{g}", """[{"loader":{"version":"0.21.0-beta.1","stable":false}},{"loader":{"version":"0.20.1","stable":true}},{"loader":{"version":"0.19.5","stable":true}}]""");
            Web.Text($"https://meta.fabricmc.net/v2/versions/loader/{g}/0.20.1/profile/json", $$"""{"id":"fabric-loader-0.20.1-{{g}}","inheritsFrom":"{{g}}"}""");
        }
        const string maven = "https://maven.fabricmc.net/net/fabricmc/fabric-api/fabric-api";
        Web.Text(maven + "/maven-metadata.xml", "<metadata><versioning><versions><version>0.150.0+26.1</version><version>0.169.4+26.3</version><version>0.170.0+26.3</version><version>0.170.1+26.4.1</version></versions></versioning></metadata>");
        foreach (var (v, rule) in new[] { ("0.150.0+26.1", ">=26.1 <26.2"), ("0.170.0+26.3", ">=26.3- <26.4-") })
        {
            var jar = ModJar("fabric-api", v, rule, provides: ["fabric-events-v0"]);
            var url = $"{maven}/{Uri.EscapeDataString(v)}/{Uri.EscapeDataString($"fabric-api-{v}.jar")}";
            Web.Pages[url] = (HttpStatusCode.OK, jar);
            Web.Text(url + ".sha256", Convert.ToHexStringLower(SHA256.HashData(jar)));
        }
    }

    // ---- Building files ----

    public static byte[] Zip(params (string Name, byte[] Data)[] files)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
            foreach (var (name, data) in files)
            {
                using var s = zip.CreateEntry(name).Open();
                s.Write(data);
            }
        return ms.ToArray();
    }

    public static byte[] ModJar(string id, string version, string minecraft, string? needs = null, string[]? provides = null, string? loader = null, Dictionary<string, object>? depends = null, Dictionary<string, object>? breaks = null)
    {
        var deps = new Dictionary<string, object> { ["minecraft"] = minecraft };
        if (needs is not null) deps[needs] = "*";
        if (loader is not null) deps["fabricloader"] = loader;
        foreach (var (k, v) in depends ?? []) deps[k] = v;
        return Zip(("fabric.mod.json", JsonSerializer.SerializeToUtf8Bytes(new { schemaVersion = 1, id, version, name = id, depends = deps, breaks = breaks ?? [], provides = provides ?? [] })));
    }

    public static byte[] PackZip(string text = "x") => Zip(("pack.mcmeta", Encoding.UTF8.GetBytes("{\"pack\":{\"description\":\"" + text + "\"}}")));

    public static byte[] LevelDat(string name, string version = "26.1", long played = 1_700_000_000_000)
    {
        using var raw = new MemoryStream();
        void Str(string s) { var b = Encoding.UTF8.GetBytes(s); raw.Write([(byte)(b.Length >> 8), (byte)b.Length]); raw.Write(b); }
        void Tag(byte t, string n) { raw.WriteByte(t); Str(n); }
        Tag(10, "");
        Tag(10, "Data");
        Tag(8, "LevelName"); Str(name);
        Tag(4, "LastPlayed"); var l = new byte[8]; BinaryPrimitives.WriteInt64BigEndian(l, played); raw.Write(l);
        Tag(12, "Skipped"); raw.Write([0, 0, 0, 1]); raw.Write(new byte[8]);
        Tag(9, "List"); raw.WriteByte(8); raw.Write([0, 0, 0, 2]); Str("a"); Str("b");
        Tag(10, "Version"); Tag(8, "Name"); Str(version); raw.WriteByte(0);
        raw.Write([0, 0]);
        using var gz = new MemoryStream();
        using (var g = new GZipStream(gz, CompressionMode.Compress, true)) g.Write(raw.ToArray());
        return gz.ToArray();
    }

    public static byte[] WorldZip(string name, string marker, (string, byte[])[]? more = null) =>
        Zip([(name + "/level.dat", LevelDat(name)), (name + "/region/r.0.0.mca", Encoding.UTF8.GetBytes(marker)), .. more ?? []]);

    /// <summary>Publishes a file in the pretend repository and describes it the way the catalog would.</summary>
    public CatalogFile Publish(string name, byte[] data, string version, string? game = null, string? variant = null)
    {
        var url = "https://files.test/" + Uri.EscapeDataString(name);
        Web.Pages[url] = (HttpStatusCode.OK, data);
        return new CatalogFile(name, url, data.Length, version, game, variant, Convert.ToHexStringLower(SHA256.HashData(data)), null);
    }

    public Project Mod(string version = "1.0.0", string slug = "forever-flying") => new($"{Repo}/mods/{slug}", Repo, Kind.Mod, "Forever Flying", "Fly", "26.1, 26.3", "https://x", slug,
        new[] { "26.3", "26.1" }.Select(g => Publish($"{slug}-{version}+mc{g}.jar", ModJar(slug.Replace("-", ""), version, g == "26.3" ? ">=26.3 <26.4" : ">=26.1 <26.2", "fabric-api", loader: ">=0.19.5"), version, g)).ToList());

    public Project Pack(string version = "1.0.0") => new($"{Repo}/texture-packs/low-fire", Repo, Kind.ResourcePack, "Low Fire", "", "26.1+", "https://x", "low-fire",
        new[] { "blue-low", "green-low" }.Select(v => Publish($"low-fire-{v}-{version}.zip", PackZip(v + version), version, null, v)).ToList());

    public Project World(string version = "1.0.0") => new($"{Repo}/worlds/maze", Repo, Kind.World, "Maze Tower", "", "26.1", "https://x", "maze",
        [Publish($"maze-world-{version}.zip", WorldZip("Maze Tower", "v" + version), version)]);

    public static Catalog Cat(params Project[] p) => new(p, null, DateTimeOffset.Now);
    public List<InstalledItem> Scan(Catalog? c = null) => Scanner.Scan(Game, c);
    public Task<string> Install(Project p, Catalog c, string game = "26.3", string? variant = null) =>
        Manager.InstallAsync(Game, p, Manager.FileFor(p, game, variant)!, game, c, null, default);

    /// <summary>Every file in the game folder with its content: for checking that nothing changed.</summary>
    public string Snapshot() => string.Join("\n", Directory.GetFiles(Game.Path, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
        .Select(f => Path.GetRelativePath(Game.Path, f) + " " + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)))));

    public string Put(string rel, byte[] data)
    {
        var p = Path.Combine(Game.Path, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, data);
        return p;
    }
}
