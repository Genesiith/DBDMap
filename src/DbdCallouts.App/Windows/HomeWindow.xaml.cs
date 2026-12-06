using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using DbdCallouts.App.Services;
using DbdCallouts.Core;
using DbdCallouts.Core.Settings;

namespace DbdCallouts.App.Windows;

public partial class HomeWindow : Window
{
    private readonly AppController _app;
    private readonly DispatcherTimer _timer;
    private string? _previewPath;
    private ImageSource? _preview;
    private bool _pulsing;

    public event Action? ClosedToTray;

    public HomeWindow(AppController app)
    {
        InitializeComponent();
        Native.ModernChrome.Apply(this);
        _app = app;

        VersionText.Text = typeof(HomeWindow).Assembly.GetName().Version?.ToString(3) ?? "";
        System.Windows.Automation.AutomationProperties.SetName(MapOnBox, ActionLabels.MapOnScreen);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Refresh();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) { Refresh(); _timer.Start(); }
            else { _timer.Stop(); SetPulse(false); ShowHome(); }
        };
        Activated += (_, _) => Refresh();
        Deactivated += (_, _) => OnDeactivatedDuringSearch();

        InitSnow();
        RestorePosition();
        LocationChanged += (_, _) => RememberPosition();
    }

    // The window opens where it was left, if that place is still on one of the screens.
    private void RestorePosition()
    {
        var s = _app.Settings;
        if (s.HomeLeft is not { } left || s.HomeTop is not { } top) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        var title = new Rect(left + 40, top + 8, 120, 24);
        var onScreen = System.Windows.Forms.Screen.AllScreens.Any(screen =>
        {
            var area = screen.WorkingArea;
            return new Rect(area.Left / dpi.DpiScaleX, area.Top / dpi.DpiScaleY, area.Width / dpi.DpiScaleX, area.Height / dpi.DpiScaleY)
                .IntersectsWith(title);
        });
        if (!onScreen) return;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = left;
        Top = top;
    }

    private void RememberPosition()
    {
        if (!IsVisible || WindowState != WindowState.Normal || Left < -5000) return;
        _app.Settings.HomeLeft = Math.Round(Left);
        _app.Settings.HomeTop = Math.Round(Top);
        _app.SettingsChanged();
    }

    public void Refresh()
    {
        var settings = _app.Settings;
        var h = settings.Hotkeys;

        var status = AppStatus.Of(_app);
        var color = (Color)ColorConverter.ConvertFromString(status.Color);
        StatusDot.Fill = new SolidColorBrush(color);
        StatusPulse.Fill = StatusDot.Fill;
        StatusBadge.Foreground = new SolidColorBrush(Lighten(color));
        StatusBadge.Text = status.Badge.ToUpperInvariant();
        StatusTitle.Text = status.MapName?.ToUpperInvariant() ?? status.Headline;
        Show(StatusDetail, status.DetailMatters ? status.Detail : "");
        SetPulse(status.Live && IsVisible);
        UpdateSteps(status);
        UpdateScreen(status);

        RedetectButton.Visibility = status.Live ? Visibility.Visible : Visibility.Collapsed;
        RedetectText.Text = string.IsNullOrWhiteSpace(h.Redetect)
            ? Loc.T("Wrong map? Detect again", "Pas la bonne map ? Relancer la détection")
            : Loc.T($"Wrong map? Detect again ({h.Redetect})", $"Pas la bonne map ? Relancer la détection ({h.Redetect})");

        var on = _app.MapOn;
        MapOnBox.IsChecked = on;
        MapOnText.Text = on ? Loc.T("Shows in matches", "Visible en partie") : Loc.T("Map hidden", "Map cachée");
        var key = string.IsNullOrWhiteSpace(h.ToggleOverlay) ? "" : $" ({h.ToggleOverlay})";
        MapOnBox.ToolTip = on
            ? Loc.T($"The map shows up by itself in your matches. Click to turn it off{key}.", $"La map s'affiche toute seule en partie. Clique pour la couper{key}.")
            : Loc.T($"The map won't show up by itself. Click to turn it back on{key}.", $"La map ne s'affiche plus toute seule. Clique pour la réactiver{key}.");
        ShowPreview();
        SetGlow(status.InMatch && on);
        HideMapButton.Visibility = _app.MapShown ? Visibility.Visible : Visibility.Collapsed;

        ShowKey(SearchKey, SearchKeyText, h.Search);
        if (_searching) SearchKey.Visibility = Visibility.Collapsed;

        var update = _app.AvailableUpdate;
        var ready = _app.UpdateReady;
        UpdateBanner.Visibility = update is null && ready is null ? Visibility.Collapsed : Visibility.Visible;
        if (ready is not null)
        {
            UpdateText.Text = Loc.T($"DBDMap {ready.ToString(3)} is ready. It installs by itself, never during a match.",
                                    $"DBDMap {ready.ToString(3)} est prête. Elle s'installe toute seule, jamais en partie.");
            UpdateButton.Content = Loc.T("Install now", "Installer");
        }
        else if (update is not null)
        {
            UpdateText.Text = Loc.T($"DBDMap {update.Version.ToString(3)} is out. Your settings are kept.",
                                    $"DBDMap {update.Version.ToString(3)} est sortie. Tes réglages sont gardés.");
            UpdateButton.Content = Loc.T("Download", "Télécharger");
        }
    }

    private bool _glowing;

    // The soft accent halo around the preview while a map is live in a match; it fades in and out.
    private void SetGlow(bool glow)
    {
        PreviewGlowShadow.Color = ThemeService.AccentHotColor;
        if (glow == _glowing) return;
        _glowing = glow;
        PreviewGlow.BeginAnimation(OpacityProperty, new DoubleAnimation(glow ? 1 : 0, TimeSpan.FromMilliseconds(glow ? 700 : 400))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        });
    }

    private static void Show(TextBlock block, string text)
    {
        block.Text = text;
        block.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static void ShowKey(FrameworkElement chip, TextBlock text, string gesture)
    {
        chip.Visibility = string.IsNullOrWhiteSpace(gesture) ? Visibility.Collapsed : Visibility.Visible;
        text.Text = gesture;
        chip.ToolTip = Shortcut(gesture);
    }

    private static string? Shortcut(string gesture) =>
        string.IsNullOrWhiteSpace(gesture) ? null : Loc.T($"Shortcut in game: {gesture}", $"Raccourci en jeu : {gesture}");

    // The status word is a bit lighter than its dot on a dark background, a bit darker on a white one, so it reads.
    private static Color Lighten(Color c) =>
        ThemeService.IsLight ? ThemeService.Mix(c, Colors.Black, 0.25) : ThemeService.Mix(c, Colors.White, 0.3);

    // A soft ring around the status dot while the game runs, so "DBDMap is watching" reads at a glance.
    private void SetPulse(bool on)
    {
        if (on == _pulsing) return;
        _pulsing = on;
        if (!on)
        {
            PulseScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            PulseScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            StatusPulse.BeginAnimation(OpacityProperty, null);
            StatusPulse.Opacity = 0;
            return;
        }
        var period = TimeSpan.FromSeconds(1.8);
        var spread = TimeSpan.FromSeconds(1.2);
        var fade = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, Duration = period };
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0.7, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(spread), new CubicEase()));
        fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(period)));
        var grow = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, Duration = period };
        grow.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        grow.KeyFrames.Add(new EasingDoubleKeyFrame(2.6, KeyTime.FromTimeSpan(spread), new CubicEase { EasingMode = EasingMode.EaseOut }));
        grow.KeyFrames.Add(new DiscreteDoubleKeyFrame(2.6, KeyTime.FromTimeSpan(period)));
        PulseScale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        PulseScale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        StatusPulse.BeginAnimation(OpacityProperty, fade);
    }

    private static readonly SolidColorBrush Done = new(Color.FromRgb(0x3F, 0xB9, 0x50));
    private static readonly SolidColorBrush Current = new(Color.FromRgb(0xE3, 0xA0, 0x08));
    private static Brush Todo => ThemeService.BrushOf("StepTodoBrush");

    private void UpdateSteps(AppStatus status)
    {
        StepsPanel.Visibility = status.Step == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (status.Step == 0) return;
        var labels = new[]
        {
            Loc.T("Game running", "Jeu lancé"),
            Loc.T("Map name read in the match intro", "Nom de la map lu à l'intro"),
            status.HiddenReason ?? Loc.T("Map on screen", "Map affichée"),
        };
        StepsPanel.Children.Clear();
        for (var i = 0; i < labels.Length; i++)
        {
            var n = i + 1;
            var done = n < status.Step;
            var current = n == status.Step;
            var blocked = current && status.HiddenReason is not null;
            var mark = new Border
            {
                Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 10, 0),
                BorderThickness = new Thickness(done ? 0 : 1.5),
                BorderBrush = blocked ? Todo : current ? Current : Todo,
                Background = done ? Done : Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Center,
                Child = done
                    ? new TextBlock { Text = "\uE73E", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 9,
                                      Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                    : current && !blocked
                        ? new Ellipse { Width = 6, Height = 6, Fill = Current }
                        : null,
            };
            var text = new TextBlock
            {
                Text = labels[i], FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap,
                Foreground = current && !blocked ? (Brush)FindResource("TextBrush") : done ? (Brush)FindResource("TextBrush") : (Brush)FindResource("MutedBrush"),
                FontWeight = current && !blocked ? FontWeights.SemiBold : FontWeights.Normal,
            };
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
            DockPanel.SetDock(mark, Dock.Left);
            row.Children.Add(mark);
            row.Children.Add(text);
            StepsPanel.Children.Add(row);
        }
    }

    // The map, big enough to read, and a small screen in its corner showing where it shows up.
    private void UpdateScreen(AppStatus status)
    {
        var overlay = _app.OverlayBounds;
        var screen = ScreenAround(overlay);
        // Same height as the switch next to it; the width follows the screen's shape (a portrait screen is narrow).
        var badgeWidth = Math.Clamp(Math.Round(ScreenBadge.Height * screen.Width / screen.Height), 14, 48);
        ScreenBadge.Width = badgeWidth;
        var scale = (badgeWidth - 2) / screen.Width;
        MiniMap.Width = Math.Max(5, overlay.Width * scale);
        MiniMap.Height = Math.Max(5, overlay.Height * scale);
        Canvas.SetLeft(MiniMap, Math.Max(0, (overlay.Left - screen.Left) * scale));
        Canvas.SetTop(MiniMap, Math.Max(0, (overlay.Top - screen.Top) * scale));

        var x = (overlay.Left + overlay.Width / 2 - screen.Left) / screen.Width;
        var y = (overlay.Top + overlay.Height / 2 - screen.Top) / screen.Height;
        PreviewCaption.Text = Spot(x, y);
        MoveButton.ToolTip = string.IsNullOrWhiteSpace(_app.Settings.Hotkeys.EditMode)
            ? Loc.T("Move and resize it on screen", "La placer et la redimensionner à l'écran")
            : Loc.T($"Move and resize it on screen ({_app.Settings.Hotkeys.EditMode})", $"La placer et la redimensionner à l'écran ({_app.Settings.Hotkeys.EditMode})");

        var live = status.InMatch && status.HiddenReason is null;
        var map = _app.CurrentMap;
        PreviewChipText.Visibility = live ? Visibility.Collapsed : Visibility.Visible;
        PreviewChipText.Text = map is null ? Loc.T("EXAMPLE", "EXEMPLE") : Loc.T("LAST MAP", "DERNIÈRE MAP");
        map ??= _app.Catalog.FindMap("coal-tower");
        _ = LoadPreviewAsync(map is null ? null : _app.ImagePathFor(map));
    }

    private static string Spot(double x, double y)
    {
        var h = x < 0.34 ? 0 : x > 0.66 ? 2 : 1;
        var v = y < 0.34 ? 0 : y > 0.66 ? 2 : 1;
        return (v, h) switch
        {
            (0, 0) => Loc.T("Top left of your screen", "En haut à gauche de l'écran"),
            (0, 1) => Loc.T("Top of your screen", "En haut de l'écran"),
            (0, 2) => Loc.T("Top right of your screen", "En haut à droite de l'écran"),
            (1, 0) => Loc.T("Left of your screen", "À gauche de l'écran"),
            (1, 1) => Loc.T("Middle of your screen", "Au centre de l'écran"),
            (1, 2) => Loc.T("Right of your screen", "À droite de l'écran"),
            (2, 0) => Loc.T("Bottom left of your screen", "En bas à gauche de l'écran"),
            (2, 1) => Loc.T("Bottom of your screen", "En bas de l'écran"),
            _ => Loc.T("Bottom right of your screen", "En bas à droite de l'écran"),
        };
    }

    private async Task LoadPreviewAsync(string? path)
    {
        if (path == _previewPath) return;
        _previewPath = path;
        _preview = path is null ? null : await _app.Thumbnails.GetAsync(path, 360);
        ShowPreview();
    }

    // Map turned off: the preview goes grey and dark, so the state reads without the label.
    private void ShowPreview()
    {
        var off = !_app.MapOn;
        PreviewVeil.Visibility = off ? Visibility.Visible : Visibility.Collapsed;
        PreviewImage.Source = off && _preview is BitmapSource color ? Grey(color) : _preview;
    }

    private BitmapSource? _greySource;
    private BitmapSource? _grey;

    private BitmapSource Grey(BitmapSource color)
    {
        if (!ReferenceEquals(color, _greySource))
        {
            _greySource = color;
            _grey = new FormatConvertedBitmap(color, PixelFormats.Gray8, null, 0);
            _grey.Freeze();
        }
        return _grey!;
    }

    private Rect ScreenAround(Rect overlay)
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        var center = new System.Drawing.Point(
            (int)((overlay.Left + overlay.Width / 2) * dpi.DpiScaleX), (int)((overlay.Top + overlay.Height / 2) * dpi.DpiScaleY));
        var bounds = System.Windows.Forms.Screen.FromPoint(center).Bounds;
        return new Rect(bounds.Left / dpi.DpiScaleX, bounds.Top / dpi.DpiScaleY, bounds.Width / dpi.DpiScaleX, bounds.Height / dpi.DpiScaleY);
    }

    private void OnPlaceMap(object sender, RoutedEventArgs e) => _app.ToggleEditMode();

    // Checked/Unchecked rather than Click: a screen reader or voice control flips the switch without clicking it.
    private void OnMapOnChanged(object sender, RoutedEventArgs e)
    {
        if (MapOnBox.IsChecked == _app.MapOn) return;
        _app.SetMapOn(MapOnBox.IsChecked == true);
        Refresh();
    }

    private void OnRedetect(object sender, RoutedEventArgs e) => _app.Redetect();
    private void OnSettings(object sender, RoutedEventArgs e) => OpenSettings();
    private void OnGuide(object sender, RoutedEventArgs e) => OpenGuide();
    private void OnStats(object sender, RoutedEventArgs e) => OpenStats();
    private void OnFeedback(object sender, RoutedEventArgs e) => AppController.OpenUrl(AppInfo.FeedbackUrl);
    private void OnQuit(object sender, RoutedEventArgs e) => _app.Quit();

    private void OnDownloadUpdate(object sender, RoutedEventArgs e)
    {
        if (_app.UpdateReady is not null) _app.InstallUpdateNow();
        else if (_app.AvailableUpdate is { } release) AppController.OpenUrl(release.Url);
    }

    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnClose(object sender, RoutedEventArgs e)
    {
        if (UninstallLocked) { FinishUninstall(); return; }
        if (PageHost.Content is WelcomePage) { _app.Quit(); return; }
        Hide();
        ClosedToTray?.Invoke();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!_app.IsQuitting && UninstallLocked)
        {
            e.Cancel = true;
            FinishUninstall();
        }
        else if (!_app.IsQuitting)
        {
            e.Cancel = true;
            Hide();
            ClosedToTray?.Invoke();
        }
        base.OnClosing(e);
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }
}
