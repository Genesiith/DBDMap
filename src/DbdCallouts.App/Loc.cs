using System.Windows.Markup;
using DbdCallouts.Core;

namespace DbdCallouts.App;

/// <summary>
/// Texte traduit dans le XAML : <c>Text="{app:T Settings, Réglages}"</c>
/// (entre apostrophes s'il y a une virgule : <c>{app:T 'Hello, you', 'Salut, toi'}</c> ; apostrophe échappée : <c>l\'intro</c>).
/// La langue est fixée au démarrage (changer de langue relance l'appli).
/// </summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class T : MarkupExtension
{
    public T() { }

    public T(string en, string fr)
    {
        En = en;
        Fr = fr;
    }

    public string En { get; set; } = "";
    public string Fr { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.T(En, Fr);
}
