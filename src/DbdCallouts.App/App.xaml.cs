using System.IO;
using System.Windows;
using DbdCallouts.App.Services;
using DbdCallouts.App.Windows;
using DbdCallouts.Core;
using DbdCallouts.Core.Settings;

namespace DbdCallouts.App;

public partial class App : Application
{
    private const string MutexName = @"Local\DBDMap.SingleInstance";

    private Mutex? _singleInstance;
    private AppController? _controller;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Désinstaller (liste des applications de Windows) : passe avant le verrou d'instance unique,
        // l'appli peut être lancée en même temps (elle sera fermée par la désinstallation).
        if (e.Args.Contains("--uninstall"))
        {
            Uninstall();
            return;
        }

        AppInfo.MigrateLegacyData();
        _singleInstance = new Mutex(initiallyOwned: true, MutexName, out var isFirst);
        // Redémarrage (changement de langue) : l'ancienne instance est en train de se fermer, on l'attend un peu.
        if (!isFirst && e.Args.Contains("--restart"))
        {
            try { isFirst = _singleInstance.WaitOne(TimeSpan.FromSeconds(8)); }
            catch (AbandonedMutexException) { isFirst = true; }
        }

        // Outils de dev (captures, démo, auto-test) : ils peuvent tourner à côté de l'appli déjà lancée.
        if (e.Args.Any(a => a is "--render-ui" or "--demo-reveal" or "--selftest")) isFirst = true;

        Log.Init(Path.Combine(SettingsStore.DefaultDirectory, "logs"));
        _controller = new AppController();
        Loc.Language = _controller.Settings.UiLanguage ?? Loc.English;
        var langIndex = Array.IndexOf(e.Args, "--lang"); // outil de dev : forcer la langue sans toucher aux réglages
        if (langIndex >= 0 && langIndex + 1 < e.Args.Length) Loc.Language = e.Args[langIndex + 1];

        if (!isFirst)
        {
            MessageBox.Show(Loc.T($"{AppInfo.Name} is already running (icon in the notification area, near the clock).",
                                  $"{AppInfo.Name} est déjà lancé (icône dans la zone de notification, près de l'horloge)."),
                AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            _controller = null;
            Shutdown();
            return;
        }

        Log.Info($"===== {AppInfo.Name} {typeof(App).Assembly.GetName().Version} =====");
        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error("Erreur non gérée", args.Exception);
            args.Handled = true; // on ne plante pas en pleine partie
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log.Error("Erreur fatale", args.ExceptionObject as Exception);

        // Outil de dev : --selftest <capture> lance la détection complète (OCR compris) sur une image, écrit le résultat
        // dans le log et quitte. Sert à vérifier l'exe publié sans lancer le jeu.
        var selftestIndex = Array.IndexOf(e.Args, "--selftest");
        if (selftestIndex >= 0 && selftestIndex + 1 < e.Args.Length)
        {
            _ = SelfTestAndQuit(e.Args[selftestIndex + 1]);
            return;
        }

        var renderIndex = Array.IndexOf(e.Args, "--render-ui");
        var demoIndex = Array.IndexOf(e.Args, "--demo-reveal"); // outil de dev : joue l'animation d'apparition
        var welcome = e.Args.Contains("--welcome");            // outil de dev : réaffiche l'écran de bienvenue

        // Premier lancement : choix de la langue de l'appli et de celle du jeu, puis le petit guide.
        var showGuide = e.Args.Contains("--guide"); // outil de dev : réaffiche le guide
        if ((_controller.Settings.UiLanguage is null || welcome) && renderIndex < 0 && demoIndex < 0)
        {
            var window = new WelcomeWindow(_controller.Settings);
            if (window.ShowDialog() != true)
            {
                Shutdown();
                return;
            }
            Loc.Language = _controller.Settings.UiLanguage ?? Loc.English;
            _controller.SettingsChanged();
            showGuide = true;
        }
        if (langIndex >= 0 && langIndex + 1 < e.Args.Length) Loc.Language = e.Args[langIndex + 1];

        StartupRegistration.Refresh(_controller.Settings.StartWithWindows);
        if (renderIndex < 0 && demoIndex < 0)
        {
            StartMenuShortcut.Refresh(_controller.Settings.StartMenuShortcut);
            // Nouvelle installation (ou réinstallation) avec des réglages gardés : pas d'accueil, mais le guide.
            if (UninstallRegistration.Refresh()) showGuide = true;
            ListenForQuit();
        }
        if (!_controller.Start(startDetection: renderIndex < 0 && demoIndex < 0))
        {
            Shutdown();
            return;
        }
        if (showGuide) _controller.OpenGuide();
        if (renderIndex >= 0 && renderIndex + 1 < e.Args.Length)
            _ = RenderAndQuit(e.Args[renderIndex + 1]);
        if (demoIndex >= 0 && demoIndex + 1 < e.Args.Length)
            _ = DemoAndQuit(e.Args[demoIndex + 1]);
    }

