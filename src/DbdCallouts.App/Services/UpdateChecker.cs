using System.IO;
using System.Net.Http;
using System.Text.Json;
using DbdCallouts.Core;

namespace DbdCallouts.App.Services;

public sealed class UpdateChecker
{
    /// <summary>A published release: its version, its page, and its files (name to download address).</summary>
    public sealed record Release(Version Version, string Url, IReadOnlyDictionary<string, string> Assets);

    private static readonly string LatestReleaseApi =
        $"https://api.github.com/repos/{AppInfo.RepositoryOwner}/{AppInfo.RepositoryName}/releases/latest";

    /// <summary>
    /// For testing the updates without publishing: a folder with a release.json shaped like GitHub's answer
    /// (tag_name, html_url, assets with name and browser_download_url, which may be file paths).
    /// </summary>
    private const string FeedVariable = "DBDMAP_UPDATE_FEED";

    public Release? Available { get; private set; }

    public static Version CurrentVersion => typeof(UpdateChecker).Assembly.GetName().Version ?? new Version(0, 0);

    public static HttpClient NewClient(TimeSpan timeout)
    {
        var http = new HttpClient { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"{AppInfo.Name}/{CurrentVersion.ToString(3)}");
        return http;
    }

    public async Task<Release?> CheckAsync()
    {
        try
        {
            string json;
            var feed = Environment.GetEnvironmentVariable(FeedVariable);
            if (!string.IsNullOrWhiteSpace(feed))
            {
                json = await File.ReadAllTextAsync(Path.Combine(feed, "release.json"));
            }
            else
            {
                using var http = NewClient(TimeSpan.FromSeconds(10));
                http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                json = await http.GetStringAsync(LatestReleaseApi);
            }

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var tag = root.GetProperty("tag_name").GetString() ?? "";
            var url = root.TryGetProperty("html_url", out var page) ? page.GetString() ?? AppInfo.RepositoryUrl : AppInfo.RepositoryUrl;
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest)) return null;

            var assets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (root.TryGetProperty("assets", out var list))
                foreach (var asset in list.EnumerateArray())
                    if (asset.GetProperty("name").GetString() is { } name && asset.GetProperty("browser_download_url").GetString() is { } address)
                        assets[name] = address;

            Log.Info($"Mises à jour : dernière version {latest}, installée {CurrentVersion.ToString(3)}.");
            Available = latest > CurrentVersion ? new Release(latest, url, assets) : null;
            return Available;
        }
        catch (Exception ex)
        {
            Log.Info("Vérification des mises à jour impossible : " + ex.Message);
            return null;
        }
    }
}
