namespace ModMapManager.Core;

public enum Status { NotInstalled, UpToDate, UpdateAvailable, OtherVersion, Unsupported }

/// <summary>Everything the app can do to a game folder. Each action finishes completely or leaves things as they were.</summary>
public sealed class Manager(HttpClient http, BackupStore backups, IGameWatcher watcher)
{
    readonly Downloader _downloads = new(http);
    readonly Fabric _fabric = new(http);
    public BackupStore Backups => backups;

    public const string FabricApiId = "fabric-api";
    static string Staging(GameFolder f) => Path.Combine(f.Path, ".mod-map-manager");

    // ---- What to install ----

    /// <summary>The file for this Minecraft version, or null when the mod doesn't have one.</summary>
    public static CatalogFile? FileFor(Project p, string game, string? variant = null) => p.Kind switch
    {
        Kind.Mod => p.Files.FirstOrDefault(f => f.GameVersion is { } g && Ver.SameLine(game, g)) ?? (p.Covers(game) ? p.Files.FirstOrDefault(f => f.GameVersion is null) : null),
        Kind.ResourcePack => p.Files.FirstOrDefault(f => f.Variant == variant) ?? p.Files[0],
        _ => p.Files[0],
    };

    public static Status StatusOf(Project p, IEnumerable<InstalledItem> installed, string game, string? variant = null)
    {
        var mine = installed.Where(i => i.ProjectId == p.Id && i.Error is null).ToList();
        if (FileFor(p, game, variant) is not { } file) return Status.Unsupported;
        if (mine.Count == 0) return Status.NotInstalled;
        if (p.Kind == Kind.World) return mine.Any(i => i.Version == file.Version) ? Status.UpToDate : Status.UpdateAvailable;
        var same = mine.Where(i => p.Kind == Kind.Mod ? i.GameVersion is null || file.GameVersion is null || i.GameVersion == file.GameVersion : i.Variant == file.Variant).ToList();
        if (same.Count == 0) return Status.OtherVersion;
        return same.Any(i => Ver.Compare(i.Version, file.Version) >= 0) ? Status.UpToDate : Status.UpdateAvailable;
    }

    /// <summary>The Minecraft versions worth offering: those your mods are made for, plus the Fabric versions already installed.</summary>
    public static List<string> GameVersions(GameFolder folder, Catalog? catalog)
    {
        if (folder.GameVersion is not null) return [folder.GameVersion];
        return ModGameVersions(catalog).Concat(folder.LauncherRoot is { } r ? Fabric.InstalledVersions(r).Select(i => i.Game) : [])
            .Distinct().OrderByDescending(Ver.TryParse).ToList();
    }

    static IEnumerable<string> ModGameVersions(Catalog? c) => c is null ? [] : c.Projects.Where(p => p.Kind == Kind.Mod).SelectMany(p => p.Files.SelectMany(f =>
        f.GameVersion is { } g ? [g]
        : p.GameText.Contains(".x") ? c.Games.Where(p.Covers)
        : c.Games.Take(1))); // no hint at all: the newest is the best guess, and installing checks the file itself


    /// <summary>Picks the version that suits the mods already there best, so an existing setup isn't called broken.</summary>
    public static string? DefaultGameVersion(GameFolder folder, Catalog? catalog, IEnumerable<InstalledItem> installed)
    {
        var options = GameVersions(folder, catalog);
        var mods = installed.Where(i => i is { Kind: Kind.Mod, Enabled: true, Loader: "fabric" }).ToList();
        var ready = folder.LauncherRoot is { } r ? Fabric.InstalledVersions(r).Select(i => i.Game).ToHashSet() : [];
        var mine = ModGameVersions(catalog).ToHashSet();
        return options.OrderByDescending(v => mods.Count(m => FitsGame(m, v) == true)).ThenByDescending(v => mine.Contains(v) && ready.Contains(v))
            .ThenByDescending(mine.Contains).ThenByDescending(Ver.TryParse).FirstOrDefault();
    }

    public static bool? FitsGame(InstalledItem mod, string game) =>
        mod.Breaks.Any(b => b.Id == "minecraft" && Ver.Matches(game, b.Rules) == true) ? false
        : mod.Depends.FirstOrDefault(d => d.Id == "minecraft") is { } d ? Ver.Matches(game, d.Rules) : null;

    // ---- Actions ----

