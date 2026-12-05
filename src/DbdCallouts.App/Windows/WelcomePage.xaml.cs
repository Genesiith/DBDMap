using System.Windows;
using System.Windows.Controls;
using DbdCallouts.Core;
using DbdCallouts.Core.Settings;

namespace DbdCallouts.App.Windows;

/// <summary>First launch, shown in the DBDMap window: interface and game languages, start with Windows.</summary>
public partial class WelcomePage : UserControl
{
    private const int GameOther = 2;

    private readonly AppSettings _settings;

    /// <summary>"Continue": the choices are in the settings. True if the interface language changed.</summary>
    public event Action<bool>? Continued;
    public event Action? QuitRequested;

    private readonly string _startLanguage;

    public WelcomePage(AppSettings settings)
    {
        InitializeComponent();
        _settings = settings;
        _startLanguage = Loc.Language;

        UiLanguageBox.SelectedIndex = Loc.IsFrench ? 1 : 0;
        GameLanguageBox.SelectedIndex = settings.MapNameLanguage == "fr" ? 1 : 0;
        StartWithWindowsBox.IsChecked = settings.StartWithWindows;
        UpdateTexts();
    }

    private void OnUiLanguage(object sender, SelectionChangedEventArgs e) => UpdateTexts();

    private void OnGameLanguage(object sender, SelectionChangedEventArgs e) => UpdateTexts();

    // The texts follow the language picked, right away.
    private void UpdateTexts()
    {
        if (Heading is null || GameHint is null || StartWithWindowsBox is null) return;
        Loc.Language = UiLanguageBox.SelectedIndex == 1 ? Loc.French : Loc.English;

        Heading.Text = Loc.T("Welcome to DBDMap", "Bienvenue dans DBDMap");
        SideText.Text = Loc.T("Callout / clock maps for Dead by Daylight, shown at the start of each match.",
                              "Les callouts / clock maps de Dead by Daylight, affichées au début de chaque partie.");
        LanguageLabel.Text = Loc.T("Language", "Langue");
        GameLabel.Text = Loc.T("Game language", "Langue du jeu");
        GameOtherItem.Content = Loc.T("Other", "Autre");
        GameHint.Text = GameLanguageBox.SelectedIndex == GameOther
            ? Loc.T("Automatic detection only works with English or French. It will be turned off: use the search (Alt+S) to show a map.",
                    "La détection automatique ne marche qu'en anglais ou en français. Elle sera désactivée : utilise la recherche (Alt+S) pour afficher une map.")
            : Loc.T("DBDMap reads the map name on screen in this language.",
                    "DBDMap lit le nom de la map à l'écran dans cette langue.");
        StartLabel.Text = Loc.T("Start with Windows", "Lancer avec Windows");
        StartHint.Text = Loc.T("DBDMap waits near the clock and does nothing until the game is running.",
                               "DBDMap attend près de l'horloge et ne fait rien tant que le jeu n'est pas lancé.");
        Tip.Text = Loc.T("In the game, set Display mode to Borderless windowed so the map can appear over it.",
                         "Dans le jeu, mets le mode d'affichage en Fenêtré sans bordure pour que la map s'affiche par-dessus.");
        QuitButton.Content = Loc.T("Quit", "Quitter");
        ContinueButton.Content = Loc.T("Continue", "Continuer");
    }

    private void OnContinue(object sender, RoutedEventArgs e)
    {
        _settings.UiLanguage = UiLanguageBox.SelectedIndex == 1 ? Loc.French : Loc.English;
        _settings.MapNameLanguage = GameLanguageBox.SelectedIndex == 1 ? "fr" : "en";
        _settings.Detection.Enabled = GameLanguageBox.SelectedIndex != GameOther;
        _settings.StartWithWindows = StartWithWindowsBox.IsChecked == true;
        Continued?.Invoke(_settings.UiLanguage != _startLanguage);
    }

    private void OnQuit(object sender, RoutedEventArgs e)
    {
        Loc.Language = _startLanguage;
        QuitRequested?.Invoke();
    }
}
