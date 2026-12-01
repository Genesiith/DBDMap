using System.Text;
using System.Text.RegularExpressions;
using DbdCallouts.Core.Catalog;
using DbdCallouts.Core.Matching;

namespace DbdCallouts.Core.Packs;

/// <summary>Une image de callouts pour une map, dans un pack donné.</summary>
public sealed record MapImage(string Pack, string MapId, string Path, string Variant)
{
    public bool IsBase => Variant.Length == 0;
}

/// <summary>
/// Index des packs d'images. Un pack = un sous-dossier de maps/packs (Hens333, KaiserAleex...),
/// rangé librement (Royaume/Map.ext en général). Les fichiers sont reconnus par leur nom,
/// avec la même tolérance aux fautes que l'OCR ("Rancid Abbatoir", "Badham Preeschool"...).
/// </summary>
public sealed class PackIndex
{
    public static readonly string[] ImageExtensions = { ".png", ".jpg", ".jpeg", ".webp", ".gif", ".bmp" };

    private static readonly Regex Parenthesis = new(@"\(([^)]*)\)", RegexOptions.Compiled);
    private static readonly Regex VariantToken = new(@"^(\d+|I{1,3}|IV|V|EU|NA)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly Dictionary<string, Dictionary<string, List<MapImage>>> _byPack = new(StringComparer.OrdinalIgnoreCase);

    public string Root { get; }
    public IReadOnlyList<string> Packs { get; private set; } = Array.Empty<string>();
    public List<string> UnmatchedFiles { get; } = new();

    private PackIndex(string root) => Root = root;

    public static PackIndex Scan(string packsRoot, MapCatalog catalog)
    {
        var index = new PackIndex(packsRoot);
        if (!Directory.Exists(packsRoot)) return index;

        var resolver = new FileNameResolver(catalog);
        var packs = new List<string>();

        foreach (var packDir in Directory.GetDirectories(packsRoot).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            var pack = System.IO.Path.GetFileName(packDir);
            var maps = new Dictionary<string, List<MapImage>>(StringComparer.OrdinalIgnoreCase);

            var files = Directory.EnumerateFiles(packDir, "*.*", SearchOption.AllDirectories)
                .Where(f => ImageExtensions.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant()))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase);

            foreach (var file in files)
            {
                var stem = System.IO.Path.GetFileNameWithoutExtension(file);
                var (matched, variant) = resolver.Resolve(stem);
                if (matched.Count == 0)
                {
                    index.UnmatchedFiles.Add(System.IO.Path.GetRelativePath(packsRoot, file));
                    continue;
                }

                foreach (var map in matched)
                {
                    if (!maps.TryGetValue(map.Id, out var list)) maps[map.Id] = list = new List<MapImage>();
                    var label = variant;
                    var n = 2;
                    while (list.Any(i => i.Variant == label)) label = $"{variant} ({n++})".Trim();
                    list.Add(new MapImage(pack, map.Id, file, label));
                }
            }

            foreach (var list in maps.Values)
                list.Sort((a, b) => a.IsBase != b.IsBase ? (a.IsBase ? -1 : 1) : string.Compare(a.Variant, b.Variant, StringComparison.OrdinalIgnoreCase));

            if (maps.Count > 0)
            {
                index._byPack[pack] = maps;
                packs.Add(pack);
            }
        }

