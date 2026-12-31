using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModMapManager.Core;

namespace ModMapManager.App;

public sealed record Choice(string Value, string Label) { public override string ToString() => Label; }

/// <summary>One of your GitHub projects, together with what's installed of it.</summary>
public sealed partial class CardVm : ObservableObject
{
    readonly MainVm _main;
    public Project Project { get; }
    public string Name => Project.Name;
    public string Description => Project.Description;
    public Kind Kind => Project.Kind;
    public bool IsMod => Kind == Kind.Mod;
    public bool IsPack => Kind == Kind.ResourcePack;
    public bool IsMap => Kind == Kind.World;
    public string Key => "project:" + Project.Id;
    public List<Choice> Variants { get; }
    public bool HasVariants => Variants.Count > 1;

    [ObservableProperty] Choice? _variant;
    [ObservableProperty] Status _status;
    [ObservableProperty] string _button = "";
    [ObservableProperty] string _meta = "";
    /// <summary>What it needs to work, and whether that's there.</summary>
    [ObservableProperty] string _needs = "";
    [ObservableProperty] bool _canInstall;
    /// <summary>Hidden when the newest version is installed: there's nothing to do then.</summary>
    [ObservableProperty] bool _showButton;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Here), nameof(Only), nameof(HasOnly), nameof(Copies))] IReadOnlyList<ItemVm> _items = [];
    public bool Here => Items.Count > 0;
    /// <summary>A mod or pack is normally installed once, so its buttons go straight on the card. Copies of a world each get a line.</summary>
    public ItemVm? Only => Items.Count == 1 && Kind != Kind.World ? Items[0] : null;
    public bool HasOnly => Only is not null;
    public IReadOnlyList<ItemVm> Copies => HasOnly ? [] : Items;
    [ObservableProperty] bool _canAddCopy;
    [ObservableProperty] bool _canPickVariant;

    public CardVm(MainVm main, Project project, IReadOnlyList<InstalledItem> installed)
    {
        (_main, Project) = (main, project);
        Variants = project.Variants.Select(v => new Choice(v, char.ToUpper(v[0]) + v[1..].Replace('-', ' '))).ToList();
        var have = HadVariant = installed.FirstOrDefault(i => i.ProjectId == project.Id)?.Variant;
        _variant = Variants.FirstOrDefault(v => v.Value == have) ?? Variants.FirstOrDefault();
        Update();
    }

    partial void OnVariantChanged(Choice? value) => Update();

    /// <summary>The installed style when this card was made. When that changes, the card starts again from the new one.</summary>
    public string? HadVariant { get; }
    public string? InstalledVariant => _main.Installed.FirstOrDefault(i => i.ProjectId == Project.Id)?.Variant;

    public CatalogFile? File => Manager.FileFor(Project, _main.Game ?? "", Variant?.Value);

    public void Update()
    {
        var game = _main.Game ?? "";
        Status = Manager.StatusOf(Project, _main.Installed, game, Variant?.Value);
        var file = File ?? Project.Files[0];
        var have = Items.Select(i => i.Item.Version).Distinct().ToList();
        var older = Kind != Kind.World && have.Count == 1 && have[0] != file.Version && have[0] is not "" ? $" (you have {have[0]})" : "";
        Meta = $"Version {file.Version}{older}  ·  {Text.Size(file.Size)}" + (Project.GameText is "" ? "" : "  ·  " + (Project.GameText.StartsWith("Any ") ? "Any Minecraft " + Project.GameText[4..] : "Minecraft " + Project.GameText));
        Needs = _main.NeedsOf(Project, Items.Count > 0);
        Button = Status switch
        {
            Status.NotInstalled => "Install",
            Status.UpdateAvailable => Kind == Kind.World ? "Get new version" : "Update",
            Status.OtherVersion => Kind == Kind.Mod ? $"Switch to {game}" : "Switch to this",
            Status.UpToDate => "",
            _ => $"Not for {game}",
        };
        ShowButton = Status != Status.UpToDate;
        CanInstall = _main.Folder is not null && Status is Status.NotInstalled or Status.UpdateAvailable or Status.OtherVersion;
        CanAddCopy = Status == Status.UpToDate && Kind == Kind.World;
        CanPickVariant = !_main.IsPending(Key);
        if (CanPickVariant) return;
        Button = _main.IsWorking(Key) ? "Working…" : "Waiting…";
        ShowButton = true;
        CanInstall = CanAddCopy = false;
    }

    [RelayCommand] Task Install() => _main.InstallAsync(this);
    [RelayCommand] void ReadMore() => _main.Open(Project.PageUrl);
}

