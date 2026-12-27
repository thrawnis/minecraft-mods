using System.Security.Cryptography;

namespace ModMapManager.Core;

public sealed record Progress(string Text, double? Fraction = null);

/// <summary>Downloads to a temporary file and checks it is exactly the file GitHub or Fabric published.</summary>
public sealed class Downloader(HttpClient http)
{
    public async Task DownloadAsync(string url, string target, long size, string? sha256, string? gitSha, string label, IProgress<Progress>? progress, CancellationToken ct)
    {
        if (sha256 is null && gitSha is null) throw new UserError($"{label} has no checksum, so it can't be checked and wasn't installed.");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        EnsureSpace(target, size);
        try
        {
            using var res = await http.GetPatientlyAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!res.IsSuccessStatusCode) throw new UserError($"Couldn't download {label} (error {(int)res.StatusCode}). Try again in a few minutes.");
            if (size <= 0) size = res.Content.Headers.ContentLength ?? 0;
            await using var from = await res.Content.ReadAsStreamAsync(ct);
            await using var to = File.Create(target);
            var buf = new byte[1 << 17];
            long done = 0;
            var last = 0L;
            while (true)
            {
                // A stalled connection gives up instead of hanging forever.
                using var stall = CancellationTokenSource.CreateLinkedTokenSource(ct);
                stall.CancelAfter(TimeSpan.FromSeconds(60));
                var n = await from.ReadAsync(buf, stall.Token);
                if (n == 0) break;
                await to.WriteAsync(buf.AsMemory(0, n), ct);
                done += n;
                if (Environment.TickCount64 - last < 100) continue;
                last = Environment.TickCount64;
                progress?.Report(new Progress(size > 0 ? $"Downloading {label}: {Text.Size(done)} of {Text.Size(size)}" : $"Downloading {label}", size > 0 ? (double)done / size : null));
            }
        }
        catch (Exception e) when (e is HttpRequestException || e is IOException && e is not FileNotFoundException || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            throw new UserError($"The download of {label} was interrupted. Nothing was changed; try again.", e);
        }
        progress?.Report(new Progress($"Checking {label}"));
        var ok = sha256 is not null ? (await Hash.Sha256(target, ct)).Equals(sha256, StringComparison.OrdinalIgnoreCase) : await Hash.Git(target, ct) == gitSha;
        if (!ok) throw new UserError($"{label} didn't arrive intact (its checksum doesn't match). Nothing was changed; try again.");
    }

    public static void EnsureSpace(string path, long needed)
    {
        long free;
        try { free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path))!).AvailableFreeSpace; }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { return; } // network folders can't say
        if (free < needed + (100L << 20)) throw new UserError($"Not enough disk space: this needs {Text.Size(needed)} and only {Text.Size(free)} is free.");
    }
}

public static class Hash
{
    public static async Task<string> Sha256(string file, CancellationToken ct = default)
    {
        await using var s = File.OpenRead(file);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(s, ct));
    }

    /// <summary>The hash git (and so GitHub) uses for a file in a repository.</summary>
    public static async Task<string> Git(string file, CancellationToken ct = default)
    {
        await using var s = File.OpenRead(file);
        return await Git(s, s.Length, ct);
    }

    public static async Task<string> Git(Stream s, long length, CancellationToken ct = default)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        sha.AppendData(System.Text.Encoding.ASCII.GetBytes($"blob {length}\0"));
        var buf = new byte[81920];
        for (int n; (n = await s.ReadAsync(buf, ct)) > 0;) sha.AppendData(buf, 0, n);
        return Convert.ToHexStringLower(sha.GetHashAndReset());
    }
}

public static class Text
{
    public static string Size(long bytes) => bytes switch
    {
        < 1 << 10 => $"{bytes} bytes",
        < 1 << 20 => $"{bytes / 1024.0:0} KB",
        < 10L << 20 => $"{bytes / 1048576.0:0.0} MB",
        < 1L << 30 => $"{bytes / 1048576.0:0} MB",
        _ => $"{bytes / 1073741824.0:0.0} GB",
    };

    public static string Count(int n, string one, string? many = null) => n == 1 ? $"1 {one}" : $"{n} {many ?? one + "s"}";
}
