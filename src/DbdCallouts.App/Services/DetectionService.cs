using System.IO;
using DbdCallouts.Core;
using DbdCallouts.Core.Detection;
using DbdCallouts.Core.Imaging;
using DbdCallouts.Core.Matching;
using DbdCallouts.Core.Settings;
using DbdCallouts.Detection;

namespace DbdCallouts.App.Services;

/// <summary>
/// Boucle de détection, en arrière-plan :
/// - toutes les 2 s, regarde si le jeu tourne (liste des processus, nom seulement) ;
/// - seulement si oui : capture quelques zones de l'écran, OCR, et décisions via la machine d'états.
/// Les événements (map trouvée, fin de partie) sont renvoyés à l'interface.
/// </summary>
public sealed class DetectionService : IDisposable
{
    private readonly AppSettings _settings;
    private readonly Func<MapMatcher> _matcher;
    private readonly DetectionStateMachine _machine = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _wake = new(0);
    private FrameAnalyzer? _analyzer;
    private DebugRecorder? _debug;
    private volatile bool _restartRequested;
    private DateTime _lastProcessCheck = DateTime.MinValue;
    private bool _gameRunning;
    private GameProcess.RunningGame? _game;
    private long _tick;
    private int _ticksInMatch;
    private Task? _loop;

    /// <summary>Appelé hors du thread de l'interface.</summary>
    public event Action<DetectionEvent>? DetectionEvent;
    /// <summary>Changement d'état (pour l'icône / les réglages). Appelé hors du thread de l'interface.</summary>
    public event Action<string>? StatusChanged;

    public string Status { get; private set; } = "démarrage";
    public string? OcrLanguage { get; private set; }
    public string? DebugFolder => _debug?.Folder;

    public DetectionService(AppSettings settings, Func<MapMatcher> matcher)
    {
        _settings = settings;
        _matcher = matcher;
    }

    public void Start() => _loop = Task.Run(RunAsync);

    /// <summary>Oublie la map en cours et relit l'écran tout de suite.</summary>
    public void Redetect()
    {
        _restartRequested = true;
        _wake.Release();
    }

    /// <summary>La langue du jeu a changé : l'OCR sera recréé dans la bonne langue au prochain tour.</summary>
    public void RecreateAnalyzer() => _recreateAnalyzer = true;

    private volatile bool _recreateAnalyzer;

    /// <summary>À appeler quand le mode debug est activé/désactivé.</summary>
    public void DebugModeChanged() => _debug = null;

    private async Task RunAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            var delay = 2000;
            try
            {
                delay = await TickAsync();
            }
            catch (Exception ex)
            {
                Log.Error("Erreur de détection", ex);
                SetStatus("erreur : " + ex.Message);
                delay = 3000;
            }