/// <summary>Something installed: part of its project's card, or a card of its own when it isn't from your GitHub.</summary>
public sealed partial class ItemVm(MainVm main, InstalledItem item) : ObservableObject
{
    public InstalledItem Item => item;
    public string Name => item.Name;
    public Kind Kind => item.Kind;
    public bool IsWorld => item.Kind == Kind.World;
    public bool IsMod => item.Kind == Kind.Mod;
    public bool IsPack => item.Kind == Kind.ResourcePack;
    public bool IsMap => IsWorld;
    public bool HasSwitch => item.Kind != Kind.World && item.Error is null;
    public string Origin => item.ModId == Manager.FabricApiId ? "Needed by mods" : "Not from your GitHub";
    public string Key => MainVm.KeyOf(item);
    public bool Free => !main.IsPending(Key);
    public bool Enabled { get => main.SwitchedTo(Key) ?? item.Enabled; set { if (value != Enabled) _ = main.SetEnabledAsync(item, value); } }
    public void QueueChanged() { OnPropertyChanged(nameof(Free)); OnPropertyChanged(nameof(Enabled)); }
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

    /// <summary>For a copy of a world on its project's card.</summary>
    public string Short => string.Join("  ·  ", new[]
    {
        item.FileName,
        item.Version is "" ? null : "Version " + item.Version,
        item.LastPlayed is { } t ? "Last played " + t.LocalDateTime.ToString("d") : null,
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
    public string Key => MainVm.KeyOf(problem);
    public bool Free => !main.IsPending(Key);
    public void QueueChanged() => OnPropertyChanged(nameof(Free));
    [RelayCommand] Task Fix() => main.FixAsync(problem);
}

public sealed partial class BackupVm(MainVm main, BackupEntry entry, long size) : ObservableObject
{
    public BackupEntry Entry => entry;
    public string Title => entry.Title;
    public string Detail => $"{entry.When.LocalDateTime:g}  ·  {Text.Size(size)}";
    public string RestoreLabel => entry.WorldZip is null ? "Undo" : "Restore";
    [ObservableProperty] bool _confirming;
    public bool Free => !main.IsPending("backup:" + entry.Id);
    public void QueueChanged() => OnPropertyChanged(nameof(Free));
    [RelayCommand] Task Restore() => main.RestoreAsync(entry);
    [RelayCommand] void AskDelete() => Confirming = true;
    [RelayCommand] void KeepIt() => Confirming = false;
    [RelayCommand] Task Delete() => main.DeleteBackupAsync(entry);
}

public enum Page { Home, Backups, Settings }

public sealed partial class MainVm : ObservableObject
{
    readonly Services _s;
    readonly GitHubCatalog _github;
    readonly Manager _manager;
    readonly AppSettings _settings;
    readonly bool _firstStart;
    BackupEntry? _undo;
    bool _loading;

    public IReadOnlyList<InstalledItem> Installed { get; private set; } = [];
    public Catalog? Catalog { get; private set; }

    public ObservableCollection<GameFolder> Folders { get; } = [];
    public ObservableCollection<string> Games { get; } = [];
    /// <summary>What the columns show: a <see cref="CardVm"/> for each GitHub project, then an <see cref="ItemVm"/> for anything else installed.</summary>
    public ObservableCollection<object> ModRows { get; } = [];
    public ObservableCollection<object> PackRows { get; } = [];
    public ObservableCollection<object> WorldRows { get; } = [];
    public IEnumerable<CardVm> Cards => ModRows.Concat(PackRows).Concat(WorldRows).OfType<CardVm>();
    List<ItemVm> _items = [];
    readonly Dictionary<string, CardVm> _cards = [];
    public ObservableCollection<ProblemVm> Problems { get; } = [];
    public ObservableCollection<BackupVm> BackupList { get; } = [];

    [ObservableProperty] Page _page;
    [ObservableProperty] GameFolder? _folder;
    [ObservableProperty] string? _game;
    [ObservableProperty] string _search = "";
    /// <summary>The "On this PC" filter.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowModsHelp), nameof(NoProblems))] bool _onlyHere;
    [ObservableProperty] bool _notify;
    [ObservableProperty] bool _autoUpdate;
    [ObservableProperty] string? _message;
    [ObservableProperty] bool _messageIsError;
    [ObservableProperty] bool _canUndo;
    [ObservableProperty] string? _playWarning;
    public bool CanFixAndPlay => Problems.Any(p => p.HasFix);
    [ObservableProperty] string? _warning;
    [ObservableProperty] int _updates;
    [ObservableProperty] string _updateAllText = "";
    [ObservableProperty] string? _appUpdate;
    [ObservableProperty] string _backupSummary = "";
    [ObservableProperty] bool _noCards;
    [ObservableProperty] string _noCardsText = "";

    public bool CanPlay => !IsPending("play");
    public bool CanUpdateAll => !IsPending("update-all");
    public bool CanFixAll => !IsPending("fix-all");
    public bool ManyFixes => Problems.Count(p => p.HasFix) > 1;
    public bool NoModRows => ModRows.Count == 0;
    public bool NoPackRows => PackRows.Count == 0;
    public bool NoWorldRows => WorldRows.Count == 0;
    public bool NoFolder => Folder is null;
    public bool HasFolder => Folder is not null;
    public bool NoProblems => OnlyHere && Problems.Count == 0 && HasFolder && ModsWarning is null;
    /// <summary>Why mods may not show up in the game: which entry the launcher last started.</summary>
    [ObservableProperty] string? _modsWarning;
    public bool ShowModsHelp => OnlyHere && ModsHelp is not "";
    [ObservableProperty] string _modsHelp = "";
    public bool NoBackups => BackupList.Count == 0;
    public bool HasProblems => Problems.Count > 0;
    public string HomeTab => (Updates, Problems.Count) switch
    {
        (0, 0) => "Mods & maps",
        (var u, 0) => $"Mods & maps ({Text.Count(u, "update")})",
        (0, var p) => $"Mods & maps ({Text.Count(p, "problem")})",
        var (u, p) => $"Mods & maps ({Text.Count(u, "update")}, {Text.Count(p, "problem")})",
    };
    public string About => $"Mod & Map Manager {_s.AppVersion}";

    public MainVm(Services services)
    {
        _s = services;
        _firstStart = !File.Exists(_s.SettingsFile);
        _settings = Json.Load<AppSettings>(_s.SettingsFile) ?? new AppSettings();
        if (_firstStart) _settings.CheckAtStartup = true;
        _github = new GitHubCatalog(_s.Http, Path.Combine(_s.DataDir, "catalog.json"));
        _manager = new Manager(_s.Http, new BackupStore(Path.Combine(_s.DataDir, "Backups")), _s.Watcher);
        _notify = _settings.CheckAtStartup;
        _autoUpdate = _settings.AutoUpdate;
    }

    /// <summary>The same for a file that was turned on or off meanwhile.</summary>
    public static string KeyOf(InstalledItem i) => "item:" + BasePath(i);
    public static string KeyOf(Problem p) => "fix:" + p.Title;
    static string BasePath(InstalledItem i) => i.Path.EndsWith(Scanner.Disabled) ? i.Path[..^Scanner.Disabled.Length] : i.Path;
    void Save() => Json.Save(_s.SettingsFile, _settings);

    // ---- Starting ----

    public async Task StartAsync()
    {
        FindFolders();
        SelfUpdate.CleanUp(_s.ExePath);
        string? recovered = null, updated = null;
        await Run("Starting", async (_, _) =>
        {
            var undone = await Task.Run(() =>
            {
                foreach (var f in Folders) if (!_s.Watcher.GameRunning(f)) Manager.CleanStaging(f);
                return Folders.Any(_s.Watcher.GameRunning) ? [] : _manager.Backups.Recover();
            });
            if (undone.Count > 0) recovered = $"The app was interrupted last time, so this was put back as it was: {string.Join(", ", undone)}.";
            return null;
        }, refresh: false);
        // Otherwise the new version didn't take: keep the note, so it isn't tried again and again.
        if (_settings.UpdatedTo == _s.AppVersion) { updated = $"This app was updated to version {_s.AppVersion}."; _settings.UpdatedTo = null; }
        Save();
        if (_settings.CheckAtStartup) Quietly(() => _s.SetStartup(true)); // the .exe may have been moved
        Catalog = _github.Cached(_s.GitHubUser);
        await Rescan();
        await ReadGitHub();
        // Said after the check, which starts with an empty message.
        foreach (var text in new[] { recovered, updated }) if (text is not null) AddResult(text, MessageIsError && Message is not null);
        if (_firstStart) AddResult("Welcome! When Windows starts, the app checks whether there's something new. You can turn that off in Settings.", MessageIsError && Message is not null);
        await AutoUpdateApp();
    }

    void Quietly(Action a) { try { a(); } catch (Exception e) { _s.Log(e); } }

    void FindFolders()
    {
        var list = _s.Finder.Find(_settings.CustomFolders);
        _loading = true;
        Folders.Clear();
        foreach (var f in list) Folders.Add(f);
        Folder = Folders.FirstOrDefault(f => f.Path == _settings.Folder) ?? Folders.FirstOrDefault();
        _loading = false;
    }

    [RelayCommand]
    async Task CheckGitHub()
    {
        if (await ReadGitHub()) await AutoUpdateApp();
    }

    Task<bool> ReadGitHub() => Run("Checking GitHub", async (_, ct) =>
    {
        Catalog = await _github.FetchAsync(_s.GitHubUser, ct);
        AfterCatalog();
        return null;
    }, keys: "check");

    void AfterCatalog()
    {
        Warning = Catalog?.Warning;
        AppUpdate = SelfUpdate.IsNewer(Catalog?.App, _s.AppVersion) ? $"Version {Catalog!.App!.Version} of this app is available." : null;
    }

    /// <summary>The repository with your projects, or your list of repositories when there are several.</summary>
    [RelayCommand]
    void OpenGitHub() => Open((Catalog?.Projects ?? []).Select(p => p.Repo).Distinct().ToList() is [var only] ? $"https://github.com/{only}" : $"https://github.com/{_s.GitHubUser}?tab=repositories");

    // ---- Showing things ----

    bool _fabricReady;

    /// <summary>For example "Needs Fabric ✓ and Fabric API  ·  added for you when you install".</summary>
    internal string NeedsOf(Project project, bool here)
    {
        if (project.Needs is not { } needs) return "";
        var note = project.NeedsNote is { } n ? "  ·  " + char.ToUpper(n[0]) + n[1..] : "";
        if (needs.Count == 0) return "Needs only Minecraft" + note;
        // Null: not something this app can look for.
        bool? Have(string need) => Folder is null ? null : need switch
        {
            "Fabric" => _fabricReady,
            "Fabric API" => Installed.Any(i => i.ModId == Manager.FabricApiId && i.Enabled),
            _ => null,
        };
        var names = needs.Select(x => Have(x) == true ? x + " ✓" : x).ToList();
        var text = "Needs " + (names.Count == 1 ? names[0] : string.Join(", ", names.SkipLast(1)) + " and " + names[^1]);
        var missing = needs.Where(x => Have(x) == false).ToList();
        var how = here || missing.Count == 0 ? ""
            : missing.Contains("Fabric") && Folder!.LauncherRoot is null ? "  ·  Choose Fabric in your launcher first"
            : "  ·  Added for you when you install";
        return text + how + note;
    }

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

        // Worlds with the last played one first, the rest by name.
        _items = items.OrderByDescending(i => i.Kind == Kind.World ? i.LastPlayed : null).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase).Select(i => new ItemVm(this, i)).ToList();
        Fill(BackupList, backups.Select(b => new BackupVm(this, b.Entry, b.Size)));
        BackupSummary = backups.Count == 0 ? "" : $"{Text.Count(backups.Count, "backup")}, {Text.Size(backups.Sum(b => b.Size))} in total. Deleting old ones frees up space.";
        ShowForGame();
    }

