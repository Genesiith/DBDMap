using System.Text.Json;
using System.Text.Json.Serialization;
using DbdCallouts.Core.Matching;

namespace DbdCallouts.Core.Catalog;

public sealed class RealmEntry
{
    public string Id { get; set; } = "";
    public string En { get; set; } = "";
    public string Fr { get; set; } = "";
    public List<string> Aliases { get; set; } = new();

    [JsonIgnore] public List<MapEntry> Maps { get; } = new();

    public IEnumerable<string> AllNames() => new[] { En, Fr }.Concat(Aliases).Where(n => !string.IsNullOrWhiteSpace(n));

    public string DisplayName(string language) => language == "fr" && Fr.Length > 0 ? Fr : En;
}

public sealed class MapEntry
{
    public string Id { get; set; } = "";
    public string Realm { get; set; } = "";
    public string En { get; set; } = "";
    public string Fr { get; set; } = "";
    public List<string> Aliases { get; set; } = new();
    public List<string> FileAliases { get; set; } = new();

    [JsonIgnore] public RealmEntry RealmEntry { get; internal set; } = null!;

    public IEnumerable<string> AllNames() => new[] { En, Fr }.Concat(Aliases).Where(n => !string.IsNullOrWhiteSpace(n));

    public string DisplayName(string language) => language == "fr" && Fr.Length > 0 ? Fr : En;

    public override string ToString() => $"{En} ({RealmEntry?.En ?? Realm})";
}

public sealed class MapCatalogFile
{
    public int Version { get; set; } = 1;
    public string? Updated { get; set; }
    public List<RealmEntry> Realms { get; set; } = new();
    public List<MapEntry> Maps { get; set; } = new();
}

public sealed class MapCatalog
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly Dictionary<string, MapEntry> _mapsById;
    private readonly Dictionary<string, RealmEntry> _realmsById;

    public IReadOnlyList<RealmEntry> Realms { get; }
    public IReadOnlyList<MapEntry> Maps { get; }

    public MapCatalog(MapCatalogFile file)
    {
        var errors = new List<string>();

        _realmsById = new Dictionary<string, RealmEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var realm in file.Realms)
        {
            if (string.IsNullOrWhiteSpace(realm.Id) || string.IsNullOrWhiteSpace(realm.En))
                errors.Add(Loc.T($"Realm without id or English name: '{realm.Id}'.", $"Royaume sans id ou sans nom anglais : '{realm.Id}'."));
            else if (!_realmsById.TryAdd(realm.Id, realm))
                errors.Add(Loc.T($"Duplicate realm: '{realm.Id}'.", $"Royaume en double : '{realm.Id}'."));
        }

        _mapsById = new Dictionary<string, MapEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var map in file.Maps)
        {
            if (string.IsNullOrWhiteSpace(map.Id) || string.IsNullOrWhiteSpace(map.En))
            {
                errors.Add(Loc.T($"Map without id or English name: '{map.Id}'.", $"Map sans id ou sans nom anglais : '{map.Id}'."));
                continue;
            }
            if (!_mapsById.TryAdd(map.Id, map))
            {
                errors.Add(Loc.T($"Duplicate map: '{map.Id}'.", $"Map en double : '{map.Id}'."));
                continue;
            }
            if (!_realmsById.TryGetValue(map.Realm, out var realm))
            {
                errors.Add(Loc.T($"Map '{map.Id}' refers to an unknown realm: '{map.Realm}'.", $"La map '{map.Id}' référence un royaume inconnu : '{map.Realm}'."));
                continue;
            }
            map.RealmEntry = realm;
            realm.Maps.Add(map);
        }

        if (errors.Count > 0)
            throw new InvalidDataException(Loc.T("Invalid maps.json:", "maps.json invalide :") + "\n- " + string.Join("\n- ", errors));

        Realms = file.Realms;
        Maps = file.Maps;
    }

    public static MapCatalog Load(string path)
    {
        using var stream = File.OpenRead(path);
        var file = JsonSerializer.Deserialize<MapCatalogFile>(stream, JsonOptions)
                   ?? throw new InvalidDataException(Loc.T("maps.json is empty.", "maps.json est vide."));
        return new MapCatalog(file);
    }

    public MapEntry? FindMap(string id) => _mapsById.GetValueOrDefault(id);
    public RealmEntry? FindRealm(string id) => _realmsById.GetValueOrDefault(id);

    public MapEntry? FindMapByName(string name)
    {
        var key = TextNormalizer.Normalize(name);
        return Maps.FirstOrDefault(m => m.AllNames().Any(n => TextNormalizer.Normalize(n) == key));
    }
}