    /// <summary>La désinstallation demande à DBDMap lancé de se fermer proprement (icône retirée, réglages enregistrés).</summary>
    private void ListenForQuit()
    {
        var quit = new EventWaitHandle(false, EventResetMode.AutoReset, Uninstaller.QuitEventName);
        new Thread(() =>
        {
            quit.WaitOne();
            Log.Info("Fermeture demandée par la désinstallation.");
            Dispatcher.BeginInvoke(() => Shutdown());
        }) { IsBackground = true, Name = "QuitListener" }.Start();
    }

    private void Uninstall()
    {
        Log.Init(Path.Combine(SettingsStore.DefaultDirectory, "logs"));
        try
        {
            var language = new SettingsStore(Path.Combine(SettingsStore.DefaultDirectory, "settings.json")).Load().UiLanguage;
            Loc.Language = language ?? (System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr" ? "fr" : Loc.English);
        }
        catch
        {
            Loc.Language = Loc.English;
        }
        Log.Info("Désinstallation demandée.");
        new UninstallWindow().ShowDialog();
        Shutdown();
    }

    private async Task SelfTestAndQuit(string imagePath)
    {
        try
        {
            var folder = MapsFolder.Locate(_controller!.Settings.MapsFolder, AppContext.BaseDirectory)
                         ?? throw new InvalidOperationException("maps introuvable");
            var catalog = Core.Catalog.MapCatalog.Load(Path.Combine(folder, MapsFolder.CatalogFileName));
            var matcher = new Core.Matching.MapMatcher(catalog);
            var ocr = Detection.OcrService.Create("en");
            var analyzer = new Detection.FrameAnalyzer(ocr, () => matcher, Core.Detection.Zones.Defaults);
            var image = await Detection.ImageFiles.LoadAsync(imagePath);
            var analysis = await analyzer.AnalyzeAsync(new Detection.ImageFrameSource(image), true, true, true, true);
            var o = analysis.Observation;
            Log.Info($"SELFTEST OK : OCR {ocr.LanguageTag}, écran={o.Screen}, intro={o.Intro?.Map?.En} ({o.Intro?.Score:0.00}), tueur={o.KillerCue}, {analysis.Duration.TotalMilliseconds:0} ms");
            StartMenuShortcut.Refresh(true);
            Log.Info($"SELFTEST raccourci : {StartMenuShortcut.ShortcutPath} existe={File.Exists(StartMenuShortcut.ShortcutPath)}");
        }
        catch (Exception ex)
        {
            Log.Error("SELFTEST ÉCHEC", ex);
        }
        Shutdown();
    }

    private async Task DemoAndQuit(string mapId)
    {
        try { await _controller!.DemoRevealAsync(mapId); }
        catch (Exception ex) { Log.Error("Démo impossible", ex); }
        Shutdown();
    }

    private async Task RenderAndQuit(string folder)
    {
        try { await _controller!.RenderSnapshotsAsync(folder); }
        catch (Exception ex) { Log.Error("Capture d'interface impossible", ex); }
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _controller?.Dispose();
        try { _singleInstance?.ReleaseMutex(); } catch { /* pas propriétaire */ }
        _singleInstance?.Dispose();
        Log.Info("Arrêt.");
        base.OnExit(e);
    }
}
