namespace DbdCallouts.Core;

public static class AppInfo
{
    public const string Name = "DBDMap";

    public const string RepositoryOwner = "Genesiith";
    public const string RepositoryName = "DBDMap";
    public const string RepositoryUrl = "https://github.com/" + RepositoryOwner + "/" + RepositoryName;
    public const string FeedbackUrl = "https://forms.gle/2hYk7VDLAe6ffroH6";

    public static readonly string[] LegacyNames = { "Fogwise", "DbdCallouts" };

    public static string DataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Name);

    public static string CacheDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name, "cache");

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

                var legacyCache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), legacyName, "cache");
                if (!Directory.Exists(CacheDirectory) && Directory.Exists(legacyCache))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(CacheDirectory)!);
                    Directory.Move(legacyCache, CacheDirectory);
                }
            }
            catch
            {
            }
        }
    }
}
