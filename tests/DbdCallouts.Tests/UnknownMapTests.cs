using DbdCallouts.Core.Detection;
using DbdCallouts.Core.Matching;

namespace DbdCallouts.Tests;

public class UnknownMapTests
{
    private readonly MapMatcher _matcher = new(TestCatalog.Instance);

    [Fact]
    public void SingleMapRealm_StillDeducedWhenOnlyTheRealmIsRead()
    {
        var result = _matcher.Match("HAWKINS NATIONAL LABORATORY");
        Assert.True(result.Accepted);
        Assert.Equal("underground-complex", result.Map!.Id);
    }

    [Fact]
    public void SingleMapRealm_NewMapNameIsNotReplacedByTheOldMap()
    {
        string[] lines = { "THE ROOFTOP ANTENNA", "HAWKINS NATIONAL LABORATORY" };
        var result = _matcher.Match(lines);
        Assert.False(result.Accepted);
        Assert.Equal("THE ROOFTOP ANTENNA", UnknownMapDetector.FromIntro(lines, result));
    }

    [Fact]
    public void Intro_KnownRealm_UnknownMap()
    {
        string[] lines = { "SILENT HARBOR", "WITHERED ISLE" };
        var result = _matcher.Match(lines);
        Assert.False(result.Accepted);
        Assert.Equal("SILENT HARBOR", UnknownMapDetector.FromIntro(lines, result));
    }

    [Fact]
    public void Intro_KnownMap_IsNotUnknown()
    {
        string[] lines = { "GREENVILLE SQUARE", "WITHERED ISLE" };
        Assert.Null(UnknownMapDetector.FromIntro(lines, _matcher.Match(lines)));
    }

    [Fact]
    public void Intro_NoRealm_IsNotReported() // texte quelconque (astuce de chargement…) : pas d'alerte
    {
        string[] lines = { "Hooks can be sabotaged with a toolbox", "TIP" };
        Assert.Null(UnknownMapDetector.FromIntro(lines, _matcher.Match(lines)));
    }

    [Fact]
    public void EscMenu_UnknownMapOfANewRealm()
    {
        string[] lines = { "THE DROWNED COAST - LIGHTHOUSE POINT", "Statue01" };
        Assert.True(UnknownMapDetector.LooksLikeEscMenuTitle(lines));
        Assert.Equal("LIGHTHOUSE POINT", UnknownMapDetector.FromEscMenu(lines, _matcher.Match(lines)));
    }

    [Fact]
    public void StateMachine_ReportsUnknownMapOnceAfterTwoReads()
    {
        var machine = new DetectionStateMachine();
        machine.GameRunning(true);
        var observation = new Observation { Intro = _matcher.Match("SILENT HARBOR", "WITHERED ISLE"), UnknownMapName = "SILENT HARBOR" };

        Assert.Null(machine.Process(observation));
        var e = machine.Process(observation);
        Assert.Equal(DetectionEventKind.UnknownMap, e!.Kind);
        Assert.Equal("SILENT HARBOR", e.Detail);
        Assert.Null(machine.Process(observation));
    }
}
