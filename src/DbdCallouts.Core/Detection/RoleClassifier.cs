using DbdCallouts.Core.Matching;

namespace DbdCallouts.Core.Detection;

public static class RoleClassifier
{
    private static readonly string[] KillerKeywords =
    {
        "MATCH DETAILS",
        "DETAILS DU MATCH", "DETAILS DE LA PARTIE", "DETAILS DE MATCH",
    };

    public static bool IsKillerCue(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            var words = TextNormalizer.Fold(line).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (var keyword in KillerKeywords)
            {
                var target = TextNormalizer.Fold(keyword);
                var size = target.Split(' ').Length;
                for (var start = 0; start + size <= words.Length; start++)
                {
                    var piece = string.Join(' ', words, start, size);
                    if (Fuzzy.Ratio(piece, target) >= 0.8) return true;
                }
            }
        }
        return false;
    }
}
