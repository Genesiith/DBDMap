using System.Globalization;
using System.Windows;
using System.Windows.Input;
using DbdCallouts.Core;
using DbdCallouts.Core.Settings;

namespace DbdCallouts.App.Windows;

/// <summary>
/// Premier lancement : langue de l'appli (EN/FR) et langue du jeu (pour lire les noms de maps).
/// Les textes changent dès qu'on choisit une langue.
/// </summary>
public partial class WelcomeWindow : Window
{
    private readonly AppSettings _settings;

    public WelcomeWindow(AppSettings settings)
    {
        InitializeComponent();
        _settings = settings;

        // Langue proposée : celle déjà choisie, sinon celle de Windows.
        var french = settings.UiLanguage == Loc.French
                     || (settings.UiLanguage is null && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr");
        (french ? UiFrench : UiEnglish).IsChecked = true;
        (settings.MapNameLanguage == "fr" ? GameFrench : GameEnglish).IsChecked = true;
        UpdateTexts();
    }

    private void OnUiLanguage(object sender, RoutedEventArgs e)
    {
        if (IsInitialized) UpdateTexts();
    }

    private void UpdateTexts()
    {
        if (Tagline is null) return;
        Loc.Language = UiFrench.IsChecked == true ? Loc.French : Loc.English;
        Tagline.Text = Loc.T("Dead by Daylight callout maps, shown automatically when your match starts.",
                             "Les cartes de callouts de Dead by Daylight, affichées toutes seules au début de tes parties.");
        LanguageTitle.Text = Loc.T("Language", "Langue");
        GameTitle.Text = Loc.T("Your game is in", "Ton jeu est en");
        GameHint.Text = Loc.T("DBDMap reads the map name on screen, so it needs to know the language of your game.",
                              "DBDMap lit le nom de la map à l'écran : il doit connaître la langue de ton jeu.");
        Tip.Text = Loc.T("Play in \"Borderless windowed\" mode (game settings → Graphics) so the map can appear over the game. DBDMap never touches the game: it only reads the screen.",
                         "Joue en mode « Fenêtré sans bordure » (réglages du jeu → Graphismes) pour que la map s'affiche par-dessus. DBDMap ne touche jamais au jeu : il lit seulement l'écran.");
        ContinueButton.Content = Loc.T("Continue", "Continuer");
    }

    private void OnContinue(object sender, RoutedEventArgs e)
    {
        _settings.UiLanguage = UiFrench.IsChecked == true ? Loc.French : Loc.English;
        _settings.MapNameLanguage = GameFrench.IsChecked == true ? "fr" : "en";
        DialogResult = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }
}