    /// <summary>Everything that depends on the chosen Minecraft version.</summary>
    void ShowForGame()
    {
        Fill(Problems, Folder is null ? [] : ProblemChecker.Check(_manager, Folder, Installed, Game, Catalog).Select(p => new ProblemVm(this, p)));
        (ModsHelp, ModsWarning) = AboutLastStart();
        if (PlayWarning is not null) PlayWarning = WhatIsWrong();
        _fabricReady = Folder is not null && (Folder.LauncherRoot is { } root ? Game is not null && Fabric.IsReady(root, Game, []) : Folder.Loader is "fabric" or "quilt");
        ShowCards();
        var updates = AllUpdates();
        Updates = updates.Count;
        UpdateAllText = $"Update all ({updates.Count})";
        foreach (var n in new[] { nameof(ShowModsHelp), nameof(ManyFixes), nameof(CanFixAndPlay), nameof(NoFolder), nameof(HasFolder), nameof(NoProblems), nameof(HasProblems), nameof(NoBackups), nameof(HomeTab) }) OnPropertyChanged(n);
    }

    /// <summary>Did the mods load? Minecraft's own log of the last start tells.</summary>
    (string Help, string? Warning) AboutLastStart()
    {
        var mods = _items.Where(m => m.IsMod && m.Item.Enabled && m.Item.Loader is "fabric").Select(m => m.Item).ToList();
        if (Folder is null || Game is null || mods.Count == 0) return ("", null);
        const string everywhere = "Mods work in every world and map, whenever Minecraft is started with Fabric.";
        if (LastStart.Read(Folder) is not { } last || last.BeforeModsChanged(Folder))
            return ($"{everywhere} Minecraft hasn't been started from this folder since your mods changed. If you did play since then, your launcher uses another folder: choose that one at the top right.", null);
        var when = $"the last time you played ({last.When.LocalDateTime:g})";
        var how = Folder.LauncherRoot is null ? $"Use a Fabric profile for Minecraft {Game} in your launcher."
            : $"In the Minecraft Launcher, open the list next to the Play button and choose the entry that starts with \"Fabric\" and has {Game}.";
        if (last.Loader is null) return ("", $"Your mods weren't loaded {when}: Minecraft was started without Fabric. {how}");
        if (last.Game != Game) return ("", $"Minecraft {last.Game} was started {when}, but {Game} is chosen at the top. {how} Or choose {last.Game} at the top.");
        var missing = mods.Where(m => m.ModId is not null && last.Mods.Count > 0 && !last.Mods.Contains(m.ModId)).Select(m => m.Name).ToList();
        if (missing.Count > 0) return ("", $"Not loaded {when}: {string.Join(", ", missing)}. Start Minecraft again. If it stays like this, remove and install {(missing.Count == 1 ? "it" : "them")} again.");
        return ($"All your mods were loaded {when}. They work in every world and map.", null);
    }

