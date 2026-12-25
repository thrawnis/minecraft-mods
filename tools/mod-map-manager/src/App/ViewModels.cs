using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModMapManager.Core;

namespace ModMapManager.App;

public sealed record Choice(string Value, string Label) { public override string ToString() => Label; }

/// <summary>One of your GitHub projects on the Get page.</summary>
public sealed partial class CardVm : ObservableObject
{
    readonly MainVm _main;
    public Project Project { get; }
    public string Name => Project.Name;
    public string Description => Project.Description;
    public Kind Kind => Project.Kind;
    public string KindText => MainVm.KindName(Kind);
    public List<Choice> Variants { get; }
    public bool HasVariants => Variants.Count > 1;

    [ObservableProperty] Choice? _variant;
    [ObservableProperty] Status _status;
    [ObservableProperty] string _button = "";
    [ObservableProperty] string _meta = "";
    [ObservableProperty] bool _canInstall;
    [ObservableProperty] bool _isInstalled;
    [ObservableProperty] bool _canAddCopy;

    public CardVm(MainVm main, Project project, IReadOnlyList<InstalledItem> installed)
    {
        (_main, Project) = (main, project);
        Variants = project.Variants.Select(v => new Choice(v, char.ToUpper(v[0]) + v[1..].Replace('-', ' '))).ToList();
        var have = installed.FirstOrDefault(i => i.ProjectId == project.Id)?.Variant;
        _variant = Variants.FirstOrDefault(v => v.Value == have) ?? Variants.FirstOrDefault();
        Update();
    }

    partial void OnVariantChanged(Choice? value) => Update();

    public CatalogFile? File => Manager.FileFor(Project, _main.Game ?? "", Variant?.Value);

    void Update()
    {
        var game = _main.Game ?? "";
        Status = Manager.StatusOf(Project, _main.Installed, game, Variant?.Value);
        var file = File ?? Project.Files[0];
        Meta = $"Version {file.Version}  ·  {Text.Size(file.Size)}" + (Project.GameText is "" ? "" : $"  ·  Minecraft {Project.GameText}");
        Button = Status switch
        {
            Status.NotInstalled => "Install",
            Status.UpdateAvailable => Kind == Kind.World ? "Get new version" : "Update",
            Status.OtherVersion => Kind == Kind.Mod ? $"Switch to {game}" : "Switch to this",
            Status.UpToDate => "Installed",
            _ => $"Not for {game}",
        };
        IsInstalled = Status == Status.UpToDate;
        CanInstall = _main.Folder is not null && Status is Status.NotInstalled or Status.UpdateAvailable or Status.OtherVersion;
        CanAddCopy = IsInstalled && Kind == Kind.World;
    }

    [RelayCommand] Task Install() => _main.InstallAsync(this);
    [RelayCommand] void ReadMore() => _main.Open(Project.PageUrl);
}

/// <summary>Something installed, on the "On this PC" page.</summary>
public sealed partial class ItemVm(MainVm main, InstalledItem item) : ObservableObject
{
    public InstalledItem Item => item;
    public string Name => item.Name;
    public Kind Kind => item.Kind;
    public bool IsWorld => item.Kind == Kind.World;
    public bool HasSwitch => item.Kind != Kind.World && item.Error is null;
    public bool IsMine => item.ProjectId is not null;
    public bool Enabled { get => item.Enabled; set => _ = main.SetEnabledAsync(item, value); }
    public string SwitchName => $"Turn {item.Name} on or off";
    public string Detail => string.Join("  ·  ", new[]
    {
        item.Version is "" ? null : "Version " + item.Version,
        item.Variant is { } v ? char.ToUpper(v[0]) + v[1..].Replace('-', ' ') : null,
        IsWorld && item.GameVersion is { } g ? "Minecraft " + g : null,
        item.LastPlayed is { } t ? "Last played " + t.LocalDateTime.ToString("d") : null,
        Text.Size(item.Size),
        IsWorld ? "Folder: " + item.FileName : item.FileName,
    }.OfType<string>());

