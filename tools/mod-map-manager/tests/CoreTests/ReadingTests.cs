using System.Net;
using System.Text;
using ModMapManager.Core;

namespace CoreTests;

public class ReadingTests
{
    [Theory]
    [InlineData("26.3", ">=26.3 <26.4", true)]
    [InlineData("26.3.1", ">=26.3 <26.4", true)]
    [InlineData("26.4", ">=26.3 <26.4", false)]
    [InlineData("26.4.1", ">=26.4- <26.5-", true)]
    [InlineData("1.20.4", "~1.20", true)]
    [InlineData("1.21", "~1.20", false)]
    [InlineData("1.21.1", "1.21.x", true)]
    [InlineData("26.3", "*", true)]
    [InlineData("26.3", "26.3", true)]
    [InlineData("0.19.5", ">=0.20.0", false)]
    [InlineData("26.3", "something odd", null)]
    public void Version_rules(string version, string rule, bool? expected) => Assert.Equal(expected, Ver.Matches(version, [rule]));

    [Fact]
    public void Any_one_rule_is_enough_and_pre_releases_are_older()
    {
        Assert.True(Ver.Matches("26.3", ["26.1", "26.3"]));
        Assert.True(Ver.Compare("26.4", "26.4-rc-2") > 0);
        Assert.True(Ver.Compare("26.4-rc-10", "26.4-rc-2") > 0);
        Assert.True(Ver.Compare("1.10", "1.9.9") > 0);
    }

    const string Readme = """
        | Name | Type | Description | Minecraft | Loader | Folder |
        |---|---|---|---|---|---|
        | Low Fire | Resource pack | Less **fire** | 26.1+ | None | [`texture-packs/low-fire/`](texture-packs/low-fire/) |
        | LA & NYC World | World | Big | 26.1 | None | [`x`](worlds/world-downtown/) |
        """;

    static List<Project> Build() => GitHubCatalog.BuildProjects("me/mc",
    [
        ("mods/hyper-tnt/release/hyper-tnt-1.0.0+mc26.1.jar", "a1", 1), ("mods/hyper-tnt/release/hyper-tnt-1.0.0+mc26.3.jar", "a3", 1),
        ("mods/hyper-tnt/src/other.jar", "zz", 1),
        ("texture-packs/low-fire/release/low-fire-blue-low-1.2.0.zip", "b1", 1), ("texture-packs/low-fire/release/low-fire-blue-lowest-1.2.0.zip", "b2", 1),
        ("worlds/world-downtown/release/la-nyc-teleport-2.2.0.zip", "c1", 1),
        ("worlds/maze/release/maze-world-1.0.0.zip", "d1", 1), ("worlds/maze/release/maze-datapack-1.0.0.zip", "d2", 1),
    ],
    [
        new("la-nyc-world-v2.2.0", "la-nyc-world-2.2.0.zip", "https://r/la", 5, "5a"),
        new("maze-world-v1.0.0", "maze-world-1.0.0.zip", "https://r/maze", 5, "5b"), new("maze-world-v1.0.0", "maze-datapack-1.0.0.zip", "https://r/mazepack", 5, "5c"),
        new("mod-map-manager-v1.0.0", "ModMapManager-1.0.0.exe", "https://r/app", 5, "5d"),
        new("v3", "cool-mod-3.0.0.jar", "https://r/cool", 5, "5e"), new("v3", "cool-mod-3.0.0-sources.jar", "https://r/src", 5, "5f"),
    ], Readme);

    [Fact]
    public void Projects_come_from_folders_and_releases()
    {
        var all = Build();
        Assert.Equal(["Cool Mod", "Hyper Tnt", "LA & NYC World", "Low Fire", "Maze"], all.Select(p => p.Name).Order());
        var tnt = all.Single(p => p.Name == "Hyper Tnt");
        Assert.Equal(["26.3", "26.1"], tnt.Files.Select(f => f.GameVersion));
        Assert.Equal("https://raw.githubusercontent.com/me/mc/HEAD/mods/hyper-tnt/release/hyper-tnt-1.0.0%2Bmc26.3.jar", tnt.Files[0].Url);
        var fire = all.Single(p => p.Name == "Low Fire");
        Assert.Equal(["blue-low", "blue-lowest"], fire.Variants);
        Assert.Equal("Less fire", fire.Description);
        var la = all.Single(p => p.Name == "LA & NYC World");
        Assert.Equal(("https://r/la", "la-nyc", "5a"), (la.Files.Single().Url, la.BaseName, la.Files[0].Sha256));
        Assert.Equal("c1", la.DatapackShas["2.2.0"]);
        Assert.Equal("https://r/maze", all.Single(p => p.Name == "Maze").Files.Single().Url); // one file, not the datapack too
    }

