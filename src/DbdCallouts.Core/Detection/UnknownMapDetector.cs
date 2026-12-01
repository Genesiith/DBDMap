using DbdCallouts.Core.Matching;

namespace DbdCallouts.Core.Detection;

/// <summary>
/// Repère un nom de map qui ne fait pas partie de maps.json (nouveau chapitre sorti après la version installée),
/// pour prévenir le joueur au lieu de ne rien afficher.
/// Prudent : seulement quand le texte a clairement la forme d'un nom de map à l'écran.
/// </summary>
public static class UnknownMapDetector
{
    /// <summary>
    /// Intro de partie : un royaume connu a été lu (ligne du dessous) mais le nom au-dessus ne correspond à aucune map.
    /// Renvoie le nom lu, ou null.
    /// </summary>
    public static string? FromIntro(IReadOnlyList<string> lines, MatchResult result)
    {
        if (result.Accepted || result.Realm is null || result.RealmScore < 0.9) return null;
        return lines
            .Where(l => !IsRealmLine(l, result) && LooksLikeName(l))
            .OrderByDescending(l => l.Length)
            .FirstOrDefault()?.Trim();
    }

    /// <summary>
    /// Menu Échap (QUIT visible, vérifié par l'appelant) : « ROYAUME - MAP » où la map est inconnue.
    /// Renvoie le nom de la map lu, ou null.
    /// </summary>
    public static string? FromEscMenu(IReadOnlyList<string> lines, MatchResult result)
    {
        if (result.Accepted) return null;
        foreach (var line in lines)
        {
            var parts = line.Split(" - ", 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 2 && LooksLikeName(parts[0]) && LooksLikeName(parts[1])) return parts[1];
        }
        return null;
    }

    /// <summary>Le texte a-t-il la forme « ROYAUME - MAP » du menu Échap ?</summary>
    public static bool LooksLikeEscMenuTitle(IEnumerable<string> lines) =>
        lines.Any(l => l.Split(" - ", 2, StringSplitOptions.TrimEntries) is [var a, var b] && LooksLikeName(a) && LooksLikeName(b));

    /// <summary>Au moins 4 lettres, et presque que des lettres et des espaces (pas un bout d'interface ou de chiffres).</summary>
    private static bool LooksLikeName(string text)
    {
        var t = text.Trim();
        var letters = t.Count(char.IsLetter);
        var allowed = t.Count(c => char.IsLetter(c) || c is ' ' or '\'' or '’' or '-' or '.');
        return letters >= 4 && allowed >= t.Length * 0.9;
    }

    private static bool IsRealmLine(string line, MatchResult result)
    {
        var folded = TextNormalizer.Fold(line);
        return result.Realm!.AllNames().Any(n => Fuzzy.Ratio(folded, TextNormalizer.Fold(n)) >= 0.8);
    }
}