    [RelayCommand] Task Remove() => main.RemoveAsync(item);
    [RelayCommand] Task BackUp() => main.BackUpAsync(item);
}

public sealed partial class ProblemVm(MainVm main, Problem problem) : ObservableObject
{
    public Problem Problem => problem;
    public string Title => problem.Title;
    public string Detail => problem.Detail;
    public string FixLabel => problem.FixLabel ?? "";
    public bool HasFix => problem.Fix is not null;
    [RelayCommand] Task Fix() => main.FixAsync([problem]);
}

public sealed partial class BackupVm(MainVm main, BackupEntry entry, long size) : ObservableObject
{
    public BackupEntry Entry => entry;
    public string Title => entry.Title;
    public string Detail => $"{entry.When.LocalDateTime:g}  ·  {Text.Size(size)}";
    public string RestoreLabel => entry.WorldZip is null ? "Undo" : "Restore";
    [ObservableProperty] bool _confirming;
    [RelayCommand] Task Restore() => main.RestoreAsync(entry);
    [RelayCommand] void AskDelete() => Confirming = true;
    [RelayCommand] void KeepIt() => Confirming = false;
    [RelayCommand] Task Delete() => main.DeleteBackupAsync(entry);
}

public enum Page { Get, Pc, Backups, Settings }

public sealed partial class MainVm : ObservableObject
{
    readonly Services _s;
    readonly GitHubCatalog _github;
    readonly Manager _manager;
    readonly AppSettings _settings;
    CancellationTokenSource? _cancel;
    BackupEntry? _undo;
    bool _loading;

    public IReadOnlyList<InstalledItem> Installed { get; private set; } = [];
    public Catalog? Catalog { get; private set; }

    public ObservableCollection<GameFolder> Folders { get; } = [];
    public ObservableCollection<string> Games { get; } = [];
    public ObservableCollection<CardVm> Cards { get; } = [];
    public ObservableCollection<ItemVm> Mods { get; } = [];
    public ObservableCollection<ItemVm> Packs { get; } = [];
    public ObservableCollection<ItemVm> Worlds { get; } = [];
    public ObservableCollection<ProblemVm> Problems { get; } = [];
    public ObservableCollection<BackupVm> BackupList { get; } = [];
    public List<Choice> Kinds { get; } = [new("", "Everything"), new("Mod", "Mods"), new("ResourcePack", "Resource packs"), new("World", "Worlds")];