    void ShowCards()
    {
        var all = Catalog?.Projects ?? [];
        var search = Search.Trim();
        bool Match(params string[] texts) => search is "" || texts.Any(t => t.Contains(search, StringComparison.OrdinalIgnoreCase));
        var cards = all.Select(CardFor).Where(c => (c.Here || !OnlyHere) && Match([c.Name, c.Description, .. c.Items.Select(i => i.Name)])).ToList();
        var known = all.Select(p => p.Id).ToHashSet();
        var others = _items.Where(i => (i.Item.ProjectId is not { } id || !known.Contains(id)) && Match(i.Name, i.Item.FileName)).ToList();
        Show(ModRows, Kind.Mod);
        Show(PackRows, Kind.ResourcePack);
        Show(WorldRows, Kind.World);
        // With the filter on, empty columns stay: they have the links to the folders.
        NoCards = cards.Count + others.Count == 0 && (search is not "" || !OnlyHere) && Catalog is not null;
        NoCardsText = search is "" ? "No Minecraft mods, resource packs or worlds were found on this GitHub profile." : "Nothing matches.";
        foreach (var n in new[] { nameof(NoModRows), nameof(NoPackRows), nameof(NoWorldRows) }) OnPropertyChanged(n);

        void Show(ObservableCollection<object> to, Kind kind) =>
            Sync(to, [.. cards.Where(c => c.Kind == kind), .. others.Where(i => i.Kind == kind)]);
    }

