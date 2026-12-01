using DbdCallouts.Core.Detection;
using DbdCallouts.Core.Matching;

namespace DbdCallouts.Tests;

public class ScreenClassifierTests
{
    [Theory]
    [InlineData(ScreenKind.Lobby, "x1.10", "PLAY")]
    [InlineData(ScreenKind.Lobby, "CANCEL")]
    [InlineData(ScreenKind.Lobby, "STARTS IN: 00:44")]
    [InlineData(ScreenKind.Lobby, "READY")]
    [InlineData(ScreenKind.Lobby, "JOUER")]
    [InlineData(ScreenKind.EndGame, "CONTINUE")]
    [InlineData(ScreenKind.EndGame, "CONTlNUE")]
    [InlineData(ScreenKind.EndGame, "CONTINUER")]
    [InlineData(ScreenKind.InGameMenu, "QUIT")]
    [InlineData(ScreenKind.Unknown, "Enter text...")]
    [InlineData(ScreenKind.Unknown)]
    public void Classify(ScreenKind expected, params string[] lines) => Assert.Equal(expected, ScreenClassifier.Classify(lines));
}

public class DetectionStateMachineTests
{
    private readonly MapMatcher _matcher = new(TestCatalog.Instance);
    private readonly DetectionStateMachine _machine = new();

    public DetectionStateMachineTests() => _machine.GameRunning(true);

    private Observation Intro(params string[] lines) => new() { Intro = _matcher.Match(lines) };
    private static Observation Screen(ScreenKind kind) => new() { Screen = kind };
    private static readonly Observation Nothing = new();

    [Fact]
    public void PerfectRead_IsAcceptedImmediately()
    {
        var e = _machine.Process(Intro("COAL TOWER", "THE MACMILLAN ESTATE"));
        Assert.Equal(DetectionEventKind.MapDetected, e!.Kind);
        Assert.Equal("coal-tower", e.Map!.Id);
        Assert.Equal(DetectionState.InMatch, _machine.State);
    }

    [Fact]
    public void ImperfectRead_NeedsTwoConcordantReads()
    {
        Assert.Null(_machine.Process(Intro("SUFFOCATON PlT", "THE MACMILLAN ESTATE")));
        var e = _machine.Process(Intro("SUFFOCATI0N PIT", "THE MACMlLLAN ESTATE"));
        Assert.Equal("suffocation-pit", e!.Map!.Id);
    }

    [Fact]
    public void DisagreeingReads_AreNotAccepted()
    {
        Assert.Null(_machine.Process(Intro("SUFFOCATON PlT", "THE MACMILLAN ESTATE")));
        Assert.Null(_machine.Process(Intro("GR0ANlNG STORHOUS", "THE MACMILLAN ESTATE")));
        Assert.Equal(DetectionState.Searching, _machine.State);
    }

    [Fact]
    public void EndOfMatch_HidesAfterTwoSightings()
    {
        _machine.Process(Intro("COAL TOWER", "THE MACMILLAN ESTATE"));
        Assert.Null(_machine.Process(Screen(ScreenKind.EndGame)));
        var e = _machine.Process(Screen(ScreenKind.EndGame));
        Assert.Equal(DetectionEventKind.MatchEnded, e!.Kind);
        Assert.Equal(DetectionState.Searching, _machine.State);
    }

    [Fact]
    public void SingleGlitchyEndRead_DoesNotHide()
    {
        _machine.Process(Intro("COAL TOWER", "THE MACMILLAN ESTATE"));
        Assert.Null(_machine.Process(Screen(ScreenKind.Lobby)));
        Assert.Null(_machine.Process(Nothing));
        Assert.Null(_machine.Process(Screen(ScreenKind.Lobby)));
        Assert.Equal(DetectionState.InMatch, _machine.State);
    }

    [Fact]
    public void EscMenu_InGame_DoesNotHide() // QUIT est dans le menu Échap : on reste en partie
    {
        _machine.Process(Intro("COAL TOWER", "THE MACMILLAN ESTATE"));
        _machine.Process(Screen(ScreenKind.InGameMenu));
        _machine.Process(Screen(ScreenKind.InGameMenu));
        Assert.Equal(DetectionState.InMatch, _machine.State);
    }

    [Fact]
    public void EscMenu_CanCorrectTheMap()
    {
        _machine.Process(Intro("COAL TOWER", "THE MACMILLAN ESTATE"));
        var e = _machine.Process(new Observation
        {
            EscMenu = _matcher.Match("THE MACMILLAN ESTATE - SHELTER WOODS"),
            Screen = ScreenKind.InGameMenu,
        });
        Assert.Equal("shelter-woods", e!.Map!.Id);
    }

    [Theory]
    [InlineData(ScreenKind.Unknown)]
    [InlineData(ScreenKind.EndGame)]
    public void EscMenuZone_WithoutQuitButton_IsIgnored(ScreenKind screen)
    {
        // Écran de fin de partie : « ROYAUME - MAP » est au même endroit, mais ce n'est pas le menu Échap.
        var e = _machine.Process(new Observation
        {
            EscMenu = _matcher.Match("SLEEPLESS DISTRICT - TRICKSTERS DELUSION"),
            Screen = screen,
        });
        Assert.Null(e);
        Assert.Equal(DetectionState.Searching, _machine.State);
    }

    [Fact]
    public void GameClosed_EmitsEventOnlyIfAMapWasShown()
    {
        _machine.Process(Intro("COAL TOWER", "THE MACMILLAN ESTATE"));
        Assert.Equal(DetectionEventKind.GameClosed, _machine.GameRunning(false)!.Kind);
        _machine.GameRunning(true);
        Assert.Null(_machine.GameRunning(false));
    }

    [Fact]
    public void LobbyBeforeAnyMatch_DoesNothing()
    {
        Assert.Null(_machine.Process(Screen(ScreenKind.Lobby)));
        Assert.Null(_machine.Process(Screen(ScreenKind.Lobby)));
        Assert.Equal(DetectionState.Searching, _machine.State);
    }
}
