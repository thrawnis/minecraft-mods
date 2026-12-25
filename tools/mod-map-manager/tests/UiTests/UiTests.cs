using System.Net;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CoreTests;
using ModMapManager.App;
using ModMapManager.Core;

namespace UiTests;

/// <summary>
/// Uses the app the way a person does: finds buttons by their text and clicks them with the mouse.
/// Set MMM_SHOTS to a folder to keep screenshots. Set MMM_USER to run the last test against a real GitHub profile.
/// </summary>
public class UiTests
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseSkia().WithInterFont().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew(typeof(UiTests));
    static readonly string? Shots = Environment.GetEnvironmentVariable("MMM_SHOTS");

    sealed class Driver(MainWindow w)
    {
        public MainWindow Window => w;
        public MainVm Vm => w.Vm;

        public async Task Idle()
        {
            await w.Started;
            for (var i = 0; i < 60000 && (Vm.Busy || i < 3); i++) { await Task.Delay(5); Dispatcher.UIThread.RunJobs(); }
            Assert.False(Vm.Busy, "still busy: " + Vm.BusyText);
            w.UpdateLayout();
        }

        static bool Shown(Visual v) => v.IsEffectivelyVisible && v.Bounds.Width > 0;
        public IEnumerable<string> Texts() => w.GetVisualDescendants().OfType<TextBlock>().Where(Shown).Select(t => t.Text ?? "");
        public bool Sees(string text) => Texts().Any(t => t.Contains(text));

        public Button Button(string text, string? near = null)
        {
            var all = w.GetVisualDescendants().OfType<Button>().Where(b => Shown(b) && b.Content as string == text).ToList();
            if (near is not null) all = all.Where(b => b.GetVisualAncestors().OfType<Border>().FirstOrDefault(x => x.Classes.Contains("card") || x.Classes.Contains("warn")) is { } card
                && card.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == near)).ToList();
            Assert.True(all.Count > 0, $"No button \"{text}\"{(near is null ? "" : $" near \"{near}\"")}. On screen: {string.Join(" | ", Texts())}");
            return all[0];
        }

        public async Task Click(string text, string? near = null)
        {
            var b = Button(text, near);
            Assert.True(b.IsEffectivelyEnabled, $"\"{text}\" is disabled");
            await Click(b);
        }

        public async Task Click(Control c)
        {
            c.BringIntoView();
            Dispatcher.UIThread.RunJobs();
            w.UpdateLayout();
            var at = c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), w)!.Value;
            w.MouseMove(at);
            w.MouseDown(at, MouseButton.Left);
            w.MouseUp(at, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            await Idle();
        }

        public void Shot(string name)
        {
            if (Shots is null) return;
            Directory.CreateDirectory(Shots);
            Dispatcher.UIThread.RunJobs();
            w.CaptureRenderedFrame()!.Save(Path.Combine(Shots, name + ".png"));
        }
    }

    static Services For(Pc pc, List<string>? opened = null, HttpClient? http = null, IGameWatcher? watcher = null) => new()
    {
        DataDir = Path.Combine(pc.Root, "data"), Http = http ?? pc.Http, Finder = new GameFolderFinder(pc.AppData, pc.Root), Watcher = watcher ?? pc.Watcher,
        Open = t => opened?.Add(t), SetStartup = on => opened?.Add("startup " + on), ExePath = Path.Combine(pc.Root, "app.exe"), AppVersion = "1.0.0",
    };

    static Task Run(Func<Task> test) => Session.Dispatch(async () => { await test(); return true; }, CancellationToken.None);

    static async Task<Driver> Open(Services s)
    {
        var d = new Driver(new MainWindow(s));
        d.Window.Show();
        await d.Idle();
        return d;
    }

    /// <summary>A GitHub profile with one mod, one resource pack in two styles and one world.</summary>
    static void Publish(Pc pc, string version, string? app = null)
    {
        const string api = "https://api.github.com";
        pc.Web.Text($"{api}/users/someone/repos?per_page=100&page=1", $$"""[{"name":"minecraft-stuff","full_name":"{{Pc.Repo}}","fork":false,"pushed_at":"{{version}}","description":"Minecraft"}]""");
        var files = new List<(string Path, byte[] Data)>
        {
            ($"mods/forever-flying/release/forever-flying-{version}+mc26.3.jar", Pc.ModJar("foreverflying", version, ">=26.3 <26.4", "fabric-api")),
            ($"mods/forever-flying/release/forever-flying-{version}+mc26.1.jar", Pc.ModJar("foreverflying", version, ">=26.1 <26.2", "fabric-api")),
            ($"texture-packs/low-fire/release/low-fire-blue-low-{version}.zip", Pc.PackZip("b" + version)),
            ($"texture-packs/low-fire/release/low-fire-green-low-{version}.zip", Pc.PackZip("g" + version)),
            ($"worlds/maze/release/maze-world-{version}.zip", Pc.WorldZip("Maze Tower", version)),
        };
        foreach (var (p, data) in files)
            pc.Web.Pages[$"https://raw.githubusercontent.com/{Pc.Repo}/HEAD/" + string.Join('/', p.Split('/').Select(Uri.EscapeDataString))] = (HttpStatusCode.OK, data);
        pc.Web.Text($"{api}/repos/{Pc.Repo}/git/trees/HEAD?recursive=1", "{\"tree\":[" + string.Join(",", files.Select(f =>
            $$"""{"path":"{{f.Path}}","type":"blob","sha":"{{Hash.Git(new MemoryStream(f.Data), f.Data.Length).Result}}","size":{{f.Data.Length}}}""")) + "]}");
        pc.Web.Text($"{api}/repos/{Pc.Repo}/releases?per_page=100", app is null ? "[]" :
            $$"""[{"tag_name":"mod-map-manager-v{{app}}","draft":false,"prerelease":false,"assets":[{"name":"ModMapManager-{{app}}.exe","browser_download_url":"https://r/x","size":3,"digest":"sha256:ab"}]}]""");
    }

    static async Task<Driver> SignedIn(Services s)
    {
        var d = await Open(s);
        d.Vm.UserInput = "https://github.com/someone/";
        await d.Click("Start");
        return d;
    }

    static string Mods(Pc pc) => string.Join(" ", Directory.Exists(pc.Game.Mods) ? Directory.GetFiles(pc.Game.Mods).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal) : []);

    [Fact]
    public Task From_first_start_to_update_remove_and_undo() => Run(async () =>
    {
        using var pc = new Pc();
        Publish(pc, "1.0.0");
        var opened = new List<string>();
        var d = await Open(For(pc, opened));
        Assert.True(d.Sees("Found on this PC: Minecraft Launcher"));
        d.Shot("welcome");
        d.Vm.UserInput = "nobody-here";
        await d.Click("Start");
        Assert.True(d.Sees("no GitHub profile"));
        d.Vm.UserInput = "https://github.com/someone/";
        await d.Click("Start");
        Assert.Contains("startup True", opened);

        await d.Click("Install", "Forever Flying");
        Assert.True(d.Sees("Fabric is set up"));
        Assert.Equal("fabric-api-0.170.0+26.3.jar forever-flying-1.0.0+mc26.3.jar", Mods(pc));
        await d.Click("Install", "Low Fire");
        await d.Click("Install", "Maze");
        Assert.False(d.Button("Installed", "Maze").IsEffectivelyEnabled);
        await d.Click("How to use it", "Maze");
        Assert.Contains(opened, o => o.StartsWith("https://github.com/someone/minecraft-stuff/tree/HEAD/worlds/maze"));

        Publish(pc, "1.1.0", app: "1.1.0");
        await d.Click("Check again");
        Assert.True(d.Sees("Version 1.1.0 of this app is available."));
        await d.Click("Update all (2)");
        Assert.Contains("forever-flying-1.1.0+mc26.3.jar", Mods(pc));
        Assert.Single(Directory.GetDirectories(pc.Game.Saves)); // worlds aren't part of "Update all"
        await d.Click("Get new version", "Maze");
        Assert.Equal(2, Directory.GetDirectories(pc.Game.Saves).Length);

        await d.Click("On this PC");
        Assert.True(d.Sees("No problems found."));
        await d.Click("Remove", "Forever Flying");
        Assert.DoesNotContain("forever-flying", Mods(pc));
        await d.Click("Undo");
        Assert.Contains("forever-flying-1.1.0+mc26.3.jar", Mods(pc));
        await d.Click(d.Window.GetVisualDescendants().OfType<ToggleSwitch>().First(t => t.IsEffectivelyVisible && t.DataContext is ItemVm { Name: "Forever Flying" }));
        Assert.Contains("forever-flying-1.1.0+mc26.3.jar.disabled", Mods(pc));
        await d.Click("Back up", "Maze Tower");

        await d.Click("Backups");
        var copy = d.Vm.BackupList.First();
        Assert.StartsWith("Copy of", copy.Title);
        var count = d.Vm.BackupList.Count;
        await d.Click("Delete", copy.Title);
        Assert.Equal(count, d.Vm.BackupList.Count); // asks first
        await d.Click("Keep it", copy.Title);
        await d.Click("Restore", copy.Title);
        Assert.Equal(3, Directory.GetDirectories(pc.Game.Saves).Length);
        await d.Click("Delete", copy.Title);
        await d.Click("Yes, delete", copy.Title);
        Assert.DoesNotContain(d.Vm.BackupList, b => b.Title == copy.Title);
        await d.Click("Settings");
        d.Window.Close();
    });

    [Fact]
    public Task Problems_can_be_fixed_all_at_once() => Run(async () =>
    {
        using var pc = new Pc();
        Publish(pc, "1.0.0");
        pc.Put("mods/broken.jar", [1, 2, 3]);
        pc.Put("mods/forever-flying-0.9.0+mc26.1.jar", Pc.ModJar("foreverflying", "0.9.0", ">=26.1 <26.2", "fabric-api"));
        var d = await SignedIn(For(pc));
        Assert.Equal("26.1", d.Vm.Game); // fits what's there
        d.Vm.Game = "26.3";
        await d.Idle();
        await d.Click(d.Vm.PcTab);
        Assert.True(d.Sees("doesn't work with Minecraft 26.3"));
        await d.Click("Fix all");
        Assert.Equal("fabric-api-0.170.0+26.3.jar forever-flying-1.0.0+mc26.3.jar", Mods(pc));
        Assert.True(d.Sees("No problems found."));
        d.Window.Close();
    });

    [Fact]
    public Task Without_Minecraft_the_app_asks_for_its_folder() => Run(async () =>
    {
        using var pc = new Pc();
        Publish(pc, "1.0.0");
        Directory.Move(Path.Combine(pc.AppData, ".minecraft"), Path.Combine(pc.Root, "Elsewhere"));
        Directory.CreateDirectory(Path.Combine(pc.Root, "Elsewhere", "mods"));
        var s = For(pc);
        var d = await SignedIn(s);
        Assert.False(d.Button("Install", "Maze").IsEffectivelyEnabled);
        s.PickFolder = () => Task.FromResult<string?>(pc.Root);
        await d.Click("Choose folder");
        Assert.True(d.Sees("doesn't look like a Minecraft folder"));
        s.PickFolder = () => Task.FromResult<string?>(Path.Combine(pc.Root, "Elsewhere", "mods"));
        await d.Click("Choose folder");
        await d.Click("Install", "Maze");
        Assert.True(Directory.Exists(Path.Combine(pc.Root, "Elsewhere", "saves", "Maze Tower")));
        d.Window.Close();
    });

    [Fact]
    public Task Running_Minecraft_gives_a_clear_message() => Run(async () =>
    {
        using var pc = new Pc();
        Publish(pc, "1.0.0");
        var d = await SignedIn(For(pc));
        pc.Watcher.Game = true;
        await d.Click("Install", "Maze");
        Assert.True(d.Sees("Minecraft is running. Close it first"));
        Assert.False(Directory.Exists(pc.Game.Saves));
        d.Window.Close();
    });

    [Fact]
    public Task News_is_told_once() => Run(async () =>
    {
        using var pc = new Pc();
        Publish(pc, "1.0.0");
        var s = For(pc);
        var d = await SignedIn(s);
        await d.Click("Install", "Low Fire");
        d.Window.Close();
        Assert.Null(await new MainVm(s).NewsAsync());
        Publish(pc, "1.1.0", app: "2.0.0");
        var news = await new MainVm(s).NewsAsync();
        Assert.Contains("Low Fire 1.1.0", news);
        Assert.Contains("this app (2.0.0)", news);
        Assert.DoesNotContain("Maze", news); // not installed, not new
        Assert.Null(await new MainVm(s).NewsAsync());
        var w = new NewsWindow(news!);
        w.Show();
        if (Shots is not null) w.CaptureRenderedFrame()!.Save(Path.Combine(Shots, "news.png"));
        w.Close();
    });

    /// <summary>The real thing: a real GitHub profile, real downloads and Fabric's real servers, in a pretend Minecraft folder.</summary>
    [Fact]
    public Task A_real_profile_works() => Run(async () =>
    {
        if (Environment.GetEnvironmentVariable("MMM_USER") is not { Length: > 0 } user) return;
        using var pc = new Pc();
        using var http = new HttpClient(new RealWeb(new HttpClientHandler()));
        http.DefaultRequestHeaders.UserAgent.ParseAdd("mod-map-manager-test");
        pc.Put("mods/some-other-mod-2.1.0.jar", Pc.ModJar("some-other-mod", "2.1.0", ">=26.1", "fabric-api"));
        pc.Put("mods/old-mod-1.4.jar", Pc.ModJar("old-mod", "1.4", "~1.21"));
        pc.Put("saves/New World/level.dat", Pc.LevelDat("My Survival World", "26.3", DateTimeOffset.Now.AddDays(-2).ToUnixTimeMilliseconds()));
        var d = await Open(For(pc, http: http, watcher: new GameWatcher()));
        d.Vm.UserInput = user;
        await d.Click("Start");
        Assert.True(d.Vm.Catalog!.Projects.Count >= 15, string.Join(", ", d.Vm.Catalog.Projects.Select(p => p.Name)));
        d.Shot("get");
        foreach (var p in d.Vm.Catalog.Projects.Where(p => p.Files[0].Size < 12 << 20).ToList())
        {
            await d.Vm.InstallAsync(d.Vm.Cards.Single(c => c.Project.Id == p.Id));
            Assert.False(d.Vm.MessageIsError, $"{p.Name}: {d.Vm.Message}");
            Assert.Equal(Status.UpToDate, d.Vm.Cards.Single(c => c.Project.Id == p.Id).Status);
        }
        d.Shot("get-installed");
        Assert.True(Fabric.IsReady(pc.Game.Path, d.Vm.Game!, [[">=0.19.5"]]));
        await d.Click(d.Vm.PcTab);
        Assert.Contains("old-mod", Assert.Single(d.Vm.Problems).Title);
        d.Shot("pc-problems");
        await d.Click("Turn off");
        Assert.Empty(d.Vm.Problems);
        d.Shot("pc");
        d.Window.RequestedThemeVariant = ThemeVariant.Dark;
        d.Shot("pc-dark");
        await d.Click("Backups");
        d.Shot("backups-dark");
        await d.Click("Get");
        d.Window.Width = 760;
        d.Shot("get-narrow-dark");
        // The Windows check of the finished .exe starts from this list, because GitHub limits anonymous visits from shared machines.
        if (Environment.GetEnvironmentVariable("MMM_SAVE_CATALOG") is { } keep) File.Copy(Path.Combine(pc.Root, "data", "catalog.json"), keep, true);
        d.Window.Close();
    });

    /// <summary>MMM_REPOS_JSON stands in for the list of repositories where that one GitHub address can't be reached.</summary>
    sealed class RealWeb(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            if (r.RequestUri!.Host == "api.github.com" && Environment.GetEnvironmentVariable("GITHUB_TOKEN") is { Length: > 0 } token)
                r.Headers.Authorization = new("Bearer", token);
            return r.RequestUri!.AbsolutePath.StartsWith("/users/") && Environment.GetEnvironmentVariable("MMM_REPOS_JSON") is { } f
                ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(File.ReadAllText(f)) })
                : base.SendAsync(r, ct);
        }
    }
}
