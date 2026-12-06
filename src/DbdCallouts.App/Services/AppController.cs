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
using DbdCallouts.Core.Stats;

namespace DbdCallouts.App.Services;

public sealed class AppController : IDisposable
{
    private readonly SettingsStore _store;
    private readonly MapStatsStore _statsStore = new(Path.Combine(AppInfo.DataDirectory, MapStatsStore.FileName));
    private bool _statsReadOnly; // screenshots of the interface show made-up numbers, never saved
    private readonly DispatcherTimer _saveTimer;
    private readonly MapImageCache _images = new();

    private OverlayWindow _overlay = null!;
    private ToastWindow _toast = null!;
    private TrayIcon? _tray;
    private DetectionService? _detection;
    private MapMatcher _matcher = null!;

    private MapEntry? _currentMap;
    public MapEntry? CurrentMap => _currentMap;
    public bool MapOn { get; private set; } = true;
    private bool _currentIsAuto;
    private IReadOnlyList<MapImage> _mapImages = Array.Empty<MapImage>();
    private int _variantIndex;
    private int _imageRequest;

    public AppSettings Settings { get; }
    /// <summary>Maps played and searched on this PC, kept across updates.</summary>
    public MapStats Stats { get; private set; }
    public event Action? StatsChanged;
    public MapCatalog Catalog { get; private set; } = null!;
    public PackIndex Packs { get; private set; } = null!;
    public MapSearch Search { get; private set; } = null!;
    public string? MapsFolderPath { get; private set; }
    public HotkeyManager Hotkeys { get; } = new();
    public IReadOnlyList<string> HotkeyErrors { get; private set; } = Array.Empty<string>();
    public string DetectionStatus => _renderStatus ?? _detection?.Status ?? "arrêtée";
    private string? _renderStatus; // only set by --render-ui, to capture the window in each state
    public ThumbnailCache Thumbnails { get; } = new();
    private UpdateChecker? _updates;
    /// <summary>A new version to download by hand (automatic updates off, or not possible for this copy).</summary>
    public UpdateChecker.Release? AvailableUpdate => _autoUpdating ? null : _updates?.Available;
    /// <summary>A new version downloaded and checked, installed as soon as the game is closed and the window hidden.</summary>
    public Version? UpdateReady { get; private set; }
    private bool _autoUpdating;
    private bool _preparingUpdate;
    private DispatcherTimer? _installTimer;
    private DispatcherTimer? _updateCheckTimer;

    /// <summary>Where the map shows up on screen (DIPs), for the preview of the DBDMap window.</summary>
    public Rect OverlayBounds => _overlay.TargetBounds();

    public string? ImagePathFor(MapEntry map) => Packs.Resolve(map.Id, Settings.PreferredPack).FirstOrDefault()?.Path;

