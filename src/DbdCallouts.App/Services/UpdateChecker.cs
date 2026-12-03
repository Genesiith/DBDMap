using System.Net.Http;
using System.Text.Json;
using DbdCallouts.Core;

namespace DbdCallouts.App.Services;

/// <summary>
/// Au lancement, demande à GitHub quelle est la dernière version publiée de DBDMap.
/// Une seule requête vers api.github.com, sans aucune donnée personnelle (pas d'identifiant, pas de statistiques).
/// Désactivable dans Réglages > Application.
/// </summary>
public sealed class UpdateChecker
{
    public sealed record Release(Version Version, string Url);

    private static readonly string LatestReleaseApi =
        $"https://api.github.com/repos/{AppInfo.RepositoryOwner}/{AppInfo.RepositoryName}/releases/latest";

    /// <summary>Nouvelle version trouvée (null si à jour ou pas encore vérifié).</summary>
    public Release? Available { get; private set; }

    public static Version CurrentVersion => typeof(UpdateChecker).Assembly.GetName().Version ?? new Version(0, 0);

    public async Task<Release?> CheckAsync()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd($"{AppInfo.Name}/{CurrentVersion.ToString(3)}");
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

            using var doc = JsonDocument.Parse(await http.GetStringAsync(LatestReleaseApi));
            var tag = doc.RootElement.GetProperty("tag_name").GetString() ?? "";
            var url = doc.RootElement.GetProperty("html_url").GetString() ?? AppInfo.RepositoryUrl;
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest)) return null;

            Log.Info($"Mises à jour : dernière version {latest}, installée {CurrentVersion.ToString(3)}.");
            Available = latest > CurrentVersion ? new Release(latest, url) : null;
            return Available;
        }
        catch (Exception ex)
        {
            Log.Info("Vérification des mises à jour impossible : " + ex.Message); // hors ligne, GitHub indisponible…
            return null;
        }
    }
}
