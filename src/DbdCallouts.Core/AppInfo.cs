namespace DbdCallouts.Core;

/// <summary>Nom du produit et dossiers de données.</summary>
public static class AppInfo
{
    public const string Name = "DBDMap";

    public const string RepositoryOwner = "Genesiith";
    public const string RepositoryName = "DBDMap";
    public const string RepositoryUrl = "https://github.com/" + RepositoryOwner + "/" + RepositoryName;

    /// <summary>Anciens noms de l'appli : leurs réglages et leur cache sont repris une fois.</summary>
    public static readonly string[] LegacyNames = { "Fogwise", "DbdCallouts" };

    /// <summary>%AppData%\DBDMap : réglages et logs.</summary>
    public static string DataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Name);

    /// <summary>%LocalAppData%\DBDMap : cache des images détourées (recalculable).</summary>
    public static string CacheDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name, "cache");

    /// <summary>Reprend settings.json et le cache d'un ancien nom si DBDMap n'en a pas encore.</summary>
    public static void MigrateLegacyData()
    {
        foreach (var legacyName in LegacyNames)
        {
            try
            {
                var legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), legacyName, "settings.json");
                var current = Path.Combine(DataDirectory, "settings.json");
                if (!File.Exists(current) && File.Exists(legacy))
                {
                    Directory.CreateDirectory(DataDirectory);
                    File.Copy(legacy, current);
                }

                // Cache des images détourées : déplacé plutôt que recalculé.
                var legacyCache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), legacyName, "cache");
                if (!Directory.Exists(CacheDirectory) && Directory.Exists(legacyCache))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(CacheDirectory)!);
                    Directory.Move(legacyCache, CacheDirectory);
                }
            }
            catch
            {
                // Pas grave : l'appli repart des réglages par défaut / recalcule le cache.
            }
        }
    }
}
