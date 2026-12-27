using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using ModMapManager.Core;

namespace ModMapManager.App;

public partial class MainWindow : Window
{
    public MainVm Vm { get; }
    public Task Started { get; private set; } = Task.CompletedTask;

    public MainWindow() : this(Services.ForThisPc()) { }

    public MainWindow(Services services)
    {
        services.PickFolder = async () =>
        {
            var picked = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Choose your Minecraft folder" });
            return picked.Count == 0 ? null : picked[0].TryGetLocalPath();
        };
        DataContext = Vm = new MainVm(services);
        InitializeComponent();
        Opened += (_, _) => Started = Vm.StartAsync();
        Closing += (_, e) =>
        {
            if (!Vm.Busy || e.CloseReason is WindowCloseReason.OSShutdown) return;
            e.Cancel = true; // finish or cancel first; the window can be closed right after
            Vm.CancelAllCommand.Execute(null);
            Vm.BusyText = "Finishing up, then you can close the app";
        };
    }
}

public static class Convert
{
    public static readonly IValueConverter IsPage = new FuncValueConverter<Page, string, bool>((p, name) => p.ToString() == name);

    static readonly Geometry
        Cube = Geometry.Parse("M12 2 L21 7 L21 17 L12 22 L3 17 L3 7 Z M12 4.3 L6.2 7.5 L12 10.7 L17.8 7.5 Z M5 9.2 L5 15.8 L11 19.1 L11 12.5 Z M19 9.2 L13 12.5 L13 19.1 L19 15.8 Z"),
        Picture = Geometry.Parse("M3 4 L21 4 L21 20 L3 20 Z M5 6 L5 15.5 L9 11 L13 15 L15.5 12.5 L19 16 L19 6 Z M15 7.5 A1.6 1.6 0 1 1 14.99 7.5 Z"),
        Map = Geometry.Parse("M3 5 L9 3 L15 5 L21 3 L21 19 L15 21 L9 19 L3 21 Z M8 5.4 L5 6.4 L5 18.3 L8 17.3 Z M10 5.4 L10 17.3 L14 18.6 L14 6.7 Z M16 6.7 L16 18.6 L19 17.6 L19 5.7 Z");
    public static readonly IValueConverter Icon = new FuncValueConverter<Kind, Geometry>(k => k switch { Kind.Mod => Cube, Kind.ResourcePack => Picture, _ => Map });
}
