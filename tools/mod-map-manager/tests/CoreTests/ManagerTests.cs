using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using ModMapManager.Core;

namespace CoreTests;

public class ManagerTests
{
    static string[] Files(string dir) => Directory.Exists(dir) ? Directory.GetFileSystemEntries(dir).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal).ToArray() : [];

    [Fact]
    public async Task Installing_a_mod_sets_up_everything_it_needs()
    {
        using var pc = new Pc();
        var mod = pc.Mod(); var cat = Pc.Cat(mod);
        var said = await pc.Install(mod, cat);
        Assert.Equal(["fabric-api-0.170.0+26.3.jar", "forever-flying-1.0.0+mc26.3.jar"], Files(pc.Game.Mods));
        Assert.True(File.Exists(Path.Combine(pc.Game.Path, "versions/fabric-loader-0.20.1-26.3/fabric-loader-0.20.1-26.3.json"))); // stable, not the beta
        var profiles = JsonNode.Parse(File.ReadAllText(Path.Combine(pc.Game.Path, "launcher_profiles.json")))!;
        Assert.Equal("fabric-loader-0.20.1-26.3", (string)profiles["profiles"]!["fabric-loader-26.3"]!["lastVersionId"]!);
        Assert.Equal("Mine", (string)profiles["profiles"]!["abc"]!["name"]!); // the launcher's own things survive
        Assert.Equal(2, (int)profiles["profiles"]!["abc"]!["keep"]![1]!);
        Assert.True((bool)profiles["settings"]!["x"]!);
        Assert.Contains("Fabric API", said);
        Assert.Contains("Fabric 26.3", said);
        Assert.Equal(Status.UpToDate, Manager.StatusOf(mod, pc.Scan(cat), "26.3"));
        Assert.Empty(ProblemChecker.Check(pc.Manager, pc.Game, pc.Scan(cat), "26.3", cat));
        Assert.False(Directory.Exists(Path.Combine(pc.Game.Path, ".mod-map-manager")));
    }

    [Fact]
    public async Task Updating_a_mod_replaces_it_and_can_be_undone()
    {
        using var pc = new Pc();
        var v1 = pc.Mod(); await pc.Install(v1, Pc.Cat(v1));
        var v2 = pc.Mod("1.1.0"); var cat = Pc.Cat(v2);
        Assert.Equal(Status.UpdateAvailable, Manager.StatusOf(v2, pc.Scan(cat), "26.3"));
        var before = pc.Snapshot();
        await pc.Install(v2, cat);
        Assert.Equal(["fabric-api-0.170.0+26.3.jar", "forever-flying-1.1.0+mc26.3.jar"], Files(pc.Game.Mods));
        await pc.Manager.RestoreAsync(pc.Backups.List().First(), null, default);
        Assert.Equal(before, pc.Snapshot());
    }

    [Fact]
    public async Task Undoing_an_old_update_never_leaves_two_versions()
    {
        using var pc = new Pc();
        foreach (var v in new[] { "1.0.0", "1.1.0", "1.2.0" }) { var m = pc.Mod(v); await pc.Install(m, Pc.Cat(m)); }
        var second = pc.Backups.List().Single(b => b.Title.Contains("Updated") && b.Title.Contains("1.1.0"));
        await pc.Manager.RestoreAsync(second, null, default);
        Assert.Equal(["fabric-api-0.170.0+26.3.jar", "forever-flying-1.0.0+mc26.3.jar"], Files(pc.Game.Mods));
    }

    [Fact]
    public async Task Switching_Minecraft_version_swaps_the_mod_and_Fabric_API()
    {
        using var pc = new Pc();
        var mod = pc.Mod(); var cat = Pc.Cat(mod);
        await pc.Install(mod, cat, "26.1");
        Assert.Equal(Status.OtherVersion, Manager.StatusOf(mod, pc.Scan(cat), "26.3"));
        Assert.Equal("26.1", Manager.DefaultGameVersion(pc.Game, cat, pc.Scan(cat)));
        var problems = ProblemChecker.Check(pc.Manager, pc.Game, pc.Scan(cat), "26.3", cat);
        Assert.Equal(2, problems.Count);
        foreach (var p in problems) await p.Fix!(null, default);
        Assert.Equal(["fabric-api-0.170.0+26.3.jar", "forever-flying-1.0.0+mc26.3.jar"], Files(pc.Game.Mods));
        Assert.Empty(ProblemChecker.Check(pc.Manager, pc.Game, pc.Scan(cat), "26.3", cat));
    }

    [Fact]
    public async Task One_file_for_any_26x_works_on_every_version()
    {
        using var pc = new Pc();
        var old = pc.Mod(); await pc.Install(old, Pc.Cat(old), "26.1");
        var any = pc.Mod("1.1.0") with { GameText = "Any 26.x", Files = [pc.Publish("forever-flying-1.1.0.jar", Pc.ModJar("foreverflying", "1.1.0", ">=26.1 <27-", "fabric-api", loader: ">=0.19.5"), "1.1.0")] };
        var cat = Pc.Cat(any) with { Games = ["26.4.1", "26.3", "26.1", "1.21.11"] };
        Assert.Equal(["26.4.1", "26.3", "26.1"], Manager.GameVersions(pc.Game, cat));
        Assert.Equal("26.1", Manager.DefaultGameVersion(pc.Game, cat, pc.Scan(cat))); // what's already set up
        Assert.Equal(Status.UpdateAvailable, Manager.StatusOf(any, pc.Scan(cat), "26.1"));
        Assert.Equal(Status.UpdateAvailable, Manager.StatusOf(any, pc.Scan(cat), "26.3"));
        Assert.Equal(Status.Unsupported, Manager.StatusOf(any, [], "1.21.11"));
        await pc.Install(any, cat, "26.3");
        Assert.Equal(["fabric-api-0.170.0+26.3.jar", "forever-flying-1.1.0.jar"], Files(pc.Game.Mods));
        Assert.Equal(Status.UpToDate, Manager.StatusOf(any, pc.Scan(cat), "26.3"));
        Assert.Empty(ProblemChecker.Check(pc.Manager, pc.Game, pc.Scan(cat), "26.3", cat));
        using var fresh = new Pc();
        Assert.Equal("26.4.1", Manager.DefaultGameVersion(fresh.Game, cat, []));
    }

    [Fact]
    public async Task A_mod_that_was_turned_off_stays_off_when_updated()
    {
        using var pc = new Pc();
        var v1 = pc.Mod(); await pc.Install(v1, Pc.Cat(v1));
        await pc.Manager.SetEnabledAsync(pc.Game, pc.Scan(Pc.Cat(v1)).Single(i => i.ProjectId == v1.Id), false);
        var v2 = pc.Mod("1.1.0"); await pc.Install(v2, Pc.Cat(v2));
        Assert.Contains("forever-flying-1.1.0+mc26.3.jar.disabled", Files(pc.Game.Mods));
        Assert.Equal(2, Files(pc.Game.Mods).Length);
        var item = pc.Scan(Pc.Cat(v2)).Single(i => i.ProjectId == v2.Id);
        Assert.False(item.Enabled);
        await pc.Manager.SetEnabledAsync(pc.Game, item, true);
        Assert.Contains("forever-flying-1.1.0+mc26.3.jar", Files(pc.Game.Mods));
    }

    [Fact]
    public async Task A_resource_pack_is_turned_on_and_keeps_its_place_when_updated()
    {
        using var pc = new Pc();
        var v1 = pc.Pack(); await pc.Install(v1, Pc.Cat(v1), variant: "blue-low");
        Assert.Equal(["vanilla", "file/Other.zip", "file/low-fire-blue-low-1.0.0.zip"], PackOptions.Read(pc.Game));
        File.WriteAllText(pc.Game.Options, File.ReadAllText(pc.Game.Options).Replace("[\"vanilla\",\"file/Other.zip\",\"file/low-fire-blue-low-1.0.0.zip\"]", "[\"vanilla\",\"file/low-fire-blue-low-1.0.0.zip\",\"file/Other.zip\"]"));
        var v2 = pc.Pack("1.1.0"); await pc.Install(v2, Pc.Cat(v2), variant: "green-low");
        Assert.Equal(["vanilla", "file/low-fire-green-low-1.1.0.zip", "file/Other.zip"], PackOptions.Read(pc.Game));
        Assert.Equal(["low-fire-green-low-1.1.0.zip"], Files(pc.Game.ResourcePacks));
        Assert.Contains("fov:0.5", File.ReadAllText(pc.Game.Options));
        await pc.Manager.RestoreAsync(pc.Backups.List().First(), null, default);
        Assert.Contains("file/low-fire-blue-low-1.0.0.zip", PackOptions.Read(pc.Game));
        Assert.DoesNotContain("file/low-fire-green-low-1.1.0.zip", PackOptions.Read(pc.Game));
        Assert.Equal(["low-fire-blue-low-1.0.0.zip"], Files(pc.Game.ResourcePacks));
    }

    [Fact]
    public async Task Updating_a_world_never_touches_the_one_you_play()
    {
        using var pc = new Pc();
        var v1 = pc.World(); await pc.Install(v1, Pc.Cat(v1));
        var mine = Path.Combine(pc.Game.Saves, "Maze Tower");
        File.WriteAllText(Path.Combine(mine, "my-progress"), "precious");
        var before = Directory.GetFiles(mine, "*", SearchOption.AllDirectories).ToDictionary(f => f, File.ReadAllBytes);
        var v2 = pc.World("1.1.0"); var cat = Pc.Cat(v2);
        Assert.Equal(Status.UpdateAvailable, Manager.StatusOf(v2, pc.Scan(cat), "26.3"));
        await pc.Install(v2, cat);
        Assert.Equal(["Maze Tower", "Maze Tower 1.1.0"], Files(pc.Game.Saves));
        Assert.Equal(before.Keys.Order(), Directory.GetFiles(mine, "*", SearchOption.AllDirectories).Order());
        foreach (var (f, data) in before) Assert.Equal(data, File.ReadAllBytes(f));
        Assert.Equal(Status.UpToDate, Manager.StatusOf(v2, pc.Scan(cat), "26.3"));
        Assert.Equal(["1.0.0", "1.1.0"], pc.Scan(cat).Select(w => w.Version).Order());
    }

    [Fact]
    public async Task Removing_and_bringing_back_a_world_keeps_every_file()
    {
        using var pc = new Pc();
        var w = pc.World(); await pc.Install(w, Pc.Cat(w));
        pc.Put("saves/Maze Tower/my-progress", "precious"u8.ToArray());
        var before = pc.Snapshot();
        var entry = await pc.Manager.RemoveAsync(pc.Game, [pc.Scan().Single(i => i.Kind == Kind.World)]);
        Assert.Empty(Files(pc.Game.Saves));
        await pc.Manager.RestoreAsync(entry, null, default);
        Assert.Equal(before, pc.Snapshot());
    }

    [Fact]
    public async Task A_removed_world_comes_back_next_to_a_newer_one_of_the_same_name()
    {
        using var pc = new Pc();
        var w = pc.World(); await pc.Install(w, Pc.Cat(w));
        var entry = await pc.Manager.RemoveAsync(pc.Game, [pc.Scan().Single(i => i.Kind == Kind.World)]);
        await pc.Install(w, Pc.Cat(w));
        await pc.Manager.RestoreAsync(entry, null, default);
        Assert.Equal(["Maze Tower", "Maze Tower (restored)"], Files(pc.Game.Saves));
    }

    [Fact]
    public async Task A_world_copy_restores_next_to_the_original()
    {
        using var pc = new Pc();
        var w = pc.World(); await pc.Install(w, Pc.Cat(w));
        pc.Put("saves/Maze Tower/my-progress", "monday"u8.ToArray());
        var copy = await pc.Manager.BackUpWorldAsync(pc.Game, pc.Scan().Single(i => i.Kind == Kind.World), null, default);
        pc.Put("saves/Maze Tower/my-progress", "tuesday"u8.ToArray());
        await pc.Manager.RestoreAsync(copy, null, default);
        Assert.Equal("tuesday", File.ReadAllText(Path.Combine(pc.Game.Saves, "Maze Tower/my-progress")));
        Assert.Equal("monday", File.ReadAllText(Path.Combine(pc.Game.Saves, "Maze Tower (restored)/my-progress")));
        Assert.Contains(pc.Backups.List(), b => b.Id == copy.Id); // the copy itself is still there
    }

    [Fact]
    public async Task Undoing_the_install_of_a_world_you_played_keeps_your_progress()
    {
        using var pc = new Pc();
        var w = pc.World(); await pc.Install(w, Pc.Cat(w));
        pc.Put("saves/Maze Tower/my-progress", "precious"u8.ToArray());
        await pc.Manager.RestoreAsync(pc.Backups.List().Single(), null, default);
        Assert.Empty(Files(pc.Game.Saves));
        await pc.Manager.RestoreAsync(pc.Backups.List().Single(), null, default);
        Assert.Equal("precious", File.ReadAllText(Path.Combine(pc.Game.Saves, "Maze Tower/my-progress")));
    }

    [Fact]
    public async Task A_corrupted_download_changes_nothing()
    {
        using var pc = new Pc();
        var v1 = pc.Mod(); await pc.Install(v1, Pc.Cat(v1));
        var v2 = pc.Mod("1.1.0");
        var file = Manager.FileFor(v2, "26.3")!;
        pc.Web.Pages[file.Url] = (HttpStatusCode.OK, Pc.ModJar("evil", "1.1.0", "*"));
        var before = pc.Snapshot(); var backups = pc.Backups.List().Count;
        var e = await Assert.ThrowsAsync<UserError>(() => pc.Install(v2, Pc.Cat(v2)));
        Assert.Contains("intact", e.Message);
        Assert.Equal(before, pc.Snapshot());
        Assert.Equal(backups, pc.Backups.List().Count);
    }

    [Fact]
    public async Task A_zip_that_escapes_its_folder_is_refused()
    {
        using var pc = new Pc();
        var bad = pc.Publish("maze-world-1.0.0.zip", Pc.WorldZip("Maze Tower", "x", [("../../../evil.txt", "x"u8.ToArray())]), "1.0.0");
        var w = pc.World() with { Files = [bad] };
        var before = pc.Snapshot();
        await Assert.ThrowsAsync<UserError>(() => pc.Install(w, Pc.Cat(w)));
        Assert.Equal(before, pc.Snapshot());
        Assert.False(File.Exists(Path.Combine(pc.Game.Path, "evil.txt")) || File.Exists(Path.Combine(pc.Root, "evil.txt")));
    }

    [Fact]
    public async Task Nothing_is_changed_while_Minecraft_runs()
    {
        using var pc = new Pc();
        var m = pc.Mod(); var cat = Pc.Cat(m); await pc.Install(m, cat);
        var item = pc.Scan(cat).First(i => i.ProjectId == m.Id);
        var before = pc.Snapshot();
        pc.Watcher.Game = true;
        await Assert.ThrowsAsync<UserError>(() => pc.Install(m, cat));
        await Assert.ThrowsAsync<UserError>(() => pc.Manager.RemoveAsync(pc.Game, [item]));
        await Assert.ThrowsAsync<UserError>(() => pc.Manager.SetEnabledAsync(pc.Game, item, false));
        await Assert.ThrowsAsync<UserError>(() => pc.Manager.RestoreAsync(pc.Backups.List()[0], null, default));
        Assert.Equal(before, pc.Snapshot());
    }

    [Fact]
    public async Task Minecraft_started_during_the_download_is_noticed()
    {
        using var pc = new Pc();
        var p = pc.Pack(); var before = pc.Snapshot();
        pc.Web.OnRequest = u => { if (u.StartsWith("https://files.test")) pc.Watcher.Game = true; };
        await Assert.ThrowsAsync<UserError>(() => pc.Install(p, Pc.Cat(p), variant: "blue-low"));
        Assert.Equal(before, pc.Snapshot());
    }

    [Fact]
    public async Task The_open_launcher_stops_Fabric_setup_before_anything_changes()
    {
        using var pc = new Pc();
        pc.Watcher.Launcher = true;
        var m = pc.Mod(); var before = pc.Snapshot();
        var e = await Assert.ThrowsAsync<UserError>(() => pc.Install(m, Pc.Cat(m)));
        Assert.Contains("Launcher", e.Message);
        Assert.Equal(before, pc.Snapshot());
    }

    [Fact]
    public void A_failed_step_rolls_everything_back()
    {
        using var pc = new Pc();
        var a = pc.Put("mods/a.jar", [1]); var b = pc.Put("mods/b.jar", [2]); var fresh = pc.Put("tmp/new.jar", [3]);
        var before = pc.Snapshot();
        Assert.ThrowsAny<IOException>(() =>
        {
            using var c = new Change(pc.Backups, pc.Game, "test");
            c.Remove(a);
            c.Packs(["x.zip"], ["Other.zip"]);
            c.Add(fresh, Path.Combine(pc.Game.Mods, "new.jar"));
            c.Add(fresh, b); // taken
        });
        Assert.Equal(["vanilla", "file/Other.zip"], PackOptions.Read(pc.Game));
        Assert.Equal(before, pc.Snapshot());
        Assert.Empty(Directory.GetDirectories(pc.Backups.Root));
    }

    [Fact]
    public void An_interrupted_change_is_rolled_back_at_the_next_start()
    {
        using var pc = new Pc();
        var a = pc.Put("mods/a.jar", [1]); var fresh = pc.Put(".mod-map-manager/s/new.jar", [3]);
        var c = new Change(pc.Backups, pc.Game, "Updated Something");
        c.Remove(a);
        c.Add(fresh, Path.Combine(pc.Game.Mods, "new.jar"));
        c.Packs([], ["Other.zip"]);
        // The power goes out here: no Commit, no Dispose.
        Assert.Empty(pc.Backups.List());
        Assert.Equal(["Updated Something"], pc.Backups.Recover());
        Manager.CleanStaging(pc.Game);
        Assert.Equal(["a.jar"], Files(pc.Game.Mods));
        Assert.Equal(["vanilla", "file/Other.zip"], PackOptions.Read(pc.Game));
        Assert.Empty(Directory.GetDirectories(pc.Backups.Root));
    }

    [Fact]
    public void An_interrupted_move_to_another_drive_loses_nothing()
    {
        using var pc = new Pc();
        var world = Path.Combine(pc.Game.Saves, "W");
        pc.Put("saves/W/level.dat", [1]); pc.Put("saves/W/region/a", [2]);
        // Everything was copied to the backup, and deleting the original had begun.
        var e = pc.Backups.New("Removed W", pc.Game.Path);
        var stored = Path.Combine(pc.Backups.DirOf(e), "files", "0", "W");
        FileOps.Copy(world, stored);
        File.Delete(Path.Combine(world, "level.dat"));
        e.Removed.Add(new MovedFile(world, stored)); pc.Backups.Save(e);
        pc.Backups.Recover();
        Assert.Equal([1], File.ReadAllBytes(Path.Combine(world, "level.dat")));
        Assert.Equal([2], File.ReadAllBytes(Path.Combine(world, "region/a")));
    }

    [Fact]
    public async Task Problems_are_found_and_fixed()
    {
        using var pc = new Pc();
        pc.Put("mods/broken.jar", "not a zip"u8.ToArray());
        pc.Put("mods/dup-1.jar", Pc.ModJar("dup", "1.0", "*"));
        pc.Put("mods/dup-2.jar", Pc.ModJar("dup", "2.0", "*"));
        pc.Put("mods/old.jar", Pc.ModJar("old", "1.0", "~1.20"));
        pc.Put("mods/forge.jar", Pc.Zip(("META-INF/mods.toml", "modId=\"f\"\nversion=\"1\"\ndisplayName=\"Forgey\""u8.ToArray())));
        pc.Put("mods/needy.jar", Pc.ModJar("needy", "1.0", "*", "cloth-config"));
        pc.Put("mods/wants-api.jar", Pc.ModJar("wantsapi", "1.0", ">=26.3", "fabric-events-v0"));
        List<Problem> Check() => ProblemChecker.Check(pc.Manager, pc.Game, pc.Scan(), "26.3", null);
        Assert.Equal(7, Check().Count);
        foreach (var p in Check().Where(p => p.Fix is not null)) await p.Fix!(null, default);
        var left = Assert.Single(Check());
        Assert.Contains("cloth-config", left.Title);
        Assert.Equal(["dup-2.jar", "fabric-api-0.170.0+26.3.jar", "forge.jar.disabled", "needy.jar", "old.jar.disabled", "wants-api.jar"], Files(pc.Game.Mods));
    }

    [Fact]
    public async Task A_busy_server_is_asked_again()
    {
        using var pc = new Pc();
        var f = pc.Publish("a.zip", [1, 2, 3], "1.0.0");
        var good = pc.Web.Pages[f.Url];
        var target = Path.Combine(pc.Root, "a.zip");
        Task Get() => new Downloader(pc.Http).DownloadAsync(f.Url, target, f.Size, f.Sha256, null, "A", null, default);
        int Asked() => pc.Web.Asked.Count(u => u == f.Url);

        pc.Web.Text(f.Url, "busy", System.Net.HttpStatusCode.ServiceUnavailable);
        pc.Web.OnRequest = _ => { if (Asked() == 3) pc.Web.Pages[f.Url] = good; };
        await Get();
        Assert.Equal([1, 2, 3], File.ReadAllBytes(target));
        Assert.Equal(3, Asked());

        // Still busy after every try: it says so. A file that isn't there isn't asked for again.
        pc.Web.OnRequest = null;
        pc.Web.Asked.Clear();
        pc.Web.Text(f.Url, "busy", System.Net.HttpStatusCode.ServiceUnavailable);
        Assert.Contains("error 503", (await Assert.ThrowsAsync<UserError>(Get)).Message);
        Assert.Equal(3, Asked());
        pc.Web.Asked.Clear();
        pc.Web.Pages.Remove(f.Url);
        await Assert.ThrowsAsync<UserError>(Get);
        Assert.Equal(1, Asked());
    }

    [Fact]
    public async Task Versions_and_conflicts_between_mods_are_checked()
    {
        using var pc = new Pc();
        List<Problem> Check() => ProblemChecker.Check(pc.Manager, pc.Game, pc.Scan(), "26.3", null).Where(p => !p.Title.StartsWith("Fabric isn't ready")).ToList();
        static Dictionary<string, object> D(string id, object rule) => new() { [id] = rule };

        // A library that's too old, and one that's right.
        pc.Put("mods/lib.jar", Pc.ModJar("lib", "1.5.0", "*"));
        pc.Put("mods/fine.jar", Pc.ModJar("fine", "1", "*", depends: D("lib", new[] { ">=9", "1.5.x", "2.1.x" })));
        Assert.Empty(Check());
        pc.Put("mods/user.jar", Pc.ModJar("user", "1", "*", depends: D("lib", ">=2.0")));
        var p = Assert.Single(Check());
        Assert.Equal("lib 1.5.0 isn't the version another mod needs", p.Title);
        Assert.StartsWith("user needs version 2.0 or newer.", p.Detail);
        Assert.Null(p.Fix);
        pc.Put("mods/user.jar", Pc.ModJar("user", "1", "*", depends: D("lib", "something-odd")));
        Assert.Empty(Check()); // never on a guess

        // Mods that refuse each other: said once, and not when the version is another one or one of them is off.
        pc.Put("mods/user.jar", Pc.ModJar("user", "1", "*", breaks: D("lib", "<2.0")));
        pc.Put("mods/lib.jar", Pc.ModJar("lib", "1.5.0", "*", breaks: D("user", "*")));
        p = Assert.Single(Check());
        Assert.Contains("can't be used together", p.Title);
        Assert.Null(p.Fix);
        pc.Put("mods/lib.jar", Pc.ModJar("lib", "2.1.0", "*"));
        Assert.Empty(Check());
        pc.Put("mods/user.jar", Pc.ModJar("user", "1", "*", breaks: D("minecraft", ">=26.3")));
        Assert.Contains("doesn't work with Minecraft 26.3", Assert.Single(Check()).Title);
        File.Delete(Path.Combine(pc.Game.Mods, "user.jar"));

        // An old Fabric API is replaced by the newest one for this Minecraft.
        pc.Put("mods/fabric-api-0.169.4+26.3.jar", Pc.ModJar("fabric-api", "0.169.4+26.3", ">=26.3- <26.4-"));
        pc.Put("mods/user.jar", Pc.ModJar("user", "1", "*", depends: new() { ["fabric-api"] = ">=0.170.0", ["fabric-events-v0"] = "*" }));
        p = Assert.Single(Check());
        await p.Fix!(null, default);
        Assert.Empty(Check());
        Assert.Equal(["fabric-api-0.170.0+26.3.jar", "fine.jar", "lib.jar", "user.jar"], Files(pc.Game.Mods));
        pc.Put("mods/user.jar", Pc.ModJar("user", "1", "*", depends: D("fabric-api", ">=0.999")));
        var e = await Assert.ThrowsAsync<UserError>(() => Assert.Single(Check()).Fix!(null, default));
        Assert.Contains("already have the newest Fabric API", e.Message);
    }

    [Fact]
    public void An_existing_setup_for_a_newer_Minecraft_is_not_called_broken()
    {
        using var pc = new Pc();
        pc.Put("mods/a.jar", Pc.ModJar("a", "1", ">=26.4"));
        pc.Put("mods/b.jar", Pc.ModJar("b", "1", "26.4.x"));
        pc.Put("versions/fabric-loader-0.20.1-26.4.1/fabric-loader-0.20.1-26.4.1.json", "{}"u8.ToArray());
        var cat = Pc.Cat(pc.Mod());
        Assert.Equal("26.4.1", Manager.DefaultGameVersion(pc.Game, cat, pc.Scan(cat)));
        Assert.Equal(Status.Unsupported, Manager.StatusOf(cat.Projects[0], [], "26.4.1"));
    }

    [Fact]
    public async Task The_app_replaces_its_own_file_and_keeps_working_if_that_fails()
    {
        using var pc = new Pc();
        var exe = pc.Put("app.exe", "old"u8.ToArray());
        var f = pc.Publish("app-2.exe", "new"u8.ToArray(), "2.0.0");
        await SelfUpdate.ApplyAsync(pc.Http, new AppRelease("2.0.0", f.Url, f.Size, f.Sha256), exe, null, default);
        Assert.Equal("new", File.ReadAllText(exe));
        SelfUpdate.CleanUp(exe);
        Assert.False(File.Exists(exe + ".old"));
        await Assert.ThrowsAsync<UserError>(() => SelfUpdate.ApplyAsync(pc.Http, new AppRelease("3.0.0", f.Url, f.Size, new string('0', 64)), exe, null, default));
        Assert.Equal("new", File.ReadAllText(exe));
        Assert.True(SelfUpdate.IsNewer(new AppRelease("1.10.0", "", 0, null), "1.9.0"));
        Assert.False(SelfUpdate.IsNewer(new AppRelease("1.0.0", "", 0, null), "1.0.0"));
    }
}
