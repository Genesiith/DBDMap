using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DbdCallouts.App.Services;
using DbdCallouts.Core;
using DbdCallouts.Core.Settings;

namespace DbdCallouts.App.Windows;

public partial class SettingsWindow : Window
{
    private readonly AppController _app;
    private readonly AppSettings _settings;
    private readonly Dictionary<string, TextBox> _hotkeyBoxes = new();
    private bool _loading = true;

    public SettingsWindow(AppController app)
    {
        InitializeComponent();
        _app = app;
        _settings = app.Settings;

        NavGame.IsChecked = true;
        VersionText.Text = $"Version {typeof(SettingsWindow).Assembly.GetName().Version?.ToString(3)}";
        BuildPackPills();
        MapsFolderText.Text = _app.MapsFolderPath ?? Loc.T("No folder chosen.", "Aucun dossier choisi.");
        var editKey = _settings.Hotkeys.EditMode.Replace("+", "⁠+⁠"); // « Alt+E » ne se coupe pas en fin de ligne
        EditHintText.Text = Loc.T(
            $"Drag the map to move it, pull the corner to resize it, mouse wheel for opacity. Shortcut: {editKey}.",
            $"Glisse la map pour la déplacer, tire le coin pour la redimensionner, molette pour l'opacité. Raccourci : {editKey}.");
        (Loc.IsFrench ? UiLangFr : UiLangEn).IsChecked = true;
        (_settings.MapNameLanguage == "fr" ? LangFr : LangEn).IsChecked = true;
        OpacitySlider.Value = _settings.Overlay.Opacity;
        OpacityValue.Text = $"{Math.Round(_settings.Overlay.Opacity * 100)} %";
        AnimateRevealBox.IsChecked = _settings.Overlay.AnimateReveal;
        HideInBackgroundBox.IsChecked = _settings.Overlay.HideWhenGameInBackground;
        RemoveBackgroundBox.IsChecked = _settings.Overlay.RemoveImageBackground;
        ExcludeCaptureBox.IsChecked = _settings.ExcludeOverlayFromCapture;
        DetectionBox.IsChecked = _settings.Detection.Enabled;
        DebugBox.IsChecked = _settings.DebugMode;
        BuildMonitorChoices();
        (_settings.Role switch
        {
            PlayerRole.Killer => RoleKiller,
            _ => RoleSurvivor,
        }).IsChecked = true;
        UpdateRoleHint();
        StartWithWindowsBox.IsChecked = StartupRegistration.IsEnabled();
        StartMenuBox.IsChecked = _settings.StartMenuShortcut;
        CheckUpdatesBox.IsChecked = _settings.CheckForUpdates;
        UpdateUpdateStatus();
        BuildHotkeyRows();
        ShowHotkeyErrors(_app.HotkeyErrors);

        // État de la détection, rafraîchi tant que la fenêtre est ouverte.
        var statusTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        statusTimer.Tick += (_, _) => UpdateStatus();
        statusTimer.Start();
        UpdateStatus();

        _loading = false;
        Closed += (_, _) =>
        {
            statusTimer.Stop();
            _app.Hotkeys.Resume();
        };
    }

    // ------------------------------------------------------------ navigation

    /// <summary>Les rubriques, rangées par ce qu'on veut faire (et non par fonctionnement interne).</summary>
    public static readonly string[] SectionNames = { "PanelGame", "PanelMap", "PanelHotkeys", "PanelApp" };

    private static Dictionary<string, (string Title, string Description)> Sections => new()
    {
        ["PanelGame"] = (Loc.T("In game", "En partie"), ""),
        ["PanelMap"] = (Loc.T("The map", "La map"), ""),
        ["PanelHotkeys"] = (Loc.T("Shortcuts", "Raccourcis"),
                            Loc.T("Click a box, then press the key combination. Backspace turns it off.",
                                  "Clique dans une case puis appuie sur la combinaison. Retour arrière pour le désactiver.")),
        ["PanelApp"] = (Loc.T("Application", "Application"), ""),
    };

