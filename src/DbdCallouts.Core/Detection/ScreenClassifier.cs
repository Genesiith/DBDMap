using DbdCallouts.Core.Matching;

namespace DbdCallouts.Core.Detection;

public enum ScreenKind
{
    Unknown,
    /// <summary>Lobby / menu principal : PLAY, READY, CANCEL...</summary>
    Lobby,
    /// <summary>Fin de partie : CONTINUE.</summary>
    EndGame,
    /// <summary>Menu Échap en partie : QUIT.</summary>
    InGameMenu,
}

/// <summary>Reconnaît le type d'écran d'après le texte du bouton en bas à droite (EN et FR).</summary>
public static class ScreenClassifier
{
    private static readonly (ScreenKind Kind, string Word)[] Keywords =
    {
        (ScreenKind.Lobby, "PLAY"), (ScreenKind.Lobby, "READY"), (ScreenKind.Lobby, "UNREADY"),
        (ScreenKind.Lobby, "CANCEL"), (ScreenKind.Lobby, "STARTS IN"),
        (ScreenKind.Lobby, "JOUER"), (ScreenKind.Lobby, "PRET"), (ScreenKind.Lobby, "ANNULER"),
        (ScreenKind.Lobby, "COMMENCE DANS"),
        (ScreenKind.EndGame, "CONTINUE"), (ScreenKind.EndGame, "CONTINUER"),
        (ScreenKind.InGameMenu, "QUIT"), (ScreenKind.InGameMenu, "QUITTER"),
    };

    /// <summary>
    /// Bouton « BACK [ESC] » en bas à gauche : présent dans tous les menus (lobby, boutique, menu Échap...),
    /// jamais pendant l'intro de partie. Sert à ralentir la détection quand on est dans les menus.
    /// </summary>
    public static bool HasBackButton(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            var words = TextNormalizer.Fold(line).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i + 1 < words.Length; i++)
            {
                var pair = words[i] + " " + words[i + 1];
                if (Fuzzy.Ratio(pair, "BACK ESC") >= 0.75 || Fuzzy.Ratio(pair, "RETOUR ECHAP") >= 0.75) return true;
            }
        }
        return false;
    }

    public static ScreenKind Classify(IEnumerable<string> lines)
    {
        var best = ScreenKind.Unknown;
        var bestScore = 0.0;

        foreach (var line in lines)
        {
            var folded = TextNormalizer.Fold(line);
            if (folded.Length == 0) continue;

            // Chaque mot et chaque paire de mots consécutifs, pour "STARTS IN 00:44".
            var words = folded.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var pieces = words.Concat(words.Zip(words.Skip(1), (a, b) => a + " " + b));

            foreach (var piece in pieces)
            {
                foreach (var (kind, keyword) in Keywords)
                {
                    var score = Fuzzy.Ratio(piece, TextNormalizer.Fold(keyword));
                    // Mots courts (PLAY, QUIT) : une seule lettre d'écart tolérée.
                    var threshold = keyword.Length <= 5 ? 0.75 : 0.8;
                    if (score >= threshold && score > bestScore)
                    {
                        best = kind;
                        bestScore = score;
                    }
                }
            }
        }
        return best;
    }
}
