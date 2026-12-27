namespace ModMapManager.Core;

public sealed record Problem(string Title, string Detail, string? FixLabel, Func<IProgress<Progress>?, CancellationToken, Task>? Fix);

/// <summary>Finds the usual reasons Minecraft won't start or a mod doesn't work, and offers a fix that can be undone.</summary>
public static class ProblemChecker
{
    static readonly HashSet<string> BuiltIn = ["minecraft", "java", "fabricloader", "mixinextras"];

    public static List<Problem> Check(Manager manager, GameFolder folder, IReadOnlyList<InstalledItem> items, string? game, Catalog? catalog)
    {
        var found = new List<Problem>();
        foreach (var i in items.Where(i => i.Error is not null))
            found.Add(i.Kind == Kind.World
                ? new Problem($"The world \"{i.Name}\" may be damaged", i.Error + " Restore a copy from Backups if you have one.", null, null)
                : new Problem($"{i.FileName} can't be used", i.Error!, "Move to Backups", (_, _) => manager.RemoveAsync(folder, [i])));

        if (game is null) return found;
        var mods = items.Where(i => i is { Kind: Kind.Mod, Enabled: true, Error: null }).ToList();
        var skip = new HashSet<string>(); // one problem per file is enough

        if (folder.Loader is null or "fabric")
            foreach (var m in mods.Where(m => m.Loader is "forge" or "neoforge" or "quilt"))
            {
                skip.Add(m.Path);
                found.Add(new Problem($"{m.Name} is a {m.Loader} mod", "It doesn't work with Fabric.", "Turn off", (_, _) => manager.SetEnabledAsync(folder, m, false)));
            }

        foreach (var g in mods.Where(m => m.ModId is not null && !skip.Contains(m.Path)).GroupBy(m => m.ModId).Where(g => g.Count() > 1))
        {
            var best = g.OrderByDescending(m => FitsScore(m, game)).ThenByDescending(m => Ver.TryParse(m.Version)).First();
            var rest = g.Where(m => m != best).ToList();
            foreach (var m in rest) skip.Add(m.Path);
            found.Add(new Problem($"{best.Name} is installed {g.Count()} times", $"Minecraft won't start with duplicates. This keeps {best.FileName}.", "Keep one",
                (_, _) => manager.RemoveAsync(folder, rest, $"Removed duplicates of {best.Name}")));
        }

        foreach (var m in mods.Where(m => m.Loader == "fabric" && !skip.Contains(m.Path) && Manager.FitsGame(m, game) == false))
        {
            skip.Add(m.Path);
            var title = $"{m.Name} doesn't work with Minecraft {game}";
            if (m.ModId == Manager.FabricApiId)
                found.Add(new Problem(title, "It's made for a different version.", "Get the right version", (p, ct) => manager.SetUpFabricApiAsync(folder, game, catalog, p, ct)));
            else if (catalog?.Projects.FirstOrDefault(p => p.Id == m.ProjectId) is { } mine && Manager.FileFor(mine, game) is { } file)
                found.Add(new Problem(title, "Your GitHub has the right one.", "Get the right version", (p, ct) => manager.InstallAsync(folder, mine, file, game, catalog, p, ct)));
            else
                found.Add(new Problem(title, "Get a newer version where you downloaded it, or turn it off.", "Turn off", (_, _) => manager.SetEnabledAsync(folder, m, false)));
        }

        var active = mods.Where(m => !skip.Contains(m.Path)).ToList();
        var provided = active.SelectMany(m => m.Provides).ToLookup(p => p.Id, p => p.Version);
        var missing = active.SelectMany(m => m.Depends.Where(d => !BuiltIn.Contains(d.Id) && !provided.Contains(d.Id)).Select(d => (Mod: m, d.Id))).GroupBy(x => x.Id).ToList();
        var apiReplaced = mods.Any(m => m.ModId == Manager.FabricApiId); // already listed above as the wrong version
        foreach (var g in missing)
        {
            var needed = string.Join(", ", g.Select(x => x.Mod.Name).Distinct().Take(3));
            if (IsFabricApi(g.Key))
            {
                if (apiReplaced)
                {
                    // It's there and fits the game, but lacks a part that a newer one has.
                    if (active.FirstOrDefault(m => m.ModId == Manager.FabricApiId) is { } api && found.All(p => p.Title != WrongVersion(api.Name, api.Version)))
                        found.Add(new Problem(WrongVersion(api.Name, api.Version), $"{needed} needs a part that isn't in it: {g.Key}.", "Update", (p, ct) => manager.SetUpFabricApiAsync(folder, game, catalog, p, ct, newer: true)));
                    continue;
                }
                apiReplaced = true;
                found.Add(new Problem("Fabric API is missing", $"Needed by {needed}.", "Install", (p, ct) => manager.SetUpFabricApiAsync(folder, game, catalog, p, ct)));
            }
            else found.Add(new Problem($"A mod called \"{g.Key}\" is missing", $"Needed by {needed}. Get it where you downloaded that mod.", null, null));
        }

        // The right mod, but not a version that will do. Several files can bring the same library: Fabric takes the one that fits.
        bool None(string id, IReadOnlyList<string> rules) => provided[id].All(v => Ver.Matches(v, rules) == false);
        var wrong = active.SelectMany(m => m.Depends.Where(d => !BuiltIn.Contains(d.Id) && provided.Contains(d.Id) && None(d.Id, d.Rules)).Select(d => (Mod: m, Need: d))).GroupBy(x => IsFabricApi(x.Need.Id) ? Manager.FabricApiId : x.Need.Id);
        foreach (var g in wrong)
        {
            var needs = string.Join(" ", g.Take(3).Select(x => $"{x.Mod.Name} needs {Words(x.Need.Rules)}{(IsFabricApi(x.Need.Id) && x.Need.Id != g.Key ? $" of its part {x.Need.Id}" : "")}."));
            var owner = active.FirstOrDefault(m => m.ModId == g.Key);
            var name = owner?.Name ?? g.Key;
            var title = WrongVersion(name, owner?.Version ?? provided[g.Key].FirstOrDefault());
            if (found.Any(p => p.Title == title)) continue;
            if (g.Key == Manager.FabricApiId)
                found.Add(new Problem(title, needs, "Update", (p, ct) => manager.SetUpFabricApiAsync(folder, game, catalog, p, ct, newer: true)));
            else if (catalog?.Projects.FirstOrDefault(p => p.Id == owner?.ProjectId) is { } mine && Manager.FileFor(mine, game) is { } file && g.All(x => Ver.Matches(file.Version, x.Need.Rules) == true))
                found.Add(new Problem(title, needs, "Update", (p, ct) => manager.InstallAsync(folder, mine, file, game, catalog, p, ct)));
            else found.Add(new Problem(title, $"{needs} Get that version where you downloaded it.", null, null));
        }

        // Which of the two has to go is for the player to choose, so there's no button.
        var pairs = new HashSet<string>();
        foreach (var m in active)
            foreach (var b in m.Breaks.Where(b => !BuiltIn.Contains(b.Id) && provided.Contains(b.Id) && !m.Provides.Any(p => p.Id == b.Id) && provided[b.Id].All(v => Ver.Matches(v, b.Rules) == true)))
            {
                var other = active.First(x => x.Provides.Any(p => p.Id == b.Id));
                if (pairs.Add(string.Join("|", new[] { m.Path, other.Path }.Order())))
                    found.Add(new Problem($"{m.Name} and {other.Name} can't be used together", $"Minecraft won't start with both. Turn one of them off{(b.Rules.All(r => r == "*") ? "" : ", or get another version of one of them")}.", null, null));
            }

        var fabricMods = active.Where(m => m.Loader == "fabric").ToList();
        if (fabricMods.Count > 0 && folder.LauncherRoot is { } root &&
            !Fabric.IsReady(root, game, fabricMods.SelectMany(m => m.Depends).Where(d => d.Id == "fabricloader").Select(d => d.Rules)))
            found.Add(new Problem($"Fabric isn't ready for Minecraft {game}", "Mods only load with Fabric.", "Set up Fabric", (p, ct) => manager.SetUpFabricAsync(folder, game, fabricMods, p, ct)));
        return found;
    }

    static string WrongVersion(string name, string? version) => $"{name} {version} isn't the version another mod needs";
    static bool IsFabricApi(string id) => id is "fabric" || id.StartsWith("fabric-") && id != "fabric-language-kotlin";

    /// <summary>">=2.0" as "version 2.0 or newer".</summary>
    static string Words(IReadOnlyList<string> rules) => rules.Count == 1 && rules[0].StartsWith(">=") && !rules[0].Contains(' ')
        ? $"version {rules[0][2..]} or newer" : $"version {string.Join(" or ", rules)}";

    static int FitsScore(InstalledItem m, string game) => Manager.FitsGame(m, game) switch { true => 2, null => 1, false => 0 };
}
