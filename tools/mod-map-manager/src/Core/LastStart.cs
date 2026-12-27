using System.Text;
using System.Text.RegularExpressions;

namespace ModMapManager.Core;

/// <summary>How Minecraft was started the last time, from its own log. <paramref name="Loader"/> is null when it was started without one, so without mods.</summary>
public sealed partial record LastStart(DateTimeOffset When, string? Loader, string? Game)
{
    /// <summary>The ids of the mods that were loaded, as far as the log lists them.</summary>
    public IReadOnlySet<string> Mods { get; init; } = new HashSet<string>();

    public static LastStart? Read(GameFolder folder)
    {
        var file = Path.Combine(folder.Path, "logs", "latest.log");
        try
        {
            if (!File.Exists(file)) return null;
            // The game may be running and writing to it. What matters is near the top.
            using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var buffer = new byte[256 << 10];
            var text = Encoding.UTF8.GetString(buffer, 0, f.ReadAtLeast(buffer, buffer.Length, false));
            var when = new DateTimeOffset(File.GetLastWriteTimeUtc(file), TimeSpan.Zero);
            var m = LoaderLine().Match(text);
            if (m.Success) return new LastStart(when, m.Groups[2].Value, m.Groups[1].Value) { Mods = ModLine().Matches(text).Select(x => x.Groups[1].Value).ToHashSet() };
            if (text.Contains("ModLauncher") || text.Contains("NeoForge", StringComparison.OrdinalIgnoreCase)) return null; // other loaders say it differently
            return text.Contains("Setting user: ") ? new LastStart(when, null, null) : null; // it got past the point where Fabric reports itself
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Was that before mods were last added, removed or switched?</summary>
    public bool BeforeModsChanged(GameFolder folder) => Directory.Exists(folder.Mods) && Directory.GetLastWriteTimeUtc(folder.Mods) > When.UtcDateTime;

    [GeneratedRegex(@"Loading Minecraft (\S+) with (Fabric|Quilt) Loader")] private static partial Regex LoaderLine();
    [GeneratedRegex(@"^\t- (\S+) ", RegexOptions.Multiline)] private static partial Regex ModLine();
}