        index.Packs = packs;
        return index;
    }

    public IReadOnlyList<MapImage> Get(string pack, string mapId) =>
        _byPack.TryGetValue(pack, out var maps) && maps.TryGetValue(mapId, out var list) ? list : Array.Empty<MapImage>();

    public int MapCount(string pack) => _byPack.TryGetValue(pack, out var maps) ? maps.Count : 0;

    /// <summary>
    /// Images à afficher pour une map : celles du pack préféré, sinon celles du pack le plus complet qui l'a.
    /// </summary>
    public IReadOnlyList<MapImage> Resolve(string mapId, string? preferredPack)
    {
        if (!string.IsNullOrEmpty(preferredPack))
        {
            var preferred = Get(preferredPack, mapId);
            if (preferred.Count > 0) return preferred;
        }

        foreach (var pack in Packs.OrderByDescending(MapCount))
        {
            var images = Get(pack, mapId);
            if (images.Count > 0) return images;
        }
        return Array.Empty<MapImage>();
    }

    public bool HasAnyImage(string mapId) => Packs.Any(p => Get(p, mapId).Count > 0);

    /// <summary>Nom de variante affiché dans la langue de l'interface ("Upper floor" -> "Étage haut").</summary>
    public static string VariantLabel(string variant) => !Loc.IsFrench ? variant : variant switch
    {
        "Upper floor" => "Étage haut",
        "Lower floor" => "Étage bas",
        _ => variant,
    };

    /// <summary>Rapport lisible : ce que chaque pack couvre, ce qui manque, les fichiers non reconnus.</summary>
    public string BuildReport(MapCatalog catalog)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{Loc.T("Packs folder", "Dossier des packs")} : {Root}");
        sb.AppendLine(Loc.T($"{catalog.Maps.Count} maps in maps.json, {Packs.Count} pack(s).",
                            $"{catalog.Maps.Count} maps dans maps.json, {Packs.Count} pack(s)."));
        sb.AppendLine();

        foreach (var pack in Packs)
        {
            sb.AppendLine($"== {pack} : {MapCount(pack)}/{catalog.Maps.Count} maps ==");
            foreach (var map in catalog.Maps)
            {
                var images = Get(pack, map.Id);
                if (images.Count == 0) continue;
                var variants = images.Count == 1 && images[0].IsBase
                    ? ""
                    : "  [" + string.Join(" | ", images.Select(i => i.IsBase ? Loc.T("main", "principale") : VariantLabel(i.Variant))) + "]";
                sb.AppendLine($"  OK  {map.En}{variants}");
            }
            var missing = catalog.Maps.Where(m => Get(pack, m.Id).Count == 0).Select(m => m.En).ToList();
            if (missing.Count > 0) sb.AppendLine($"  {Loc.T("Missing", "Manquantes")} : " + string.Join(", ", missing));
            sb.AppendLine();
        }

        var nowhere = catalog.Maps.Where(m => !HasAnyImage(m.Id)).Select(m => m.En).ToList();
        sb.AppendLine(nowhere.Count == 0
            ? Loc.T("Every map has at least one image.", "Toutes les maps ont au moins une image.")
            : Loc.T("Maps without any image: ", "Maps sans aucune image : ") + string.Join(", ", nowhere));

        if (UnmatchedFiles.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine(Loc.T("Unrecognized files (rename them or add them as fileAliases in maps.json):",
                                "Fichiers non reconnus (à renommer ou à ajouter en fileAliases dans maps.json) :"));
            foreach (var f in UnmatchedFiles) sb.AppendLine("  ? " + f);
        }
        return sb.ToString();
    }

    /// <summary>Transforme un nom de fichier en (maps, variante).</summary>
    internal sealed class FileNameResolver
    {
        private readonly List<(MapEntry Map, string Norm)> _names = new();
        private readonly Dictionary<string, List<MapEntry>> _fileAliases = new();

        public FileNameResolver(MapCatalog catalog)
        {
            foreach (var map in catalog.Maps)
            {
                foreach (var name in map.AllNames())
                {
                    var norm = TextNormalizer.Normalize(name);
                    _names.Add((map, norm));
                    var stripped = TextNormalizer.StripLeadingArticle(norm);
                    if (stripped != norm) _names.Add((map, stripped));
                }
                foreach (var alias in map.FileAliases)
                {
                    var norm = TextNormalizer.Normalize(alias);
                    if (!_fileAliases.TryGetValue(norm, out var list)) _fileAliases[norm] = list = new List<MapEntry>();
                    list.Add(map);
                }
            }
        }

        public (IReadOnlyList<MapEntry> Maps, string Variant) Resolve(string fileStem)
        {
            var stem = fileStem.Replace('_', ' ');

            // "Coal Tower 1 - Istari" : ce qui suit " - " est la signature de l'auteur.
            var dash = stem.IndexOf(" - ", StringComparison.Ordinal);
            if (dash > 0) stem = stem[..dash];

            // "Midwich (Upper Floor)" : la parenthèse décrit la variante.
            var parenthesized = Parenthesis.Matches(stem).Select(m => m.Groups[1].Value.Trim()).Where(v => v.Length > 0).ToList();
            stem = Parenthesis.Replace(stem, " ");

            // "Coal Tower 2", "Dead Dawg Saloon EU", "Badham Preschool III" : suffixes de variante.
            var words = TextNormalizer.Normalize(stem).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
            var suffixes = new List<string>();
            while (words.Count > 1 && VariantToken.IsMatch(words[^1]))
            {
                suffixes.Insert(0, words[^1]);
                words.RemoveAt(words.Count - 1);
            }
            var key = string.Join(' ', words);

            var variant = parenthesized.Count > 0
                ? string.Join(" / ", parenthesized.Select(Translate))
                : string.Join(" ", suffixes.Select(Translate));

            if (_fileAliases.TryGetValue(key, out var aliased)) return (aliased, variant);

            var exact = _names.Where(n => n.Norm == key).Select(n => n.Map).Distinct().ToList();
            if (exact.Count > 0) return (exact, variant);

            var best = _names
                .Select(n => (n.Map, Score: Fuzzy.Ratio(key, n.Norm)))
                .Concat(_fileAliases.SelectMany(kv => kv.Value.Select(m => (Map: m, Score: Fuzzy.Ratio(key, kv.Key)))))
                .OrderByDescending(x => x.Score)
                .FirstOrDefault();

            return best.Map is not null && best.Score >= 0.85
                ? (new[] { best.Map }, variant)
                : (Array.Empty<MapEntry>(), variant);
        }

        private static string Translate(string raw)
        {
            var norm = TextNormalizer.Normalize(raw);
            return norm switch
            {
                "UPPER FLOOR" => "Upper floor",
                "LOWER FLOOR" => "Lower floor",
                "I" or "1" => "Version 1",
                "II" or "2" => "Version 2",
                "III" or "3" => "Version 3",
                "IV" or "4" => "Version 4",
                "V" or "5" => "Version 5",
                _ when int.TryParse(norm, out var n) => $"Version {n}",
                _ => raw.Trim(),
            };
        }
    }
}
