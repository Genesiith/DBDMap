namespace DbdCallouts.Core;

public static class MapsFolder
{
    public const string CatalogFileName = "maps.json";
    public const string PacksFolderName = "packs";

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
