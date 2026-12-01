using DbdCallouts.Core.Matching;

namespace DbdCallouts.Tests;

public class MapSearchTests
{
    private readonly MapSearch _search = new(TestCatalog.Instance);

    private string First(string query) => _search.Search(query).First().Map.Id;

    [Theory]
    [InlineData("coa", "coal-tower")]
    [InlineData("gre", "greenville-square")]
    [InlineData("groa", "groaning-storehouse")]
    [InlineData("iron", "ironworks-of-misery")]
    [InlineData("ct", "coal-tower")]
    [InlineData("mid", "midwich")]
    [InlineData("tow", "coal-tower")]
    [InlineData("fonderie", "ironworks-of-misery")]
    [InlineData("etable", "fractured-cowshed")]
    [InlineData("game", "the-game")]
    [InlineData("nostr", "nostromo-wreckage")]
    [InlineData("tricks", "tricksters-delusion")]
    public void FewLetters_FindTheMap(string query, string expectedId) => Assert.Equal(expectedId, First(query));

    [Fact]
    public void Rpd_ReturnsBothWings()
    {
        var ids = _search.Search("rpd").Take(2).Select(h => h.Map.Id).ToHashSet();
        Assert.Equal(new HashSet<string> { "rpd-east", "rpd-west" }, ids);
    }

    [Fact]
    public void RealmName_ListsItsMaps()
    {
        var ids = _search.Search("macmillan").Select(h => h.Map.RealmEntry.Id).Take(5);
        Assert.All(ids, id => Assert.Equal("macmillan", id));
    }

    [Fact] public void EmptyQuery_ReturnsNothing() => Assert.Empty(_search.Search("  "));
    [Fact] public void NonsenseQuery_ReturnsNothing() => Assert.Empty(_search.Search("zzzq"));
}
