using System.IO.Compression;

namespace ModMapManager.Core;

public static class FileOps
{
    public static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    public static long SizeOf(string path)
    {
        if (File.Exists(path)) return new FileInfo(path).Length;
        if (!Directory.Exists(path)) return 0;
        long n = 0;
        foreach (var f in new DirectoryInfo(path).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint })) n += f.Length;
        return n;
    }

    /// <summary>Moves a file or folder. Across drives it copies everything, checks it, and only then deletes the original.</summary>
    public static void Move(string from, string to)
    {
        if (Exists(to)) throw new IOException($"{to} already exists");
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        var sameDrive = string.Equals(Path.GetPathRoot(Path.GetFullPath(from)), Path.GetPathRoot(Path.GetFullPath(to)), StringComparison.OrdinalIgnoreCase);
        if (File.Exists(from) && sameDrive) { File.Move(from, to); return; }
        if (sameDrive)
            try { Directory.Move(from, to); return; }
            catch (IOException) when (!OperatingSystem.IsWindows() && Directory.Exists(from) && !Directory.Exists(to)) { } // another file system: copy
        Downloader.EnsureSpace(to, SizeOf(from));
        try { Copy(from, to); }
        catch { Delete(to); throw; }
        if (SizeOf(from) != SizeOf(to)) { Delete(to); throw new IOException($"Copying {from} to another drive didn't work"); }
        try { Delete(from); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Copy(to, from, onlyMissing: true); // something is in use: put back what was already deleted
            Delete(to);
            throw;
        }
    }

    public static void Copy(string from, string to, bool onlyMissing = false)
    {
        if (File.Exists(from))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            if (!onlyMissing || !File.Exists(to)) File.Copy(from, to);
            return;
        }
        Directory.CreateDirectory(to);
        foreach (var e in new DirectoryInfo(from).EnumerateFileSystemInfos())
            if (e.LinkTarget is null) Copy(e.FullName, Path.Combine(to, e.Name), onlyMissing);
    }

    public static void Delete(string path)
    {
        if (File.Exists(path))
        {
            File.SetAttributes(path, FileAttributes.Normal);
            File.Delete(path);
        }
        else if (Directory.Exists(path))
        {
            foreach (var f in new DirectoryInfo(path).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
                if (f.IsReadOnly) f.IsReadOnly = false;
            Directory.Delete(path, true);
        }
    }

    /// <summary>A name that isn't taken: "World", "World (2)", "World (3)"…</summary>
    public static string FreeName(string dir, string name)
    {
        var path = Path.Combine(dir, name);
        for (var i = 2; Exists(path); i++) path = Path.Combine(dir, $"{name} ({i})");
        return path;
    }

    /// <summary>Unzips a world. Refuses files that would land outside the target folder.</summary>
    public static void Unzip(string zipFile, string target, string label, IProgress<Progress>? progress, CancellationToken ct)
    {
        try
        {
            using var zip = ZipFile.OpenRead(zipFile);
            var total = zip.Entries.Sum(e => e.Length);
            Downloader.EnsureSpace(target, total);
            var root = Path.GetFullPath(target) + Path.DirectorySeparatorChar;
            Directory.CreateDirectory(root);
            long done = 0, last = 0;
            foreach (var e in zip.Entries)
            {
                ct.ThrowIfCancellationRequested();
                var path = Path.GetFullPath(Path.Combine(root, e.FullName));
                if (!path.StartsWith(root, StringComparison.Ordinal)) throw new UserError($"{label} contains an unsafe file path, so it wasn't installed.");
                if (e.FullName.EndsWith('/') || e.FullName.EndsWith('\\')) { Directory.CreateDirectory(path); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                e.ExtractToFile(path);
                done += e.Length;
                if (Environment.TickCount64 - last < 100) continue;
                last = Environment.TickCount64;
                progress?.Report(new Progress($"Unpacking {label}", total > 0 ? (double)done / total : null));
            }
        }
        catch (InvalidDataException e) { throw new UserError($"{label} is damaged and couldn't be unpacked. Nothing was changed.", e); }
    }

    public static void Zip(string dir, string zipFile, string label, IProgress<Progress>? progress, CancellationToken ct)
    {
        var files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories);
        var total = files.Sum(f => new FileInfo(f).Length);
        Downloader.EnsureSpace(zipFile, total);
        Directory.CreateDirectory(Path.GetDirectoryName(zipFile)!);
        long done = 0, last = 0;
        using var zip = ZipFile.Open(zipFile, ZipArchiveMode.Create);
        foreach (var f in files)
        {
            ct.ThrowIfCancellationRequested();
            var rel = Path.GetRelativePath(dir, f).Replace('\\', '/');
            if (rel != "session.lock") zip.CreateEntryFromFile(f, Path.GetFileName(dir) + "/" + rel, CompressionLevel.Fastest);
            done += new FileInfo(f).Length;
            if (Environment.TickCount64 - last < 100) continue;
            last = Environment.TickCount64;
            progress?.Report(new Progress($"Backing up {label}", total > 0 ? (double)done / total : null));
        }
    }
}
