using DbdCallouts.Core.Catalog;
using DbdCallouts.Core.Matching;

namespace DbdCallouts.Core.Detection;

public enum DetectionState
{
    GameNotRunning,
    Searching,
    InMatch,
}

public sealed class Observation
{
    public MatchResult? Intro { get; init; }
    public MatchResult? EscMenu { get; init; }
    public ScreenKind Screen { get; init; }
    public bool KillerCue { get; init; }
    public bool MenuVisible { get; init; }
    public string? UnknownMapName { get; init; }
}

public enum DetectionEventKind
{
    MapDetected,
    UnknownMap,
    KillerDetected,
    MatchEnded,
    GameClosed,
}

public sealed record DetectionEvent(DetectionEventKind Kind, MapEntry? Map, double Score, string Detail, bool Killer = false);

public sealed class DetectionStateMachine
{
    public double InstantAcceptScore { get; set; } = 0.95;
    public int ConfirmationsNeeded { get; set; } = 2;
    public int EndConfirmationsNeeded { get; set; } = 2;

    private MapEntry? _pendingMap;
    private int _pendingCount;
    private int _endCount;
    private string? _unknownName;
    private int _unknownCount;
    private bool _unknownReported;

    public DetectionState State { get; private set; } = DetectionState.GameNotRunning;
    public MapEntry? CurrentMap { get; private set; }
    public bool KillerCue { get; private set; }

    public DetectionEvent? GameRunning(bool running)
    {
        if (!running)
        {
            if (State == DetectionState.GameNotRunning) return null;
            var hadMap = CurrentMap is not null;
            Reset(DetectionState.GameNotRunning);
            return hadMap ? new DetectionEvent(DetectionEventKind.GameClosed, null, 0, "jeu fermé") : null;
        }

        if (State == DetectionState.GameNotRunning) Reset(DetectionState.Searching);
        return null;
    }

    public void Restart()
    {
        var killer = KillerCue;
        Reset(State == DetectionState.GameNotRunning ? DetectionState.GameNotRunning : DetectionState.Searching);
        KillerCue = killer;
    }

    public DetectionEvent? Process(Observation observation)
    {
        if (State == DetectionState.GameNotRunning) return null;

        if (observation.Screen is ScreenKind.EndGame or ScreenKind.Lobby)
        {
            _pendingMap = null;
            _pendingCount = 0;
            if (State != DetectionState.InMatch)
            {
                KillerCue = false;
                _unknownReported = false;
                _unknownCount = 0;
                return null;
            }

            if (++_endCount >= EndConfirmationsNeeded)
            {
                var detail = observation.Screen == ScreenKind.EndGame ? "fin de partie" : "retour au lobby";
                Reset(DetectionState.Searching);
                return new DetectionEvent(DetectionEventKind.MatchEnded, null, 0, detail);
            }
            return null;
        }
        _endCount = 0;

        if (observation.KillerCue && !KillerCue)
        {
            KillerCue = true;
            if (State == DetectionState.InMatch)
                return new DetectionEvent(DetectionEventKind.KillerDetected, CurrentMap, 0, "indice Tueur (MATCH DETAILS)", Killer: true);
        }

        var escMenu = observation.Screen == ScreenKind.InGameMenu ? observation.EscMenu : null;
        var match = Best(observation.Intro, escMenu);
        if (match?.Map is null) return UnknownMap(observation.UnknownMapName);

        if (State == DetectionState.InMatch && match.Map == CurrentMap)
        {
            _pendingMap = null;
            _pendingCount = 0;
            return null;
        }

        if (match.Map == _pendingMap) _pendingCount++;
        else
        {
            _pendingMap = match.Map;
            _pendingCount = 1;
        }

        if (_pendingCount >= ConfirmationsNeeded || match.Score >= InstantAcceptScore)
        {
            CurrentMap = match.Map;
            State = DetectionState.InMatch;
            _pendingMap = null;
            _pendingCount = 0;
            return new DetectionEvent(DetectionEventKind.MapDetected, match.Map, match.Score, match.Reason, KillerCue);
        }
        return null;
    }

    private DetectionEvent? UnknownMap(string? name)
    {
        if (name is null || State != DetectionState.Searching || _unknownReported) return null;

        var same = _unknownName is not null && Fuzzy.Ratio(TextNormalizer.Fold(name), TextNormalizer.Fold(_unknownName)) >= 0.8;
        _unknownCount = same ? _unknownCount + 1 : 1;
        _unknownName = name;
        if (_unknownCount < ConfirmationsNeeded) return null;

        _unknownReported = true;
        return new DetectionEvent(DetectionEventKind.UnknownMap, null, 0, name);
    }

    private static MatchResult? Best(MatchResult? a, MatchResult? b)
    {
        var accepted = new[] { a, b }.Where(r => r is { Accepted: true, Map: not null }).ToList();
        return accepted.OrderByDescending(r => r!.Score).FirstOrDefault();
    }

    private void Reset(DetectionState state)
    {
        State = state;
        CurrentMap = null;
        KillerCue = false;
        _unknownName = null;
        _unknownCount = 0;
        _unknownReported = false;
        _pendingMap = null;
        _pendingCount = 0;
        _endCount = 0;
    }
}
