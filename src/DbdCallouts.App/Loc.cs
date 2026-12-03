using System.Windows.Markup;
using DbdCallouts.Core;

namespace DbdCallouts.App;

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
