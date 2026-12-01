namespace DbdCallouts.Core;

/// <summary>Trouve le dossier "maps" (celui qui contient maps.json).</summary>
public static class MapsFolder
{
    public const string CatalogFileName = "maps.json";
    public const string PacksFolderName = "packs";

    /// <summary>
    /// 1) dossier choisi dans les réglages ; 2) "maps" à côté de l'exe ;
    /// 3) en développement, "maps" dans un dossier parent (racine du dépôt).
    /// </summary>
    public static string? Locate(string? configured, string baseDirectory)
    {
        if (IsValid(configured)) return configured;

        var dir = new DirectoryInfo(baseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "maps");
            if (IsValid(candidate)) return candidate;
            dir = dir.Parent;
        }
        return null;
    }

    public static bool IsValid(string? folder) =>
        !string.IsNullOrWhiteSpace(folder) && File.Exists(Path.Combine(folder, CatalogFileName));
}
