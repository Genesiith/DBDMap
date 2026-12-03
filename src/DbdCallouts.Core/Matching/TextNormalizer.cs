using System.Globalization;
using System.Text;

namespace DbdCallouts.Core.Matching;

public static class TextNormalizer
{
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
