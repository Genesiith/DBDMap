using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DbdCallouts.Core;
using DbdCallouts.Core.Settings;

namespace DbdCallouts.App.Windows;

/// <summary>
/// Premier lancement : langue de l'appli (anglais par défaut), langue du jeu, lancement avec Windows.
/// La détection automatique ne marche que si le jeu est en anglais ou en français ;
/// pour une autre langue, elle est désactivée et la recherche manuelle reste disponible.
/// </summary>
public partial class WelcomeWindow : Window
{
    private const int GameOther = 2;

    private readonly AppSettings _settings;

    public WelcomeWindow(AppSettings settings)
    {
        InitializeComponent();
        _settings = settings;

        UiLanguageBox.SelectedIndex = settings.UiLanguage == Loc.French ? 1 : 0;
        GameLanguageBox.SelectedIndex = settings.MapNameLanguage == "fr" ? 1 : 0;
        StartWithWindowsBox.IsChecked = settings.StartWithWindows;
        VersionText.Text = $"Version {typeof(WelcomeWindow).Assembly.GetName().Version?.ToString(3)}";
        UpdateTexts();
    }

    private void OnUiLanguage(object sender, SelectionChangedEventArgs e) => UpdateTexts();

    private void OnGameLanguage(object sender, SelectionChangedEventArgs e) => UpdateTexts();

    private void UpdateTexts()
    {
        if (Heading is null || GameHint is null || StartWithWindowsBox is null) return;
        Loc.Language = UiLanguageBox.SelectedIndex == 1 ? Loc.French : Loc.English;

        WindowTitle.Text = Loc.T("DBDMap setup", "Configuration de DBDMap");
        SideText.Text = Loc.T("Callout / clock maps for Dead by Daylight, shown at the start of each match.",
                              "Les callout / clock maps de Dead by Daylight, affichées au début de chaque partie.");
        Heading.Text = Loc.T("Before you start", "Avant de commencer");
        LanguageLabel.Text = Loc.T("Language", "Langue");
        GameLabel.Text = Loc.T("Game language", "Langue du jeu");
        GameOtherItem.Content = Loc.T("Other", "Autre");
        GameHint.Text = GameLanguageBox.SelectedIndex == GameOther
            ? Loc.T("Automatic detection only works with English or French. It will be turned off: use the search (Alt+S) to show a map.",
                    "La détection automatique ne marche qu'en anglais ou en français. Elle sera désactivée : utilise la recherche (Alt+S) pour afficher une map.")
            : Loc.T("DBDMap reads the map name on screen in this language.",
                    "DBDMap lit le nom de la map à l'écran dans cette langue.");
        StartWithWindowsBox.Content = Loc.T("Start with Windows", "Lancer avec Windows");
        Tip.Text = Loc.T("In the game, set Display mode to Borderless windowed so the map can appear over it.",
                         "Dans le jeu, mets le mode d'affichage en Fenêtré sans bordure pour que la map s'affiche par-dessus.");
        QuitButton.Content = Loc.T("Quit", "Quitter");
        ContinueButton.Content = Loc.T("Continue", "Continuer");
    }

    private void OnContinue(object sender, RoutedEventArgs e)
    {
        _settings.UiLanguage = UiLanguageBox.SelectedIndex == 1 ? Loc.French : Loc.English;
        _settings.MapNameLanguage = GameLanguageBox.SelectedIndex == 1 ? "fr" : "en";
        // Jeu dans une autre langue : la détection ne peut pas lire les noms, on la coupe.
        _settings.Detection.Enabled = GameLanguageBox.SelectedIndex != GameOther;
        _settings.StartWithWindows = StartWithWindowsBox.IsChecked == true;
        DialogResult = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }
}
