using System.Diagnostics;
using Avalonia;

namespace ModMapManager.App;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Two copies working on the same files would get in each other's way.
        using var single = new Mutex(false, "ModMapManager.Main");
        var background = args.Contains(Startup.Argument);
        if (!background)
            try { if (!single.WaitOne(args.Contains("--restarted") ? 15000 : 0)) { ShowRunning(); return 0; } }
            catch (AbandonedMutexException) { } // the other copy crashed: this one takes over
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont();

    public static void StartAgain(string exe)
    {
        using var p = Process.Start(new ProcessStartInfo(exe, "--restarted") { UseShellExecute = false });
    }

    /// <summary>Brings the copy that's already open to the front.</summary>
    static void ShowRunning()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var me = Process.GetCurrentProcess();
        foreach (var p in Process.GetProcessesByName(me.ProcessName))
            using (p)
                if (p.Id != me.Id && p.MainWindowHandle != 0) { ShowWindow(p.MainWindowHandle, 9); SetForegroundWindow(p.MainWindowHandle); }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(nint window);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(nint window, int command);
}