    private void OnNav(object sender, RoutedEventArgs e)
    {
        var target = (string)((FrameworkElement)sender).Tag;
        foreach (var name in Sections.Keys)
            ((FrameworkElement)FindName(name)).Visibility = name == target ? Visibility.Visible : Visibility.Collapsed;
        (SectionTitle.Text, SectionDescription.Text) = Sections[target];
        SectionDescription.Visibility = SectionDescription.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        ContentScroll?.ScrollToTop();
    }

    /// <summary>Ouvre directement une section (ex. depuis le menu de l'icône).</summary>
    public void ShowSection(string panel)
    {
        foreach (var nav in new[] { NavGame, NavMap, NavHotkeys, NavApp })
            if ((string)nav.Tag == panel) nav.IsChecked = true;
    }

    // ------------------------------------------------------------ détection

    private void UpdateStatus()
    {
        var status = _app.DetectionStatus;
        var (color, title, detail) = status switch
        {
            _ when !_settings.Detection.Enabled => ("#6E6C73", Loc.T("Detection turned off", "Détection désactivée"),
                Loc.T($"Use the manual search ({_settings.Hotkeys.Search}).", $"Utilise la recherche manuelle ({_settings.Hotkeys.Search}).")),
            _ when status.StartsWith("en partie") => ("#3FB950", Loc.T("In a match: ", "En partie : ") + status["en partie : ".Length..],
                Loc.T("The map stays on screen until the end screen.", "La map restera affichée jusqu'à l'écran de fin.")),
            "recherche de la map" => ("#E3A008", Loc.T("Game found, waiting for a match", "Jeu détecté, en attente d'une partie"),
                Loc.T("The map will show up during the next match intro.", "La map s'affichera à l'intro de la prochaine partie.")),
            "jeu en arrière-plan" => ("#E3A008", Loc.T("Game running in the background", "Jeu lancé, en arrière-plan"),
                Loc.T("Detection resumes as soon as you're back in the game (nothing is read meanwhile).",
                      "La détection reprend dès que tu reviens dans le jeu (rien n'est lu en attendant).")),
            "en attente du jeu" => ("#6E6C73", Loc.T("Waiting for the game", "En attente du jeu"),
                Loc.T("Nothing is captured until Dead by Daylight is running.", "Rien n'est capturé tant que Dead by Daylight n'est pas lancé.")),
            _ when status.StartsWith("erreur") => ("#D7202C", Loc.T("Detection error", "Erreur de détection"), status),
            "arrêtée" => ("#6E6C73", Loc.T("Stopped", "Arrêtée"),
                Loc.T("Restart DBDMap to start it again.", "Relance DBDMap pour la redémarrer.")),
            _ => ("#6E6C73", Loc.T("Starting...", "Démarrage..."), ""),
        };
        var brush = (System.Windows.Media.SolidColorBrush)new System.Windows.Media.BrushConverter().ConvertFromString(color)!;
        StatusDot.Fill = brush;
        DetectionStatusText.Text = title;
        DetectionStatusDetail.Text = detail;
        DetectionStatusDetail.Visibility = detail.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdatePreview(inMatch: status.StartsWith("en partie"));
    }

    private string? _previewPath;

    /// <summary>Aperçu de la map en cours (ou de la dernière affichée), dans le pack choisi.</summary>
    private async void UpdatePreview(bool inMatch)
    {
        var map = _app.CurrentMap;
        var path = map is null ? null : _app.ImagePathFor(map);
        PreviewCaption.Text = map is null || inMatch ? ""
            : Loc.T($"Last map: {map.DisplayName(_settings.MapNameLanguage)}", $"Dernière map : {map.DisplayName(_settings.MapNameLanguage)}");
        PreviewCaption.Visibility = PreviewCaption.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        PreviewEmpty.Visibility = path is null ? Visibility.Visible : Visibility.Collapsed;
        if (path == _previewPath) return;
        _previewPath = path;
        PreviewImage.Source = path is null ? null : await _app.Thumbnails.GetAsync(path, 300);
    }

