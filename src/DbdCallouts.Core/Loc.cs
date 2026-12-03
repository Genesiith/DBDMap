namespace DbdCallouts.Core;

public static class Loc
{
    public const string English = "en";
    public const string French = "fr";

    public static string Language { get; set; } = English;

    public static bool IsFrench => Language == French;

    public static string T(string en, string fr) => IsFrench ? fr : en;
}