    static void GitHub(Pc pc, string pushed = "t1")
    {
        pc.Web.Text("https://api.github.com/users/someone/repos?per_page=100&page=1", $$"""[{"name":"minecraft-stuff","full_name":"{{Pc.Repo}}","fork":false,"pushed_at":"{{pushed}}","description":null},{"name":"f","full_name":"someone/f","fork":true,"pushed_at":"x","description":null},{"name":"site","full_name":"someone/site","fork":false,"pushed_at":"x","description":""}]""");
        pc.Web.Text($"https://api.github.com/repos/{Pc.Repo}/git/trees/HEAD?recursive=1", """{"tree":[{"path":"mods/a-b/release/a-b-1.0.0+mc26.3.jar","type":"blob","sha":"s","size":9},{"path":"mods","type":"tree","sha":"t"}]}""");
        pc.Web.Text("https://api.github.com/repos/someone/site/git/trees/HEAD?recursive=1", """{"tree":[]}""");
        pc.Web.Text($"https://api.github.com/repos/{Pc.Repo}/releases?per_page=100", """[{"tag_name":"mod-map-manager-v1.2.0","draft":false,"prerelease":false,"assets":[{"name":"ModMapManager-1.2.0.exe","browser_download_url":"https://r/x","size":3,"digest":"sha256:ab"}]}]""");
    }

    [Fact]
    public async Task Fetching_uses_few_requests_and_remembers()
    {
        using var pc = new Pc();
        GitHub(pc);
        var gh = new GitHubCatalog(pc.Http, Path.Combine(pc.Root, "cache.json"));
        var c = await gh.FetchAsync("someone");
        Assert.Equal("A B", Assert.Single(c.Projects).Name);
        Assert.Equal("1.2.0", c.App!.Version);
        pc.Web.Asked.Clear();
        await gh.FetchAsync("Someone");
        Assert.Equal(2, pc.Web.Asked.Count(u => u.StartsWith("https://api.github.com"))); // unchanged repositories aren't read again
        pc.Web.Text("https://api.github.com/users/someone/repos?per_page=100&page=1", "{}", HttpStatusCode.Forbidden);
        var limited = await gh.FetchAsync("someone");
        Assert.Single(limited.Projects);
        Assert.Contains("limiting", limited.Warning);
        Assert.Null(gh.Cached("else"));
        Assert.Contains("no GitHub profile", (await Assert.ThrowsAsync<UserError>(() => gh.FetchAsync("nobody"))).Message);
        await Assert.ThrowsAsync<UserError>(() => gh.FetchAsync("bad/name"));
    }

    [Fact]
    public void Worlds_packs_and_mods_installed_by_hand_are_recognised()
    {
        using var pc = new Pc();
        var pack = Pc.PackZip("datapack");
        pc.Put("saves/Whatever/level.dat", Pc.LevelDat("My Maze", "26.3"));
        pc.Put("saves/Whatever/datapacks/maze-datapack.zip", pack);
        pc.Put("saves/City/level.dat", Pc.LevelDat("City"));
        pc.Put("saves/City/datapacks/la-nyc-teleport-2.1.1.zip", pack);
        pc.Put("saves/Own/level.dat", Pc.LevelDat("Own"));
        pc.Put("saves/Bad/level.dat", [1, 2, 3]);
        pc.Put("resourcepacks/low-fire-blue-low-1.1.0 (1).zip", Pc.PackZip());
        pc.Put("mods/renamed.jar", Pc.ModJar("hypertnt", "0.9.0", ">=26.3 <26.4"));
        var sha = Hash.Git(new MemoryStream(pack), pack.Length).Result;
        var projects = Build().Select(p => p.BaseName == "maze" ? p with { DatapackShas = new Dictionary<string, string> { ["1.0.0"] = sha } } : p).ToArray();
        var items = pc.Scan(Pc.Cat(projects));
        InstalledItem Get(string n) => items.Single(i => i.Name == n);
        Assert.Equal(("1.0.0", "26.3"), (Get("My Maze").Version, Get("My Maze").GameVersion));
        Assert.Equal("2.1.1", Get("City").Version);
        Assert.Null(Get("Own").ProjectId);
        Assert.Equal(2023, Get("Own").LastPlayed!.Value.Year);
        Assert.NotNull(Get("Bad").Error);
        Assert.Equal(("1.1.0", "blue-low"), (Get("Low Fire").Version, Get("Low Fire").Variant));
        Assert.Equal("0.9.0", Get("Hyper Tnt").Version);
    }