            try { await _wake.WaitAsync(delay, _stop.Token); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task<int> TickAsync()
    {
        if (!_settings.Detection.Enabled)
        {
            SetStatus("détection désactivée");
            return 1000;
        }

        // 1) Le jeu tourne-t-il ? (vérifié toutes les 2 s)
        if (DateTime.UtcNow - _lastProcessCheck > TimeSpan.FromSeconds(2) || !_gameRunning)
        {
            _lastProcessCheck = DateTime.UtcNow;
            _game = GameProcess.Find();
            if (_game is not null != _gameRunning) Log.Info(_game is not null ? $"Jeu détecté ({_game.Name})." : "Jeu fermé.");
            _gameRunning = _game is not null;
            Emit(_machine.GameRunning(_gameRunning));
        }
        if (!_gameRunning || _game is null)
        {
            SetStatus("en attente du jeu");
            return 2000;
        }

        // Jeu en arrière-plan (bureau, navigateur, réglages...) : l'écran ne montre pas le jeu, on ne lit rien.
        if (!GameProcess.IsForeground(_game))
        {
            SetStatus("jeu en arrière-plan");
            return 1000;
        }

        if (_restartRequested)
        {
            _restartRequested = false;
            _machine.Restart();
            _analyzer?.ClearCache();
            Log.Info("Nouvelle détection demandée.");
        }

        // 2) Lecture de l'écran.
        if (_recreateAnalyzer)
        {
            _recreateAnalyzer = false;
            _analyzer = null;
        }
        _analyzer ??= CreateAnalyzer();
        var monitor = ScreenCapture.FindMonitor(_settings.Detection.Monitor);
        var source = new ScreenFrameSource(monitor);
        var inMatch = _machine.State == DetectionState.InMatch;
        _tick++;
        _ticksInMatch = inMatch ? _ticksInMatch + 1 : 0;

        // En partie : le bouton en bas à droite à chaque fois (fin de partie), le menu Échap une fois sur deux,
        // et l'indice Tueur pendant les ~30 premières secondes (la fin de l'intro), tant qu'il n'est pas vu.
        var analysis = await _analyzer.AnalyzeAsync(source,
            readIntro: !inMatch,
            readEscMenu: !inMatch || _tick % 2 == 0,
            readBottomRight: inMatch,
            readRoleCue: inMatch && !_machine.KillerCue && _ticksInMatch <= 30);

        var before = _machine.State;
        var detectionEvent = _machine.Process(analysis.Observation);
        SetStatus(_machine.State switch
        {
            DetectionState.InMatch => "en partie : " + _machine.CurrentMap?.En,
            _ => "recherche de la map",
        });

        // 3) Mode debug : images des zones + texte lu + décision.
        if (_settings.DebugMode)
        {
            try
            {
                _debug ??= new DebugRecorder(Path.Combine(SettingsStore.DefaultDirectory, "logs", "debug"));
                var decision = detectionEvent is null ? null : $"{detectionEvent.Kind} {detectionEvent.Map?.En} {detectionEvent.Score:0.000} {detectionEvent.Detail}";
                await _debug.RecordAsync(analysis, before.ToString(), decision);
            }
            catch (Exception ex)
            {
                Log.Warn("Debug : " + ex.Message);
            }
        }

        Emit(detectionEvent);
        if (_machine.State == DetectionState.InMatch) return _settings.Detection.InMatchIntervalMs;
        // Dans les menus (lobby, boutique...), l'intro ne peut pas apparaître d'un coup : on lit moins souvent.
        // Entre le lobby et l'intro, il y a toujours l'écran de chargement, lu au rythme normal.
        return analysis.Observation.MenuVisible ? _settings.Detection.MenuIntervalMs : _settings.Detection.SearchIntervalMs;
    }

    private FrameAnalyzer CreateAnalyzer()
    {
        var ocr = OcrService.Create(_settings.MapNameLanguage);
        OcrLanguage = ocr.LanguageTag;
        Log.Info($"OCR prêt : {ocr.LanguageTag} (installées : {string.Join(", ", OcrService.AvailableLanguages())})");
        return new FrameAnalyzer(ocr, _matcher, () =>
        {
            var zones = Zones.Defaults();
            foreach (var (name, rect) in _settings.Detection.Zones) zones[name] = rect;
            return zones;
        });
    }

    private void Emit(DetectionEvent? detectionEvent)
    {
        if (detectionEvent is null) return;
        Log.Info($"Détection : {detectionEvent.Kind} {detectionEvent.Map?.En} ({detectionEvent.Score:0.000}) : {detectionEvent.Detail}{(detectionEvent.Killer ? " [Tueur]" : "")}");
        DetectionEvent?.Invoke(detectionEvent);
    }

    private void SetStatus(string status)
    {
        if (status == Status) return;
        Status = status;
        StatusChanged?.Invoke(status);
    }

    public void Dispose()
    {
        _stop.Cancel();
        try { _loop?.Wait(1500); } catch { /* ignoré */ }
        _stop.Dispose();
    }
}
