using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ModMapManager.App;

/// <summary>The small notification in the corner of the screen.</summary>
public partial class NewsWindow : Window
{
    public bool OpenApp { get; private set; }
    public NewsWindow() : this("") { }
    public NewsWindow(string news)
    {
        InitializeComponent();
        News.Text = news;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Opened += (_, _) =>
        {
            if (Screens.Primary is not { } s) return;
            var size = PixelSize.FromSize(FrameSize ?? ClientSize, s.Scaling);
            Position = new PixelPoint(s.WorkingArea.Right - size.Width - 16, s.WorkingArea.Bottom - size.Height - 16);
        };
    }
    void OnOpen(object? sender, RoutedEventArgs e) { OpenApp = true; Close(); }
    void OnLater(object? sender, RoutedEventArgs e) => Close();
}
