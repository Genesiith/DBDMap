using DbdCallouts.Core;

namespace DbdCallouts.App.Services;

public static class ActionLabels
{
    /// <summary>Name of the "map shown or hidden" switch (Alt+M), the same in the window, the menu and the shortcuts.</summary>
    public static string MapOnScreen => Loc.T("Map on screen", "Map à l'écran");
    /// <summary>Name of the "read the map name at the start of a match" setting.</summary>
    public static string AutoDetection => Loc.T("Automatic detection", "Détection automatique");

    public static string ToggleOverlay => Loc.T("Map on screen (show / hide)", "Map à l'écran (afficher / cacher)");
    public static string Search => Loc.T("Search a map", "Rechercher une map");
    public static string NextVariant => Loc.T("Next floor / version", "Étage ou version suivante");
    public static string EditMode => Loc.T("Move / resize the map", "Déplacer / redimensionner la map");
    public static string Redetect => Loc.T("Detect again", "Relancer la détection");
}
