using DbdCallouts.Core.Packs;

namespace DbdCallouts.Tests;

public class PackIndexTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dbdcallouts-tests-" + Guid.NewGuid().ToString("N"));

    private void Touch(string relative)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, Array.Empty<byte>());
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* ignoré */ }
    }

    [Fact]
    public void RealPackFileNames_AreResolved()
    {
        // Noms réels (fautes comprises) relevés dans les packs.
        Touch("A/Coldwind Farm/Rancid Abbatoir.webp");
        Touch("A/Springwood/Badham Preeschool.png");
        Touch("A/Hawkins National Laboratory/The Undrground Complex.jpg");
        Touch("A/Disturbed Ward/Crotus Prenn Asylum.jpg");
        Touch("A/Disturbed Ward/Father Cambell's Chapel.jpg");
        Touch("A/Gideon Meat Plant/Gideon Meat Plant.gif");
        Touch("A/Backwater Swamp/Pale Rose - Istari.jpg");
        Touch("A/Autohaven Wreckers/Azarov’s Resting Place.jpg");
        Touch("A/Sleepless District/Tricksters Delusion.webp");
        Touch("A/notes.txt");

        var index = PackIndex.Scan(_root, TestCatalog.Instance);

        Assert.Empty(index.UnmatchedFiles);
        foreach (var id in new[] { "rancid-abattoir", "badham-preschool", "underground-complex", "disturbed-ward",
                                   "father-campbells-chapel", "the-game", "pale-rose", "azarovs-resting-place", "tricksters-delusion" })
            Assert.Single(index.Get("A", id));
    }

    [Fact]
    public void Floors_BecomeVariants_BaseFirst()
    {
        Touch("K/Silent Hill/Midwich Elementary School.png");
        Touch("K/Silent Hill/Midwich (Upper Floor).png");
        Touch("K/Silent Hill/Midwich (Lower Floor).png");

        var variants = PackIndex.Scan(_root, TestCatalog.Instance).Get("K", "midwich").Select(i => i.Variant).ToList();

        Assert.Equal(new[] { "", "Lower floor", "Upper floor" }, variants);
    }

    [Fact]
    public void NumberedAndRegionalVersions_BecomeVariants()
    {
        Touch("S/Macmillan Estate I/Coal Tower 1 - Istari.jpg");
        Touch("S/Macmillan Estate II/Coal Tower 2 - Istari.jpg");
        Touch("S/Grave of Glenvale/Dead Dawg Saloon EU - Istari.jpg");
        Touch("S/Grave of Glenvale/Dead Dawg Saloon NA - Istari.jpg");

        var index = PackIndex.Scan(_root, TestCatalog.Instance);

        Assert.Equal(new[] { "Version 1", "Version 2" }, index.Get("S", "coal-tower").Select(i => i.Variant));
        Assert.Equal(new[] { "EU", "NA" }, index.Get("S", "dead-dawg-saloon").Select(i => i.Variant));
    }

    [Fact]
    public void WholeRpdImage_GoesToBothWings()
    {
        Touch("C/Raccoon City/Raccoon City Police Station (Lower Floor).jpg");

        var index = PackIndex.Scan(_root, TestCatalog.Instance);

        Assert.Single(index.Get("C", "rpd-east"));
        Assert.Single(index.Get("C", "rpd-west"));
    }

    [Fact]
    public void Resolve_FallsBackToAnotherPack()
    {
        Touch("Small/Withered Isle/Greenville Square.png");
        Touch("Big/Withered Isle/Greenville Square.png");
        Touch("Big/Withered Isle/Fallen Refuge.png");

        var index = PackIndex.Scan(_root, TestCatalog.Instance);

        Assert.Equal("Small", index.Resolve("greenville-square", "Small")[0].Pack);
        Assert.Equal("Big", index.Resolve("fallen-refuge", "Small")[0].Pack);
        Assert.Empty(index.Resolve("coal-tower", "Small"));
    }

    [Fact]
    public void UnknownFile_IsReported()
    {
        Touch("X/Somewhere/Totally Unknown Place.png");
        var index = PackIndex.Scan(_root, TestCatalog.Instance);
        Assert.Single(index.UnmatchedFiles);
    }
}
