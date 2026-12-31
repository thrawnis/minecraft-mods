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

        /// <summary>The buttons on one card.</summary>
        public IEnumerable<string> Buttons(string card) => w.GetVisualDescendants().OfType<Border>().First(b => Shown(b) && b.Classes.Contains("card") && b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == card))
            .GetVisualDescendants().OfType<Button>().Where(Shown).Select(b => b.Content as string ?? "");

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
            Press(text, near);
            await Idle();
        }

        public async Task Click(Control c)
        {
            Press(c);
            await Idle();
        }

        /// <summary>Clicks without waiting until it's done.</summary>
        public void Press(string text, string? near = null)
        {
            var b = Button(text, near);
            Assert.True(b.IsEffectivelyEnabled, $"\"{text}\" is disabled");
            Press(b);
        }

        public async Task Until(Func<bool> what)
        {
            for (var i = 0; i < 4000 && !what(); i++) { await Task.Delay(5); Dispatcher.UIThread.RunJobs(); }
            Assert.True(what(), "waited too long. On screen: " + string.Join(" | ", Texts()));
            w.UpdateLayout();
        }

        public void Press(Control c)
        {
            c.BringIntoView();
            Dispatcher.UIThread.RunJobs();
            w.UpdateLayout();
            // A click goes to what has been drawn, so look first, like a person does.
            Point at = default;
            object? under = null;
            for (var i = 0; i < 400; i++)
            {
                at = c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), w)!.Value;
                under = w.InputHitTest(at);
                if (under is Visual v && (v == c || c.IsVisualAncestorOf(v))) break;
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Thread.Sleep(5);
                Dispatcher.UIThread.RunJobs();
                w.UpdateLayout();
            }
            Assert.True(under is Visual u && (u == c || c.IsVisualAncestorOf(u)), $"{c} at {at} is behind {under}");
            w.MouseMove(at);
            w.MouseDown(at, MouseButton.Left);
            w.MouseUp(at, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            w.UpdateLayout();
        }

        public void Shot(string name)
        {
            if (Shots is null) return;
            Directory.CreateDirectory(Shots);
            Dispatcher.UIThread.RunJobs();
            w.CaptureRenderedFrame()!.Save(Path.Combine(Shots, name + ".png"));
        }
    }

    static Services For(Pc pc, List<string>? opened = null, HttpClient? http = null, IGameWatcher? watcher = null, Func<string, string?, bool>? openApp = null, string version = "1.0.0", string user = "someone") => new()
    {
        GitHubUser = user, DataDir = Path.Combine(pc.Root, "data"), Http = http ?? pc.Http, Finder = new GameFolderFinder(pc.AppData, pc.Root), Watcher = watcher ?? pc.Watcher,
        OpenApp = openApp ?? ((name, _) => { opened?.Add(name); return true; }), Open = t => opened?.Add(t), SetStartup = on => opened?.Add("startup " + on), ExePath = Path.Combine(pc.Root, "app.exe"), AppVersion = version,
    };

    static Task Run(Func<Task> test) => Session.Dispatch(async () => { await test(); return true; }, CancellationToken.None);

    static async Task<Driver> Open(Services s)
    {
        var d = new Driver(new MainWindow(s));
        ToolTip.SetServiceEnabled(d.Window, false); // the pretend screen draws them on a layer that catches clicks; Windows gives them their own window
        d.Window.Show();
        await d.Idle();
        return d;
    }

    /// <summary>A GitHub profile with one mod, one resource pack in two styles and one world.</summary>
    static void Publish(Pc pc, string version, string? app = null, string appHash = "ab")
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
            $$"""[{"tag_name":"mod-map-manager-v{{app}}","draft":false,"prerelease":false,"assets":[{"name":"ModMapManager-{{app}}.exe","browser_download_url":"https://r/x","size":3,"digest":"sha256:{{appHash}}"}]}]""");
    }

    static async Task<Driver> SignedIn(Services s)
    {
        return await Open(s);
    }

    static string Mods(Pc pc) => string.Join(" ", Directory.Exists(pc.Game.Mods) ? Directory.GetFiles(pc.Game.Mods).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal) : []);

    [Fact]
    public Task From_first_start_to_update_remove_and_undo() => Run(async () =>
    {
        using var pc = new Pc();
        Publish(pc, "1.0.0");
        var opened = new List<string>();
        var d = await Open(For(pc, opened));
        Assert.True(d.Sees("You can turn that off in Settings."));
        d.Shot("welcome");
        Assert.Contains("startup True", opened);

        await d.Click("Install", "Forever Flying");
        Assert.True(d.Sees("Fabric is set up"));
        Assert.Equal("fabric-api-0.170.0+26.3.jar forever-flying-1.0.0+mc26.3.jar", Mods(pc));
        await d.Click("Install", "Low Fire");
        await d.Click("Install", "Maze");
        Assert.True(d.Button("Remove", "Maze").IsEffectivelyEnabled);
        Assert.Equal(["Install a fresh copy"], d.Buttons("Maze").Where(b => b.StartsWith("Install")));
        await d.Click("Details on GitHub", "Maze");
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
        await d.Click("Open mods folder");
        await d.Click("Open resource packs folder");
        await d.Click("Open worlds folder");
        Assert.Equal([pc.Game.Mods, pc.Game.ResourcePacks, pc.Game.Saves], opened[^3..]);
        await d.Click("Remove", "Forever Flying");
        Assert.DoesNotContain("forever-flying", Mods(pc));
        await d.Click("Undo");
        Assert.Contains("forever-flying-1.1.0+mc26.3.jar", Mods(pc));
        await d.Click(d.Window.GetVisualDescendants().OfType<ToggleSwitch>().First(t => t.IsEffectivelyVisible && t.DataContext is ItemVm { Name: "Forever Flying" }));
        Assert.Contains("forever-flying-1.1.0+mc26.3.jar.disabled", Mods(pc));
        await d.Click("Back up", "Maze");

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
        await d.Click(d.Window.GetVisualDescendants().OfType<CheckBox>().Single(c => c.IsEffectivelyVisible && ((string)c.Content!).StartsWith("Tell me")));
        d.Shot("settings");
        Assert.Equal("startup False", opened[^1]);
        d.Window.Close();

        // What was chosen is kept, and the welcome isn't said again.
        d = await Open(For(pc, opened));
        Assert.False(d.Vm.Notify);
        Assert.False(d.Sees("Welcome!"));
        Assert.Equal("startup False", opened[^1]);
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
        Assert.Contains("(2 problems)", d.Vm.HomeTab);
        Assert.True(d.Sees("doesn't work with Minecraft 26.3"));
        await d.Click("Fix all");
        Assert.Equal("fabric-api-0.170.0+26.3.jar forever-flying-1.0.0+mc26.3.jar", Mods(pc));
        Assert.Equal("Mods & maps", d.Vm.HomeTab);
        await d.Click("On this PC");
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
    public Task Updates_itself_and_starts_again() => Run(async () =>
    {
        using var pc = new Pc();
        var exe = Path.Combine(pc.Root, "app.exe");
        File.WriteAllText(exe, "old");
        pc.Web.Pages["https://r/x"] = (HttpStatusCode.OK, "new"u8.ToArray());
        var hash = System.Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData("new"u8));
        var restarts = 0;
        Services App(string version) { var s = For(pc, version: version); s.Restart = () => restarts++; return s; }

        // A damaged download is never used; the button stays.
        Publish(pc, "1.0.0", app: "2.0.0", appHash: new string('0', 64));
        var d = await Open(App("1.0.0"));
        Assert.Equal((0, "old"), (restarts, File.ReadAllText(exe)));
        Assert.True(d.Button("Update the app").IsEffectivelyEnabled);
        Assert.True(d.Sees("Welcome!"));

        // Turned off: nothing happens by itself. Turned on again: it does it straight away.
        d.Vm.AutoUpdate = false;
        Publish(pc, "1.0.0", app: "2.0.0", appHash: hash);
        await d.Click("Check again");
        Assert.Equal((0, "old"), (restarts, File.ReadAllText(exe)));
        await d.Click("Settings");
        await d.Click(d.Window.GetVisualDescendants().OfType<CheckBox>().Single(c => c.IsEffectivelyVisible && ((string)c.Content!).StartsWith("Update this app")));
        await d.Until(() => restarts == 1);
        Assert.Equal("new", File.ReadAllText(exe));
        d.Window.Close();

        // A new version that turns out to be the old one isn't installed over and over.
        d = await Open(App("1.0.0"));
        Assert.Equal(1, restarts);
        Assert.True(d.Button("Update the app").IsEffectivelyEnabled);
        d.Window.Close();

        // The new version says so once.
        d = await Open(App("2.0.0"));
        Assert.True(d.Sees("This app was updated to version 2.0.0."));
        Assert.False(File.Exists(exe + ".old"));
        d.Shot("updated");
        d.Window.Close();
        d = await Open(App("2.0.0"));
        Assert.False(d.Sees("This app was updated"));
        d.Window.Close();
        Assert.Equal(1, restarts);

        // When Windows starts it's done quietly, and there's nothing left to tell.
        File.WriteAllText(exe, "old");
        Assert.Null(await new MainVm(App("1.0.0")).NewsAsync());
        Assert.Equal((1, "new"), (restarts, File.ReadAllText(exe)));
        d = await Open(App("2.0.0"));
        Assert.True(d.Sees("This app was updated to version 2.0.0."));
        d.Window.Close();
    });

    [Fact]
    public Task Updating_itself_waits_for_the_queue() => Run(async () =>
    {
        using var pc = new Pc();
        var exe = Path.Combine(pc.Root, "app.exe");
        File.WriteAllText(exe, "old");
        pc.Web.Pages["https://r/x"] = (HttpStatusCode.OK, "new"u8.ToArray());
        Publish(pc, "1.0.0");
        var web = new SlowWeb(pc.Web, "r/x");
        var s = For(pc, http: new HttpClient(web));
        string? modsAtRestart = null;
        s.Restart = () => modsAtRestart = Mods(pc);
        var d = await Open(s);
        Publish(pc, "1.0.0", app: "2.0.0", appHash: System.Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData("new"u8)));
        d.Press("Check again");
        await d.Until(() => d.Sees("Updating this app to version 2.0.0"));
        d.Press("Install", "Forever Flying");
        web.Go.SetResult();
        await d.Until(() => modsAtRestart is not null);
        Assert.Contains("forever-flying", modsAtRestart);
        d.Window.Close();
    });

    [Fact]
    public Task Cards_say_what_is_needed_and_link_to_GitHub() => Run(async () =>
    {
        using var pc = new Pc();
        Publish(pc, "1.0.0");
        pc.Web.Text($"https://raw.githubusercontent.com/{Pc.Repo}/HEAD/README.md", """
            | Name | Needs | Folder |
            |---|---|---|
            | Forever Flying | Fabric, Fabric API; in multiplayer the server needs it too | [x](mods/forever-flying/) |
            | Maze | Nothing else | [x](worlds/maze/) |
            """);
        var opened = new List<string>();
        var d = await Open(For(pc, opened));
        string Needs(string name) => d.Vm.Cards.Single(c => c.Name == name).Needs;
        Assert.True(d.Sees("Needs Fabric and Fabric API  ·  Added for you when you install  ·  In multiplayer the server needs it too"));
        Assert.True(d.Sees("Needs only Minecraft"));
        Assert.Equal("", Needs("Low Fire")); // the table doesn't say

        await d.Click("Install", "Forever Flying");
        Assert.Equal("Needs Fabric ✓ and Fabric API ✓  ·  In multiplayer the server needs it too", Needs("Forever Flying"));
        await d.Click("Remove", "Forever Flying");
        foreach (var f in Directory.GetFiles(pc.Game.Mods, "fabric-api*")) File.Delete(f);
        await d.Click("Check again");
        Assert.StartsWith("Needs Fabric ✓ and Fabric API  ·  Added for you", Needs("Forever Flying"));

        await d.Click("View on GitHub");
        Assert.Equal($"https://github.com/{Pc.Repo}", opened[^1]);
        await d.Click("Details on GitHub", "Forever Flying");
        Assert.Equal($"https://github.com/{Pc.Repo}/tree/HEAD/mods/forever-flying#readme", opened[^1]);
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

    /// <summary>Holds back one download until it's let go, like a slow connection.</summary>
    sealed class SlowWeb(HttpMessageHandler inner, string part) : DelegatingHandler(inner)
    {
        public TaskCompletionSource Go = new();
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            if (r.RequestUri!.AbsoluteUri.Contains(part)) await Go.Task.WaitAsync(ct);
            return await base.SendAsync(r, ct);
        }
    }

    [Fact]
    public Task Clicks_line_up_while_something_is_busy() => Run(async () =>
    {
        using var pc = new Pc();
        Publish(pc, "1.0.0");
        var web = new SlowWeb(pc.Web, "maze-world");
        var d = await SignedIn(For(pc, http: new HttpClient(web)));

        // A slow world first, then more clicks while it's downloading.
        d.Press("Install", "Maze");
        await d.Until(() => d.Sees("Working…"));
        d.Vm.Cards.Single(c => c.IsPack).Variant = d.Vm.Cards.Single(c => c.IsPack).Variants[1];
        d.Press("Install", "Low Fire");
        d.Press("Install", "Forever Flying");
        Assert.Equal(["Installing Low Fire", "Installing Forever Flying"], d.Vm.Waiting.Select(j => j.Text));
        Assert.False(d.Button("Waiting…", "Forever Flying").IsEffectivelyEnabled);
        Assert.True(d.Sees("Next (2)"));
        Assert.Equal("", Mods(pc)); // nothing runs side by side
        d.Shot("queue");

        // One is taken out again, and put back.
        d.Press(d.Window.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && b.Content as string == "✕"));
        Assert.Equal(["Installing Forever Flying"], d.Vm.Waiting.Select(j => j.Text));
        d.Press("Install", "Low Fire");
        web.Go.SetResult();
        await d.Idle();
        Assert.Equal("fabric-api-0.170.0+26.3.jar forever-flying-1.0.0+mc26.3.jar", Mods(pc));
        Assert.Equal("low-fire-green-low-1.0.0.zip", Path.GetFileName(Assert.Single(Directory.GetFiles(pc.Game.ResourcePacks)))); // the style that was picked
        Assert.Single(Directory.GetDirectories(pc.Game.Saves));
        foreach (var name in new[] { "Maze", "Forever Flying", "Low Fire" }) Assert.Contains($"Installed {name} 1.0.0", d.Vm.Message); // every result stays readable
        Assert.False(d.Vm.MessageIsError);
        double Top(string name) => d.Window.GetVisualDescendants().OfType<TextBlock>().First(t => t.IsEffectivelyVisible && t.Text == name && t.Classes.Contains("name")).TranslatePoint(default, d.Window)!.Value.Y;
        var top = Top("Maze");
        d.Press("OK");
        Assert.Equal(top, Top("Maze")); // messages don't move the cards

        // Cancelling the running one goes on with the next; a failure doesn't stop the rest.
        Publish(pc, "1.1.0");
        await d.Click("Check again");
        web.Go = new();
        d.Press("Get new version", "Maze");
        d.Press("Update all (2)");
        Assert.False(d.Button("Waiting…", "Low Fire").IsEffectivelyEnabled);
        await d.Click("Cancel");
        Assert.Contains("Cancelled: Installing Maze.", d.Vm.Message);
        Assert.Contains("Updated Forever Flying, Low Fire.", d.Vm.Message);
        Assert.Contains("forever-flying-1.1.0+mc26.3.jar", Mods(pc));

        // On this PC: a switch shows its new position while it waits, also when an earlier job replaces the file.
        d.Vm.OnlyHere = true;
        await d.Idle();
        ToggleSwitch Switch(string name) => d.Window.GetVisualDescendants().OfType<ToggleSwitch>().First(t => t.IsEffectivelyVisible && t.DataContext is ItemVm i && i.Name == name);
        d.Vm.OnlyHere = false;
        d.Window.UpdateLayout();
        web.Go = new();
        d.Press("Get new version", "Maze");
        d.Vm.OnlyHere = true;
        d.Window.UpdateLayout();
        d.Press(Switch("Forever Flying"));
        d.Press("Remove", "Low Fire");
        Assert.False(Switch("Forever Flying").IsChecked);
        Assert.False(Switch("Forever Flying").IsEffectivelyEnabled);
        web.Go.SetResult();
        await d.Idle();
        Assert.Contains("forever-flying-1.1.0+mc26.3.jar.disabled", Mods(pc));
        Assert.Empty(Directory.GetFiles(pc.Game.ResourcePacks));
        Assert.Equal(2, Directory.GetDirectories(pc.Game.Saves).Length);

        // Taking a switch out of the queue puts it back; "Cancel all" empties the queue.
        d.Vm.OnlyHere = false;
        Publish(pc, "1.2.0");
        await d.Click("Check again");
        web.Go = new();
        d.Press("Get new version", "Maze");
        d.Vm.OnlyHere = true;
        d.Window.UpdateLayout();
        d.Press(Switch("Forever Flying"));
        Assert.True(Switch("Forever Flying").IsChecked);
        await d.Click("Cancel all");
        Assert.False(Switch("Forever Flying").IsChecked);
        Assert.Contains("forever-flying-1.1.0+mc26.3.jar.disabled", Mods(pc));
        Assert.Equal(2, Directory.GetDirectories(pc.Game.Saves).Length);
        d.Window.Close();
    });

    [Fact]
    public Task It_says_when_mods_were_not_loaded() => Run(async () =>
    {
        using var pc = new Pc();
        Publish(pc, "1.0.0");
        var d = await SignedIn(For(pc));
        await d.Click("Install", "Forever Flying");
        await d.Click("On this PC");
        Assert.True(d.Sees("hasn't been started from this folder"));
        async Task Played(string log)
        {
            pc.Put("logs/latest.log", System.Text.Encoding.UTF8.GetBytes(log));
            File.SetLastWriteTimeUtc(Path.Combine(pc.Game.Path, "logs", "latest.log"), DateTime.UtcNow.AddMinutes(1));
            await d.Click("Check again");
        }
        await Played("Setting user: A\n");
        Assert.True(d.Sees("Minecraft was started without Fabric"));
        Assert.False(d.Sees("No problems found."));
        d.Shot("not-loaded");
        await Played("Loading Minecraft 26.1 with Fabric Loader 0.20.1\nSetting user: A\n");
        Assert.True(d.Sees("Minecraft 26.1 was started the last time") && d.Sees("but 26.3 is chosen"));
        await Played("Loading Minecraft 26.3 with Fabric Loader 0.20.1\r\nLoading 3 mods:\r\n\t- fabric-api 0.170.0\r\n\t- java 25\r\nSetting user: A\r\n");
        Assert.True(d.Sees("Forever Flying. Start Minecraft again."));
        await Played("Loading Minecraft 26.3 with Fabric Loader 0.20.1\nLoading 3 mods:\n\t- fabric-api 0.170.0\n\t- foreverflying 1.0.0\nSetting user: A\n");
        Assert.Null(d.Vm.ModsWarning);
        Assert.True(d.Sees("All your mods were loaded"));
        d.Window.Close();
    });

    [Fact]
    public Task Play_warns_about_problems() => Run(async () =>
    {
        using var pc = new Pc();
        Publish(pc, "1.0.0");
        pc.Put("mods/broken.jar", [1, 2, 3]);
        var opened = new List<string>();
        var d = await SignedIn(For(pc, opened));
        opened.Clear();
        await d.Click("Backups");
        await d.Click("Play");
        Assert.Empty(opened);
        Assert.True(d.Sees("Before you play, there is 1 problem: broken.jar can't be used."));
        Assert.True(d.Sees("Problems")); // back on the page that lists them
        d.Shot("play-warning");
        await d.Click("Not now");
        Assert.False(d.Sees("Before you play"));
        await d.Click("Play");
        await d.Click("Play anyway");
        Assert.Equal(["Minecraft Launcher"], opened);
        Assert.False(d.Sees("Before you play"));
        await d.Click("Play");
        await d.Click("Fix and play");
        Assert.Equal(["Minecraft Launcher", "Minecraft Launcher"], opened);
        Assert.Equal("", Mods(pc));

        // Something no button can fix: it says so again instead of starting. A file added outside the app is noticed.
        pc.Put("mods/needy.jar", Pc.ModJar("needy", "1.0", "*", "other-mod"));
        await d.Click("Play");
        Assert.True(d.Sees("\"other-mod\" is missing"));
        Assert.Equal(2, opened.Count);
        d.Window.Close();
    });

    [Fact]
    public Task Play_opens_the_right_launcher() => Run(async () =>
    {
        using var pc = new Pc();
        Publish(pc, "1.0.0");
        pc.Put("../PrismLauncher/instances/My Pack/instance.cfg", "[General]\nname=Fun\n"u8.ToArray());
        pc.Put("../PrismLauncher/instances/My Pack/minecraft/options.txt", []);
        var opened = new List<string>();
        var there = true;
        var web = new SlowWeb(pc.Web, "maze-world");
        var d = await SignedIn(For(pc, http: new HttpClient(web), openApp: (name, args) => { opened.Add($"{name} {args}".Trim()); return there; }));

        // While something is being installed, Play waits for it.
        d.Press("Install", "Forever Flying");
        d.Press("Install", "Maze");
        d.Press("Play");
        await d.Until(() => d.Vm.BusyText.Contains("Maze"));
        Assert.Empty(opened);
        web.Go.SetResult();
        await d.Idle();
        Assert.Equal(["Minecraft Launcher"], opened);
        Assert.True(d.Sees("Check that \"Fabric 26.3\" is chosen"));

        d.Vm.Folder = d.Vm.Folders.Single(f => f.Name == "Fun");
        await d.Idle();
        await d.Click("Play");
        Assert.Equal("Prism Launcher --launch \"My Pack\"", opened[^1]);
        there = false;
        await d.Click("Play");
        Assert.True(d.Sees("Prism Launcher wasn't found"));
        pc.Watcher.Game = true;
        await d.Click("Play");
        Assert.True(d.Sees("already running"));
        d.Window.Close();
    });

    /// <summary>Only on the build machine: it adds something to the Start menu.</summary>
    [Fact]
    public void Apps_are_found_in_the_real_Start_menu()
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("CI") is null) return;
        using var pc = new Pc();
        var (told, program) = (Path.Combine(pc.Root, "told.txt"), Path.Combine(pc.Root, "launcher.cmd"));
        File.WriteAllText(program, $"@echo %*> \"{told}\"\r\n");
        var link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Pretend Launcher.lnk");
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!)!;
        var shortcut = shell.CreateShortcut(link);
        shortcut.TargetPath = program;
        shortcut.Save();
        try
        {
            var opened = false;
            for (var i = 0; i < 60 && !opened; i++) { opened = StartMenu.Open("Pretend Launcher", "--launch \"My Pack\""); if (!opened) Thread.Sleep(500); }
            Assert.True(opened, "not found in the Start menu");
            for (var i = 0; i < 60 && !(File.Exists(told) && new FileInfo(told).Length > 0); i++) Thread.Sleep(250);
            Assert.Contains("--launch \"My Pack\"", File.ReadAllText(told));
            Assert.False(StartMenu.Open("There is no such app", null));
        }
        finally { File.Delete(link); }
    }

    [Fact]
    public Task Mods_are_on_the_left_and_worlds_on_the_right() => Run(async () =>
    {
        using var pc = new Pc();
        Publish(pc, "1.0.0");
        var d = await SignedIn(For(pc));
        double Left(string name) => d.Window.GetVisualDescendants().OfType<TextBlock>().First(t => t.IsEffectivelyVisible && t.Text == name && t.Classes.Contains("name")).TranslatePoint(default, d.Window)!.Value.X;
        var middle = d.Window.Bounds.Width / 2;
        Assert.True(Left("Forever Flying") < middle && Left("Low Fire") < middle && Left("Maze") > middle);
        d.Vm.Search = "maze";
        await d.Idle();
        Assert.True(Left("Maze") > middle);
        Assert.True(d.Sees("No mods here."));
        d.Vm.Search = "";
        await d.Idle();
        await d.Click("Install", "Forever Flying");
        await d.Click("Install", "Maze");
        await d.Click("On this PC");
        Assert.True(Left("Forever Flying") < middle && Left("Maze") > middle);

        // The filter leaves out what isn't installed; things from elsewhere are listed with and without it.
        Assert.False(d.Sees("Low Fire"));
        Assert.True(d.Sees("No resource packs here."));
        Assert.True(d.Sees("Needed by mods"));
        await d.Click("Everything");
        Assert.True(d.Sees("Low Fire") && d.Sees("Needed by mods"));
        d.Vm.Search = "fabric-api";
        await d.Idle();
        Assert.True(d.Sees("Needed by mods"));
        Assert.Empty(d.Vm.Cards); // the text about what was just installed may still be there
        d.Window.Close();
    });

    /// <summary>The real thing: a real GitHub profile, real downloads and Fabric's real servers, in a pretend Minecraft folder.</summary>
    [Fact]
    public Task A_real_profile_works() => Run(async () =>
    {
        if (Environment.GetEnvironmentVariable("MMM_USER") is not { Length: > 0 } user) return;
        using var pc = new Pc();
        var web = new SlowWeb(new RealWeb(new HttpClientHandler()), "knotts-berry-farm");
        using var http = new HttpClient(web);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("mod-map-manager-test");
        pc.Put("mods/some-other-mod-2.1.0.jar", Pc.ModJar("some-other-mod", "2.1.0", ">=26.1", "fabric-api"));
        pc.Put("mods/old-mod-1.4.jar", Pc.ModJar("old-mod", "1.4", "~1.21"));
        pc.Put("saves/New World/level.dat", Pc.LevelDat("My Survival World", "26.3", DateTimeOffset.Now.AddDays(-2).ToUnixTimeMilliseconds()));
        var d = await Open(For(pc, http: http, watcher: new GameWatcher(), version: "99.0.0", user: user));
        await d.Click("OK");
        Assert.True(d.Vm.Catalog!.Projects.Count >= 15, string.Join(", ", d.Vm.Catalog.Projects.Select(p => p.Name)));
        d.Shot("get");
        // Several clicks in a row, the first one on a larger world.
        foreach (var name in new[] { "Knott's Berry Farm", "Forever Flying", "Hit Flash", "Maze Tower" }) d.Press("Install", name);
        Assert.Equal(3, d.Vm.Waiting.Count);
        d.Shot("queue");
        web.Go.SetResult();
        await d.Idle();
        Assert.False(d.Vm.MessageIsError, d.Vm.Message);
        foreach (var p in d.Vm.Catalog.Projects.Where(p => p.Files[0].Size < 12 << 20).ToList())
        {
            if (Manager.StatusOf(p, d.Vm.Installed, d.Vm.Game!, null) == Status.UpToDate) continue; // from the queue
            await d.Vm.InstallAsync(d.Vm.Cards.Single(c => c.Project.Id == p.Id));
            Assert.False(d.Vm.MessageIsError, $"{p.Name}: {d.Vm.Message}");
            Assert.Equal(Status.UpToDate, d.Vm.Cards.Single(c => c.Project.Id == p.Id).Status);
        }
        d.Shot("get-installed");
        // What the table says is needed is what the mods really ask for.
        foreach (var p in d.Vm.Catalog.Projects)
        {
            Assert.NotNull(p.Needs);
            if (p.Kind != Kind.Mod) { Assert.Empty(p.Needs); continue; }
            var asks = d.Vm.Installed.Single(i => i.ProjectId == p.Id).Depends.Select(x => x.Id).Where(x => x is not ("minecraft" or "java"))
                .Select(x => x switch { "fabricloader" => "Fabric", Manager.FabricApiId => "Fabric API", _ => x });
            Assert.Equal(asks.Order(), p.Needs.Order());
        }
        Assert.True(Fabric.IsReady(pc.Game.Path, d.Vm.Game!, [[">=0.19.5"]]));
        await d.Click("On this PC");
        Assert.Contains("old-mod", Assert.Single(d.Vm.Problems).Title);
        d.Shot("pc-problems");
        await d.Click("Turn off");
        Assert.Empty(d.Vm.Problems);
        d.Shot("pc");
        d.Window.RequestedThemeVariant = ThemeVariant.Dark;
        d.Shot("pc-dark");
        await d.Click("Backups");
        d.Shot("backups-dark");
        await d.Click(d.Vm.HomeTab);
        await d.Click("Everything");
        d.Window.Width = 920;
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