    /// <summary>Choix de l'écran du jeu (affiché seulement s'il y a plusieurs écrans).</summary>
    private void BuildMonitorChoices()
    {
        var monitors = DbdCallouts.Detection.ScreenCapture.Monitors();
        MonitorSection.Visibility = monitors.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        MonitorBox.Items.Clear();
        var current = DbdCallouts.Detection.ScreenCapture.FindMonitor(_settings.Detection.Monitor);
        for (var i = 0; i < monitors.Count; i++)
        {
            var monitor = monitors[i];
            MonitorBox.Items.Add(new ComboBoxItem
            {
                Content = $"{Loc.T("Screen", "Écran")} {i + 1} ({monitor.Width}x{monitor.Height}{(monitor.IsPrimary ? Loc.T(", main", ", principal") : "")})",
                Tag = monitor,
            });
            if (monitor.DeviceName == current.DeviceName) MonitorBox.SelectedIndex = i;
        }
    }

    private void OnMonitorChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || MonitorBox.SelectedItem is not ComboBoxItem { Tag: DbdCallouts.Detection.ScreenCapture.MonitorInfo monitor }) return;
        _settings.Detection.Monitor = monitor.IsPrimary ? null : monitor.DeviceName;
        _app.SettingsChanged();
    }

    private void OnDetectionChanged(object sender, RoutedEventArgs e) => _app.SetDetectionEnabled(DetectionBox.IsChecked == true);

    private void OnDebugChanged(object sender, RoutedEventArgs e) => _app.SetDebugMode(DebugBox.IsChecked == true);

    private void OnOpenLogs(object sender, RoutedEventArgs e) => _app.OpenLogsFolder();

    private void OnUninstall(object sender, RoutedEventArgs e) => _app.Uninstall();

    private void UpdateRoleHint() =>
        RoleHint.Text = _settings.Role switch
        {
            PlayerRole.Killer => Loc.T($"The map never shows up by itself ({_settings.Hotkeys.ToggleOverlay} still shows it). {_settings.Hotkeys.ToggleRole} to switch back to Survivor. DBDMap starts in Survivor mode every time.",
                                       $"La map ne s'affiche jamais toute seule ({_settings.Hotkeys.ToggleOverlay} la montre quand même). {_settings.Hotkeys.ToggleRole} pour repasser en Survivant. DBDMap démarre toujours en mode Survivant."),
            _ => Loc.T($"The map shows up in every match. Playing Killer? {_settings.Hotkeys.ToggleRole} switches to Killer mode.",
                       $"La map s'affiche à chaque partie. Tu joues Tueur ? {_settings.Hotkeys.ToggleRole} passe en mode Tueur."),
        };

    // ------------------------------------------------------------ packs

    private void BuildPackPills()
    {
        PackPanel.Children.Clear();
        var total = _app.Catalog.Maps.Count;
        // Même map dans chaque carte, pour comparer les styles d'un coup d'œil.
        var sample = _app.Catalog.Maps.FirstOrDefault(m => _app.Packs.Packs.All(p => _app.Packs.Get(p, m.Id).Any()));

        foreach (var pack in _app.Packs.Packs)
        {
            var path = (sample is null ? null : _app.Packs.Get(pack, sample.Id).FirstOrDefault()?.Path)
                       ?? _app.Catalog.Maps.Select(m => _app.Packs.Get(pack, m.Id).FirstOrDefault()?.Path).FirstOrDefault(p => p is not null);
            var thumb = new System.Windows.Controls.Image
            {
                Stretch = System.Windows.Media.Stretch.UniformToFill,
            };
            System.Windows.Media.RenderOptions.SetBitmapScalingMode(thumb, System.Windows.Media.BitmapScalingMode.HighQuality);
            if (path is not null) LoadThumb(thumb, path);

            var count = _app.Packs.MapCount(pack);
            var card = new StackPanel { Width = 150 };
            card.Children.Add(new Border
            {
                Height = 96,
                CornerRadius = new CornerRadius(6),
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x0B, 0x0B, 0x0D)),
                ClipToBounds = true,
                Child = thumb,
            });
            card.Children.Add(new TextBlock { Text = pack, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 8, 4, 0) });
            card.Children.Add(new TextBlock
            {
                Text = $"{count}/{total} maps",
                FontSize = 11.5,
                Foreground = (System.Windows.Media.Brush)FindResource(count == total ? "TextBrush" : "MutedBrush"),
                Margin = new Thickness(4, 1, 4, 4),
            });

            var pill = new RadioButton
            {
                Style = (Style)FindResource("PackCard"),
                GroupName = "Pack",
                Content = card,
                IsChecked = string.Equals(pack, _settings.PreferredPack, StringComparison.OrdinalIgnoreCase),
                Tag = pack,
            };
            pill.Checked += (_, _) =>
            {
                if (_loading) return;
                _settings.PreferredPack = pack;
                _app.SettingsChanged();
                _app.RefreshCurrentMap();
                _app.PrewarmImages();
            };
            PackPanel.Children.Add(pill);
        }

        PackInfo.Text = _app.Packs.Packs.Count == 0
            ? Loc.T("No pack found in ", "Aucun pack trouvé dans ") + System.IO.Path.Combine(_app.MapsFolderPath ?? "?", MapsFolder.PacksFolderName)
            : Loc.T("If a map is missing from your pack, the image from the most complete pack is used instead.",
                    "Si une map manque dans ton pack, l'image du pack le plus complet est utilisée à la place.");
    }

    private async void LoadThumb(System.Windows.Controls.Image target, string path) =>
        target.Source = await _app.Thumbnails.GetAsync(path, 300);

    private void OnPackReport(object sender, RoutedEventArgs e)
    {
        var path = System.IO.Path.Combine(SettingsStore.DefaultDirectory, Loc.T("pack-report.txt", "rapport-packs.txt"));
        System.IO.File.WriteAllText(path, _app.Packs.BuildReport(_app.Catalog));
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private void OnOpenMapsFolder(object sender, RoutedEventArgs e)
    {
        if (_app.MapsFolderPath is not null)
            Process.Start(new ProcessStartInfo(_app.MapsFolderPath) { UseShellExecute = true });
    }

    private void OnChangeMapsFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = Loc.T("Choose the \"maps\" folder (the one with maps.json)", "Choisis le dossier « maps » (celui qui contient maps.json)"),
            InitialDirectory = _app.MapsFolderPath ?? "",
        };
        if (dialog.ShowDialog(this) != true) return;

        if (!_app.TrySetMapsFolder(dialog.FolderName, out var error))
        {
            _app.Toast(error);
            return;
        }
        _loading = true;
        BuildPackPills();
        _loading = false;
    }

    private void OnRescan(object sender, RoutedEventArgs e)
    {
        _app.ReloadMaps();
        _loading = true;
        BuildPackPills();
        _loading = false;
        _app.Toast(Loc.T($"{_app.Packs.Packs.Count} pack(s) found.", $"{_app.Packs.Packs.Count} pack(s) trouvé(s)."));
    }

    // ------------------------------------------------------------ affichage

    private void OnLanguageChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.MapNameLanguage = LangFr.IsChecked == true ? "fr" : "en";
        _app.SettingsChanged();
        _app.GameLanguageChanged();
    }

    private void OnUiLanguageChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var language = UiLangFr.IsChecked == true ? Loc.French : Loc.English;
        if (language == Loc.Language) return;
        _settings.UiLanguage = language;
        _app.Restart(); // les textes sont fixés au démarrage
    }

    private void OnOpacityChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (OpacityValue is null) return; // pendant le chargement du XAML
        OpacityValue.Text = $"{Math.Round(e.NewValue * 100)} %";
        if (_loading) return;
        _settings.Overlay.Opacity = Math.Round(e.NewValue, 2);
        _app.ApplyDisplaySettings();
        _app.SettingsChanged();
    }

    private void OnRemoveBackgroundChanged(object sender, RoutedEventArgs e)
    {
        _settings.Overlay.RemoveImageBackground = RemoveBackgroundBox.IsChecked == true;
        _app.SettingsChanged();
        _app.BackgroundRemovalChanged();
    }

    private void OnExcludeCaptureChanged(object sender, RoutedEventArgs e)
    {
        _settings.ExcludeOverlayFromCapture = ExcludeCaptureBox.IsChecked == true;
        _app.ApplyDisplaySettings();
        _app.SettingsChanged();
    }

    private void OnResetGeometry(object sender, RoutedEventArgs e) => _app.ResetOverlayGeometry();

    private void OnEditPosition(object sender, RoutedEventArgs e)
    {
        Close(); // laisse la place pour déplacer la map
        _app.ToggleEditMode();
    }

    private void OnHideInBackgroundChanged(object sender, RoutedEventArgs e)
    {
        _settings.Overlay.HideWhenGameInBackground = HideInBackgroundBox.IsChecked == true;
        _app.SettingsChanged();
    }

    private void OnAnimateRevealChanged(object sender, RoutedEventArgs e)
    {
        _settings.Overlay.AnimateReveal = AnimateRevealBox.IsChecked == true;
        _app.SettingsChanged();
    }

    private void OnRoleChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.Role = RoleKiller.IsChecked == true ? PlayerRole.Killer : PlayerRole.Survivor;
        UpdateRoleHint();
        _app.SettingsChanged();
    }

    // ------------------------------------------------------------ raccourcis

    private static (string Key, string Label)[] HotkeyLabels => new[]
    {
        (nameof(HotkeySettings.ToggleOverlay), ActionLabels.ToggleOverlay),
        (nameof(HotkeySettings.Search), ActionLabels.Search),
        (nameof(HotkeySettings.NextVariant), ActionLabels.NextVariant),
        (nameof(HotkeySettings.EditMode), ActionLabels.EditMode),
        (nameof(HotkeySettings.Redetect), ActionLabels.Redetect),
        (nameof(HotkeySettings.ToggleRole), ActionLabels.ToggleRole),
    };

    private void BuildHotkeyRows()
    {
        HotkeyList.Children.Clear();
        _hotkeyBoxes.Clear();

        for (var i = 0; i < HotkeyLabels.Length; i++)
        {
            var (key, label) = HotkeyLabels[i];
            var line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            HotkeyList.Children.Add(new Border
            {
                Style = (Style)FindResource(i == 0 ? "RowFirst" : "Row"),
                Padding = new Thickness(16, 9, 16, 9),
                Child = line,
            });

            line.Children.Add(new TextBlock { Text = label, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) });

            var box = new TextBox
            {
                Style = (Style)FindResource("HotkeyBox"),
                Text = Display(GetHotkey(key)),
                Tag = key,
                HorizontalAlignment = HorizontalAlignment.Right,
            };
            box.GotKeyboardFocus += (_, _) => { _app.Hotkeys.Suspend(); box.Text = Loc.T("Press the keys...", "Appuie sur les touches..."); };
            box.LostKeyboardFocus += (_, _) => { box.Text = Display(GetHotkey(key)); ApplyHotkeys(); };
            box.PreviewKeyDown += OnHotkeyKeyDown;
            Grid.SetColumn(box, 1);
            line.Children.Add(box);
            _hotkeyBoxes[key] = box;
        }
    }

    private static string Display(string gesture) => string.IsNullOrWhiteSpace(gesture) ? Loc.T("off", "désactivé") : gesture;

    private void OnHotkeyKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        var box = (TextBox)sender;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var name = (string)box.Tag;

        if (key == Key.Tab) { e.Handled = false; return; }
        if (key == Key.Escape) { Keyboard.ClearFocus(); TitleBar.Focus(); return; }
        if (key is Key.Back or Key.Delete)
        {
            SetHotkey(name, "");
            box.Text = Display("");
            return;
        }
        if (HotkeyGesture.IsModifierKey(key))
        {
            box.Text = new HotkeyGesture(Keyboard.Modifiers, Key.None).ToString().Replace("None", "...");
            return;
        }

        var isFunctionKey = key is >= Key.F1 and <= Key.F24;
        if (Keyboard.Modifiers == ModifierKeys.None && !isFunctionKey)
        {
            box.Text = Loc.T("Add Ctrl, Alt or Shift", "Ajoute Ctrl, Alt ou Shift");
            return;
        }

        var gesture = new HotkeyGesture(Keyboard.Modifiers, key).ToString();
        SetHotkey(name, gesture);
        box.Text = gesture;
        TitleBar.Focus();
        Keyboard.ClearFocus();
    }

    private string GetHotkey(string name) =>
        (string?)typeof(HotkeySettings).GetProperty(name)!.GetValue(_settings.Hotkeys) ?? "";

    private void SetHotkey(string name, string value)
    {
        typeof(HotkeySettings).GetProperty(name)!.SetValue(_settings.Hotkeys, value);
        _app.SettingsChanged();
    }

    private void ApplyHotkeys()
    {
        _app.Hotkeys.Resume();
        ShowHotkeyErrors(_app.ApplyHotkeys());
    }

    private void ShowHotkeyErrors(IReadOnlyList<string> errors)
    {
        HotkeyErrors.Visibility = errors.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        HotkeyErrors.Text = Loc.T("Unavailable: ", "Non disponibles : ") + string.Join(" ; ", errors);
    }

    private void OnResetHotkeys(object sender, RoutedEventArgs e)
    {
        _settings.Hotkeys = new HotkeySettings();
        _app.SettingsChanged();
        BuildHotkeyRows();
        ShowHotkeyErrors(_app.ApplyHotkeys());
    }

    // ------------------------------------------------------------ général

    private void UpdateUpdateStatus()
    {
        var current = UpdateChecker.CurrentVersion.ToString(3);
        var update = _app.AvailableUpdate;
        UpdateStatusText.Text = update is null
            ? Loc.T($"Installed version: {current}.", $"Version installée : {current}.")
            : Loc.T($"Installed version: {current}. Version {update.Version} is available.",
                    $"Version installée : {current}. La version {update.Version} est disponible.");
        DownloadUpdateButton.Visibility = update is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnStartMenuChanged(object sender, RoutedEventArgs e)
    {
        _settings.StartMenuShortcut = StartMenuBox.IsChecked == true;
        StartMenuShortcut.Refresh(_settings.StartMenuShortcut);
        _app.SettingsChanged();
    }

    private void OnCheckUpdatesChanged(object sender, RoutedEventArgs e)
    {
        _settings.CheckForUpdates = CheckUpdatesBox.IsChecked == true;
        _app.SettingsChanged();
    }

    private async void OnCheckNow(object sender, RoutedEventArgs e)
    {
        UpdateStatusText.Text = Loc.T("Checking...", "Vérification...");
        await _app.CheckForUpdatesAsync(TimeSpan.Zero);
        UpdateUpdateStatus();
        if (_app.AvailableUpdate is null) UpdateStatusText.Text += Loc.T(" You're up to date.", " Tu as la dernière version.");
    }

    private void OnDownloadUpdate(object sender, RoutedEventArgs e)
    {
        if (_app.AvailableUpdate is { } update) AppController.OpenUrl(update.Url);
    }

    private void OnStartWithWindowsChanged(object sender, RoutedEventArgs e)
    {
        var enabled = StartWithWindowsBox.IsChecked == true;
        StartupRegistration.Set(enabled);
        _settings.StartWithWindows = enabled;
        _app.SettingsChanged();
    }

    // ------------------------------------------------------------ fenêtre

    private void OnTitleBarDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
