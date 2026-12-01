namespace DbdCallouts.Core;

/// <summary>
/// Langue de l'interface (anglais ou français), choisie au premier lancement.
/// Les textes sont écrits par paires à l'endroit où ils servent : <c>Loc.T("Search", "Rechercher")</c>,
/// ce qui évite un fichier de clés à tenir à jour.
/// </summary>
public static class Loc
{
    public const string English = "en";
    public const string French = "fr";

    public static string Language { get; set; } = English;

    public static bool IsFrench => Language == French;

    public static string T(string en, string fr) => IsFrench ? fr : en;
}
