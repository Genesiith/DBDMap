using DbdCallouts.Core.Imaging;

namespace DbdCallouts.Core.Detection;

/// <summary>
/// Zones de l'écran lues par l'OCR, en coordonnées relatives (marchent à toutes les résolutions 16:9).
/// Repérées sur des captures 1080p et 4K, avec de la marge pour le réglage "UI Scale" du jeu.
/// Modifiables dans settings.json (detection.zones).
/// </summary>
public static class Zones
{
    /// <summary>Intro de partie : nom de la map en grand, royaume dessous, en bas à gauche.</summary>
    public const string Intro = "intro";
    /// <summary>Menu Échap, onglet Joueurs : "ROYAUME - MAP" centré en bas.</summary>
    public const string EscMenu = "escMenu";
    /// <summary>Bouton en bas à droite : PLAY/READY/CANCEL (lobby), QUIT (menu Échap), CONTINUE (fin de partie).</summary>
    public const string BottomRight = "bottomRight";
    /// <summary>En haut à droite : « TAB MATCH DETAILS », affiché au Tueur pendant l'intro (pas au Survivant).</summary>
    public const string RoleCue = "roleCue";

    public static Dictionary<string, RelativeRect> Defaults() => new()
    {
        [Intro] = new RelativeRect(0.00, 0.72, 0.55, 0.24),
        [EscMenu] = new RelativeRect(0.25, 0.78, 0.50, 0.12),
        [BottomRight] = new RelativeRect(0.70, 0.82, 0.29, 0.15),
        [RoleCue] = new RelativeRect(0.78, 0.02, 0.22, 0.08),
    };
}
