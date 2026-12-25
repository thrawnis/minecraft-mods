using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

namespace ModMapManager.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var services = Services.ForThisPc();
            services.Restart = () => { Program.StartAgain(services.ExePath); desktop.Shutdown(); };
            Dispatcher.UIThread.UnhandledException += (_, e) => services.Log(e.Exception);
            if (desktop.Args?.Contains(Startup.Argument) == true)
            {
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                Dispatcher.UIThread.Post(() => _ = CheckForNews(desktop, services));
            }
            else desktop.MainWindow = new MainWindow(services);
        }
        base.OnFrameworkInitializationCompleted();
    }

    static async Task CheckForNews(IClassicDesktopStyleApplicationLifetime desktop, Services services)
    {
        string? news = null;
        // Right after Windows starts there may be no internet yet.
        for (var i = 0; i < 3; i++)
        {
            await Task.Delay(TimeSpan.FromSeconds(i == 0 ? 20 : 120));
            try { news = await new MainVm(services).NewsAsync(); break; }
            catch (Exception e) { services.Log(e); }
        }
        if (news is null) { desktop.Shutdown(); return; }
        var note = new NewsWindow(news);
        note.Closed += (_, _) => { if (note.OpenApp) Program.StartAgain(services.ExePath); desktop.Shutdown(); };
        note.Show();
    }
}
