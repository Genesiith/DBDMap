using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DbdCallouts.Core;
using DbdCallouts.Core.Settings;

namespace DbdCallouts.App.Windows;

/// <summary>
/// Petit guide affiché après la configuration du premier lancement : comment DBDMap marche et ses raccourcis.
/// On peut le rouvrir depuis le menu de l'icône (« Comment ça marche »).
/// </summary>
public partial class GuideWindow : Window
{
    public GuideWindow(AppSettings settings)
    {
        InitializeComponent();
        var h = settings.Hotkeys;

        WindowTitle.Text = Loc.T("How DBDMap works", "Comment marche DBDMap");
        StepsHeading.Text = Loc.T("How it works", "Comment ça marche");
        KeysHeading.Text = Loc.T("Shortcuts", "Raccourcis");
        KeysHint.Text = Loc.T("They work in game. You can change them in Settings.",
                              "Ils marchent en jeu. Tu peux les changer dans les Réglages.");
        FooterText.Text = Loc.T("Open this again from the DBDMap icon menu, near the clock.",
                                "Tu peux revoir cette fenêtre depuis le menu de l'icône DBDMap, près de l'horloge.");
        OkButton.Content = Loc.T("Got it", "C'est parti");

        Step(1, Loc.T("Leave DBDMap running", "Laisse DBDMap tourner"),
                Loc.T("It waits in the notification area, near the clock. Right click the icon for the menu, double click for Settings.",
                      "Il attend dans la zone de notification, près de l'horloge. Clic droit sur l'icône pour le menu, double-clic pour les Réglages."));
        Step(2, Loc.T("Set the game to Borderless windowed", "Mets le jeu en Fenêtré sans bordure"),
                Loc.T("In Dead by Daylight settings, Graphics, Display mode. Otherwise the map can't show over the game.",
                      "Dans les paramètres de Dead by Daylight, Graphismes, Mode d'affichage. Sinon la map ne peut pas s'afficher par-dessus."));
        Step(3, Loc.T("Play", "Joue"),
                Loc.T($"The map shows up by itself when the match starts and hides at the end. Not found? {Key(h.Search)} to search it.",
                      $"La map s'affiche toute seule au début de la partie et se cache à la fin. Pas trouvée ? {Key(h.Search)} pour la chercher."));
        Step(4, Loc.T("Playing Killer?", "Tu joues Tueur ?"),
                Loc.T($"{Key(h.ToggleRole)} turns on Killer mode: the map stops showing up by itself.",
                      $"{Key(h.ToggleRole)} active le mode Tueur : la map ne s'affiche plus toute seule."));

        Shortcut(h.ToggleOverlay, Loc.T("Map on / off", "Activer / désactiver la map"));
        Shortcut(h.Search, Loc.T("Search a map", "Chercher une map"));
        Shortcut(h.NextVariant, Loc.T("Next floor / version", "Étage / version suivant"));
        Shortcut(h.EditMode, Loc.T("Move / resize the map", "Déplacer / redimensionner"));
        Shortcut(h.Redetect, Loc.T("Detect again", "Relancer la détection"));
        Shortcut(h.ToggleRole, Loc.T("Killer mode on / off", "Mode Tueur on / off"));
    }

    private static string Key(string gesture) =>
        string.IsNullOrWhiteSpace(gesture) ? Loc.T("the icon menu", "le menu de l'icône")
            : gesture.Replace("+", "⁠+⁠"); // « Alt+S » ne se coupe pas en fin de ligne

    private void Step(int number, string title, string text)
    {
        var badge = new Border
        {
            Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Margin = new Thickness(0, 1, 12, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Background = (Brush)FindResource("AccentSoftBrush"),
            BorderBrush = (Brush)FindResource("AccentBrush"), BorderThickness = new Thickness(1),
            Child = new TextBlock
            {
                Text = number.ToString(), FontSize = 11, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        };
        var body = new StackPanel();
        body.Children.Add(new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold });
        body.Children.Add(new TextBlock { Text = text, Style = (Style)FindResource("MutedText"), Margin = new Thickness(0, 2, 0, 0) });

        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
        DockPanel.SetDock(badge, Dock.Left);
        row.Children.Add(badge);
        row.Children.Add(body);
        StepsPanel.Children.Add(row);
    }

    private void Shortcut(string gesture, string label)
    {
        var chip = new Border
        {
            Background = (Brush)FindResource("Surface2Brush"), BorderBrush = (Brush)FindResource("BorderBrush"),
            BorderThickness = new Thickness(1, 1, 1, 2), CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 2, 7, 2),
            MinWidth = 58, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(gesture) ? "-" : gesture, FontSize = 11.5, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
            },
        };
        var row = new DockPanel { Margin = new Thickness(0, 5, 0, 5) };
        var key = new Border { Width = 76, Child = chip };
        DockPanel.SetDock(key, Dock.Left);
        row.Children.Add(key);
        row.Children.Add(new TextBlock { Text = label, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        KeysPanel.Children.Add(row);
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }
}
