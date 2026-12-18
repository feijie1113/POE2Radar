using System.Net.Http.Headers;
using System.Text.Json;

namespace POE2Radar.Overlay;

internal sealed record UpstreamReleaseInfo(string TagName, string ReleaseUrl, bool IsNewer);

/// <summary>Checks the public upstream Releases API once, without downloading or applying updates.</summary>
internal static class UpstreamReleaseChecker
{
    private static readonly Uri LatestReleaseEndpoint = new("https://api.github.com/repos/Sikaka/POE2Radar/releases/latest");
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(4);

    public static async Task<UpstreamReleaseInfo?> CheckAsync(Version currentVersion)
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
            var tagName = tagValue.GetString();
            if (string.IsNullOrWhiteSpace(tagName) ||
                !Version.TryParse(tagName.TrimStart('v', 'V'), out var upstreamVersion))
                return null;

            var releaseUrl = $"https://github.com/Sikaka/POE2Radar/releases/tag/{Uri.EscapeDataString(tagName)}";
            return new UpstreamReleaseInfo(tagName, releaseUrl, upstreamVersion > currentVersion);
        }
        catch
        {
            // Network errors, rate limits, malformed responses, and timeout are all non-fatal.
            return null;
        }
    }
}
