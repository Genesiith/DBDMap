using System.Security.Cryptography;
using System.Text.Json;

namespace DbdCallouts.Core.Updates;

/// <summary>
/// "update.json", published with each release: the exe and the maps zip with their size and SHA-256, and every file of the
/// maps folder, so DBDMap downloads the images again only when one of them changed.
/// </summary>
public sealed class UpdateManifest
{
    public const string FileName = "update.json";
    public const string ExeAssetName = "DBDMap.exe";
    public const string MapsAssetName = "DBDMap-maps.zip";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public string Version { get; set; } = "";
    public UpdateFile Exe { get; set; } = new();
    public UpdateFile Maps { get; set; } = new();
    public List<MapsFile> MapsFiles { get; set; } = new();

    public static UpdateManifest Parse(string json) =>
        JsonSerializer.Deserialize<UpdateManifest>(json, Options) ?? throw new InvalidDataException("update.json vide");

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>For the release workflow: describes the exe, the maps zip and the maps folder they come from.</summary>
    public static UpdateManifest Build(string version, string exePath, string mapsZipPath, string mapsFolder) => new()
    {
        Version = version,
        Exe = UpdateFile.Of(exePath, ExeAssetName),
        Maps = UpdateFile.Of(mapsZipPath, MapsAssetName),
        MapsFiles = Directory.EnumerateFiles(mapsFolder, "*", SearchOption.AllDirectories)
            .Select(path => new MapsFile
            {
                Path = RelativePath(mapsFolder, path),
                Size = new FileInfo(path).Length,
                Sha256 = Hash(path),
            })
            .OrderBy(f => f.Path, StringComparer.Ordinal)
            .ToList(),
    };

    /// <summary>The files of the release missing or different in this maps folder. Files only found here (own packs) don't count.</summary>
    public IReadOnlyList<MapsFile> MissingMapsFiles(string? localMapsFolder) =>
        MapsFiles.Where(f =>
        {
            if (localMapsFolder is null) return true;
            var local = System.IO.Path.Combine(localMapsFolder, f.Path.Replace('/', System.IO.Path.DirectorySeparatorChar));
            if (!File.Exists(local)) return true;
            // Same size: only then is it worth reading the file.
            return new FileInfo(local).Length != f.Size || !string.Equals(Hash(local), f.Sha256, StringComparison.OrdinalIgnoreCase);
        }).ToList();

    public static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    public static string RelativePath(string folder, string path) =>
        System.IO.Path.GetRelativePath(folder, path).Replace('\\', '/');
}

public sealed class UpdateFile
{
    public string Name { get; set; } = "";
    public long Size { get; set; }
    public string Sha256 { get; set; } = "";

    public static UpdateFile Of(string path, string name) => new()
    {
        Name = name,
        Size = new FileInfo(path).Length,
        Sha256 = UpdateManifest.Hash(path),
    };

    /// <summary>True if this file on disk is exactly the one described.</summary>
    public bool Matches(string path) =>
        File.Exists(path) && new FileInfo(path).Length == Size
        && string.Equals(UpdateManifest.Hash(path), Sha256, StringComparison.OrdinalIgnoreCase);
}

public sealed class MapsFile
{
    /// <summary>Inside the maps folder, with "/" (also the path inside the maps zip).</summary>
    public string Path { get; set; } = "";
    public long Size { get; set; }
    public string Sha256 { get; set; } = "";
}
