using DbdCallouts.Core.Detection;
using DbdCallouts.Core.Matching;

namespace DbdCallouts.Tests;

public class RoleClassifierTests
{
    [Theory]
    [InlineData(true, "TAB MATCH DETAILS")]
    [InlineData(true, "TAB", "MATCH DETAILS", "17:04")]
    [InlineData(true, "MATCH DETAlLS")]          // OCR approximatif
    [InlineData(true, "TAB MATCH DETAILS 01.ALL")]
    [InlineData(true, "DÉTAILS DE LA PARTIE")]
    [InlineData(false, "TAB ABANDON")]           // visible par les deux camps
    [InlineData(false, "17:04", "90 fps", "01.ALL")]
    [InlineData(false, "BOLD +6")]
    [InlineData(false)]
    public void IsKillerCue(bool expected, params string[] lines) => Assert.Equal(expected, RoleClassifier.IsKillerCue(lines));
}

public class BackButtonTests
{
    [Theory]
    [InlineData(true, "BACK [ESC]")]
    [InlineData(true, "< BACK [ESC]", "x1.10")]
    [InlineData(true, "BACK IESCI")]
    [InlineData(true, "RETOUR [ÉCHAP]")]
    [InlineData(false, "GREENVILLE SQUARE", "WITHERED ISLE")]
    [InlineData(false, "BACKWATER SWAMP")]
    [InlineData(false)]
    public void HasBackButton(bool expected, params string[] lines) => Assert.Equal(expected, ScreenClassifier.HasBackButton(lines));
}

public class RoleStateMachineTests
{
    private readonly MapMatcher _matcher = new(TestCatalog.Instance);
    private readonly DetectionStateMachine _machine = new();

    public RoleStateMachineTests() => _machine.GameRunning(true);

    private Observation Intro(bool killer) => new() { Intro = _matcher.Match(new[] { "COAL TOWER", "THE MACMILLAN ESTATE" }), KillerCue = killer };
    private static Observation Screen(ScreenKind kind) => new() { Screen = kind };

    [Fact]
    public void CueWithMapName_MarksMapDetectedAsKiller()
    {
        var e = _machine.Process(Intro(killer: true));
        Assert.Equal(DetectionEventKind.MapDetected, e!.Kind);
        Assert.True(e.Killer);
    }

    [Fact]
    public void Survivor_MapDetectedIsNotKiller()
    {
        var e = _machine.Process(Intro(killer: false));
        Assert.False(e!.Killer);
    }

    [Fact]
    public void CueAfterMap_RaisesKillerDetectedOnce()
    {
        _machine.Process(Intro(killer: false));
        var e = _machine.Process(new Observation { KillerCue = true });
        Assert.Equal(DetectionEventKind.KillerDetected, e!.Kind);
        Assert.Null(_machine.Process(new Observation { KillerCue = true }));
    }

    [Fact]
    public void Cue_IsForgottenAfterTheMatch()
    {
        _machine.Process(Intro(killer: true));
        _machine.Process(Screen(ScreenKind.EndGame));
        _machine.Process(Screen(ScreenKind.EndGame));
        _machine.Process(Screen(ScreenKind.Lobby));

        var e = _machine.Process(Intro(killer: false));
        Assert.False(e!.Killer);
    }

    [Fact]
    public void Redetect_KeepsTheCue()
    {
        _machine.Process(Intro(killer: true));
        _machine.Restart();
        var e = _machine.Process(Intro(killer: false));
        Assert.True(e!.Killer);
    }
}
