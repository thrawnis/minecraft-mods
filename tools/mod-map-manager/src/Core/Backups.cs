namespace ModMapManager.Core;

public sealed record MovedFile(string From, string Stored);

/// <summary>One change the app made (or one world copy), with everything needed to undo it.</summary>
public sealed class BackupEntry
{
    public string Id { get; set; } = "";
    public DateTimeOffset When { get; set; }
    public string Title { get; set; } = "";
    public string Folder { get; set; } = "";
    /// <summary>False while the change is still running: found at the next start, it means the app was interrupted.</summary>
    public bool Finished { get; set; }
    public List<MovedFile> Added { get; set; } = [];
    public List<MovedFile> Removed { get; set; } = [];
    public List<string> PacksOn { get; set; } = [];
    public List<string> PacksOff { get; set; } = [];
    /// <summary>For a world copy: the name of the zip next to this entry.</summary>
    public string? WorldZip { get; set; }
    public string? WorldName { get; set; }
}

/// <summary>Keeps everything the app replaces or removes, so any change can be undone.</summary>
public sealed class BackupStore(string root)
{
    public string Root => root;
    string EntryFile(string id) => Path.Combine(root, id, "entry.json");
    public string DirOf(BackupEntry e) => Path.Combine(root, e.Id);

    public List<BackupEntry> List() =>
        Directory.Exists(root)
            ? Directory.GetDirectories(root).Select(d => Json.Load<BackupEntry>(Path.Combine(d, "entry.json"))).OfType<BackupEntry>()
                .Where(e => e.Finished).OrderByDescending(e => e.When).ThenByDescending(e => e.Id).ToList()
            : [];

    public long SizeOf(BackupEntry e) => FileOps.SizeOf(DirOf(e));

    public BackupEntry New(string title, string folder)
    {
        var id = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss");
        for (var i = 2; Directory.Exists(Path.Combine(root, id)); i++) id = $"{DateTime.Now:yyyy-MM-dd HH-mm-ss} {i}";
        Directory.CreateDirectory(Path.Combine(root, id));
        return new BackupEntry { Id = id, When = DateTimeOffset.Now, Title = title, Folder = folder };
    }

    public void Save(BackupEntry e) => Json.Save(EntryFile(e.Id), e);
    public void Delete(BackupEntry e) => FileOps.Delete(DirOf(e));

    /// <summary>Puts things back if the app was closed or crashed in the middle of a change. Returns what was undone.</summary>
    public List<string> Recover()
    {
        var undone = new List<string>();
        if (!Directory.Exists(root)) return undone;
        foreach (var d in Directory.GetDirectories(root))
            if (Json.Load<BackupEntry>(Path.Combine(d, "entry.json")) is { Finished: false } e)
            {
                try
                {
                    Change.Rollback(e);
                    Delete(e);
                    if (e.Added.Count + e.Removed.Count > 0) undone.Add(e.Title);
                }
                catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } // still in use: try again next time
            }
        return undone;
    }
}

/// <summary>
/// A set of file changes that either all happen or are all undone. Each step is written down before it is
/// taken, so an interrupted change can be rolled back at the next start.
/// </summary>
public sealed class Change : IDisposable
{
    readonly BackupStore _store;
    readonly GameFolder _folder;
    readonly BackupEntry _entry;
    bool _done;

    public Change(BackupStore store, GameFolder folder, string title)
    {
        (_store, _folder) = (store, folder);
        _entry = store.New(title, folder.Path);
        _store.Save(_entry);
    }

    /// <summary>Takes a file or folder out of the game, into the backup.</summary>
    public void Remove(string path)
    {
        var step = new MovedFile(path, Path.Combine(_store.DirOf(_entry), "files", _entry.Removed.Count.ToString(), Path.GetFileName(path)));
        _entry.Removed.Add(step);
        _store.Save(_entry);
        FileOps.Move(step.From, step.Stored);
    }

    /// <summary>Puts a prepared file or folder into the game.</summary>
    public void Add(string source, string target)
    {
        if (FileOps.Exists(target)) throw new IOException($"{target} already exists");
        _entry.Added.Add(new MovedFile(target, source));
        _store.Save(_entry);
        FileOps.Move(source, target);
    }

    public bool Packs(IReadOnlyCollection<string> on, IReadOnlyCollection<string> off)
    {
        var now = PackOptions.Read(_folder);
        _entry.PacksOn = on.Where(p => !now.Contains("file/" + p)).ToList();
        _entry.PacksOff = off.Where(p => now.Contains("file/" + p)).ToList();
        _store.Save(_entry);
        return PackOptions.Change(_folder, on, off);
    }

    public BackupEntry Commit()
    {
        _entry.Finished = true;
        _store.Save(_entry);
        _done = true;
        return _entry;
    }

    public void Dispose()
    {
        if (_done) return;
        Rollback(_entry);
        _store.Delete(_entry);
    }

    internal static void Rollback(BackupEntry e)
    {
        foreach (var a in Enumerable.Reverse(e.Added))
            if (FileOps.Exists(a.From) && !FileOps.Exists(a.Stored)) FileOps.Move(a.From, a.Stored);
        foreach (var r in Enumerable.Reverse(e.Removed))
            if (FileOps.Exists(r.Stored))
                if (!FileOps.Exists(r.From)) FileOps.Move(r.Stored, r.From);
                else FileOps.Copy(r.Stored, r.From, onlyMissing: true); // interrupted while moving to another drive
        PackOptions.Change(new GameFolder("", LauncherKind.Custom, e.Folder, null, null), e.PacksOff, e.PacksOn);
    }
}
