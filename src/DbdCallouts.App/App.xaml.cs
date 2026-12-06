using System.IO;
using System.Windows;
using DbdCallouts.App.Services;
using DbdCallouts.App.Windows;
using DbdCallouts.Core;
using DbdCallouts.Core.Settings;

namespace DbdCallouts.App;

public partial class App : Application
{
    // DBDMAP_INSTANCE (tests only) runs a second copy next to the usual one, without sending it anything.
    private static readonly string Instance =
        Environment.GetEnvironmentVariable("DBDMAP_INSTANCE") is { Length: > 0 } name ? "." + name : "";
    private static readonly string MutexName = @"Local\DBDMap.SingleInstance" + Instance;
    private static readonly string ShowEventName = @"Local\DBDMap.ShowWindow" + Instance;
    private static readonly string UninstallEventName = @"Local\DBDMap.ShowUninstall" + Instance;

    private Mutex? _singleInstance;
    private AppController? _controller;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Contains("--uninstall"))
        {
            Uninstall();
            return;
        }

        AppInfo.MigrateLegacyData();
        _singleInstance = new Mutex(initiallyOwned: true, MutexName, out var isFirst);
        if (!isFirst && e.Args.Contains("--restart"))
        {
            try { isFirst = _singleInstance.WaitOne(TimeSpan.FromSeconds(8)); }
            catch (AbandonedMutexException) { isFirst = true; }
        }

        if (e.Args.Any(a => a is "--render-ui" or "--demo-reveal" or "--selftest")) isFirst = true;

        Log.Init(Path.Combine(SettingsStore.DefaultDirectory, "logs"));
        // A new version downloaded earlier goes in place now, before anything is loaded, and starts instead of this one.
        if (isFirst && !e.Args.Any(a => a is "--render-ui" or "--demo-reveal" or "--selftest") && AutoUpdater.TryApplyAtStartup(e.Args))
        {
            Shutdown();
            return;
        }
        _controller = new AppController();
        // First launch: the window opens in the language of Windows, the welcome page lets the player change it.
        Loc.Language = _controller.Settings.UiLanguage
                       ?? (System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr" ? Loc.French : Loc.English);
        var langIndex = Array.IndexOf(e.Args, "--lang");
        if (langIndex >= 0 && langIndex + 1 < e.Args.Length) Loc.Language = e.Args[langIndex + 1];

        // Colours before any window opens. "--theme light:violet" tries a theme for the screenshots, without saving it.
        var themeIndex = Array.IndexOf(e.Args, "--theme");
        var theme = themeIndex >= 0 && themeIndex + 1 < e.Args.Length ? e.Args[themeIndex + 1].Split(':') : null;
        Services.ThemeService.ReservedUnlocked = theme?[0] == "glass-gradient" || Services.ThemeUnlock.IsValid(_controller.Settings.ThemeCode);
        Services.ThemeService.Apply(theme?[0] ?? _controller.Settings.ThemeBackground,
                                    theme?.ElementAtOrDefault(1) ?? _controller.Settings.ThemeAccent);

        if (!isFirst && EventWaitHandle.TryOpenExisting(ShowEventName, out var showEvent))
        {
            showEvent.Set();
            showEvent.Dispose();
            _controller = null;
            Shutdown();
            return;
        }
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
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log.Error("Erreur fatale", args.ExceptionObject as Exception);

        var selftestIndex = Array.IndexOf(e.Args, "--selftest");
        if (selftestIndex >= 0 && selftestIndex + 1 < e.Args.Length)
        {
            _ = SelfTestAndQuit(e.Args[selftestIndex + 1]);
            return;
        }

        var renderIndex = Array.IndexOf(e.Args, "--render-ui");
        var demoIndex = Array.IndexOf(e.Args, "--demo-reveal");
        var welcome = e.Args.Contains("--welcome");

        var showGuide = e.Args.Contains("--guide");
        var firstRun = (_controller.Settings.UiLanguage is null || welcome) && renderIndex < 0 && demoIndex < 0;

        // A test copy (DBDMAP_INSTANCE) leaves the shortcut, Start with Windows and the app list to the real one.
        var registers = renderIndex < 0 && demoIndex < 0 && Instance.Length == 0;
        if (registers) StartupRegistration.Refresh(_controller.Settings.StartWithWindows);
        if (renderIndex < 0 && demoIndex < 0)
        {
            if (registers) StartMenuShortcut.Refresh(_controller.Settings.StartMenuShortcut);
            if (registers && UninstallRegistration.Refresh()) showGuide = true;
            ListenForQuit();
            ListenForShow();
            ListenForUninstall();
        }
        if (!_controller.Start(startDetection: renderIndex < 0 && demoIndex < 0))
        {
            Shutdown();
            return;
        }
        if (renderIndex < 0 && demoIndex < 0)
        {
            Task.Run(AutoUpdater.DeleteOldExe);
            var updatedIndex = Array.IndexOf(e.Args, "--updated");
            if (updatedIndex >= 0) _controller.ShowUpdated(updatedIndex + 1 < e.Args.Length ? e.Args[updatedIndex + 1] : null);
        }
        if (firstRun) _controller.OpenWelcome();
        else
        {
            if (renderIndex < 0 && demoIndex < 0 && !e.Args.Contains("--startup")) _controller.OpenHome();
            if (showGuide) _controller.OpenGuide();
        }
        if (renderIndex >= 0 && renderIndex + 1 < e.Args.Length)
            _ = RenderAndQuit(e.Args[renderIndex + 1]);
        if (demoIndex >= 0 && demoIndex + 1 < e.Args.Length)
            _ = DemoAndQuit(e.Args[demoIndex + 1]);
    }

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

    private void ListenForShow()
    {
        var show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        new Thread(() =>
        {
            while (true)
            {
                show.WaitOne();
                Dispatcher.BeginInvoke(() => _controller?.OpenHome());
            }
        }) { IsBackground = true, Name = "ShowListener" }.Start();
    }

    // "Uninstall" in the Windows app list while DBDMap is running: its own window shows the uninstall page.
    private void ListenForUninstall()
    {
        var request = new EventWaitHandle(false, EventResetMode.AutoReset, UninstallEventName);
        new Thread(() =>
        {
            while (true)
            {
                request.WaitOne();
                Dispatcher.BeginInvoke(() => _controller?.Uninstall());
            }
        }) { IsBackground = true, Name = "UninstallListener" }.Start();
    }

    private void Uninstall()
    {
        if (EventWaitHandle.TryOpenExisting(UninstallEventName, out var running))
        {
            using (running) running.Set();
            Shutdown();
            return;
        }
        Log.Init(Path.Combine(SettingsStore.DefaultDirectory, "logs"));
        var settings = new AppSettings();
        try { settings = new SettingsStore(Path.Combine(SettingsStore.DefaultDirectory, "settings.json")).Load(); }
        catch { }
        Loc.Language = settings.UiLanguage ?? (System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr" ? "fr" : Loc.English);
        Services.ThemeService.ReservedUnlocked = Services.ThemeUnlock.IsValid(settings.ThemeCode);
        Services.ThemeService.Apply(settings.ThemeBackground, settings.ThemeAccent);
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
        try { _singleInstance?.ReleaseMutex(); } catch {  }
        _singleInstance?.Dispose();
        Log.Info("Arrêt.");
        base.OnExit(e);
    }
}
