using DbdCallouts.Core;
using DbdCallouts.Core.Catalog;

namespace DbdCallouts.Tests;

/// <summary>Charge le vrai maps.json du dépôt (les tests valident donc aussi la base).</summary>
public static class TestCatalog
{
    private static readonly Lazy<MapCatalog> Lazy = new(() =>
    {
        var folder = MapsFolder.Locate(null, AppContext.BaseDirectory)
                     ?? throw new InvalidOperationException("Dossier maps introuvable depuis " + AppContext.BaseDirectory);
        return MapCatalog.Load(Path.Combine(folder, MapsFolder.CatalogFileName));
    });

    public static MapCatalog Instance => Lazy.Value;
}
