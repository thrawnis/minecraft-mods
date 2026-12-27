using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Win32;
using ModMapManager.Core;

namespace ModMapManager.App;

/// <summary>Everything outside the app that it touches, in one place so tests can swap it.</summary>
public sealed class Services
{
    /// <summary>The GitHub profile this app is for. Change it here to use the app with another one.</summary>
    public string GitHubUser { get; init; } = "thrawnis";
    public required string DataDir { get; init; }
    public required HttpClient Http { get; init; }
    public required GameFolderFinder Finder { get; init; }
    public required IGameWatcher Watcher { get; init; }
    public Action<string> Open { get; init; } = OpenInWindows;
    /// <summary>Opens an installed app by its name in the Start menu. False when it isn't there.</summary>
    public Func<string, string?, bool> OpenApp { get; init; } = StartMenu.Open;
    public Action<bool> SetStartup { get; init; } = Startup.Set;
    public Func<Task<string?>> PickFolder { get; set; } = () => Task.FromResult<string?>(null);
    public Action Restart { get; set; } = () => { };
    public string ExePath { get; init; } = Environment.ProcessPath ?? "";
    public string AppVersion { get; init; } = typeof(Services).Assembly.GetName().Version!.ToString(3);
    public string SettingsFile => Path.Combine(DataDir, "settings.json");

    public static Services ForThisPc()
    {
        var http = new HttpClient(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(15), AutomaticDecompression = System.Net.DecompressionMethods.All }) { Timeout = TimeSpan.FromSeconds(60) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("mod-map-manager");
        return new Services
        {
            DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ModMapManager"),
            Http = http, Finder = GameFolderFinder.ForThisPc(), Watcher = new GameWatcher(),
        };
    }

    public void Log(Exception e)
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            var file = Path.Combine(DataDir, "errors.log");
            if (File.Exists(file) && new FileInfo(file).Length > 1 << 20) File.Delete(file);
            File.AppendAllText(file, $"{DateTime.Now:s} {AppVersion}\n{e}\n\n");
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
    }

    static void OpenInWindows(string target)
    {
        // Only web pages and existing folders: never run a file.
        if (!target.StartsWith("https://") && !Directory.Exists(target)) return;
        using var p = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
    }
}

/// <summary>Finds apps the way the Start menu does, so it works for apps from the Microsoft Store as well.</summary>
public static class StartMenu
{
    public static bool Open(string name, string? arguments)
    {
        if (!OperatingSystem.IsWindows()) return false;
        var opened = false;
        Exception? error = null;
        var thread = new Thread(() => { try { opened = OperatingSystem.IsWindows() && OpenInWindows(name, arguments); } catch (Exception e) { error = e; } });
        thread.SetApartmentState(ApartmentState.STA); // the Windows shell asks for this
        thread.Start();
        thread.Join();
        return error is null ? opened : throw new UserError($"{name} couldn't be started. Open it yourself from the Start menu.", error);
    }

    [SupportedOSPlatform("windows")]
    static bool OpenInWindows(string name, string? arguments)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true)!)!;
        foreach (var app in shell.NameSpace("shell:AppsFolder").Items())
        {
            if (!string.Equals((string)app.Name, name, StringComparison.OrdinalIgnoreCase)) continue;
            // Only the program itself can be told what to do; its Start menu entry just opens it.
            var exe = arguments is null ? null : app.ExtendedProperty("System.Link.TargetParsingPath") as string;
            using var p = File.Exists(exe)
                ? Process.Start(new ProcessStartInfo(exe!, arguments!) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) })
                : Process.Start(new ProcessStartInfo("explorer.exe", $"\"shell:AppsFolder\\{(string)app.Path}\""));
            return true;
        }
        return false;
    }
}

/// <summary>Checking for news when Windows starts, for this Windows user only.</summary>
public static class Startup
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "ModMapManager";
    public const string Argument = "--background";

    public static void Set(bool on) { if (OperatingSystem.IsWindows()) SetWindows(on); }

    [SupportedOSPlatform("windows")]
    static void SetWindows(bool on)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on) key.SetValue(Name, $"\"{Environment.ProcessPath}\" {Argument}");
        else key.DeleteValue(Name, false);
    }
}
