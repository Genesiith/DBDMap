using DbdCallouts.Core.Catalog;
using DbdCallouts.Core.Matching;

namespace DbdCallouts.Core.Detection;

public enum DetectionState
{
    /// <summary>Le jeu n'est pas lancé : aucune capture.</summary>
    GameNotRunning,
    /// <summary>Menus, lobby, chargement : on guette le nom de la map.</summary>
    Searching,
    /// <summary>En partie, map connue : on guette la fin de partie / le retour au lobby.</summary>
    InMatch,
}

/// <summary>Ce qui a été lu sur une image.</summary>
public sealed class Observation
{
    public MatchResult? Intro { get; init; }
    public MatchResult? EscMenu { get; init; }
    public ScreenKind Screen { get; init; }
    /// <summary>Indice "je joue Tueur" vu à l'écran (voir <see cref="RoleClassifier"/>).</summary>
    public bool KillerCue { get; init; }
    /// <summary>Un menu est affiché (bouton « BACK [ESC] ») : pas d'intro de partie à l'écran.</summary>
    public bool MenuVisible { get; init; }
}

public enum DetectionEventKind
{
    MapDetected,
    /// <summary>L'indice Tueur est apparu après l'affichage de la map, dans la même partie.</summary>
    KillerDetected,
    MatchEnded,
    GameClosed,
}

/// <param name="Killer">Pour MapDetected : l'indice Tueur a déjà été vu dans cette partie.</param>
public sealed record DetectionEvent(DetectionEventKind Kind, MapEntry? Map, double Score, string Detail, bool Killer = false);

/// <summary>
/// Décide quand afficher et cacher la map, à partir des lectures successives.
/// Ne fait aucune capture lui-même : il est donc testable sans le jeu.
/// - Une map n'est retenue qu'après 2 lectures concordantes (ou 1 lecture quasi parfaite).
/// - La fin de partie / le lobby doit être vu 2 fois de suite avant de cacher.
/// </summary>
public sealed class DetectionStateMachine
{
    public double InstantAcceptScore { get; set; } = 0.95;
    public int ConfirmationsNeeded { get; set; } = 2;
    public int EndConfirmationsNeeded { get; set; } = 2;

    private MapEntry? _pendingMap;
    private int _pendingCount;
    private int _endCount;

    public DetectionState State { get; private set; } = DetectionState.GameNotRunning;
    public MapEntry? CurrentMap { get; private set; }
    /// <summary>L'indice Tueur a été vu depuis la fin de la dernière partie.</summary>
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

    /// <summary>
    /// Oublie la map en cours et recommence à chercher ("forcer une nouvelle détection").
    /// Le rôle déjà repéré est gardé : on relit en général la même partie.
    /// </summary>
    public void Restart()
    {
        var killer = KillerCue;
        Reset(State == DetectionState.GameNotRunning ? DetectionState.GameNotRunning : DetectionState.Searching);
        KillerCue = killer;
    }

    public DetectionEvent? Process(Observation observation)
    {
        if (State == DetectionState.GameNotRunning) return null;

        // Fin de partie ou retour au lobby.
        if (observation.Screen is ScreenKind.EndGame or ScreenKind.Lobby)
        {
            _pendingMap = null;
            _pendingCount = 0;
            if (State != DetectionState.InMatch)
            {
                KillerCue = false; // une nouvelle partie se prépare : le rôle sera relu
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

        // Indice Tueur : retenu pour la partie ; s'il arrive après l'affichage de la map, on le signale.
        if (observation.KillerCue && !KillerCue)
        {
            KillerCue = true;
            if (State == DetectionState.InMatch)
                return new DetectionEvent(DetectionEventKind.KillerDetected, CurrentMap, 0, "indice Tueur (MATCH DETAILS)", Killer: true);
        }

        // Nom de map lu (intro ou menu Échap). La zone du menu Échap ne compte que si le menu est bien ouvert
        // (bouton QUIT en bas à droite) : d'autres écrans, comme celui de fin de partie, affichent aussi
        // « ROYAUME - MAP » au même endroit.
        var escMenu = observation.Screen == ScreenKind.InGameMenu ? observation.EscMenu : null;
        var match = Best(observation.Intro, escMenu);
        if (match?.Map is null) return null;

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
        _pendingMap = null;
        _pendingCount = 0;
        _endCount = 0;
    }
}