    public async Task<string> InstallAsync(GameFolder folder, Project project, CatalogFile file, string game, Catalog? catalog, IProgress<Progress>? progress, CancellationToken ct)
    {
        CheckNotRunning(folder);
        var notes = new List<string>();
        return await Work(folder, async stage =>
        {
            var download = Path.Combine(stage, file.FileName);
            await _downloads.DownloadAsync(file.Url, download, file.Size, file.Sha256, file.GitSha, project.Name, progress, ct);
            if (project.Kind == Kind.World) return InstallWorld(folder, project, file, download, stage, progress, ct);

            var old = Scanner.Scan(WithoutWorlds(folder), catalog).Where(i => i.ProjectId == project.Id).ToList();
            var stayOff = old.Count > 0 && old.All(i => !i.Enabled) && (project.Kind == Kind.Mod || old.Any(i => i.Variant == file.Variant));
            var verb = old.Count == 0 ? "Installed" : old.All(i => i.Version == file.Version) ? "Changed" : "Updated";
            if (project.Kind == Kind.Mod)
            {
                var mod = Scanner.ReadMod(download);
                if (mod.Error is not null) throw new UserError($"{project.Name} is damaged on GitHub, so it wasn't installed.");
                if (mod.Loader is not (null or "fabric")) throw new UserError($"{project.Name} is a {mod.Loader} mod. This app only installs Fabric mods.");
                if (FitsGame(mod, game) == false) throw new UserError($"{project.Name} doesn't work with Minecraft {game}.");
                if (mod.Loader == "fabric")
                {
                    if (await PrepareFabric(folder, game, [mod], progress, ct) is { } note) notes.Add(note);
                    if (mod.Depends.FirstOrDefault(d => d.Id is FabricApiId or "fabric") is { } api && await PrepareFabricApi(folder, game, stage, catalog, api.Rules, false, progress, ct)) notes.Add("Fabric API was set up too.");
                }
            }
            CheckNotRunning(folder); // downloads take a while: Minecraft may have been started meanwhile
            using var change = new Change(backups, folder, $"{verb} {project.Name} {file.Version}{(file.Variant is { } v ? $" ({v})" : "")}");
            foreach (var o in old) change.Remove(o.Path);
            var dir = project.Kind == Kind.Mod ? folder.Mods : folder.ResourcePacks;
            var target = Path.Combine(dir, file.FileName + (project.Kind == Kind.Mod && stayOff ? Scanner.Disabled : ""));
            if (FileOps.Exists(target)) change.Remove(target);
            change.Add(download, target);
            if (project.Kind == Kind.ResourcePack && !change.Packs(stayOff ? [] : [file.FileName], old.Select(o => o.FileName).ToList()))
                notes.Add("Turn it on in Minecraft: Options → Resource Packs.");
            change.Commit();
            notes.Insert(0, $"{verb} {project.Name} {file.Version}." + (stayOff ? " It's still turned off." : ""));
            return string.Join(" ", notes);
        });
    }

    string InstallWorld(GameFolder folder, Project project, CatalogFile file, string zip, string stage, IProgress<Progress>? progress, CancellationToken ct)
    {
        var unpacked = Path.Combine(stage, "world");
        FileOps.Unzip(zip, unpacked, project.Name, progress, ct);
        File.Delete(zip);
        var worlds = Directory.GetFiles(unpacked, "level.dat", SearchOption.AllDirectories).Select(f => Path.GetDirectoryName(f)!).OrderBy(d => d.Length).ToList();
        if (worlds.Count == 0) throw new UserError($"{project.Name} has no Minecraft world in it, so it wasn't installed.");
        var name = worlds[0] == unpacked ? project.Name : Path.GetFileName(worlds[0]);
        Json.Save(Path.Combine(worlds[0], Scanner.WorldMarker), new Scanner.Marker(project.BaseName, file.Version));
        // A world you already have is never touched: the new one goes next to it, with its version in the folder name.
        var second = Directory.Exists(Path.Combine(folder.Saves, name));
        var target = second ? FileOps.FreeName(folder.Saves, $"{name} {file.Version}") : Path.Combine(folder.Saves, name);
        using var change = new Change(backups, folder, $"Installed {project.Name} {file.Version}");
        change.Add(worlds[0], target);
        change.Commit();
        return $"Installed {project.Name} {file.Version}." + (second ? $" Your existing world wasn't changed; the new one is in the folder \"{Path.GetFileName(target)}\"." : "");
    }

    /// <summary>Makes sure Fabric is there. Returns a note for the user when something was set up.</summary>
    async Task<string?> PrepareFabric(GameFolder folder, string game, IEnumerable<InstalledItem> mods, IProgress<Progress>? progress, CancellationToken ct)
    {
        if (folder.Loader is not (null or "fabric" or "quilt"))
            throw new UserError($"\"{folder.Name}\" uses {folder.Loader}, but this mod needs Fabric. Make a Fabric profile in your launcher and pick it at the top.");
        if (folder.LauncherRoot is null)
            return folder.Loader is null ? $"Make sure this profile uses Fabric for Minecraft {game} in your launcher." : null;
        var rules = mods.SelectMany(m => m.Depends).Where(d => d.Id == "fabricloader").Select(d => d.Rules);
        if (Fabric.IsReady(folder.LauncherRoot, game, rules)) return null;
        if (watcher.LauncherRunning()) throw new UserError("Close the Minecraft Launcher first. Fabric has to be added to it, and the launcher would overwrite that while it's open.");
        progress?.Report(new Progress($"Setting up Fabric for Minecraft {game}"));
        var name = await _fabric.InstallAsync(folder, game, Path.Combine(backups.Root, "launcher settings"), ct);
        return $"Fabric is set up: choose \"{name}\" in the Minecraft Launcher and press Play.";
    }