    /// <summary>Changes only what's different, so cards stay where they are: you may be clicking one while the queue is running.</summary>
    static void Sync(ObservableCollection<object> to, List<object> want)
    {
        for (var i = to.Count - 1; i >= 0; i--) if (!want.Contains(to[i])) to.RemoveAt(i);
        for (var i = 0; i < want.Count; i++)
        {
            if (i < to.Count && to[i] == want[i]) continue;
            var at = to.IndexOf(want[i]);
            if (at < 0) to.Insert(i, want[i]); else to.Move(at, i);
        }
    }

    CardVm CardFor(Project p)
    {
        var card = _cards.GetValueOrDefault(p.Id);
        if (card is null || card.Project != p || card.HadVariant != card.InstalledVariant)
        {
            var made = _cards[p.Id] = new CardVm(this, p, Installed);
            // The list was read again from GitHub: keep the style you picked.
            if (card?.Variant is { } picked && card.HadVariant == made.HadVariant) made.Variant = made.Variants.FirstOrDefault(v => v == picked) ?? made.Variant;
            card = made;
        }
        var items = _items.Where(i => i.Item.ProjectId == p.Id).ToList();
        if (!card.Items.SequenceEqual(items)) card.Items = items;
        card.Update();
        return card;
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
    partial void OnOnlyHereChanged(bool value) => ShowCards();
    [RelayCommand] void ShowEverything() => OnlyHere = false;
    [RelayCommand] void ShowOnThisPc() => OnlyHere = true;
    partial void OnPageChanged(Page value) { if (Idle) Dismiss(); }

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
        _settings.CheckAtStartup = value;
        Save();
        Quietly(() => _s.SetStartup(value));
    }

