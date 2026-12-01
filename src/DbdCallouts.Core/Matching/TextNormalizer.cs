using System.Globalization;
using System.Text;

namespace DbdCallouts.Core.Matching;

/// <summary>
/// Met un texte sous une forme comparable : majuscules, sans accents, sans apostrophes,
/// ponctuation remplacée par des espaces, espaces fusionnés.
/// </summary>
public static class TextNormalizer
{
    /// <summary>"Léry's  Memorial-Institute" -> "LERYS MEMORIAL INSTITUTE"</summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;

        var decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        var lastWasSpace = true;

        foreach (var raw in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(raw) == UnicodeCategory.NonSpacingMark) continue;

            switch (raw)
            {
                // Les apostrophes disparaissent sans laisser d'espace : "Wreckers' Yard" = "Wreckers Yard".
                case '\'': case '’': case '‘': case '`': case '´': case 'ʼ':
                    continue;
                case 'œ': case 'Œ':
                    Append("OE"); continue;
                case 'æ': case 'Æ':
                    Append("AE"); continue;
                case 'ß':
                    Append("SS"); continue;
            }

            if (char.IsLetterOrDigit(raw))
            {
                sb.Append(char.ToUpperInvariant(raw));
                lastWasSpace = false;
            }
            else if (!lastWasSpace)
            {
                sb.Append(' ');
                lastWasSpace = true;
            }
        }

        return sb.ToString().Trim();

        void Append(string s)
        {
            sb.Append(s);
            lastWasSpace = false;
        }
    }

    /// <summary>
    /// Normalise puis replie les confusions classiques de l'OCR (0/O, 1/I, 5/S, 8/B).
    /// Appliqué des deux côtés de la comparaison, ça rend "lRONW0RKS" égal à "IRONWORKS".
    /// </summary>
    public static string Fold(string? text)
    {
        var normalized = Normalize(text?.Replace('|', 'I'));
        if (normalized.Length == 0) return normalized;

        var chars = normalized.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = chars[i] switch
            {
                '0' => 'O',
                '1' => 'I',
                '5' => 'S',
                '8' => 'B',
                _ => chars[i],
            };
        }
        return new string(chars);
    }

    /// <summary>Retire un article initial ("THE ", "LE ", "LA ", "L ") d'un texte déjà normalisé.</summary>
    public static string StripLeadingArticle(string normalized)
    {
        foreach (var article in new[] { "THE ", "LE ", "LA ", "LES ", "L " })
        {
            if (normalized.StartsWith(article, StringComparison.Ordinal) && normalized.Length > article.Length + 2)
                return normalized[article.Length..];
        }
        return normalized;
    }
}
