using System.Diagnostics;

namespace ModMapManager.Core;

public interface IGameWatcher
{
    bool GameRunning(GameFolder folder);
    bool LauncherRunning();
}

/// <summary>Notices a running Minecraft, so files aren't changed underneath it.</summary>
public sealed class GameWatcher : IGameWatcher
{
    public bool GameRunning(GameFolder folder)
    {
        if (OperatingSystem.IsWindows())
            foreach (var p in Process.GetProcesses())
                using (p)
                    try { if (p.ProcessName is "javaw" or "java" && p.MainWindowTitle.StartsWith("Minecraft", StringComparison.OrdinalIgnoreCase)) return true; }
                    catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        return Directory.Exists(folder.Saves) && Directory.GetDirectories(folder.Saves).Any(WorldOpen);
    }

    /// <summary>Minecraft keeps session.lock open for as long as a world is being played.</summary>
    static bool WorldOpen(string world)
    {
        var file = Path.Combine(world, "session.lock");
        if (!File.Exists(file)) return false;
        try { using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None); return false; }
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return false; }
    }

    public bool LauncherRunning() => OperatingSystem.IsWindows() && new[] { "MinecraftLauncher", "Minecraft" }.Any(n =>
    {
        var all = Process.GetProcessesByName(n);
        foreach (var p in all) p.Dispose();
        return all.Length > 0;
    });
}