    public AppController()
    {
        _store = new SettingsStore(Path.Combine(SettingsStore.DefaultDirectory, "settings.json"));
        Settings = _store.Load();
        Stats = _statsStore.Load();
        // The Killer role is gone: an old settings file that still says Killer must not hide the map.
        Settings.Role = PlayerRole.Survivor;
        // Whoever turned off the update check before automatic updates existed keeps it off.
        if (!Settings.CheckForUpdates) Settings.AutoUpdate = false;
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SaveNow(); };
    }

    public bool Start(bool startDetection = true)
    {
        if (!LoadMapsWithPrompt()) return false;

        _overlay = new OverlayWindow(Settings.Overlay, Settings.ExcludeOverlayFromCapture);
        _overlay.GeometryChanged += SettingsChanged;
        _toast = new ToastWindow(Settings.ExcludeOverlayFromCapture);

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
        Notify(Note.Done, Loc.T($"{AppInfo.Name} is ready", $"{AppInfo.Name} est prêt"),
               Loc.T("The map shows up by itself in matches.", "La map s'affiche toute seule en partie."), 3.5);
        if (HotkeyErrors.Count > 0)
            _tray.ShowBalloon(Loc.T("Shortcuts unavailable", "Raccourcis indisponibles"), string.Join("\n", HotkeyErrors));
        if (startDetection)
        {
            if (Settings.CheckForUpdates) _ = CheckForUpdatesAsync(TimeSpan.FromSeconds(8));
            // Left running for days: a look every 6 hours.
            _updateCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(6) };
            _updateCheckTimer.Tick += (_, _) => { if (Settings.CheckForUpdates && UpdateReady is null) _ = CheckForUpdatesAsync(TimeSpan.Zero); };
            _updateCheckTimer.Start();
        }
        return true;
    }

    private DispatcherTimer? _focusTimer;
    private DbdCallouts.Detection.GameProcess.RunningGame? _game;
    private DateTime _lastGameLookup = DateTime.MinValue;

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

    public async Task CheckForUpdatesAsync(TimeSpan delay)
    {
        await Task.Delay(delay);
        _updates ??= new UpdateChecker();
        var release = await _updates.CheckAsync();
        if (release is null) return;

        if (Settings.AutoUpdate && AutoUpdater.CanInstall)
        {
            if (_preparingUpdate || UpdateReady == release.Version) return;
            _autoUpdating = true;
            _preparingUpdate = true;
            try
            {
                if (await AutoUpdater.PrepareAsync(release))
                {
                    UpdateReady = release.Version;
                    _homeWindow?.Refresh();
                    WatchForInstall();
                    return;
                }
            }
            catch (Exception ex) { Log.Error("Téléchargement de la mise à jour impossible", ex); }
            finally { _preparingUpdate = false; }
            // Not possible this time: the notice to download it by hand, as before.
            _autoUpdating = false;
            _homeWindow?.Refresh();
        }

        var version = release.Version.ToString(3);
        Notify(Note.Update, Loc.T($"DBDMap {version} is available", $"DBDMap {version} est disponible"),
               Loc.T("Open DBDMap to download it.", "Ouvre DBDMap pour la télécharger."), 6);
        _tray?.ShowBalloon(
            Loc.T($"DBDMap {version} is available", $"DBDMap {version} est disponible"),
            Loc.T("Click here to open the download page.", "Clique ici pour ouvrir la page de téléchargement."),
            () => OpenUrl(release.Url));
    }

    // The update goes in once nobody needs DBDMap: game closed, no map on screen, window hidden.
    private void WatchForInstall()
    {
        if (_installTimer is null)
        {
            _installTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _installTimer.Tick += (_, _) => { if (CanInstallNow()) InstallUpdateNow(); };
        }
        _installTimer.Start();
        if (CanInstallNow()) InstallUpdateNow();
    }

    private bool CanInstallNow() =>
        UpdateReady is not null && !_uninstalling && _homeWindow is not { IsVisible: true }
        && !_overlay.IsShown && !_overlay.IsEditMode && DbdCallouts.Detection.GameProcess.Find() is null;

    /// <summary>Restarts DBDMap now on the downloaded version (it is put in place as it starts).</summary>
    public void InstallUpdateNow()
    {
        if (UpdateReady is null || _uninstalling) return;
        _installTimer?.Stop();
        Log.Info($"Installation de la mise à jour {UpdateReady.ToString(3)}.");
        Restart(_homeWindow is { IsVisible: true } ? "" : "--startup");
    }

    /// <summary>Just after an update: says so, in place of "DBDMap is ready".</summary>
    public void ShowUpdated(string? from)
    {
        var version = UpdateChecker.CurrentVersion.ToString(3);
        Log.Info($"Démarré après la mise à jour {from} -> {version}.");
        Notify(Note.Done, Loc.T("DBDMap updated", "DBDMap mis à jour"), Loc.T($"Version {version}", $"Version {version}"), 4);
    }

    public static void OpenUrl(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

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
            Notify(Note.Error, Loc.T("The map list has an error", "La liste des maps a une erreur"),
                   "maps.json : " + ex.Message.Split('\n')[0], 8);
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

    public void PrewarmImages()
    {
        var paths = Catalog.Maps.Select(m => Packs.Resolve(m.Id, Settings.PreferredPack).FirstOrDefault()?.Path)
            .OfType<string>();
        _images.Prewarm(paths, Settings.Overlay.RemoveImageBackground);
    }

    private void OnDetection(DetectionEvent e)
    {
        switch (e.Kind)
        {
            case DetectionEventKind.MapDetected when e.Map is not null:
                // Counted even with the map turned off: the match was played all the same.
                if (Stats.RecordDetected(e.Map.Id, DateTime.Now)) SaveStats();
                if (!MapOn)
                {
                    RememberMap(e.Map);
                    _currentMap = e.Map;
                    _currentIsAuto = true;
                    _mapImages = Packs.Resolve(e.Map.Id, Settings.PreferredPack);
                    _variantIndex = 0;
                    Log.Info("Map coupée : map détectée mais non affichée.");
                    if (Settings.DebugMode)
                        Notify(Note.MapOff, Loc.T($"Map off: {e.Map.DisplayName(Settings.MapNameLanguage)} not shown", $"Map désactivée : {e.Map.DisplayName(Settings.MapNameLanguage)} non affichée"),
                               Loc.T($"{HotkeyText(Settings.Hotkeys.ToggleOverlay)} to turn it on.", $"{HotkeyText(Settings.Hotkeys.ToggleOverlay)} pour la réactiver."));
                    return;
                }
                ShowMap(e.Map, auto: true, $"détection auto ({e.Score:0.00})");
                if (Settings.DebugMode) Notify(Note.Done, Loc.T($"Detected: {e.Map.DisplayName(Settings.MapNameLanguage)}", $"Détectée : {e.Map.DisplayName(Settings.MapNameLanguage)}"),
                                               Loc.T($"Score {e.Score:0.00} (debug mode)", $"Score {e.Score:0.00} (mode debug)"));
                break;

            case DetectionEventKind.UnknownMap:
                Log.Info("Map inconnue lue à l'écran : " + e.Detail);
                var update = _updates?.Available is { } available
                    ? Loc.T($" Update {available.Version} is out.", $" Mise à jour {available.Version} dispo.")
                    : "";
                Notify(Note.Warning, Loc.T($"{e.Detail} isn't in DBDMap yet", $"{e.Detail} n'est pas encore dans DBDMap"),
                       Loc.T($"{HotkeyText(Settings.Hotkeys.Search)} to search it.{update}", $"{HotkeyText(Settings.Hotkeys.Search)} pour la chercher.{update}"), 6);
                break;

            case DetectionEventKind.MatchEnded:
            case DetectionEventKind.GameClosed:
                Stats.EndMatch();
                if (_currentIsAuto && !_overlay.IsEditMode)
                {
                    if (_overlay.IsShown)
                    {
                        _overlay.FadeOut();
                        Log.Info("Overlay caché : " + e.Detail);
                    }
                    _currentMap = null;
                }
                break;
        }
    }

    /// <summary>A map chosen in the search, counted apart from the matches.</summary>
    public void RecordSearch(MapEntry map)
    {
        Stats.RecordSearched(map.Id);
        SaveStats();
    }

    public void ResetStats()
    {
        Stats.Reset(DateTime.Now);
        SaveStats();
        Log.Info("Statistiques remises à zéro.");
    }

    private void SaveStats()
    {
        StatsChanged?.Invoke();
        if (_statsReadOnly || _uninstalling) return;
        try { _statsStore.Save(Stats); }
        catch (Exception ex) { Log.Error("Statistiques non enregistrées", ex); }
    }

    public void Redetect()
    {
        if (_detection is null || !Settings.Detection.Enabled)
        {
            Notify(Note.Warning, Loc.T("Automatic detection is off", "La détection automatique est désactivée"),
                   Loc.T($"{HotkeyText(Settings.Hotkeys.Search)} to search the map.", $"{HotkeyText(Settings.Hotkeys.Search)} pour chercher la map."));
            return;
        }
        _detection.Redetect();
        Stats.ExpectRedetection();
        if (_currentIsAuto && _overlay.IsShown) _overlay.FadeOut();
        Notify(Note.Info, Loc.T("Detecting again", "Détection relancée"));
    }

    public void SetDetectionEnabled(bool enabled)
    {
        Settings.Detection.Enabled = enabled;
        SettingsChanged();
        Notify(enabled ? Note.Done : Note.Info,
               enabled ? Loc.T("Automatic detection on", "Détection automatique activée") : Loc.T("Automatic detection off", "Détection automatique désactivée"),
               enabled ? null : Loc.T($"{HotkeyText(Settings.Hotkeys.Search)} to search a map.", $"{HotkeyText(Settings.Hotkeys.Search)} pour chercher une map."));
    }

    public void SetDebugMode(bool enabled)
    {
        Settings.DebugMode = enabled;
        _detection?.DebugModeChanged();
        SettingsChanged();
        Notify(Note.Info, enabled ? Loc.T("Debug mode on", "Mode debug activé") : Loc.T("Debug mode off", "Mode debug désactivé"),
               enabled ? Loc.T("Captures saved in the logs.", "Captures enregistrées dans les logs.") : null);
    }

    public void ShowMap(MapEntry map, bool auto, string source)
    {
        var sameMap = map == _currentMap;
        if (!auto) MapOn = true;
        RememberMap(map);
        _currentMap = map;
        _currentIsAuto = auto;
        _mapImages = Packs.Resolve(map.Id, Settings.PreferredPack);
        _variantIndex = 0;
        if (Settings.LastVariants.TryGetValue(map.Id, out var lastVariant))
        {
            var index = _mapImages.ToList().FindIndex(i => i.Variant == lastVariant);
            if (index >= 0) _variantIndex = index;
        }

        var reveal = Settings.Overlay.AnimateReveal && !_overlay.IsShown;
        _ = UpdateOverlayImageAsync(fadeIn: true, reveal);
        Log.Info($"Map affichée : {map.En} ({source}), {_mapImages.Count} image(s)");

        if (!sameMap && _mapImages.Count > 1)
            Notify(Note.Floors, Loc.T($"{map.DisplayName(Settings.MapNameLanguage)}: {CurrentVariantLabel()}", $"{map.DisplayName(Settings.MapNameLanguage)} : {CurrentVariantLabel()}"),
                   Loc.T($"{HotkeyText(Settings.Hotkeys.NextVariant)}: next floor", $"{HotkeyText(Settings.Hotkeys.NextVariant)} : étage suivant"), 3);

        if (NativeMethods.IsExclusiveFullscreenRunning())
            Notify(Note.Warning, Loc.T("The map can't show over the game", "La map ne peut pas s'afficher sur le jeu"),
                   Loc.T("Set the game to Borderless windowed.", "Mets le jeu en Fenêtré sans bordure."), 5);
    }

    public void RefreshCurrentMap()
    {
        if (_currentMap is null) return;
        var variant = _mapImages.ElementAtOrDefault(_variantIndex)?.Variant;
        _mapImages = Packs.Resolve(_currentMap.Id, Settings.PreferredPack);
        _variantIndex = Math.Max(0, _mapImages.ToList().FindIndex(i => i.Variant == variant));
        _ = UpdateOverlayImageAsync(fadeIn: false);
    }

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

    /// <summary>True while a map is drawn on the screen.</summary>
    public bool MapShown => _overlay.IsShown;

    /// <summary>Takes the map off the screen (after a search, a test) without turning it off for the matches.</summary>
    public void HideMap()
    {
        if (!_overlay.IsShown) return;
        _overlay.FadeOut();
        Log.Info("Map enlevée de l'écran.");
        _homeWindow?.Refresh();
    }

    public void SetMapOn(bool on)
    {
        if (on == MapOn) return;
        if (on) ToggleOverlay();
        else TurnMapOff();
    }

    private void TurnMapOff()
    {
        var key = HotkeyText(Settings.Hotkeys.ToggleOverlay);
        MapOn = false;
        if (_overlay.IsShown) _overlay.FadeOut();
        Log.Info("Map désactivée.");
        Notify(Note.MapOff, Loc.T("Map off", "Map désactivée"),
               Loc.T($"{key} to turn it back on.", $"{key} pour la réactiver."), 2.5);
        _homeWindow?.Refresh();
    }

    public void ToggleOverlay()
    {
        if (MapOn && (_overlay.IsShown || _currentMap is null))
        {
            TurnMapOff();
            return;
        }

        MapOn = true;
        Log.Info("Map activée.");
        _homeWindow?.Refresh();
        if (_currentMap is not null)
        {
            _ = UpdateOverlayImageAsync(fadeIn: true);
            Notify(Note.MapOn, Loc.T("Map on", "Map activée"), _currentMap.DisplayName(Settings.MapNameLanguage), 2.5);
        }
        else
        {
            Notify(Note.MapOn, Loc.T("Map on", "Map activée"),
                   Loc.T("Shows up in your next match.", "Elle s'affichera à la prochaine partie."), 2.5);
        }
    }

    public void NextVariant()
    {
        if (_currentMap is null)
        {
            Notify(Note.Info, Loc.T("No map on screen", "Aucune map à l'écran"),
                   Loc.T($"{HotkeyText(Settings.Hotkeys.Search)} to search one.", $"{HotkeyText(Settings.Hotkeys.Search)} pour en chercher une."), 2.5);
            return;
        }
        if (_mapImages.Count <= 1)
        {
            var name = _currentMap.DisplayName(Settings.MapNameLanguage);
            Notify(Note.Floors, Loc.T($"{name} has a single floor", $"{name} n'a qu'un seul étage"), null, 2.5);
            return;
        }

        _variantIndex = (_variantIndex + 1) % _mapImages.Count;
        Settings.LastVariants[_currentMap.Id] = _mapImages[_variantIndex].Variant;
        SettingsChanged();
        _ = UpdateOverlayImageAsync(fadeIn: true);
        Notify(Note.Floors, CurrentVariantLabel(), null, 1.5);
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
            Notify(Note.Edit, Loc.T("Edit mode", "Mode édition"),
                   Loc.T($"Drag, resize from the corner, wheel for opacity. {HotkeyText(Settings.Hotkeys.EditMode)} when done.",
                         $"Glisse, coin pour la taille, molette pour l'opacité. {HotkeyText(Settings.Hotkeys.EditMode)} pour finir."), 5);
        }
        else
        {
            _overlay.SetEditMode(false);
            if (_currentMap is null) _overlay.FadeOut();
            Notify(Note.Done, Loc.T("Position saved", "Position enregistrée"));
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
        Notify(Note.Done, Loc.T("Position and size reset", "Position et taille réinitialisées"));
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

    // The search is in the DBDMap window: the shortcut brings it up with the cursor in the field,
    // and the same shortcut again closes the search.
    public void OpenSearch()
    {
        if (_homeWindow is { IsActive: true, IsSearching: true })
        {
            _homeWindow.EndSearch();
            return;
        }
        EnsureHome().PrepareShortcutSearch();
        OpenHome();
        _homeWindow!.FocusSearch();
    }

    /// <summary>The last maps shown, most recent first, for the search before anything is typed.</summary>
    public IEnumerable<MapEntry> RecentMaps() =>
        Settings.RecentMaps.Select(id => Catalog.FindMap(id)).OfType<MapEntry>();

    private void RememberMap(MapEntry map)
    {
        var recent = Settings.RecentMaps;
        if (recent.Count > 0 && recent[0] == map.Id) return;
        recent.Remove(map.Id);
        recent.Insert(0, map.Id);
        if (recent.Count > 8) recent.RemoveRange(8, recent.Count - 8);
        SettingsChanged();
    }

    private HomeWindow? _homeWindow;
    private bool _toldAboutTray;

    private HomeWindow EnsureHome()
    {
        if (_homeWindow is null)
        {
            _homeWindow = new HomeWindow(this);
            _homeWindow.ClosedToTray += () =>
            {
                if (_toldAboutTray) return;
                _toldAboutTray = true;
                Notify(Note.Info, Loc.T("DBDMap is still running", "DBDMap reste lancé"),
                       Loc.T("Its icon is near the clock.", "Son icône est près de l'horloge."), 3.5);
            };
        }
        return _homeWindow;
    }

    public void OpenHome()
    {
        EnsureHome();
        _homeWindow!.Show();
        if (_homeWindow.WindowState == WindowState.Minimized) _homeWindow.WindowState = WindowState.Normal;
        _homeWindow.Activate();
        _homeWindow.Topmost = true;
        _homeWindow.Topmost = false;
    }

    /// <summary>
    /// First launch: the DBDMap window opens on the welcome page. Then the guide; if the interface language
    /// was changed, DBDMap restarts in it first (menus and tray included).
    /// </summary>
    public void OpenWelcome()
    {
        OpenHome();
        _homeWindow!.OpenWelcome(languageChanged =>
        {
            Loc.Language = Settings.UiLanguage ?? Loc.English;
            StartupRegistration.Set(Settings.StartWithWindows);
            Log.Info($"Premier lancement : interface {Settings.UiLanguage}, jeu {Settings.MapNameLanguage}, détection {(Settings.Detection.Enabled ? "oui" : "non")}.");
            if (languageChanged)
            {
                Restart("--guide");
                return;
            }
            SaveNow();
            GameLanguageChanged();
            _homeWindow!.OpenGuide();
        }, Quit);
    }

    // Settings and the guide are pages of the DBDMap window.
    public void OpenGuide()
    {
        OpenHome();
        _homeWindow!.OpenGuide();
    }

    public void OpenSettings()
    {
        OpenHome();
        _homeWindow!.OpenSettings();
    }

    public void OpenLogsFolder()
    {
        var folder = _detection?.DebugFolder ?? Path.Combine(SettingsStore.DefaultDirectory, "logs");
        Directory.CreateDirectory(folder);
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    /// <summary>A notification: what happened in the title, what to do in the detail. Stays long enough to be read.</summary>
    public void Notify(Note kind, string title, string? detail = null, double seconds = 0)
    {
        if (seconds <= 0) seconds = Math.Clamp(1.8 + (title.Length + (detail?.Length ?? 0)) / 28.0, 2.2, 8);
        _toast?.ShowMessage(kind, title, detail, seconds);
    }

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
        });
        return HotkeyErrors;
    }

    private static string HotkeyText(string gesture) =>
        string.IsNullOrWhiteSpace(gesture) ? Loc.T("the tray icon menu", "le menu de l'icône") : gesture;

    public void SettingsChanged()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private bool _uninstalling;

    /// <summary>
    /// The uninstall runs in this window: detection, shortcuts and the map stop, and nothing is saved anymore
    /// (the settings may be deleted).
    /// </summary>
    public void PrepareUninstall()
    {
        _uninstalling = true;
        _saveTimer.Stop();
        _installTimer?.Stop();
        _updateCheckTimer?.Stop();
        _detection?.Dispose();
        _detection = null;
        Hotkeys.Suspend();
        if (_overlay.IsShown) _overlay.FadeOut();
        Log.Info("Désinstallation depuis la fenêtre DBDMap.");
    }

    private void SaveNow()
    {
        if (_uninstalling) return;
        try { _store.Save(Settings); }
        catch (Exception ex) { Log.Error("Sauvegarde des réglages impossible", ex); }
    }

    public bool IsQuitting { get; private set; }

    public void Quit()
    {
        IsQuitting = true;
        Application.Current.Shutdown();
    }

    /// <summary>Opens the uninstall page in the DBDMap window.</summary>
    public void Uninstall()
    {
        OpenHome();
        _homeWindow!.OpenUninstall();
    }

    public void Restart(string extraArguments = "")
    {
        _saveTimer.Stop();
        SaveNow();
        if (Environment.ProcessPath is { } exe)
            Process.Start(new ProcessStartInfo(exe, ("--restart " + extraArguments).Trim()) { UseShellExecute = false });
        Quit();
    }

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

    public async Task RenderSnapshotsAsync(string folder)
    {
        Directory.CreateDirectory(folder);
        var savedAnimate = Settings.Overlay.AnimateReveal;
        Settings.Overlay.AnimateReveal = false;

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



        var home = new HomeWindow(this) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = 0 };
        home.Show();
        await Task.Delay(600);
        Snapshot((FrameworkElement)home.Content, Path.Combine(folder, "accueil.png"));

        _renderStatus = "en attente du jeu";
        home.Refresh();
        await Task.Delay(500);
        Snapshot((FrameworkElement)home.Content, Path.Combine(folder, "accueil-attente.png"));

        _renderStatus = "en partie : " + Catalog.FindMap("coal-tower")!.DisplayName(Settings.MapNameLanguage);
        home.Refresh();
        await Task.Delay(500);
        Snapshot((FrameworkElement)home.Content, Path.Combine(folder, "accueil-partie.png"));

        MapOn = false;
        home.Refresh();
        await Task.Delay(500);
        Snapshot((FrameworkElement)home.Content, Path.Combine(folder, "accueil-coupee.png"));
        MapOn = true;
        _renderStatus = null;
        home.Refresh();

        foreach (var (text, file) in new[] { ("co", "recherche.png"), ("", "recherche-vide.png"), ("xqzw", "recherche-aucun.png") })
        {
            home.RenderSearch(text);
            await Task.Delay(500);
            Snapshot((FrameworkElement)home.Content, Path.Combine(folder, file));
        }
        home.EndSearch();
        Snapshot(home.RenderThemePicker(), Path.Combine(folder, "theme.png"));

        home.OpenGuide();
        await Task.Delay(500);
        Snapshot((FrameworkElement)home.Content, Path.Combine(folder, "guide.png"));

        var settingsPage = home.OpenSettings();
        foreach (var panel in SettingsPage.SectionNames)
        {
            settingsPage.ShowSection(panel);
            await Task.Delay(700);
            Snapshot((FrameworkElement)home.Content, Path.Combine(folder, $"reglages-{panel[5..].ToLowerInvariant()}.png"));
        }
        settingsPage.ShowWhole();
        foreach (var panel in SettingsPage.SectionNames)
        {
            settingsPage.ShowSection(panel);
            await Task.Delay(300);
            Snapshot((FrameworkElement)home.Content, Path.Combine(folder, $"reglages-{panel[5..].ToLowerInvariant()}-complet.png"));
        }
        home.ShowHome();

        var language = Loc.Language;
        home.OpenWelcome(_ => { }, () => { });
        await Task.Delay(500);
        Snapshot((FrameworkElement)home.Content, Path.Combine(folder, "bienvenue.png"));
        home.DropPage();
        Loc.Language = language;

        home.OpenUninstall();
        await Task.Delay(500);
        Snapshot((FrameworkElement)home.Content, Path.Combine(folder, "desinstaller-fenetre.png"));
        home.DropPage();

        // Stats: made-up numbers, never saved over the real ones.
        _statsReadOnly = true;
        var realStats = Stats;
        Stats = new MapStats();
        home.OpenStats();
        await Task.Delay(400);
        Snapshot((FrameworkElement)home.Content, Path.Combine(folder, "statistiques-vide.png"));
        home.DropPage();
        var day = DateTime.Today.AddDays(-40);
        Stats.Since = day;
        foreach (var (id, played) in new[] { ("coal-tower", 14), ("midwich", 11), ("greenville-square", 9), ("ironworks-of-misery", 6), ("groaning-storehouse", 4), ("fractured-cowshed", 3), ("the-game", 1) })
            for (var i = 0; i < played; i++) { Stats.RecordDetected(id, day.AddHours(i * 5 + played)); Stats.EndMatch(); }
        for (var i = 0; i < 5; i++) Stats.RecordSearched("midwich");
        home.OpenStats();
        await Task.Delay(400);
        Snapshot((FrameworkElement)home.Content, Path.Combine(folder, "statistiques.png"));
        home.DropPage();
        Stats = realStats;
        _renderStatus = null;
        home.Hide();

        var uninstall = new UninstallWindow(preview: true) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = 0 };
        uninstall.Show();
        await Task.Delay(400);
        Snapshot((FrameworkElement)uninstall.Content, Path.Combine(folder, "desinstaller.png"));
        await uninstall.RunAsync();
        await Task.Delay(300);
        Snapshot((FrameworkElement)uninstall.Content, Path.Combine(folder, "desinstaller-fin.png"));
        uninstall.Close();

        _toast.ShowMessage(Note.Edit, Loc.T("Edit mode", "Mode édition"),
            Loc.T("Drag, resize from the corner, wheel for opacity. Alt+E when done.",
                  "Glisse, coin pour la taille, molette pour l'opacité. Alt+E pour finir."), 5);
        _toast.Left = -8000;
        await Task.Delay(400);
        Snapshot((FrameworkElement)_toast.Content, Path.Combine(folder, "message.png"));
        _toast.ShowMessage(Note.Done, Loc.T($"{AppInfo.Name} is ready", $"{AppInfo.Name} est prêt"),
            Loc.T("The map shows up by itself in matches.", "La map s'affiche toute seule en partie."), 5);
        await Task.Delay(400);
        Snapshot((FrameworkElement)_toast.Content, Path.Combine(folder, "message-pret.png"));
        _toast.ShowMessage(Note.Warning, Loc.T("Midwich isn't in DBDMap yet", "Midwich n'est pas encore dans DBDMap"),
            Loc.T("Alt+S to search it.", "Alt+S pour la chercher."), 5);
        await Task.Delay(400);
        Snapshot((FrameworkElement)_toast.Content, Path.Combine(folder, "message-alerte.png"));
        await (_tray?.SnapshotMenuAsync(Path.Combine(folder, "menu.png")) ?? Task.CompletedTask);
        Settings.Overlay.AnimateReveal = savedAnimate;
    }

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

        var visual = new System.Windows.Media.DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            // Glass shows what is behind the window: a dark blue-grey stands in for it.
            var backdrop = ThemeService.IsGlass ? System.Windows.Media.Color.FromRgb(36, 40, 52) : System.Windows.Media.Color.FromRgb(46, 64, 58);
            dc.DrawRectangle(new System.Windows.Media.SolidColorBrush(backdrop), null, new Rect(0, 0, width, height));
            // Exactly the element's own area, not stretched to whatever it draws outside (shadows, glows).
            dc.DrawRectangle(new System.Windows.Media.VisualBrush(element)
            {
                Stretch = System.Windows.Media.Stretch.None,
                ViewboxUnits = System.Windows.Media.BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, width, height),
                AlignmentX = System.Windows.Media.AlignmentX.Left,
                AlignmentY = System.Windows.Media.AlignmentY.Top,
            }, null, new Rect(0, 0, width, height));
        }
        bitmap.Render(visual);

        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }
}
