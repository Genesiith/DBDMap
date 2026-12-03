using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using DbdCallouts.App.Native;
using DbdCallouts.App.Windows;
using DbdCallouts.Core;
using DbdCallouts.Core.Catalog;
using DbdCallouts.Core.Detection;
using DbdCallouts.Core.Matching;
using DbdCallouts.Core.Packs;
using DbdCallouts.Core.Settings;

namespace DbdCallouts.App.Services;

/// <summary>Chef d'orchestre : réglages, base des maps, overlay, détection, raccourcis, recherche, icône.</summary>
public sealed class AppController : IDisposable
{
    private readonly SettingsStore _store;
    private readonly DispatcherTimer _saveTimer;
    private readonly MapImageCache _images = new();

    private OverlayWindow _overlay = null!;
    private ToastWindow _toast = null!;
    private SearchWindow _searchWindow = null!;
    private SettingsWindow? _settingsWindow;
    private TrayIcon? _tray;
    private DetectionService? _detection;
    private MapMatcher _matcher = null!;

    private MapEntry? _currentMap;
    /// <summary>Map en cours (ou la dernière affichée), pour l'aperçu des réglages.</summary>
    public MapEntry? CurrentMap => _currentMap;
    /// <summary>Interrupteur Alt+M : coupé, la map détectée n'est plus affichée (jusqu'au prochain Alt+M ou une recherche).</summary>
    public bool MapOn { get; private set; } = true;
    private bool _currentIsAuto;
    private IReadOnlyList<MapImage> _mapImages = Array.Empty<MapImage>();
    private int _variantIndex;
    private int _imageRequest;

    public AppSettings Settings { get; }
    public MapCatalog Catalog { get; private set; } = null!;
    public PackIndex Packs { get; private set; } = null!;
    public MapSearch Search { get; private set; } = null!;
    public string? MapsFolderPath { get; private set; }
    public HotkeyManager Hotkeys { get; } = new();
    public IReadOnlyList<string> HotkeyErrors { get; private set; } = Array.Empty<string>();
    public string DetectionStatus => _detection?.Status ?? "arrêtée";
    public ThumbnailCache Thumbnails { get; } = new();
    private UpdateChecker? _updates;
    /// <summary>Nouvelle version disponible sur GitHub (null si à jour, pas vérifié ou vérification désactivée).</summary>
    public UpdateChecker.Release? AvailableUpdate => _updates?.Available;

    /// <summary>Image principale d'une map dans le pack choisi (ou le plus complet), null si aucune.</summary>
    public string? ImagePathFor(MapEntry map) => Packs.Resolve(map.Id, Settings.PreferredPack).FirstOrDefault()?.Path;

