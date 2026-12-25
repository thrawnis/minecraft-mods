using System.Text.RegularExpressions;

namespace ModMapManager.Core;

/// <summary>A dotted version such as 26.3, 1.0.0+mc26.1 or 26.4-rc-2. The "+build" part is ignored when comparing.</summary>
public sealed class Ver : IComparable<Ver>
{
    readonly long[] _parts;
    readonly string? _pre;
    public string Text { get; }

    Ver(string text, long[] parts, string? pre) { Text = text; _parts = parts; _pre = pre; }

    public static Ver? TryParse(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var m = Regex.Match(s.Trim(), @"^v?(\d{1,12}(?:\.\d{1,12})*)(?:-([0-9A-Za-z.\-]*))?(?:\+.*)?$");
        return m.Success
            ? new Ver(s.Trim(), m.Groups[1].Value.Split('.').Select(long.Parse).ToArray(), m.Groups[2].Success ? m.Groups[2].Value : null)
            : null;
    }

    public long Part(int i) => i < _parts.Length ? _parts[i] : 0;
    public int Count => _parts.Length;

    public int CompareTo(Ver? other)
    {
        if (other is null) return 1;
        for (var i = 0; i < Math.Max(Count, other.Count); i++)
            if (Part(i) != other.Part(i)) return Part(i).CompareTo(other.Part(i));
        if (_pre == other._pre) return 0;
        if (_pre is null) return 1; // a release is newer than its pre-releases
        if (other._pre is null) return -1;
        string[] a = _pre.Split('.', '-'), b = other._pre.Split('.', '-');
        for (var i = 0; i < Math.Min(a.Length, b.Length); i++)
        {
            bool na = long.TryParse(a[i], out var x), nb = long.TryParse(b[i], out var y);
            var c = na && nb ? x.CompareTo(y) : na ? -1 : nb ? 1 : string.CompareOrdinal(a[i], b[i]);
            if (c != 0) return c;
        }
        return a.Length.CompareTo(b.Length);
    }

    /// <summary>Compares two version texts; text that isn't a version counts as oldest.</summary>
    public static int Compare(string? a, string? b)
    {
        Ver? x = TryParse(a), y = TryParse(b);
        return x is null ? (y is null ? 0 : -1) : x.CompareTo(y);
    }

    /// <summary>Does Minecraft <paramref name="game"/> belong to the line a file is labelled for? 26.3 covers 26.3.1, not 26.4.</summary>
    public static bool SameLine(string game, string label) => game == label || game.StartsWith(label + ".", StringComparison.Ordinal);

    /// <summary>
    /// Fabric's version rules: every space-separated term must hold (">=26.1 &lt;26.2"), and any one of several rules is enough.
    /// Returns null when a rule can't be understood, so nobody is told a mod is broken on a guess.
    /// </summary>
    public static bool? Matches(string version, IReadOnlyCollection<string> anyOf)
    {
        if (anyOf.Count == 0) return true;
        if (TryParse(version) is not { } v) return null;
        var unknown = false;
        foreach (var rule in anyOf)
        {
            var all = true;
            foreach (var term in rule.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var r = Term(v, term);
                if (r is null) unknown = true;
                if (r != true) { all = false; break; }
            }
            if (all) return true;
        }
        return unknown ? null : false;
    }

    static bool? Term(Ver v, string term)
    {
        if (term == "*") return true;
        var m = Regex.Match(term, @"^(>=|<=|>|<|=|\^|~)?(.+)$");
        string op = m.Groups[1].Value, rest = m.Groups[2].Value;
        var wild = Regex.Match(rest, @"^(\d+(?:\.\d+)*)\.[xX*]$");
        if (wild.Success && (op == "" || op == "="))
        {
            var w = TryParse(wild.Groups[1].Value)!;
            return Enumerable.Range(0, w.Count).All(i => v.Part(i) == w.Part(i));
        }
        if (TryParse(rest) is not { } t) return null;
        var c = v.CompareTo(t);
        return op switch
        {
            ">=" => c >= 0,
            "<=" => c <= 0,
            ">" => c > 0,
            "<" => c < 0,
            "^" => c >= 0 && v.Part(0) == t.Part(0),
            "~" => c >= 0 && v.Part(0) == t.Part(0) && v.Part(1) == t.Part(1),
            _ => c == 0,
        };
    }
}
