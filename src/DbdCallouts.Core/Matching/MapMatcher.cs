using System.Text.RegularExpressions;
using DbdCallouts.Core.Catalog;

namespace DbdCallouts.Core.Matching;

public sealed class MatcherOptions
{
    public double MinScore { get; set; } = 0.82;
    public double MinMargin { get; set; } = 0.04;
    public double CertainScore { get; set; } = 0.97;
    public double RealmScore { get; set; } = 0.85;
    public double SameRealmBonus { get; set; } = 0.03;
    public double OtherRealmPenalty { get; set; } = 0.06;
}

public sealed record MatchCandidate(MapEntry Map, double Score, string MatchedText, string MatchedName);

public sealed class MatchResult
{
    public MapEntry? Map { get; init; }
    public double Score { get; init; }
    public double Margin { get; init; }
    public bool Accepted { get; init; }
    public RealmEntry? Realm { get; init; }
    public double RealmScore { get; init; }
    public string Reason { get; init; } = "";
    public IReadOnlyList<MatchCandidate> Top { get; init; } = Array.Empty<MatchCandidate>();

    public override string ToString() =>
        Map is null
            ? $"aucune map ({Reason})"
            : $"{(Accepted ? "OK" : "REFUSÉ")} {Map.En} score={Score:0.000} écart={Margin:0.000} ({Reason})";
}

public sealed class MapMatcher
{
    private static readonly Regex Separator = new(@"\s+[-–—:|]\s+", RegexOptions.Compiled);

    private readonly MapCatalog _catalog;
    private readonly MatcherOptions _options;
    private readonly List<(MapEntry Map, string Name, string Folded)> _mapNames = new();
    private readonly List<(RealmEntry Realm, string Folded)> _realmNames = new();

    public MapMatcher(MapCatalog catalog, MatcherOptions? options = null)
    {
        _catalog = catalog;
        _options = options ?? new MatcherOptions();

        foreach (var map in catalog.Maps)
        {
            var seen = new HashSet<string>();
            foreach (var name in map.AllNames())
            {
                var folded = TextNormalizer.Fold(name);
                if (folded.Length > 0 && seen.Add(folded)) _mapNames.Add((map, name, folded));
                var stripped = TextNormalizer.StripLeadingArticle(folded);
                if (stripped != folded && seen.Add(stripped)) _mapNames.Add((map, name, stripped));
            }
        }

        foreach (var realm in catalog.Realms)
        {
            foreach (var name in realm.AllNames())
            {
                var folded = TextNormalizer.Fold(name);
                if (folded.Length > 0) _realmNames.Add((realm, folded));
            }
        }
    }

    public MatchResult Match(params string[] lines) => Match((IEnumerable<string>)lines);

    public MatchResult Match(IEnumerable<string> lines)
    {
        var candidates = BuildCandidates(lines);
        if (candidates.Count == 0)
            return new MatchResult { Reason = "aucun texte lu" };

        RealmEntry? realm = null;
        double realmScore = 0;
        var mapLines = new List<string>();

        foreach (var text in candidates)
        {
            var (bestRealm, rScore) = BestRealm(text);
            var mScore = _mapNames.Count == 0 ? 0 : _mapNames.Max(n => NameScore(text, n.Folded));

            if (bestRealm is not null && rScore >= _options.RealmScore && rScore >= mScore)
            {
                if (rScore > realmScore) { realm = bestRealm; realmScore = rScore; }
            }
            else
            {
                mapLines.Add(text);
            }
        }

        var perMap = new Dictionary<MapEntry, MatchCandidate>();
        foreach (var text in mapLines)
        {
            foreach (var (map, name, folded) in _mapNames)
            {
                var score = NameScore(text, folded);
                if (realm is not null)
                    score = map.RealmEntry == realm
                        ? Math.Min(1.0, score + _options.SameRealmBonus)
                        : score - _options.OtherRealmPenalty;

                if (!perMap.TryGetValue(map, out var existing) || score > existing.Score)
                    perMap[map] = new MatchCandidate(map, score, text, name);
            }
        }

        var ranked = perMap.Values.OrderByDescending(c => c.Score).ToList();
        var top = ranked.FirstOrDefault();

        var legibleUnknownName = mapLines.Any(text =>
            text.Count(char.IsLetter) >= 6 && _mapNames.Max(n => NameScore(text, n.Folded)) < 0.55);
        if ((top is null || top.Score < _options.MinScore) && realm is { Maps.Count: 1 } && !legibleUnknownName)
        {
            var only = realm.Maps[0];
            return new MatchResult
            {
                Map = only,
                Score = realmScore * 0.95,
                Margin = 1,
                Accepted = realmScore * 0.95 >= _options.MinScore,
                Realm = realm,
                RealmScore = realmScore,
                Reason = "déduite du royaume (une seule map)",
                Top = ranked.Take(5).ToList(),
            };
        }

        if (top is null)
            return new MatchResult { Realm = realm, RealmScore = realmScore, Reason = "aucune ligne de map" };

        var second = ranked.Skip(1).FirstOrDefault();
        var margin = top.Score - (second?.Score ?? 0);

        string reason;
        bool accepted;
        if (top.Score < _options.MinScore)
        {
            accepted = false;
            reason = $"score trop bas (< {_options.MinScore:0.00})";
        }
        else if (margin < _options.MinMargin && top.Score < _options.CertainScore)
        {
            accepted = false;
            reason = $"ambigu avec {second!.Map.En}";
        }
        else
        {
            accepted = true;
            reason = $"lu « {top.MatchedText} »";
        }

        return new MatchResult
        {
            Map = top.Map,
            Score = top.Score,
            Margin = margin,
            Accepted = accepted,
            Realm = realm,
            RealmScore = realmScore,
            Reason = reason,
            Top = ranked.Take(5).ToList(),
        };
    }

    private static double NameScore(string text, string name)
    {
        var ratio = Fuzzy.Ratio(text, name);
        if (text.Length > name.Length && name.Length >= 6)
            ratio = Math.Max(ratio, Fuzzy.PartialRatio(text, name) * 0.97);
        return ratio;
    }

    private (RealmEntry? Realm, double Score) BestRealm(string text)
    {
        RealmEntry? best = null;
        double bestScore = 0;
        foreach (var (realm, folded) in _realmNames)
        {
            var score = Fuzzy.Ratio(text, folded);
            if (score > bestScore) { best = realm; bestScore = score; }
        }
        return (best, bestScore);
    }

    private static List<string> BuildCandidates(IEnumerable<string> lines)
    {
        var folded = new List<string>();
        var result = new List<string>();

        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var f = TextNormalizer.Fold(line);
            if (f.Length < 3) continue;
            folded.Add(f);
            result.Add(f);

            foreach (var part in Separator.Split(line))
            {
                var p = TextNormalizer.Fold(part);
                if (p.Length >= 3 && p != f) result.Add(p);
            }
        }

        for (var i = 0; i + 1 < folded.Count; i++)
            result.Add(folded[i] + " " + folded[i + 1]);

        return result.Distinct().ToList();
    }
}