    partial void OnAutoUpdateChanged(bool value)
    {
        _settings.AutoUpdate = value;
        Save();
        if (value) _ = AutoUpdateApp();
    }

    [RelayCommand] void Go(Page page) => Page = page;
    public void Open(string target) => Quietly(() => _s.Open(target));
    [RelayCommand]
    void OpenKindFolder(Kind kind)
    {
        if (Folder is null) return;
        var path = kind switch { Kind.Mod => Folder.Mods, Kind.ResourcePack => Folder.ResourcePacks, _ => Folder.Saves };
        Quietly(() => { Directory.CreateDirectory(path); _s.Open(path); }); // Minecraft only makes these when it needs them
    }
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

    // A job may have to wait for others, so each one looks up what it's about again when its turn comes.

    public Task InstallAsync(CardVm card)
    {
        var (folder, game, before, variant, id) = (Folder!, Game ?? "", card.Status, card.Variant?.Value, card.Project.Id);
        return Run($"{(before == Status.UpdateAvailable && card.Kind != Kind.World ? "Updating" : "Installing")} {card.Name}", async (p, ct) =>
        {
            var project = Catalog?.Projects.FirstOrDefault(x => x.Id == id) ?? card.Project;
            if (before != Status.UpToDate && Manager.StatusOf(project, Installed, game, variant) == Status.UpToDate) return null; // "Update all" already did it
            var file = Manager.FileFor(project, game, variant) ?? throw new UserError($"{project.Name} has no file for Minecraft {game}.");
            return await _manager.InstallAsync(folder, project, file, game, Catalog, p, ct);
        }, keys: card.Key);
    }

    [RelayCommand]
    Task UpdateAll()
    {
        var game = Game ?? "";
        return Run("Updating everything", async (p, ct) =>
        {
            var updates = AllUpdates();
            if (updates.Count == 0) return null;
            var done = new List<string>();
            foreach (var c in updates)
                try { await _manager.InstallAsync(Folder!, c.Project, c.File!, game, Catalog, p, ct); done.Add(c.Name); }
                catch (OperationCanceledException) when (done.Count > 0) { return $"Cancelled. Already updated: {string.Join(", ", done)}."; }
                catch (UserError e) when (done.Count > 0) { throw new UserError($"{e.Message} Already updated: {string.Join(", ", done)}.", e); }
            return $"Updated {string.Join(", ", done)}.";
        }, keys: ["update-all", .. AllUpdates().Select(c => c.Key)]);
    }

    /// <summary>The item as it is now: an earlier job may have updated it, turned it off or removed it.</summary>
    InstalledItem Now(InstalledItem item) =>
        Installed.FirstOrDefault(i => i.Kind == item.Kind && GameFolderFinder.PathComparer.Equals(BasePath(i), BasePath(item)))
        ?? Installed.FirstOrDefault(i => i.Kind == Kind.Mod && item.Kind == Kind.Mod && i.ModId is not null && i.ModId == item.ModId)
        ?? throw new UserError($"{item.Name} isn't there any more, so nothing was changed.");

