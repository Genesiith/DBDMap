using DbdCallouts.Core.Matching;

namespace DbdCallouts.Core.Detection;

/// <summary>
/// Reconnaît le rôle joué d'après un indice affiché à l'écran :
/// pendant l'intro, le Tueur voit « TAB MATCH DETAILS » en haut à droite, le Survivant non.
/// (« TAB ABANDON », visible par les deux camps au même endroit, n'est pas un indice.)
/// </summary>
public static class RoleClassifier
{
    private static readonly string[] KillerKeywords =
    {
        "MATCH DETAILS",
        // Interface du jeu en français (formulations possibles).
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
