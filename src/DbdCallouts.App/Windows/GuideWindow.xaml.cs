using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DbdCallouts.App.Services;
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

        WindowTitle.Text = Loc.T("DBDMap guide", "Guide de DBDMap");
        StepsHeading.Text = Loc.T("How it works", "Comment ça marche");
        KeysHeading.Text = Loc.T("Shortcuts", "Raccourcis");
        KeysHint.Text = Loc.T("They work in game. You can change them in Settings.",
                              "Ils marchent en jeu. Tu peux les changer dans les Réglages.");
        FooterText.Text = Loc.T("Open this again from the DBDMap icon menu, near the clock.",
                                "Tu peux revoir cette fenêtre depuis le menu de l'icône DBDMap, près de l'horloge.");
        OkButton.Content = Loc.T("Got it", "C'est parti");

        Step(1, Loc.T("DBDMap waits near the clock", "DBDMap attend près de l'horloge"),
                Loc.T("It has no window of its own, just an icon at the bottom right of the screen, near the clock (click the ^ arrow if you don't see it). Leave it open while you play. Right click the icon for the menu, double click for Settings.",
                      "Il n'a pas de fenêtre à lui, juste une icône en bas à droite de l'écran, près de l'horloge (clique sur la flèche ^ si tu ne la vois pas). Laisse-le ouvert pendant que tu joues. Clic droit sur l'icône pour le menu, double-clic pour les Réglages."));
        Step(2, Loc.T("Game in Borderless windowed", "Jeu en fenêtré sans bordure"),
                Loc.T("In Dead by Daylight settings, Graphics, Display mode. Otherwise the map can't show over the game.",
                      "Dans les paramètres de Dead by Daylight, Graphismes, Mode d'affichage. Sinon la map ne peut pas s'afficher par-dessus."));
        Step(3, Loc.T("The map shows up by itself", "La map s'affiche toute seule"),
                Loc.T($"When the match starts, and it hides at the end. Not found? {Key(h.Search)} to search it.",
                      $"Au début de la partie, et elle se cache à la fin. Pas trouvée ? {Key(h.Search)} pour la chercher."));
        Step(4, Loc.T("Killer mode", "Mode Tueur"),
                Loc.T($"Playing Killer? {Key(h.ToggleRole)} and the map stops showing up by itself. Same key to switch back, and DBDMap always starts in Survivor mode.",
                      $"Tu joues Tueur ? {Key(h.ToggleRole)} et la map ne s'affiche plus toute seule. Même touche pour revenir, et DBDMap démarre toujours en mode Survivant."));

        Shortcut(h.ToggleOverlay, ActionLabels.ToggleOverlay);
        Shortcut(h.Search, ActionLabels.Search);
        Shortcut(h.NextVariant, ActionLabels.NextVariant);
        Shortcut(h.EditMode, ActionLabels.EditMode);
        Shortcut(h.Redetect, ActionLabels.Redetect);
        Shortcut(h.ToggleRole, ActionLabels.ToggleRole);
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
            Style = (Style)FindResource("KeyCap"), MinWidth = 58, HorizontalAlignment = HorizontalAlignment.Left,
            Child = new TextBlock
            {
                Style = (Style)FindResource("KeyCapText"), Text = string.IsNullOrWhiteSpace(gesture) ? "-" : gesture,
            },
        };
        var row = new DockPanel();
        var key = new Border { Width = 76, Child = chip };
        DockPanel.SetDock(key, Dock.Left);
        row.Children.Add(key);
        row.Children.Add(new TextBlock { Text = label, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        // Mêmes lignes séparées par un filet que dans les Réglages
        KeysPanel.Children.Add(new Border
        {
            Style = (Style)FindResource(KeysPanel.Children.Count == 0 ? "RowFirst" : "Row"),
            Padding = new Thickness(12, 7, 12, 7),
            Child = row,
        });
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }
}
