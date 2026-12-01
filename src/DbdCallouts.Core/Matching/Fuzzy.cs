namespace DbdCallouts.Core.Matching;

/// <summary>Mesures de similarité entre chaînes (déjà normalisées).</summary>
public static class Fuzzy
{
    /// <summary>Distance de Levenshtein classique.</summary>
    public static int Levenshtein(string a, string b)
    {
        if (a.Length == 0) return b.Length;
        if (b.Length == 0) return a.Length;

        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) previous[j] = j;

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }
            (previous, current) = (current, previous);
        }
        return previous[b.Length];
    }

    /// <summary>Similarité globale entre 0 et 1 (1 = identique).</summary>
    public static double Ratio(string a, string b)
    {
        if (a.Length == 0 && b.Length == 0) return 1;
        var max = Math.Max(a.Length, b.Length);
        return 1.0 - (double)Levenshtein(a, b) / max;
    }

    /// <summary>
    /// Meilleure similarité entre <paramref name="pattern"/> et n'importe quelle sous-chaîne de
    /// <paramref name="text"/> (algorithme de Sellers). Sert quand l'OCR a lu du texte en trop
    /// autour du nom de la map.
    /// </summary>
    public static double PartialRatio(string text, string pattern)
    {
        if (pattern.Length == 0) return 0;
        if (text.Length == 0) return 0;

        var previous = new int[text.Length + 1]; // ligne 0 : que des zéros, le motif peut commencer n'importe où
        var current = new int[text.Length + 1];

        for (var i = 1; i <= pattern.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= text.Length; j++)
            {
                var cost = pattern[i - 1] == text[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }
            (previous, current) = (current, previous);
        }

        var best = previous.Min();
        return Math.Max(0, 1.0 - (double)best / pattern.Length);
    }
}