    /// <param name="rules">The versions that will do.</param>
    /// <param name="newer">Replace the one that's there, even if it seems to do.</param>
    async Task<bool> PrepareFabricApi(GameFolder folder, string game, string stage, Catalog? catalog, IReadOnlyList<string> rules, bool newer, IProgress<Progress>? progress, CancellationToken ct)
    {
        var have = Scanner.Scan(WithoutWorlds(folder), catalog).Where(m => m.ModId == FabricApiId).ToList();
        if (!newer && have.Any(m => m.Enabled && FitsGame(m, game) != false && Ver.Matches(m.Version, rules) != false)) return false;
        progress?.Report(new Progress("Finding Fabric API"));
        var api = await _fabric.FindApiAsync(game, ct);
        if (have.Any(m => m.Enabled && m.FileName == api.FileName))
        {
            if (newer) throw new UserError($"You already have the newest Fabric API for Minecraft {game}. Get another version of the mod that asks for a different one.");
            return false;
        }
        var download = Path.Combine(stage, api.FileName);
        await _downloads.DownloadAsync(api.Url, download, 0, api.Sha256, null, "Fabric API", progress, ct);
        var mod = Scanner.ReadMod(download);
        if (mod.Error is not null || FitsGame(mod, game) == false) throw new UserError($"No Fabric API was found that works with Minecraft {game}.");
        CheckNotRunning(folder);
        using var change = new Change(backups, folder, $"{(have.Count == 0 ? "Installed" : "Updated")} Fabric API {mod.Version}");
        foreach (var m in have) change.Remove(m.Path);
        var target = Path.Combine(folder.Mods, api.FileName);
        if (FileOps.Exists(target)) change.Remove(target);
        change.Add(download, target);
        change.Commit();
        return true;
    }

    public Task<string> SetUpFabricAsync(GameFolder folder, string game, IEnumerable<InstalledItem> mods, IProgress<Progress>? progress, CancellationToken ct) =>
        Work(folder, async _ => await PrepareFabric(folder, game, mods, progress, ct) ?? "Fabric is ready.");

    public Task<string> SetUpFabricApiAsync(GameFolder folder, string game, Catalog? catalog, IProgress<Progress>? progress, CancellationToken ct, bool newer = false)
    {
        CheckNotRunning(folder);
        return Work(folder, async stage => await PrepareFabricApi(folder, game, stage, catalog, [], newer, progress, ct) ? "Fabric API is ready." : "Fabric API was already there.");
    }

    /// <summary>Moves something to Backups. Nothing is deleted.</summary>
    public Task<BackupEntry> RemoveAsync(GameFolder folder, IReadOnlyList<InstalledItem> items, string? title = null) => Task.Run(() => Friendly(() =>
    {
        CheckNotRunning(folder);
        using var change = new Change(backups, folder, title ?? $"Removed {items[0].Name}{(items[0].Version is "" ? "" : " " + items[0].Version)}");
        foreach (var i in items) change.Remove(i.Path);
        change.Packs([], items.Where(i => i.Kind == Kind.ResourcePack).Select(i => i.FileName).ToList());
        return change.Commit();
    }));

    /// <summary>Turns a mod or resource pack on or off without removing it.</summary>
    public Task SetEnabledAsync(GameFolder folder, InstalledItem item, bool on) => Task.Run(() => Friendly(() =>
    {
        CheckNotRunning(folder);
        if (item.Enabled == on) return true;
        if (item.Kind == Kind.ResourcePack)
        {
            if (!PackOptions.Change(folder, on ? [item.FileName] : [], on ? [] : [item.FileName]))
                throw new UserError("Start Minecraft once first: it hasn't created its options yet.");
            return true;
        }
        var target = on ? item.Path[..^Scanner.Disabled.Length] : item.Path + Scanner.Disabled;
        if (File.Exists(target)) throw new UserError($"There's already a file called {Path.GetFileName(target)}. Remove one of the two first.");
        File.Move(item.Path, target);
        return true;
    }));