    public async Task RemoveAsync(InstalledItem item)
    {
        BackupEntry? entry = null;
        if (!await Run($"Removing {item.Name}", async (_, _) => { entry = await _manager.RemoveAsync(Folder!, [Now(item)]); return $"{item.Name} was moved to Backups."; }, keys: KeyOf(item))) return;
        if (_results.Count != 1) return; // with several results, it wouldn't be clear what "Undo" is about
        _undo = entry;
        CanUndo = entry is not null;
    }

    [RelayCommand] Task Undo() => _undo is { } e ? RestoreAsync(e) : Task.CompletedTask;

    public Task SetEnabledAsync(InstalledItem item, bool on) => Run($"Turning {(on ? "on" : "off")} {item.Name}", async (_, _) =>
    {
        var now = Now(item);
        if (now.Enabled != on) await _manager.SetEnabledAsync(Folder!, now, on);
        return null;
    }, turnOn: on, keys: KeyOf(item));

    public Task BackUpAsync(InstalledItem item) => Run($"Backing up {item.Name}", async (p, ct) =>
    {
        await _manager.BackUpWorldAsync(Folder!, Now(item), p, ct);
        return $"{item.Name} is backed up. You'll find it under Backups.";
    }, keys: KeyOf(item));

    Task FixAsync(string text, IReadOnlyList<Problem> problems, params string[] keys) => Run(text, async (p, ct) =>
    {
        var fixedOnes = new List<Problem>();
        foreach (var title in problems.Select(x => x.Title))
        {
            // Something earlier in the queue may have solved it already.
            if (Problems.FirstOrDefault(x => x.Title == title)?.Problem is not { Fix: { } fix } now) continue;
            await fix(p, ct);
            fixedOnes.Add(now);
        }
        return fixedOnes.Count switch { 0 => null, 1 => $"Fixed: {fixedOnes[0].Title}.", var n => $"Fixed {Text.Count(n, "problem")}." };
    }, keys: keys);

    public Task FixAsync(Problem problem) => FixAsync($"Fixing: {problem.Title}", [problem], KeyOf(problem));

    [RelayCommand]
    Task FixAll()
    {
        var all = Problems.Where(p => p.HasFix).Select(p => p.Problem).ToList();
        return FixAsync("Fixing all problems", all, ["fix-all", .. all.Select(KeyOf)]);
    }

    public Task RestoreAsync(BackupEntry entry) => Run($"Restoring: {entry.Title}", async (p, ct) => await _manager.RestoreAsync(entry, p, ct), keys: "backup:" + entry.Id);

    public Task DeleteBackupAsync(BackupEntry entry) => Run($"Deleting the backup: {entry.Title}", async (_, _) =>
    {
        await Task.Run(() =>
        {
            try { _manager.Backups.Delete(entry); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new UserError("Windows didn't allow this backup to be deleted. Close any open folders and try again.", e); }
        });
        return "The backup was deleted.";
    }, keys: "backup:" + entry.Id);

    /// <summary>Opens the launcher that belongs to the chosen folder. In the queue too, so everything you asked for before it is ready first.</summary>
    [RelayCommand] Task Play() => Play(false);
    [RelayCommand] Task PlayAnyway() => Play(true);
    [RelayCommand] void NotNow() => PlayWarning = null;

    /// <summary>Fixes come first in the queue. If something is left after that, Play says so again.</summary>
    [RelayCommand]
    Task FixAndPlay()
    {
        _ = FixAll();
        return Play(false);
    }

    /// <summary>What to know before playing. Null when all is well.</summary>
    string? WhatIsWrong()
    {
        if (Problems.Count == 0) return null;
        var more = Problems.Count - 3;
        return $"Before you play, there {(Problems.Count == 1 ? "is 1 problem" : $"are {Problems.Count} problems")}: {string.Join("; ", Problems.Take(3).Select(p => p.Title))}{(more > 0 ? $"; and {more} more" : "")}. Mods may not work, or Minecraft may not start.";
    }

    Task Play(bool anyway)
    {
        PlayWarning = null;
        if (Folder is not { } folder) return Task.CompletedTask;
        var game = Game ?? "";
        return Run("Opening Minecraft", async (_, _) =>
        {
            await Rescan(); // files may have been changed outside the app
            if (!anyway && WhatIsWrong() is { } wrong) { Page = Page.Home; PlayWarning = wrong; return null; }
            return await Task.Run(() => OpenLauncher(folder, game));
        }, refresh: false, keys: "play");
    }

