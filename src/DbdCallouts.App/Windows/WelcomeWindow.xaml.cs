using System.Windows;
using System.Windows.Input;
using DbdCallouts.Core;
using DbdCallouts.Core.Settings;

namespace DbdCallouts.App.Windows;

/// <summary>
/// Premier lancement : langue de l'appli (anglais par défaut) et langue du jeu.
/// La détection automatique ne marche que si le jeu est en anglais ou en français ;
/// pour une autre langue, elle est désactivée et la recherche manuelle reste disponible.
/// </summary>
public partial class WelcomeWindow : Window
{
    private readonly AppSettings _settings;

    public WelcomeWindow(AppSettings settings)
    {
        InitializeComponent();
        _settings = settings;

        (settings.UiLanguage == Loc.French ? UiFrench : UiEnglish).IsChecked = true;
        (settings.MapNameLanguage == "fr" ? GameFrench : GameEnglish).IsChecked = true;
        UpdateTexts();
    }

    private void OnUiLanguage(object sender, RoutedEventArgs e) => UpdateTexts();

    private void OnGameLanguage(object sender, RoutedEventArgs e) => UpdateTexts();

    private void UpdateTexts()
    {
        if (Heading is null || GameHint is null) return;
        Loc.Language = UiFrench.IsChecked == true ? Loc.French : Loc.English;

        WindowTitle.Text = Loc.T("DBDMap setup", "Configuration de DBDMap");
        Heading.Text = Loc.T("Welcome to DBDMap", "Bienvenue dans DBDMap");
        Intro.Text = Loc.T("Shows the callout / clock map of your current Dead by Daylight match, for competitive play and experienced squads.",
                           "Affiche la callout / clock map de ta partie de Dead by Daylight, pour la compétition et les squads expérimentés.");
        LanguageLabel.Text = Loc.T("Language", "Langue");
        GameLabel.Text = Loc.T("Game language", "Langue du jeu");
        GameOther.Content = Loc.T("Other", "Autre");
        GameHint.Text = GameOther.IsChecked == true
            ? Loc.T("Automatic detection only works when the game is in English or French. It will be turned off: use the search (Alt+S) to show a map.",
                    "La détection automatique ne marche que si le jeu est en anglais ou en français. Elle sera désactivée : utilise la recherche (Alt+S) pour afficher une map.")
            : Loc.T("DBDMap reads the map name on screen in this language.",
                    "DBDMap lit le nom de la map à l'écran dans cette langue.");
        Tip.Text = Loc.T("Set the game's display mode to Borderless windowed so the map can appear over it.",
                         "Mets le mode d'affichage du jeu en Fenêtré sans bordure pour que la map s'affiche par-dessus.");
        QuitButton.Content = Loc.T("Quit", "Quitter");
        ContinueButton.Content = Loc.T("Continue", "Continuer");
    }

    private void OnContinue(object sender, RoutedEventArgs e)
    {
        _settings.UiLanguage = UiFrench.IsChecked == true ? Loc.French : Loc.English;
        _settings.MapNameLanguage = GameFrench.IsChecked == true ? "fr" : "en";
        // Jeu dans une autre langue : la détection ne peut pas lire les noms, on la coupe.
        _settings.Detection.Enabled = GameOther.IsChecked != true;
        DialogResult = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }
}