    [ObservableProperty] Page _page;
    [ObservableProperty] bool _welcome;
    [ObservableProperty] string _userInput = "";
    [ObservableProperty] GameFolder? _folder;
    [ObservableProperty] string? _game;
    [ObservableProperty] Choice _kindFilter;
    [ObservableProperty] string _search = "";
    [ObservableProperty] bool _notify;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Idle))] bool _busy;
    [ObservableProperty] string _busyText = "";
    [ObservableProperty] double _busyValue;
    [ObservableProperty] bool _busyUnknown = true;
    [ObservableProperty] string? _message;
    [ObservableProperty] bool _messageIsError;
    [ObservableProperty] bool _canUndo;
    [ObservableProperty] string? _warning;
    [ObservableProperty] int _updates;
    [ObservableProperty] string _updateAllText = "";
    [ObservableProperty] bool _canFixAll;
    [ObservableProperty] string? _appUpdate;
    [ObservableProperty] string _backupSummary = "";
    [ObservableProperty] bool _noCards;
    [ObservableProperty] string _noCardsText = "";

    public bool Idle => !Busy;
    public bool NoFolder => Folder is null && !Welcome;
    public bool HasFolder => Folder is not null;
    public bool NoProblems => Problems.Count == 0 && HasFolder;
    public bool NoMods => Mods.Count == 0;
    public bool NoPacks => Packs.Count == 0;
    public bool NoWorlds => Worlds.Count == 0;
    public bool NoBackups => BackupList.Count == 0;
    public bool HasProblems => Problems.Count > 0;
    public string PcTab => Problems.Count > 0 ? $"On this PC ({Text.Count(Problems.Count, "problem")})" : "On this PC";
    public string GetTab => Updates > 0 ? $"Get ({Text.Count(Updates, "update")})" : "Get";
    public string About => $"Mod & Map Manager {_s.AppVersion}";
    public string FoundText => Folders.Count == 0 ? "Minecraft wasn't found on this PC. You can choose its folder in the next step."
        : $"Found on this PC: {string.Join(", ", Folders.Take(4).Select(f => f.Name))}{(Folders.Count > 4 ? $" and {Folders.Count - 4} more" : "")}";

    public MainVm(Services services)
    {
        _s = services;
        _kindFilter = Kinds[0];
        _settings = Json.Load<AppSettings>(_s.SettingsFile) ?? new AppSettings();
        _github = new GitHubCatalog(_s.Http, Path.Combine(_s.DataDir, "catalog.json"));
        _manager = new Manager(_s.Http, new BackupStore(Path.Combine(_s.DataDir, "Backups")), _s.Watcher);
        _welcome = _settings.GitHubUser is null;
        _userInput = _settings.GitHubUser ?? "";
        _notify = _settings.CheckAtStartup || _welcome;
    }

    public static string KindName(Kind k) => k switch { Kind.Mod => "Mod", Kind.ResourcePack => "Resource pack", _ => "World" };
    void Save() => Json.Save(_s.SettingsFile, _settings);

    // ---- Starting ----

    public async Task StartAsync()
    {
        FindFolders();
        SelfUpdate.CleanUp(_s.ExePath);
        await Run("Starting", async (_, _) =>
        {
            var undone = await Task.Run(() =>
            {
                foreach (var f in Folders) if (!_s.Watcher.GameRunning(f)) Manager.CleanStaging(f);
                return Folders.Any(_s.Watcher.GameRunning) ? [] : _manager.Backups.Recover();
            });
            return undone.Count == 0 ? null : $"The app was interrupted last time, so this was put back as it was: {string.Join(", ", undone)}.";
        }, refresh: false);
        if (Welcome) return;
        if (_settings.CheckAtStartup) Quietly(() => _s.SetStartup(true)); // the .exe may have been moved
        Catalog = _github.Cached(_settings.GitHubUser!);
        await Rescan();
        await CheckGitHub();
    }

    void Quietly(Action a) { try { a(); } catch (Exception e) { _s.Log(e); } }

    [RelayCommand]
    async Task Begin()
    {
        var user = CleanUser(UserInput);
        if (!GitHubCatalog.ValidUser(user)) { Say("Type your GitHub username, for example the part after github.com/ in your profile's address.", true); return; }
        var ok = await Run("Reading your GitHub profile", async (_, ct) => { Catalog = await _github.FetchAsync(user, ct); return null; }, refresh: false);
        if (!ok) return;
        _settings.GitHubUser = user;
        _settings.CheckAtStartup = Notify;
        Save();
        Quietly(() => _s.SetStartup(Notify));
        UserInput = user;
        Welcome = false;
        Page = Page.Get;
        AfterCatalog();
        await Rescan();
    }

    /// <summary>Accepts a pasted profile address as well as a name.</summary>
    static string CleanUser(string s)
    {
        s = s.Trim().TrimStart('@');
        var i = s.IndexOf("github.com/", StringComparison.OrdinalIgnoreCase);
        return (i >= 0 ? s[(i + 11)..] : s).Split('/', '?')[0];
    }

    void FindFolders()
    {
        var list = _s.Finder.Find(_settings.CustomFolders);
        _loading = true;
        Folders.Clear();
        foreach (var f in list) Folders.Add(f);
        Folder = Folders.FirstOrDefault(f => f.Path == _settings.Folder) ?? Folders.FirstOrDefault();
        _loading = false;
        OnPropertyChanged(nameof(FoundText));
    }

    [RelayCommand]
    Task CheckGitHub() => Run("Checking GitHub", async (_, ct) =>
    {
        Catalog = await _github.FetchAsync(_settings.GitHubUser!, ct);
        AfterCatalog();
        return null;
    });

    void AfterCatalog()
    {
        Warning = Catalog?.Warning;
        AppUpdate = SelfUpdate.IsNewer(Catalog?.App, _s.AppVersion) ? $"Version {Catalog!.App!.Version} of this app is available." : null;
    }

    // ---- Showing things ----

    async Task Rescan()
    {
        var folder = Folder;
        var catalog = Catalog;
        var (items, backups) = await Task.Run(() => (folder is null ? [] : Scanner.Scan(folder, catalog), _manager.Backups.List().Select(b => (Entry: b, Size: _manager.Backups.SizeOf(b))).ToList()));
        if (folder != Folder) return; // another folder was picked meanwhile
        Installed = items;

        _loading = true;
        var games = folder is null ? [] : Manager.GameVersions(folder, catalog);
        var pick = folder is not null && _settings.GameVersions.GetValueOrDefault(folder.Path) is { } saved && games.Contains(saved) ? saved
            : folder is null ? null : Manager.DefaultGameVersion(folder, catalog, items);
        Games.Clear();
        foreach (var g in games) Games.Add(g);
        Game = pick;
        _loading = false;

        Fill(Mods, items.Where(i => i.Kind == Kind.Mod).OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).Select(i => new ItemVm(this, i)));
        Fill(Packs, items.Where(i => i.Kind == Kind.ResourcePack).OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).Select(i => new ItemVm(this, i)));
        Fill(Worlds, items.Where(i => i.Kind == Kind.World).OrderByDescending(i => i.LastPlayed).Select(i => new ItemVm(this, i)));
        Fill(BackupList, backups.Select(b => new BackupVm(this, b.Entry, b.Size)));
        BackupSummary = backups.Count == 0 ? "" : $"{Text.Count(backups.Count, "backup")}, {Text.Size(backups.Sum(b => b.Size))} in total. Deleting old ones frees up space.";
        ShowForGame();
    }

    /// <summary>Everything that depends on the chosen Minecraft version.</summary>
    void ShowForGame()
    {
        Fill(Problems, Folder is null ? [] : ProblemChecker.Check(_manager, Folder, Installed, Game, Catalog).Select(p => new ProblemVm(this, p)));
        CanFixAll = Problems.Count(p => p.HasFix) > 1;
        ShowCards();
        var updates = AllUpdates();
        Updates = updates.Count;
        UpdateAllText = $"Update all ({updates.Count})";
        foreach (var n in new[] { nameof(NoFolder), nameof(HasFolder), nameof(NoProblems), nameof(HasProblems), nameof(NoMods), nameof(NoPacks), nameof(NoWorlds), nameof(NoBackups), nameof(PcTab), nameof(GetTab) }) OnPropertyChanged(n);
    }

    void ShowCards()
    {
        var all = Catalog?.Projects ?? [];
        Fill(Cards, all.Where(p => (KindFilter.Value is "" || p.Kind.ToString() == KindFilter.Value) && (Search.Trim() is "" || (p.Name + " " + p.Description).Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase)))
            .Select(p => new CardVm(this, p, Installed)));
        NoCards = Cards.Count == 0 && Catalog is not null;
        NoCardsText = all.Count == 0 ? "No Minecraft mods, resource packs or worlds were found on this GitHub profile." : "Nothing matches.";
    }

    /// <summary>Mods and packs with a newer version. Worlds are left out: a new copy of a world is something to choose.</summary>
    List<CardVm> AllUpdates() => (Catalog?.Projects ?? []).Where(p => p.Kind != Kind.World).Select(p => new CardVm(this, p, Installed)).Where(c => c.Status == Status.UpdateAvailable).ToList();

    static void Fill<T>(ObservableCollection<T> to, IEnumerable<T> from)
    {
        var list = from.ToList();
        to.Clear();
        foreach (var x in list) to.Add(x);
    }

    partial void OnSearchChanged(string value) => ShowCards();
    partial void OnKindFilterChanged(Choice value) => ShowCards();
    partial void OnPageChanged(Page value) => Message = null;

    partial void OnFolderChanged(GameFolder? value)
    {
        if (_loading || value is null) return;
        _settings.Folder = value.Path;
        Save();
        _ = Run("Looking at " + value.Name, (_, _) => Task.FromResult<string?>(null));
    }

    partial void OnGameChanged(string? value)
    {
        if (_loading || value is null || Folder is null) return;
        _settings.GameVersions[Folder.Path] = value;
        Save();
        ShowForGame();
    }

    partial void OnNotifyChanged(bool value)
    {
        if (Welcome) return;
        _settings.CheckAtStartup = value;
        Save();
        Quietly(() => _s.SetStartup(value));
    }

    [RelayCommand] void Go(Page page) => Page = page;
    public void Open(string target) => Quietly(() => _s.Open(target));
    [RelayCommand] void OpenGameFolder() { if (Folder is not null) Open(Folder.Path); }
    [RelayCommand] void OpenBackupFolder() { Directory.CreateDirectory(_manager.Backups.Root); Open(_manager.Backups.Root); }

    [RelayCommand]
    async Task AddFolder()
    {
        if (await _s.PickFolder() is not { } path) return;
        // Forgiving: the mods or saves folder itself, or an instance folder, leads to the right place.
        if (Path.GetFileName(path) is "mods" or "saves" or "resourcepacks") path = Path.GetDirectoryName(path)!;
        path = new[] { path, Path.Combine(path, ".minecraft"), Path.Combine(path, "minecraft") }.FirstOrDefault(p => Directory.Exists(p) && GameFolderFinder.LooksLikeGameFolder(p)) ?? "";
        if (path is "") { Say("That doesn't look like a Minecraft folder. It should contain folders such as \"mods\" or \"saves\".", true); return; }
        if (!_settings.CustomFolders.Contains(path)) _settings.CustomFolders.Add(path);
        _settings.Folder = path;
        Save();
        FindFolders();
        await Run("Looking at the folder", (_, _) => Task.FromResult<string?>(null));
    }

    // ---- Doing things ----

    void Say(string text, bool error = false) { Message = text; MessageIsError = error; CanUndo = false; _undo = null; }
    [RelayCommand] void Dismiss() => Message = null;
    [RelayCommand] void Cancel() => _cancel?.Cancel();

    /// <summary>Runs one task at a time, with progress, and turns every failure into a plain message.</summary>
    async Task<bool> Run(string text, Func<IProgress<Progress>, CancellationToken, Task<string?>> action, bool refresh = true)
    {
        if (Busy) return false;
        Busy = true; BusyText = text; BusyUnknown = true; BusyValue = 0; Message = null;
        using var cancel = _cancel = new CancellationTokenSource();
        var ok = false;
        try
        {
            var progress = new Progress<Progress>(p => { BusyText = p.Text; BusyUnknown = p.Fraction is null; BusyValue = (p.Fraction ?? 0) * 100; });
            if (await action(progress, cancel.Token) is { } done) Say(done);
            ok = true;
        }
        catch (OperationCanceledException) { Say("Cancelled."); }
        catch (UserError e) { Say(e.Message, true); if (e.InnerException is not null) _s.Log(e); }
        catch (Exception e) { _s.Log(e); Say($"Something unexpected went wrong, and it was stopped. ({e.Message})", true); }
        if (refresh)
            try { await Rescan(); }
            catch (Exception e) { _s.Log(e); Say($"The Minecraft folder couldn't be read. ({e.Message})", true); }
        _cancel = null;
        Busy = false;
        return ok;
    }

    public Task InstallAsync(CardVm card) => Run("Starting", async (p, ct) =>
        await _manager.InstallAsync(Folder!, card.Project, card.File!, Game ?? "", Catalog, p, ct));

    [RelayCommand]
    Task UpdateAll() => Run("Starting", async (p, ct) =>
    {
        var updates = AllUpdates();
        var done = new List<string>();
        foreach (var c in updates)
            try { await _manager.InstallAsync(Folder!, c.Project, c.File!, Game ?? "", Catalog, p, ct); done.Add(c.Name); }
            catch (OperationCanceledException) when (done.Count > 0) { return $"Cancelled. Already updated: {string.Join(", ", done)}."; }
            catch (UserError e) when (done.Count > 0) { throw new UserError($"{e.Message} Already updated: {string.Join(", ", done)}.", e); }
        return $"Updated {string.Join(", ", done)}.";
    });

    public async Task RemoveAsync(InstalledItem item)
    {
        BackupEntry? entry = null;
        if (!await Run($"Removing {item.Name}", async (_, _) => { entry = await _manager.RemoveAsync(Folder!, [item]); return $"{item.Name} was moved to Backups."; })) return;
        _undo = entry;
        CanUndo = entry is not null;
    }

    [RelayCommand] Task Undo() => _undo is { } e ? RestoreAsync(e) : Task.CompletedTask;

    public Task SetEnabledAsync(InstalledItem item, bool on) => Run(on ? "Turning on" : "Turning off", async (_, _) =>
    {
        await _manager.SetEnabledAsync(Folder!, item, on);
        return null;
    });

    public Task BackUpAsync(InstalledItem item) => Run($"Backing up {item.Name}", async (p, ct) =>
    {
        await _manager.BackUpWorldAsync(Folder!, item, p, ct);
        return $"{item.Name} is backed up. You'll find it under Backups.";
    });

    public Task FixAsync(IReadOnlyList<Problem> problems) => Run("Fixing", async (p, ct) =>
    {
        foreach (var x in problems) await x.Fix!(p, ct);
        return problems.Count == 1 ? $"Fixed: {problems[0].Title}." : $"Fixed {Text.Count(problems.Count, "problem")}.";
    });

    [RelayCommand]
    Task FixAll() => FixAsync(Problems.Where(p => p.HasFix).Select(p => p.Problem).ToList());

    public Task RestoreAsync(BackupEntry entry) => Run("Restoring", async (p, ct) => await _manager.RestoreAsync(entry, p, ct));

    public Task DeleteBackupAsync(BackupEntry entry) => Run("Deleting the backup", async (_, _) =>
    {
        await Task.Run(() =>
        {
            try { _manager.Backups.Delete(entry); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new UserError("Windows didn't allow this backup to be deleted. Close any open folders and try again.", e); }
        });
        return "The backup was deleted.";
    });

    [RelayCommand]
    async Task UpdateApp()
    {
        if (Catalog?.App is not { } release) return;
        if (await Run("Updating the app", async (p, ct) => { await SelfUpdate.ApplyAsync(_s.Http, release, _s.ExePath, p, ct); return null; }, refresh: false)) _s.Restart();
    }

    // ---- Notifications ----

    /// <summary>For the check at Windows start: what's new, or null when there's nothing to say.</summary>
    public async Task<string?> NewsAsync()
    {
        if (_settings.GitHubUser is not { } user || !_settings.CheckAtStartup) return null;
        var before = _github.Cached(user)?.Projects.Select(p => p.Id).ToHashSet();
        FindFolders();
        Catalog = await _github.FetchAsync(user);
        if (Catalog.Warning is not null) return null;
        if (Folder is not null)
        {
            Installed = await Task.Run(() => Scanner.Scan(Folder, Catalog));
            _loading = true;
            Game = _settings.GameVersions.GetValueOrDefault(Folder.Path) ?? Manager.DefaultGameVersion(Folder, Catalog, Installed);
            _loading = false;
        }
        var updates = Catalog.Projects.Select(p => new CardVm(this, p, Installed)).Where(c => c.Status == Status.UpdateAvailable).Select(c => $"{c.Name} {c.Project.Version}").ToList();
        var added = Catalog.Projects.Where(p => before?.Contains(p.Id) == false).Select(p => p.Name).ToList();
        var news = new List<string>();
        if (updates.Count > 0) news.Add($"{(updates.Count == 1 ? "Update" : "Updates")}: {string.Join(", ", updates)}");
        if (added.Count > 0) news.Add($"New: {string.Join(", ", added)}");
        if (SelfUpdate.IsNewer(Catalog.App, _s.AppVersion)) news.Add($"A new version of this app ({Catalog.App!.Version})");
        var text = string.Join("\n", news);
        if (text is "" || text == _settings.LastNotified) return null;
        _settings.LastNotified = text;
        Save();
        return text;
    }
}