    public AppController()
    {
        _store = new SettingsStore(Path.Combine(SettingsStore.DefaultDirectory, "settings.json"));
        Settings = _store.Load();
        // La map s'affiche toujours par défaut : le mode Tueur ne dure que jusqu'à la fermeture de DBDMap,
        // sinon un Alt+K oublié la cache à chaque lancement sans que l'on comprenne pourquoi.
        Settings.Role = PlayerRole.Survivor;
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SaveNow(); };
    }

    /// <summary>Démarre l'appli. Renvoie false si l'utilisateur abandonne (pas de dossier maps).</summary>
    public bool Start(bool startDetection = true)
    {
        if (!LoadMapsWithPrompt()) return false;

        _overlay = new OverlayWindow(Settings.Overlay, Settings.ExcludeOverlayFromCapture);
        _overlay.GeometryChanged += SettingsChanged;
        _toast = new ToastWindow(Settings.ExcludeOverlayFromCapture);
        _searchWindow = new SearchWindow(() => Search, () => Settings.MapNameLanguage, ImagePathFor, Thumbnails);
        _searchWindow.MapChosen += map => ShowMap(map, auto: false, "recherche manuelle");

        ApplyHotkeys();
        _tray = new TrayIcon(this);
        StartFocusWatcher();
        PrewarmImages();

        if (startDetection)
        {
            _detection = new DetectionService(Settings, () => _matcher);
            _detection.DetectionEvent += e => Application.Current.Dispatcher.BeginInvoke(() => OnDetection(e));
            _detection.Start();
        }

        Log.Info($"Démarrage : {Catalog.Maps.Count} maps, packs = {string.Join(", ", Packs.Packs)}, dossier = {MapsFolderPath}");
        Toast(Loc.T($"{AppInfo.Name} is ready. The map will show up by itself in a match ({HotkeyText(Settings.Hotkeys.Search)} to search).",
                    $"{AppInfo.Name} est prêt. La map s'affichera toute seule en partie ({HotkeyText(Settings.Hotkeys.Search)} pour chercher)."), 3.5);
        if (HotkeyErrors.Count > 0)
            _tray.ShowBalloon(Loc.T("Shortcuts unavailable", "Raccourcis indisponibles"), string.Join("\n", HotkeyErrors));
        if (startDetection && Settings.CheckForUpdates) _ = CheckForUpdatesAsync(TimeSpan.FromSeconds(8));
        return true;
    }

    // ================================================================ jeu au premier plan

    private DispatcherTimer? _focusTimer;
    private DbdCallouts.Detection.GameProcess.RunningGame? _game;
    private DateTime _lastGameLookup = DateTime.MinValue;

    /// <summary>
    /// 4 fois par seconde : quelle fenêtre est devant ? Si ce n'est ni le jeu ni DBDMap (navigateur, Discord...),
    /// la map est cachée, puis réaffichée au retour dans le jeu. Seulement quand le jeu tourne : sans le jeu,
    /// une map choisie à la main reste affichée normalement.
    /// </summary>
    private void StartFocusWatcher()
    {
        _focusTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _focusTimer.Tick += (_, _) => UpdateOverlayFocus();
        _focusTimer.Start();
    }

    private void UpdateOverlayFocus()
    {
        if (DateTime.UtcNow - _lastGameLookup > TimeSpan.FromSeconds(2))
        {
            _lastGameLookup = DateTime.UtcNow;
            _game = DbdCallouts.Detection.GameProcess.Find();
        }

        var hide = false;
        if (Settings.Overlay.HideWhenGameInBackground && _game is not null && !_overlay.IsEditMode)
        {
            var foreground = DbdCallouts.Detection.GameProcess.ForegroundProcessId();
            var gameOrUs = foreground == 0 || foreground == Environment.ProcessId || _game.ProcessIds.Contains(foreground);
            hide = !gameOrUs;
        }
        _overlay.SetSuppressed(hide);
    }

    // ================================================================ mises à jour

    /// <summary>
    /// Demande à GitHub la dernière version ; si elle est plus récente, le signale deux fois : notification
    /// de DBDMap (toujours visible) et notification Windows cliquable (que Windows peut cacher : ne pas déranger, jeu...).
    /// </summary>
    public async Task CheckForUpdatesAsync(TimeSpan delay)
    {
        await Task.Delay(delay); // laisse l'appli démarrer tranquillement
        _updates ??= new UpdateChecker();
        var release = await _updates.CheckAsync();
        if (release is null) return;

        var version = release.Version.ToString(3);
        Toast(Loc.T($"DBDMap {version} is available. To download it, right click the DBDMap icon near the clock.",
                    $"DBDMap {version} est disponible. Pour la télécharger, clic droit sur l'icône DBDMap près de l'horloge."), 9);
        _tray?.ShowBalloon(
            Loc.T($"DBDMap {version} is available", $"DBDMap {version} est disponible"),
            Loc.T("Click here to open the download page.", "Clique ici pour ouvrir la page de téléchargement."),
            () => OpenUrl(release.Url));
    }

    public static void OpenUrl(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    // ================================================================ maps et packs

    private bool LoadMapsWithPrompt()
    {
        while (true)
        {
            var folder = MapsFolder.Locate(Settings.MapsFolder, AppContext.BaseDirectory);
            if (folder is not null)
            {
                try
                {
                    LoadMaps(folder);
                    return true;
                }
                catch (Exception ex)
                {
                    Log.Error("Chargement des maps impossible", ex);
                    MessageBox.Show(ex.Message, $"{AppInfo.Name}: maps.json", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }

            var answer = MessageBox.Show(
                Loc.T("The \"maps\" folder was not found.\nIt must contain maps.json and a packs subfolder.\n\nChoose it now?",
                      "Le dossier « maps » est introuvable.\nIl doit contenir maps.json et un sous-dossier packs.\n\nLe choisir maintenant ?"),
                AppInfo.Name, MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return false;

            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = Loc.T("\"maps\" folder (contains maps.json)", "Dossier « maps » (contient maps.json)") };
            if (dialog.ShowDialog() != true) return false;
            Settings.MapsFolder = dialog.FolderName;
            SaveNow();
        }
    }

    private void LoadMaps(string folder)
    {
        var catalog = MapCatalog.Load(Path.Combine(folder, MapsFolder.CatalogFileName));
        var packs = PackIndex.Scan(Path.Combine(folder, MapsFolder.PacksFolderName), catalog);
        Catalog = catalog;
        Packs = packs;
        Search = new MapSearch(catalog);
        _matcher = new MapMatcher(catalog);
        MapsFolderPath = folder;
        foreach (var file in packs.UnmatchedFiles) Log.Warn($"Image non reconnue : {file}");
    }

    public void ReloadMaps()
    {
        try
        {
            LoadMaps(MapsFolderPath ?? MapsFolder.Locate(Settings.MapsFolder, AppContext.BaseDirectory)!);
            if (_currentMap is not null) _currentMap = Catalog.FindMap(_currentMap.Id);
            RefreshCurrentMap();
            PrewarmImages();
        }
        catch (Exception ex)
        {
            Log.Error("Rechargement des maps impossible", ex);
            Toast(Loc.T("Error in maps.json: ", "Erreur dans maps.json : ") + ex.Message.Split('\n')[0]);
        }
    }

    public bool TrySetMapsFolder(string folder, out string error)
    {
        error = "";
        if (!MapsFolder.IsValid(folder))
        {
            error = Loc.T("This folder doesn't contain maps.json.", "Ce dossier ne contient pas maps.json.");
            return false;
        }
        Settings.MapsFolder = folder;
        MapsFolderPath = folder;
        ReloadMaps();
        SettingsChanged();
        return true;
    }

    /// <summary>Prépare en arrière-plan les images du pack choisi (détourage mis en cache).</summary>
    public void PrewarmImages()
    {
        var paths = Catalog.Maps.Select(m => Packs.Resolve(m.Id, Settings.PreferredPack).FirstOrDefault()?.Path)
            .OfType<string>();
        _images.Prewarm(paths, Settings.Overlay.RemoveImageBackground);
    }

    // ================================================================ détection

    private void OnDetection(DetectionEvent e)
    {
        switch (e.Kind)
        {
            case DetectionEventKind.MapDetected when e.Map is not null:
                // Le rôle n'est plus deviné à l'écran : depuis que le Survivant a aussi « TAB MATCH DETAILS »,
                // cet indice cachait la map à tort. Seul le mode Tueur (Alt+K) la retient.
                if (Settings.Role == PlayerRole.Killer || !MapOn)
                {
                    // Mode Tueur ou map coupée (Alt+M) : on retient la map sans l'afficher (Alt+M l'affiche).
                    _currentMap = e.Map;
                    _currentIsAuto = true;
                    _mapImages = Packs.Resolve(e.Map.Id, Settings.PreferredPack);
                    _variantIndex = 0;
                    Log.Info(MapOn ? "Mode Tueur : map détectée mais non affichée." : "Map coupée (Alt+M) : map détectée mais non affichée.");
                    if (Settings.DebugMode)
                        Toast(Loc.T($"Killer: {e.Map.DisplayName(Settings.MapNameLanguage)} not shown",
                                    $"Tueur : {e.Map.DisplayName(Settings.MapNameLanguage)} non affichée"));
                    return;
                }
                ShowMap(e.Map, auto: true, $"détection auto ({e.Score:0.00})");
                if (Settings.DebugMode) Toast($"{Loc.T("Detected", "Détecté")} : {e.Map.DisplayName(Settings.MapNameLanguage)} ({e.Score:0.00})");
                break;

            case DetectionEventKind.UnknownMap:
                // Nouveau chapitre sorti après cette version : on le dit plutôt que de ne rien afficher.
                Log.Info("Map inconnue lue à l'écran : " + e.Detail);
                var update = _updates?.Available is { } available
                    ? Loc.T($" DBDMap {available.Version} is available.", $" DBDMap {available.Version} est disponible.")
                    : "";
                Toast(Loc.T($"Unknown map: {e.Detail}. DBDMap needs an update for this map.{update} Meanwhile, use the search ({HotkeyText(Settings.Hotkeys.Search)}).",
                            $"Map inconnue : {e.Detail}. DBDMap doit être mis à jour pour cette map.{update} En attendant, utilise la recherche ({HotkeyText(Settings.Hotkeys.Search)})."), 8);
                break;

            case DetectionEventKind.MatchEnded:
            case DetectionEventKind.GameClosed:
                // On ne cache que ce que la détection a affiché, pas une map choisie à la main.
                if (_currentIsAuto && !_overlay.IsEditMode)
                {
                    if (_overlay.IsShown)
                    {
                        _overlay.FadeOut();
                        Log.Info("Overlay caché : " + e.Detail);
                    }
                    _currentMap = null; // la partie est finie : Alt+M au lobby ne réaffiche pas l'ancienne map
                }
                break;
        }
    }

    public void Redetect()
    {
        if (_detection is null || !Settings.Detection.Enabled)
        {
            Toast(Loc.T("Automatic detection is turned off (Settings).", "La détection automatique est désactivée (Réglages)."));
            return;
        }
        _detection.Redetect();
        if (_currentIsAuto && _overlay.IsShown) _overlay.FadeOut();
        Toast(Loc.T("Detecting again...", "Nouvelle détection..."));
    }

    /// <summary>Raccourci : mode Tueur (la map ne s'affiche pas toute seule), ou retour au mode Survivant.</summary>
    public void ToggleRole()
    {
        Settings.Role = Settings.Role == PlayerRole.Killer ? PlayerRole.Auto : PlayerRole.Killer;
        SettingsChanged();
        if (Settings.Role == PlayerRole.Killer)
        {
            if (_currentIsAuto && _overlay.IsShown) _overlay.FadeOut();
            Toast(Loc.T("Killer mode: the map won't show up by itself", "Mode Tueur : la map ne s'affichera pas toute seule"));
        }
        else
        {
            Toast(Loc.T("Survivor mode: the map shows up in every match", "Mode Survivant : la map s'affiche à chaque partie"));
        }
    }

    public void SetDetectionEnabled(bool enabled)
    {
        Settings.Detection.Enabled = enabled;
        SettingsChanged();
        Toast(enabled ? Loc.T("Automatic detection on", "Détection automatique activée")
                      : Loc.T("Automatic detection off", "Détection automatique désactivée"));
    }

    public void SetDebugMode(bool enabled)
    {
        Settings.DebugMode = enabled;
        _detection?.DebugModeChanged();
        SettingsChanged();
        Toast(enabled ? Loc.T("Debug mode on: captures and read text are saved in the logs", "Mode debug activé : captures et textes enregistrés dans les logs")
                      : Loc.T("Debug mode off", "Mode debug désactivé"));
    }

    // ================================================================ overlay

    /// <summary>Affiche une map (détection auto ou recherche manuelle).</summary>
    public void ShowMap(MapEntry map, bool auto, string source)
    {
        var sameMap = map == _currentMap;
        if (!auto) MapOn = true; // une map choisie à la main rallume l'affichage
        _currentMap = map;
        _currentIsAuto = auto;
        _mapImages = Packs.Resolve(map.Id, Settings.PreferredPack);
        _variantIndex = 0;
        if (Settings.LastVariants.TryGetValue(map.Id, out var lastVariant))
        {
            var index = _mapImages.ToList().FindIndex(i => i.Variant == lastVariant);
            if (index >= 0) _variantIndex = index;
        }

        // Nouvelle apparition (overlay caché) : petite animation depuis le centre de l'écran.
        var reveal = Settings.Overlay.AnimateReveal && !_overlay.IsShown;
        _ = UpdateOverlayImageAsync(fadeIn: true, reveal);
        Log.Info($"Map affichée : {map.En} ({source}), {_mapImages.Count} image(s)");

        if (!sameMap && _mapImages.Count > 1)
            Toast(Loc.T($"{CurrentVariantLabel()}. {HotkeyText(Settings.Hotkeys.NextVariant)} to switch floor/version",
                        $"{CurrentVariantLabel()}. {HotkeyText(Settings.Hotkeys.NextVariant)} pour changer d'étage/version"), 3);

        if (NativeMethods.IsExclusiveFullscreenRunning())
            Toast(Loc.T("The game seems to be in exclusive fullscreen: switch it to \"Borderless windowed\" to see the map.",
                        "Le jeu semble en plein écran exclusif : passe-le en « Fenêtré sans bordure » pour voir la map."), 5);
    }

    public void RefreshCurrentMap()
    {
        if (_currentMap is null) return;
        var variant = _mapImages.ElementAtOrDefault(_variantIndex)?.Variant;
        _mapImages = Packs.Resolve(_currentMap.Id, Settings.PreferredPack);
        _variantIndex = Math.Max(0, _mapImages.ToList().FindIndex(i => i.Variant == variant));
        _ = UpdateOverlayImageAsync(fadeIn: false);
    }

    /// <summary>Charge l'image (détourée, en arrière-plan) puis l'affiche. Les demandes dépassées sont ignorées.</summary>
    private async Task UpdateOverlayImageAsync(bool fadeIn, bool reveal = false)
    {
        if (_currentMap is null) return;
        var request = ++_imageRequest;
        var image = _mapImages.ElementAtOrDefault(_variantIndex);

        if (image is null)
        {
            _overlay.SetImage(null, $"{_currentMap.DisplayName(Settings.MapNameLanguage)}\n"
                                    + Loc.T("No image for this map in your packs.", "Aucune image pour cette map dans tes packs."));
        }
        else
        {
            try
            {
                var bitmap = await _images.GetAsync(image.Path, Settings.Overlay.RemoveImageBackground);
                if (request != _imageRequest) return;
                _overlay.SetImage(bitmap);
            }
            catch (Exception ex)
            {
                if (request != _imageRequest) return;
                Log.Error($"Image illisible : {image.Path}", ex);
                var webp = image.Path.EndsWith(".webp", StringComparison.OrdinalIgnoreCase);
                _overlay.SetImage(null, webp
                    ? Loc.T("Windows can't read WebP images on this PC.\nInstall \"WebP Image Extensions\" (free) from the Microsoft Store, or pick another pack.",
                            "Windows ne sait pas lire les images WebP sur ce PC.\nInstalle « Extensions d'image WebP » (gratuit) depuis le Microsoft Store, ou choisis un autre pack.")
                    : $"{Loc.T("Unreadable image:", "Image illisible :")}\n{Path.GetFileName(image.Path)}");
            }
        }

        if (reveal) _overlay.Reveal();
        else if (fadeIn) _overlay.FadeIn();
    }

    private string CurrentVariantLabel()
    {
        var image = _mapImages.ElementAtOrDefault(_variantIndex);
        if (image is null) return "";
        return $"{(image.IsBase ? Loc.T("Full map", "Plan complet") : PackIndex.VariantLabel(image.Variant))} ({_variantIndex + 1}/{_mapImages.Count})";
    }

    public void ToggleOverlay()
    {
        // Interrupteur : une notification dit toujours si la map est maintenant activée ou désactivée,
        // même au lobby quand aucune map n'est à l'écran.
        var key = HotkeyText(Settings.Hotkeys.ToggleOverlay);
        if (MapOn && (_overlay.IsShown || _currentMap is null))
        {
            MapOn = false;
            if (_overlay.IsShown) _overlay.FadeOut();
            Log.Info("Map désactivée (Alt+M).");
            Toast(Loc.T($"Map OFF: it won't show up until you press {key} again",
                        $"Map DÉSACTIVÉE : elle ne s'affichera plus jusqu'au prochain {key}"), 2.5);
            return;
        }

        MapOn = true;
        Log.Info("Map activée (Alt+M).");
        if (_currentMap is not null)
        {
            _ = UpdateOverlayImageAsync(fadeIn: true);
            Toast(Loc.T($"Map ON: {_currentMap.DisplayName(Settings.MapNameLanguage)}",
                        $"Map ACTIVÉE : {_currentMap.DisplayName(Settings.MapNameLanguage)}"), 2);
        }
        else
        {
            Toast(Loc.T("Map ON: it will show up by itself in the next match",
                        "Map ACTIVÉE : elle s'affichera toute seule à la prochaine partie"), 2.5);
        }
    }

    public void NextVariant()
    {
        if (_currentMap is null)
        {
            Toast(Loc.T("No map shown.", "Aucune map affichée."));
            return;
        }
        if (_mapImages.Count <= 1)
        {
            var name = _currentMap.DisplayName(Settings.MapNameLanguage);
            Toast(Loc.T($"No other floor/version for {name} in this pack.", $"Pas d'autre étage/version pour {name} dans ce pack."));
            return;
        }

        _variantIndex = (_variantIndex + 1) % _mapImages.Count;
        Settings.LastVariants[_currentMap.Id] = _mapImages[_variantIndex].Variant;
        SettingsChanged();
        _ = UpdateOverlayImageAsync(fadeIn: true);
        Toast(CurrentVariantLabel(), 1.5);
    }

    public void ToggleEditMode()
    {
        if (!_overlay.IsEditMode)
        {
            if (_currentMap is null)
                _overlay.SetImage(null, Loc.T("Move and resize this frame:\nthe map will show up here.",
                                              "Place et dimensionne ce cadre :\nla map s'affichera ici."));
            _overlay.SetEditMode(true);
            _overlay.FadeIn();
            Toast(Loc.T($"Edit mode: {HotkeyText(Settings.Hotkeys.EditMode)} when done",
                        $"Mode édition : {HotkeyText(Settings.Hotkeys.EditMode)} pour terminer"), 3);
        }
        else
        {
            _overlay.SetEditMode(false);
            if (_currentMap is null) _overlay.FadeOut();
            Toast(Loc.T("Position saved", "Position enregistrée"));
        }
    }

    public void ResetOverlayGeometry()
    {
        var defaults = new OverlaySettings();
        Settings.Overlay.Left = null;
        Settings.Overlay.Top = null;
        Settings.Overlay.Width = defaults.Width;
        Settings.Overlay.Height = defaults.Height;
        _overlay.ApplyGeometry();
        SettingsChanged();
        Toast(Loc.T("Position and size reset", "Position et taille réinitialisées"));
    }

    public void ApplyDisplaySettings()
    {
        _overlay.ApplyOpacity();
        _overlay.SetCaptureExclusion(Settings.ExcludeOverlayFromCapture);
        _toast.SetCaptureExclusion(Settings.ExcludeOverlayFromCapture);
    }

    public void BackgroundRemovalChanged()
    {
        PrewarmImages();
        _ = UpdateOverlayImageAsync(fadeIn: false);
    }

    // ================================================================ fenêtres

    /// <summary>Ouvre la recherche, ou la referme si elle est déjà ouverte.</summary>
    public void OpenSearch()
    {
        if (_searchWindow.IsVisible) _searchWindow.Hide();
        else _searchWindow.Open();
    }

    private GuideWindow? _guideWindow;

    /// <summary>Petit guide : comment ça marche et les raccourcis (après le premier lancement, ou depuis le menu de l'icône).</summary>
    public void OpenGuide()
    {
        if (_guideWindow is { IsLoaded: true })
        {
            _guideWindow.Activate();
            return;
        }
        _guideWindow = new GuideWindow(Settings);
        _guideWindow.Closed += (_, _) => _guideWindow = null;
        _guideWindow.Show();
        _guideWindow.Activate();
    }

    public void OpenSettings()
    {
        if (_settingsWindow is { IsLoaded: true })
        {
            _settingsWindow.Activate();
            return;
        }
        _settingsWindow = new SettingsWindow(this);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    public void OpenLogsFolder()
    {
        var folder = _detection?.DebugFolder ?? Path.Combine(SettingsStore.DefaultDirectory, "logs");
        Directory.CreateDirectory(folder);
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    public void Toast(string message, double seconds = 2.2) => _toast?.ShowMessage(message, seconds);

    // ================================================================ raccourcis

    public IReadOnlyList<string> ApplyHotkeys()
    {
        var h = Settings.Hotkeys;
        HotkeyErrors = Hotkeys.SetAll(new (string, string, Action)[]
        {
            (ActionLabels.ToggleOverlay, h.ToggleOverlay, ToggleOverlay),
            (ActionLabels.EditMode, h.EditMode, ToggleEditMode),
            (ActionLabels.Search, h.Search, OpenSearch),
            (ActionLabels.NextVariant, h.NextVariant, NextVariant),
            (ActionLabels.Redetect, h.Redetect, Redetect),
            (ActionLabels.ToggleRole, h.ToggleRole, ToggleRole),
        });
        return HotkeyErrors;
    }

    private static string HotkeyText(string gesture) =>
        string.IsNullOrWhiteSpace(gesture) ? Loc.T("the tray icon menu", "le menu de l'icône") : gesture;

    // ================================================================ réglages et sortie

    /// <summary>Un réglage a changé : sauvegarde automatique (regroupée).</summary>
    public void SettingsChanged()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void SaveNow()
    {
        try { _store.Save(Settings); }
        catch (Exception ex) { Log.Error("Sauvegarde des réglages impossible", ex); }
    }

    public void Quit() => Application.Current.Shutdown();

    /// <summary>
    /// Ouvre la fenêtre de désinstallation (un autre DBDMap lancé avec --uninstall, comme depuis la liste des
    /// applications de Windows). Celui-ci reste ouvert tant que l'utilisateur n'a pas confirmé.
    /// </summary>
    public void Uninstall()
    {
        SaveNow();
        if (Environment.ProcessPath is { } exe)
            Process.Start(new ProcessStartInfo(exe, "--uninstall") { UseShellExecute = false });
    }

    /// <summary>Relance l'appli (changement de langue de l'interface).</summary>
    public void Restart()
    {
        _saveTimer.Stop();
        SaveNow();
        if (Environment.ProcessPath is { } exe)
            Process.Start(new ProcessStartInfo(exe, "--restart") { UseShellExecute = false });
        Quit();
    }

    /// <summary>La langue du jeu a changé : noms de maps affichés et langue de l'OCR.</summary>
    public void GameLanguageChanged()
    {
        _detection?.RecreateAnalyzer();
        RefreshCurrentMap();
    }

    public void Dispose()
    {
        _saveTimer.Stop();
        SaveNow();
        _detection?.Dispose();
        Hotkeys.Dispose();
        _tray?.Dispose();
    }

    /// <summary>
    /// Outil de développement (--render-ui dossier) : enregistre l'overlay, la recherche et les réglages
    /// en PNG, hors écran, pour vérifier le rendu sans manipuler l'appli.
    /// </summary>
    public async Task RenderSnapshotsAsync(string folder)
    {
        Directory.CreateDirectory(folder);
        var savedRole = Settings.Role;
        var savedAnimate = Settings.Overlay.AnimateReveal;
        Settings.Overlay.AnimateReveal = false; // l'animation déplacerait l'overlay à l'écran

        foreach (var (pack, id) in new[] { ("Hens333", "greenville-square"), ("KaiserAleex", "coal-tower"), ("SamoelColt", "coal-tower") })
        {
            var preferred = Settings.PreferredPack;
            Settings.PreferredPack = pack;
            ShowMap(Catalog.FindMap(id)!, auto: false, "capture d'interface");
            Settings.PreferredPack = preferred;
            _overlay.Left = -8000;
            await Task.Delay(1500);
            Snapshot((FrameworkElement)_overlay.Content, Path.Combine(folder, $"overlay-{pack}.png"));
        }

        _overlay.SetEditMode(true);
        await Task.Delay(200);
        Snapshot((FrameworkElement)_overlay.Content, Path.Combine(folder, "overlay-edition.png"));

        _searchWindow.Open();
        _searchWindow.Left = -8000;
        var box = (System.Windows.Controls.TextBox)_searchWindow.FindName("QueryBox");
        box.Text = "co";
        await Task.Delay(300);
        Snapshot((FrameworkElement)_searchWindow.Content, Path.Combine(folder, "recherche.png"));
        box.Text = "";
        await Task.Delay(600);
        Snapshot((FrameworkElement)_searchWindow.Content, Path.Combine(folder, "recherche-vide.png"));
        box.Text = "xqzw";
        await Task.Delay(600);
        Snapshot((FrameworkElement)_searchWindow.Content, Path.Combine(folder, "recherche-aucun.png"));

        var settings = new SettingsWindow(this) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = 0 };
        settings.Show();
        foreach (var panel in SettingsWindow.SectionNames)
        {
            settings.ShowSection(panel);
            await Task.Delay(700); // vignettes des packs décodées en arrière-plan
            Snapshot((FrameworkElement)settings.Content, Path.Combine(folder, $"reglages-{panel[5..].ToLowerInvariant()}.png"));
        }
        // Pages entières (fenêtre agrandie), pour voir ce qui est sous la ligne de flottaison.
        settings.Height = 1400;
        foreach (var panel in SettingsWindow.SectionNames)
        {
            settings.ShowSection(panel);
            await Task.Delay(300);
            Snapshot((FrameworkElement)settings.Content, Path.Combine(folder, $"reglages-{panel[5..].ToLowerInvariant()}-complet.png"));
        }
        settings.Close();

        var language = Loc.Language;
        var welcome = new WelcomeWindow(new AppSettings { UiLanguage = language }) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = 0 };
        welcome.Show();
        await Task.Delay(400);
        Snapshot((FrameworkElement)welcome.Content, Path.Combine(folder, "bienvenue.png"));
        welcome.Close();
        Loc.Language = language;

        var guide = new GuideWindow(Settings) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = 0 };
        guide.Show();
        await Task.Delay(400);
        Snapshot((FrameworkElement)guide.Content, Path.Combine(folder, "guide.png"));
        guide.Close();

        var uninstall = new UninstallWindow(preview: true) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = 0 };
        uninstall.Show();
        await Task.Delay(400);
        Snapshot((FrameworkElement)uninstall.Content, Path.Combine(folder, "desinstaller.png"));
        await uninstall.RunAsync();
        await Task.Delay(300);
        Snapshot((FrameworkElement)uninstall.Content, Path.Combine(folder, "desinstaller-fin.png"));
        uninstall.Close();

        _toast.ShowMessage(Loc.T("Edit mode: Alt+E when done", "Mode édition : Alt+E pour terminer"), 5);
        _toast.Left = -8000;
        await Task.Delay(400);
        Snapshot((FrameworkElement)_toast.Content, Path.Combine(folder, "message.png"));
        Settings.Role = savedRole;
        Settings.Overlay.AnimateReveal = savedAnimate;
    }

    /// <summary>
    /// Outil de développement (--demo-reveal id) : joue l'animation d'apparition, visible dans les captures
    /// d'écran (le temps de la démo seulement, rien n'est enregistré).
    /// </summary>
    public async Task DemoRevealAsync(string mapId)
    {
        var map = Catalog.FindMap(mapId) ?? Catalog.Maps[0];
        _overlay.SetCaptureExclusion(false);
        Settings.Overlay.AnimateReveal = true;
        await Task.Delay(1500);
        ShowMap(map, auto: true, "démo");
        await Task.Delay(3000);
        var foreground = DbdCallouts.Detection.GameProcess.ForegroundProcessId();
        Log.Info($"Démo : jeu lancé={_game is not null}, fenêtre devant=PID {foreground}, map affichée={_overlay.IsShown}, fenêtre visible={_overlay.IsVisible}");
        await Task.Delay(1000);
    }

    private static T? FindChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is T found) return found;
            if (FindChild<T>(child) is { } deeper) return deeper;
        }
        return null;
    }

    private static void Snapshot(FrameworkElement element, string path)
    {
        element.UpdateLayout();
        var width = Math.Max(1, (int)Math.Ceiling(element.ActualWidth));
        var height = Math.Max(1, (int)Math.Ceiling(element.ActualHeight));
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(width, height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);

        // Fond "jeu" (herbe sombre) derrière, pour juger la transparence.
        var visual = new System.Windows.Media.DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(46, 64, 58)), null, new Rect(0, 0, width, height));
            dc.DrawRectangle(new System.Windows.Media.VisualBrush(element), null, new Rect(0, 0, width, height));
        }
        bitmap.Render(visual);

        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }
}
