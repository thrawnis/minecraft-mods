namespace ModMapManager.Core;

public sealed class AppSettings
{
    public string? Folder { get; set; }
    public List<string> CustomFolders { get; set; } = [];
    /// <summary>The Minecraft version picked for each game folder.</summary>
    public Dictionary<string, string> GameVersions { get; set; } = [];
    /// <summary>Check for updates when Windows starts.</summary>
    public bool CheckAtStartup { get; set; }
    /// <summary>What the last notification was about, so the same news isn't shown twice.</summary>
    public string? LastNotified { get; set; }
    /// <summary>Replace this app with a newer version without asking.</summary>
    public bool AutoUpdate { get; set; } = true;
    /// <summary>The version the app was just replaced with: said once at the next start.</summary>
    public string? UpdatedTo { get; set; }
}

/// <summary>Replaces the running .exe with a newer one: Windows allows renaming a running program, not overwriting it.</summary>
public static class SelfUpdate
{
    public static bool IsNewer(AppRelease? release, string current) => release is not null && Ver.Compare(release.Version, current) > 0;

    public static async Task ApplyAsync(HttpClient http, AppRelease release, string exe, IProgress<Progress>? progress, CancellationToken ct)
    {
        string fresh = exe + ".new", old = exe + ".old";
        try
        {
            await new Downloader(http).DownloadAsync(release.Url, fresh, release.Size, release.Sha256, null, "the app update", progress, ct);
            FileOps.Delete(old);
            File.Move(exe, old);
            try { File.Move(fresh, exe); }
            catch { File.Move(old, exe); throw; }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new UserError("The app couldn't replace itself. Move it to a folder you can change, such as Documents, or download the new version from GitHub.", e);
        }
        finally
        {
            try { FileOps.Delete(fresh); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    public static void CleanUp(string exe)
    {
        try { FileOps.Delete(exe + ".old"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