    string OpenLauncher(GameFolder folder, string game)
    {
        if (_s.Watcher.GameRunning(folder)) throw new UserError("Minecraft is already running.");
        var (app, arguments, next) = folder switch
        {
            { LauncherRoot: not null } => ("Minecraft Launcher", null, Fabric.PickEntry(folder, game, _s.Watcher.LauncherRunning()) is { } entry
                ? $"Check that \"{entry}\" is chosen next to the Play button, then press Play." : "Press Play there."),
            // Prism keeps the game in a folder inside the instance, and starts an instance by its folder's name.
            { Launcher: LauncherKind.Prism } => ("Prism Launcher", (string?)$"--launch \"{Path.GetFileName(Path.GetDirectoryName(folder.Path))}\"", $"It starts \"{folder.Name}\"."),
            { Launcher: LauncherKind.CurseForge } => ("CurseForge", null, $"Press Play on \"{folder.Name}\" there."),
            { Launcher: LauncherKind.Modrinth } => ("Modrinth App", null, $"Press Play on \"{folder.Name}\" there."),
            _ => throw new UserError("The app doesn't know which launcher this folder belongs to. Start Minecraft from that launcher."),
        };
        if (!_s.OpenApp(app, arguments)) throw new UserError($"{app} wasn't found in the Start menu. Open it yourself, or install it first.");
        return $"{app} is opening. {next}";
    }

    [RelayCommand]
    async Task UpdateApp()
    {
        if (Catalog?.App is not { } release) return;
        var done = Run("Updating the app", async (p, ct) => { await SelfUpdate.ApplyAsync(_s.Http, release, _s.ExePath, p, ct); return null; }, refresh: false, keys: "app");
        if (await done) await StartNewVersion(release);
    }

    async Task StartNewVersion(AppRelease release)
    {
        if (Busy) await _drained.Task; // finish what was asked for meanwhile, then start again
        _settings.UpdatedTo = release.Version;
        Save();
        _s.Restart();
    }

    /// <summary>The newer version to install without asking, if there is one. Only a download that can be checked is used.</summary>
    AppRelease? AutomaticUpdate => _settings.AutoUpdate && SelfUpdate.IsNewer(Catalog?.App, _s.AppVersion) && Catalog!.App!.Sha256 is not null
        && Catalog.App.Version != _settings.UpdatedTo ? Catalog.App : null;

    /// <summary>Updates the app by itself. When that doesn't work, "Update the app" stays at the top, and the next start tries again.</summary>
    async Task AutoUpdateApp()
    {
        if (AutomaticUpdate is not { } release) return;
        var said = Message;
        var bad = MessageIsError;
        var replaced = false;
        await Run($"Updating this app to version {release.Version}", async (p, ct) =>
        {
            try { await SelfUpdate.ApplyAsync(_s.Http, release, _s.ExePath, p, ct); replaced = true; }
            catch (Exception e) when (!ct.IsCancellationRequested) { _s.Log(e); }
            return null;
        }, refresh: false, keys: "app");
        if (replaced) await StartNewVersion(release);
        else if (said is not null && Message is null) Say(said, bad);
    }

    // ---- Notifications ----

    /// <summary>For the check at Windows start: what's new, or null when there's nothing to say.</summary>
    public async Task<string?> NewsAsync()
    {
        if (!_settings.CheckAtStartup) return null;
        var user = _s.GitHubUser;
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
        if (AutomaticUpdate is { } release)
            try
            {
                await SelfUpdate.ApplyAsync(_s.Http, release, _s.ExePath, null, CancellationToken.None);
                _settings.UpdatedTo = release.Version;
                Save();
            }
            catch (Exception e) { _s.Log(e); }
        if (SelfUpdate.IsNewer(Catalog.App, _s.AppVersion) && Catalog.App!.Version != _settings.UpdatedTo) news.Add($"A new version of this app ({Catalog.App!.Version})");
        var text = string.Join("\n", news);
        if (text is "" || text == _settings.LastNotified) return null;
        _settings.LastNotified = text;
        Save();
        return text;
    }
}
