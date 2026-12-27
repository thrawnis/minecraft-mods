namespace ModMapManager.Core;

public static class Web
{
    /// <summary>How long to wait before each new try.</summary>
    public static IReadOnlyList<TimeSpan> Waits { get; set; } = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(10)];

    /// <summary>A GET that tries again when the server says it's briefly too busy (errors 500 to 599).</summary>
    public static async Task<HttpResponseMessage> GetPatientlyAsync(this HttpClient http, string url, HttpCompletionOption until, CancellationToken ct)
    {
        foreach (var wait in Waits)
        {
            var res = await http.GetAsync(url, until, ct);
            if ((int)res.StatusCode < 500) return res;
            res.Dispose();
            await Task.Delay(wait, ct);
        }
        return await http.GetAsync(url, until, ct);
    }
}