    [Fact]
    public void Every_launcher_is_found()
    {
        using var pc = new Pc();
        void F(string p, string s) { p = Path.Combine(pc.Root, p); Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllText(p, s); }
        F("curseforge/minecraft/Instances/A/minecraftinstance.json", """{"name":"Pack A","gameVersion":"26.1","baseModLoader":{"name":"fabric-0.20.1-26.1"}}""");
        F("curseforge/minecraft/Instances/Broken/minecraftinstance.json", "{");
        F("AppData/ModrinthApp/profiles/Fun/options.txt", "");
        F("AppData/PrismLauncher/instances/P/instance.cfg", "[General]\nname=Prism one\n");
        F("AppData/PrismLauncher/instances/P/mmc-pack.json", """{"components":[{"uid":"net.minecraft","version":"26.3"},{"uid":"net.neoforged","version":"1"}]}""");
        F("AppData/PrismLauncher/instances/P/minecraft/options.txt", "");
        F("Own/options.txt", "");
        F("AppData/.minecraft/launcher_profiles.json", $$"""{"profiles":{"x":{"name":"Separate","gameDir":{{System.Text.Json.JsonSerializer.Serialize(Path.Combine(pc.Root, "Own"))}},"lastVersionId":"fabric-loader-0.20.1-26.3"} } }""");
        var all = new GameFolderFinder(pc.AppData, pc.Root).Find([Path.Combine(pc.Root, "Own"), "/nowhere"]);
        Assert.Equal(["Minecraft Launcher", "Separate", "Pack A", "Fun", "Prism one"], all.Select(f => f.Name));
        Assert.Equal(("26.3", "neoforge"), (all[4].GameVersion, all[4].Loader));
        Assert.Equal(("26.1", "fabric"), (all[2].GameVersion, all[2].Loader));
        Assert.Equal("26.3", all[1].GameVersion);
        Assert.Equal(all[0].Path, all[1].LauncherRoot);
    }

    [Fact]
    public void The_last_start_is_read_from_the_log()
    {
        using var pc = new Pc();
        Assert.Null(LastStart.Read(pc.Game));
        LastStart? With(string log) { pc.Put("logs/latest.log", System.Text.Encoding.UTF8.GetBytes(log)); return LastStart.Read(pc.Game); }
        Assert.Equal(("Fabric", "26.4.1"), With("[03:12:14] [main/INFO] (FabricLoader/GameProvider) Loading Minecraft 26.4.1 with Fabric Loader 0.20.1\n[x] Setting user: A\n") is { } a ? (a.Loader, a.Game) : default);
        Assert.Null(With("[03:12:14] [Render thread/INFO]: Setting user: A\n")!.Loader);
        Assert.Null(With("[03:12:14] [main/INFO]: Starting\n")); // too early to tell
        Assert.Null(With("ModLauncher running\nSetting user: A\n"));
        Directory.CreateDirectory(pc.Game.Mods);
        var start = With("Setting user: A\n")!;
        Directory.SetLastWriteTimeUtc(pc.Game.Mods, start.When.UtcDateTime.AddMinutes(-1));
        Assert.False(start.BeforeModsChanged(pc.Game));
        Directory.SetLastWriteTimeUtc(pc.Game.Mods, start.When.UtcDateTime.AddMinutes(1));
        Assert.True(start.BeforeModsChanged(pc.Game));
    }

    [Fact]
    public void The_launchers_Fabric_entry_is_picked()
    {
        using var pc = new Pc();
        var file = Path.Combine(pc.Game.Path, "launcher_profiles.json");
        Assert.Null(Fabric.PickEntry(pc.Game, "26.3", false));
        File.WriteAllText(file, """{"profiles":{"a":{"name":"Old","lastVersionId":"fabric-loader-0.19.5-26.3","lastUsed":"2026-01-01T00:00:00.000Z"},"b":{"name":"New","lastVersionId":"fabric-loader-0.20.1-26.3","lastUsed":"2026-02-01T00:00:00.000Z"},"c":{"name":"Elsewhere","gameDir":"/elsewhere","lastVersionId":"fabric-loader-0.20.1-26.3","lastUsed":"2026-03-01T00:00:00.000Z"},"d":{"name":"Plain","lastVersionId":"26.3"},"e":{"name":"Other","lastVersionId":"fabric-loader-0.20.1-26.1"}},"keep":1}""");
        var before = File.ReadAllText(file);
        Assert.Equal("New", Fabric.PickEntry(pc.Game, "26.3", launcherOpen: true));
        Assert.Equal(before, File.ReadAllText(file)); // an open launcher would overwrite it
        Assert.Equal("Other", Fabric.PickEntry(pc.Game, "26.1", false));
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!;
        Assert.True(string.CompareOrdinal((string)json["profiles"]!["e"]!["lastUsed"]!, "2026-06") > 0);
        Assert.Equal("2026-02-01T00:00:00.000Z", (string)json["profiles"]!["b"]!["lastUsed"]!);
        Assert.Equal(1, (int)json["keep"]!);
    }

    [Fact]
    public void Bundled_libraries_and_odd_json_are_understood()
    {
        using var pc = new Pc();
        var inner = Pc.ModJar("inner-lib", "1", "*");
        var json = "{\"id\":\"outer\",\"version\":\"1\",\"description\":\"two\nlines\",\"jars\":[{\"file\":\"META-INF/jars/i.jar\"}],\"depends\":{\"minecraft\":[\"26.1\",\"26.3\"]}}";
        var item = Scanner.ReadMod(pc.Put("mods/o.jar", Pc.Zip(("fabric.mod.json", Encoding.UTF8.GetBytes(json)), ("META-INF/jars/i.jar", inner))));
        Assert.Null(item.Error);
        Assert.Contains("inner-lib", item.Provides.Select(p => p.Id));
        Assert.True(Manager.FitsGame(item, "26.3"));
        Assert.False(Manager.FitsGame(item, "26.2"));
    }
}
