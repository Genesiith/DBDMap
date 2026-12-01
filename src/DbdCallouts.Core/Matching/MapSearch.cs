using DbdCallouts.Core.Catalog;

namespace DbdCallouts.Core.Matching;

public sealed record SearchHit(MapEntry Map, double Score, string MatchedName);

/// <summary>
/// Recherche manuelle instantanée : 2-3 lettres suffisent ("coa" -> Coal Tower, "rpd" -> les deux ailes,
/// "ct" -> initiales de Coal Tower, "macm" -> toutes les maps du domaine MacMillan).
/// </summary>
public sealed class MapSearch
{
    private readonly List<(MapEntry Map, string Name, string Norm, string[] Words, string Initials, bool IsRealm)> _entries = new();

    public MapSearch(MapCatalog catalog)
    {
        foreach (var map in catalog.Maps)
        {
            foreach (var name in map.AllNames().Distinct())
                Add(map, name, isRealm: false);
            foreach (var realmName in map.RealmEntry.AllNames().Distinct())
                Add(map, realmName, isRealm: true);
        }
    }

    private void Add(MapEntry map, string name, bool isRealm)
    {
        var norm = TextNormalizer.Normalize(name);
        if (norm.Length == 0) return;
        var words = norm.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var initials = new string(words.Select(w => w[0]).ToArray());
        _entries.Add((map, name, norm, words, initials, isRealm));
    }

    public IReadOnlyList<SearchHit> Search(string? query, int max = 8)
    {
        var q = TextNormalizer.Normalize(query);
        if (q.Length == 0) return Array.Empty<SearchHit>();
        var qNoSpace = q.Replace(" ", "");

        var best = new Dictionary<MapEntry, SearchHit>();
        foreach (var e in _entries)
        {
            var score = Score(q, qNoSpace, e.Norm, e.Words, e.Initials);
            if (score <= 0) continue;
            if (e.IsRealm) score *= 0.6;

            if (!best.TryGetValue(e.Map, out var hit) || score > hit.Score)
                best[e.Map] = new SearchHit(e.Map, score, e.Name);
        }

        return best.Values
            .OrderByDescending(h => h.Score)
            .ThenBy(h => h.Map.En, StringComparer.OrdinalIgnoreCase)
            .Take(max)
            .ToList();
    }

    private static double Score(string q, string qNoSpace, string norm, string[] words, string initials)
    {
        if (norm == q) return 100;
        if (norm.StartsWith(q, StringComparison.Ordinal)) return 95 - Math.Min(10, (norm.Length - q.Length) * 0.2);

        // Début d'un mot : "tow" -> Coal TOWer ; mots consécutifs : "coal to".
        for (var i = 0; i < words.Length; i++)
        {
            var rest = string.Join(' ', words.Skip(i));
            if (rest.StartsWith(q, StringComparison.Ordinal)) return 88 - i;
        }

        if (qNoSpace.Length >= 2 && initials.StartsWith(qNoSpace, StringComparison.Ordinal)) return 80;
        if (norm.Contains(q, StringComparison.Ordinal)) return 70;
        if (qNoSpace.Length >= 3 && IsSubsequence(qNoSpace, norm.Replace(" ", ""))) return 50;

        if (q.Length >= 4)
        {
            var fuzzy = Fuzzy.PartialRatio(norm, q);
            if (fuzzy >= 0.75) return 40 * fuzzy;
        }
        return 0;
    }

    private static bool IsSubsequence(string needle, string haystack)
    {
        var i = 0;
        foreach (var c in haystack)
        {
            if (c == needle[i] && ++i == needle.Length) return true;
        }
        return false;
    }
}
