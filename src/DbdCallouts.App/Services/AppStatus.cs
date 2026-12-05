using DbdCallouts.Core.Settings;
using DbdCallouts.Core;

namespace DbdCallouts.App.Services;

public sealed record AppStatus(string Color, string Title, string Detail, bool InMatch)
{
    /// <summary>Short label for the status chip of the DBDMap window.</summary>
    public string Badge { get; init; } = "";

    /// <summary>The map of the current match, when there is one.</summary>
    public string? MapName { get; init; }

    /// <summary>Big title of the DBDMap window: what to do or what is shown, the chip already says the state.</summary>
    public string Headline { get; init; } = "";

    /// <summary>
    /// How far along the three steps of the DBDMap window it is: 1 = waiting for the game, 2 = waiting for the match intro,
    /// 3 = showing the map, 4 = all done. 0 hides the steps (detection off, stopped, error).
    /// </summary>
    public int Step { get; init; }

    /// <summary>Why the map isn't on screen during this match (map turned off), if it isn't.</summary>
    public string? HiddenReason { get; init; }

    /// <summary>The detail line adds something the steps don't say.</summary>
    public bool DetailMatters { get; init; } = true;

    /// <summary>The game is running and DBDMap is watching it: the status dot pulses.</summary>
    public bool Live => Color is "#3FB950" or "#E3A008";

    public static AppStatus Of(AppController app)
    {
        var settings = app.Settings;
        var status = app.DetectionStatus;
        var inMatch = status.StartsWith("en partie");
        var (color, title, detail) = status switch
        {
            _ when !settings.Detection.Enabled => ("#6E6C73", Loc.T("Detection turned off", "Détection désactivée"),
                Loc.T($"Use the manual search ({settings.Hotkeys.Search}).", $"Utilise la recherche manuelle ({settings.Hotkeys.Search}).")),
            _ when inMatch => ("#3FB950", Loc.T("In a match: ", "En partie : ") + status["en partie : ".Length..],
                Loc.T("The map stays on screen until the end screen.", "La map restera affichée jusqu'à l'écran de fin.")),
            "recherche de la map" => ("#E3A008", Loc.T("Game found, waiting for a match", "Jeu détecté, en attente d'une partie"),
                Loc.T("The map will show up during the next match intro.", "La map s'affichera à l'intro de la prochaine partie.")),
            "jeu en arrière-plan" => ("#E3A008", Loc.T("Game running in the background", "Jeu lancé, en arrière-plan"),
                Loc.T("Detection resumes as soon as you're back in the game (nothing is read meanwhile).",
                      "La détection reprend dès que tu reviens dans le jeu (rien n'est lu en attendant).")),
            "en attente du jeu" => ("#6E6C73", Loc.T("Waiting for the game", "En attente du jeu"),
                Loc.T("Launch Dead by Daylight: the map will show up by itself when your match starts.",
                      "Lance Dead by Daylight : la map s'affichera toute seule au début de ta partie.")),
            _ when status.StartsWith("erreur") => ("#D7202C", Loc.T("Detection error", "Erreur de détection"), status),
            "arrêtée" => ("#6E6C73", Loc.T("Stopped", "Arrêtée"),
                Loc.T("Restart DBDMap to start it again.", "Relance DBDMap pour la redémarrer.")),
            _ => ("#6E6C73", Loc.T("Starting...", "Démarrage..."), ""),
        };
        var (badge, headline) = status switch
        {
            _ when !settings.Detection.Enabled => (Loc.T("Detection off", "Détection coupée"), Loc.T("Manual search", "Recherche manuelle")),
            _ when inMatch => (Loc.T("In a match", "En partie"), status["en partie : ".Length..]),
            "recherche de la map" => (Loc.T("Game found", "Jeu détecté"), Loc.T("Ready for the match", "Prêt pour la partie")),
            "jeu en arrière-plan" => (Loc.T("In the background", "En arrière-plan"), Loc.T("Detection paused", "Détection en pause")),
            "en attente du jeu" => (Loc.T("Waiting", "En attente"), Loc.T("Launch Dead by Daylight", "Lance Dead by Daylight")),
            _ when status.StartsWith("erreur") => (Loc.T("Error", "Erreur"), Loc.T("Detection error", "Erreur de détection")),
            "arrêtée" => (Loc.T("Stopped", "Arrêtée"), Loc.T("Detection stopped", "Détection arrêtée")),
            _ => (Loc.T("Starting", "Démarrage"), Loc.T("One moment...", "Un instant...")),
        };
        if (status == "en attente du jeu")
            detail = Loc.T("The map will show up by itself when your match starts.", "La map s'affichera toute seule au début de ta partie.");
        var step = !settings.Detection.Enabled ? 0
            : inMatch ? 4
            : status switch { "recherche de la map" or "jeu en arrière-plan" => 2, "en attente du jeu" => 1, _ => 0 };
        var hidden = !inMatch ? null
            : !app.MapOn ? Loc.T("Hidden: map turned off", "Cachée : map désactivée")
            : null;
        if (hidden is not null) step = 3;

        return new AppStatus(color, title, detail, inMatch)
        {
            Step = step,
            HiddenReason = hidden,
            DetailMatters = step == 0 || status == "jeu en arrière-plan",
            Badge = badge,
            Headline = headline,
            MapName = inMatch ? status["en partie : ".Length..] : null,
        };
    }
}
