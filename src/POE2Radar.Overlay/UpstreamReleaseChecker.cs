using System.Net.Http.Headers;
using System.Text.Json;

namespace POE2Radar.Overlay;

internal sealed record UpstreamReleaseInfo(string TagName, string ReleaseUrl, bool IsNewer);

/// <summary>Checks the public upstream Releases API once, without downloading or applying updates.</summary>
internal static class UpstreamReleaseChecker
{
    private static readonly Uri LatestReleaseEndpoint = new("https://api.github.com/repos/Sikaka/POE2Radar/releases/latest");
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(4);

    private static readonly Version Current = typeof(RadarApp).Assembly.GetName().Version!;

    internal static object Status(Task<UpstreamReleaseInfo?> check)
    {
        var complete = check.IsCompleted;
        var release = complete && check.IsCompletedSuccessfully ? check.Result : null;
        return new
        {
            current = Current.ToString(),
            latest = release?.TagName,
            updateAvailable = release?.IsNewer ?? false,
            url = release?.ReleaseUrl ?? "",
            checkComplete = complete
        };
    }

    internal static UpstreamReleaseInfo? Parse(string? tag, Version current)
    {
        if (tag is not ['v' or 'V', ..] || !Version.TryParse(tag.AsSpan(1), out var upstream)
            || upstream.Build < 0 || upstream.Revision >= 0) return null;

        // The fourth component belongs to this fork only.
        var baseline = new Version(current.Major, current.Minor, current.Build);
        return new(tag, $"https://github.com/Sikaka/POE2Radar/releases/tag/{tag}", upstream > baseline);
    }

    internal static async Task<UpstreamReleaseInfo?> CheckAsync()
    {
        try
        {
            using var client = new HttpClient { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("POE2Radar-Custom-VersionCheck/1.0");
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var timeout = new CancellationTokenSource(RequestTimeout);
            using var response = await client.GetAsync(
                LatestReleaseEndpoint, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;

            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token).ConfigureAwait(false);
            if (!json.RootElement.TryGetProperty("tag_name", out var tagValue)) return null;
            return Parse(tagValue.GetString(), Current);
        }
        catch
        {
            // Network errors, rate limits, malformed responses, and timeout are all non-fatal.
            return null;
        }
    }
}