    public Task<BackupEntry> BackUpWorldAsync(GameFolder folder, InstalledItem world, IProgress<Progress>? progress, CancellationToken ct) => Task.Run(() => Friendly(() =>
    {
        CheckNotRunning(folder);
        var entry = backups.New($"Copy of {world.Name}", folder.Path);
        try
        {
            entry.WorldZip = "world.zip";
            entry.WorldName = world.FileName;
            FileOps.Zip(world.Path, Path.Combine(backups.DirOf(entry), entry.WorldZip), world.Name, progress, ct);
            entry.Finished = true;
            backups.Save(entry);
            return entry;
        }
        catch { backups.Delete(entry); throw; }
    }));

    /// <summary>Undoes a change, or brings back a world copy. What it replaces goes to Backups too.</summary>
    public Task<string> RestoreAsync(BackupEntry entry, IProgress<Progress>? progress, CancellationToken ct)
    {
        var folder = GameFolderFinder.Custom(entry.Folder);
        if (!Directory.Exists(entry.Folder)) throw new UserError($"The folder this came from is gone: {entry.Folder}");
        CheckNotRunning(folder);
        return Work(folder, stage => Task.FromResult(entry.WorldZip is null ? Undo(entry, folder) : RestoreCopy(entry, folder, stage, progress, ct)));
    }

    string RestoreCopy(BackupEntry entry, GameFolder folder, string stage, IProgress<Progress>? progress, CancellationToken ct)
    {
        var unpacked = Path.Combine(stage, "world");
        FileOps.Unzip(Path.Combine(backups.DirOf(entry), entry.WorldZip!), unpacked, entry.WorldName!, progress, ct);
        var name = Directory.Exists(Path.Combine(folder.Saves, entry.WorldName!)) ? $"{entry.WorldName} (restored)" : entry.WorldName!;
        var target = FileOps.FreeName(folder.Saves, name);
        using var change = new Change(backups, folder, $"Restored {entry.WorldName}");
        change.Add(Path.Combine(unpacked, entry.WorldName!), target);
        change.Commit();
        return $"Restored as \"{Path.GetFileName(target)}\". Your other worlds weren't changed.";
    }

    string Undo(BackupEntry entry, GameFolder folder)
    {
        if (entry.Removed.Any(r => !FileOps.Exists(r.Stored))) throw new UserError("Part of this backup is missing, so it can't be restored.");
        using var change = new Change(backups, folder, $"Undid: {entry.Title}");
        var mods = Directory.Exists(folder.Mods) ? Scanner.Scan(WithoutWorlds(folder), null) : [];
        var gone = new HashSet<string>(GameFolderFinder.PathComparer);
        void Take(string path) { if (FileOps.Exists(path) && gone.Add(path)) change.Remove(path); }

        foreach (var a in entry.Added)
        {
            Take(a.From);
            Take(a.From.EndsWith(Scanner.Disabled) ? a.From[..^Scanner.Disabled.Length] : a.From + Scanner.Disabled); // turned on or off since
        }
        foreach (var r in entry.Removed)
        {
            var target = r.From;
            if (IsIn(target, folder.Saves)) target = FileOps.Exists(target) ? FileOps.FreeName(folder.Saves, Path.GetFileName(target) + " (restored)") : target;
            else
            {
                // The same mod in a newer version may have been installed since: two of them would stop Minecraft from starting.
                if (IsIn(target, folder.Mods) && Scanner.ReadMod(r.Stored).ModId is { } id)
                    foreach (var m in mods.Where(m => m.ModId == id)) Take(m.Path);
                Take(target);
            }
            change.Add(r.Stored, target);
        }
        change.Packs(entry.PacksOff, entry.PacksOn);
        change.Commit();
        backups.Delete(entry);
        return $"Done. {entry.Title}: undone.";
    }

    static bool IsIn(string path, string dir) => GameFolderFinder.PathComparer.Equals(Path.GetDirectoryName(path), dir);

    // ---- Helpers ----

    /// <summary>Worlds are slow to read; leave them out when only mods and packs matter.</summary>
    static GameFolder WithoutWorlds(GameFolder f) => f with { SkipWorlds = true };

    void CheckNotRunning(GameFolder folder)
    {
        if (watcher.GameRunning(folder)) throw new UserError("Minecraft is running. Close it first, then try again.");
    }

    async Task<string> Work(GameFolder folder, Func<string, Task<string>> action)
    {
        var stage = Path.Combine(Staging(folder), Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(stage);
            return await Task.Run(() => action(stage));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw Explain(e); }
        finally { CleanStaging(folder); }
    }

    public static void CleanStaging(GameFolder folder)
    {
        try { FileOps.Delete(Staging(folder)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // cleaned up next time
    }

    static T Friendly<T>(Func<T> action)
    {
        try { return action(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw Explain(e); }
    }

    static UserError Explain(Exception e) => new($"Windows didn't allow a file to be changed, so everything was put back as it was. Close Minecraft and any open folders, then try again. ({e.Message})", e);
}
