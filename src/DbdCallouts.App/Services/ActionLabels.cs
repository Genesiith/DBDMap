using DbdCallouts.Core;

namespace DbdCallouts.App.Services;

/// <summary>
/// Noms des actions à raccourci, les mêmes partout (guide, réglages, menu de l'icône, messages de conflit).
/// </summary>
public static class ActionLabels
{
    public static string ToggleOverlay => Loc.T("Map on / off", "Activer / désactiver la map");
    public static string Search => Loc.T("Search a map", "Rechercher une map");
    public static string NextVariant => Loc.T("Next floor / version", "Étage ou version suivante");
    public static string EditMode => Loc.T("Move / resize the map", "Déplacer / redimensionner la map");
    public static string Redetect => Loc.T("Detect again", "Relancer la détection");
    public static string ToggleRole => Loc.T("Killer mode on / off", "Activer / désactiver le mode Tueur");
}
