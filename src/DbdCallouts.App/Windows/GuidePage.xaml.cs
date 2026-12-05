using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DbdCallouts.App.Services;
using DbdCallouts.Core;
using DbdCallouts.Core.Settings;

namespace DbdCallouts.App.Windows;

/// <summary>"How it works", shown in the DBDMap window in place of the home view.</summary>
public partial class GuidePage : UserControl
{
    public event Action? BackRequested;

    public GuidePage(AppSettings settings)
    {
        InitializeComponent();
        var h = settings.Hotkeys;

        Step(1, Loc.T("Leave DBDMap running", "Laisse DBDMap lancé"),
                Loc.T("Closing its window doesn't quit it: DBDMap keeps running as an icon near the clock (click the ^ arrow if you don't see it). Click that icon to open the window again, right click for the menu.",
                      "Fermer sa fenêtre ne le quitte pas : DBDMap reste lancé, avec une icône près de l'horloge (clique sur la flèche ^ si tu ne la vois pas). Clique sur cette icône pour rouvrir la fenêtre, clic droit pour le menu."));
        Step(2, Loc.T("Game in Borderless windowed", "Jeu en fenêtré sans bordure"),
                Loc.T("In Dead by Daylight settings, Graphics, Display mode. Otherwise the map can't show over the game.",
                      "Dans les paramètres de Dead by Daylight, Graphismes, Mode d'affichage. Sinon la map ne peut pas s'afficher par-dessus."));
        Step(3, Loc.T("The map shows up by itself", "La map s'affiche toute seule"),
                Loc.T($"When the match starts, and it hides at the end. Not found? {Key(h.Search)} to search it.",
                      $"Au début de la partie, et elle se cache à la fin. Pas trouvée ? {Key(h.Search)} pour la chercher."));
        Step(4, Loc.T("Don't need it this match?", "Pas besoin de la map ?"),
                Loc.T($"Turn off the switch on the map preview, or press {Key(h.ToggleOverlay)}: the map stops showing up by itself until you turn it back on.",
                      $"Coupe l'interrupteur sur l'aperçu de la map, ou appuie sur {Key(h.ToggleOverlay)} : la map ne s'affiche plus toute seule jusqu'à ce que tu la réactives."));

        Shortcut(h.ToggleOverlay, ActionLabels.ToggleOverlay);
        Shortcut(h.Search, ActionLabels.Search);
        Shortcut(h.NextVariant, ActionLabels.NextVariant);
        Shortcut(h.EditMode, ActionLabels.EditMode);
        Shortcut(h.Redetect, ActionLabels.Redetect);
    }

    private static string Key(string gesture) =>
        string.IsNullOrWhiteSpace(gesture) ? Loc.T("the icon menu", "le menu de l'icône")
            : gesture.Replace("+", "⁠+⁠");

    private void Step(int number, string title, string text)
    {
        var badge = new Border
        {
            Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Margin = new Thickness(0, 1, 12, 0),
            VerticalAlignment = VerticalAlignment.Top, BorderThickness = new Thickness(1),
            Child = new TextBlock
            {
                Text = number.ToString(), FontSize = 11, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        };
        badge.SetResourceReference(Border.BackgroundProperty, "AccentSoftBrush");
        badge.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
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
            Style = (Style)FindResource("KeyCap"), MinWidth = 54, HorizontalAlignment = HorizontalAlignment.Left,
            Child = new TextBlock
            {
                Style = (Style)FindResource("KeyCapText"), Text = string.IsNullOrWhiteSpace(gesture) ? "-" : gesture,
            },
        };
        var row = new DockPanel();
        var key = new Border { Width = 68, Child = chip };
        DockPanel.SetDock(key, Dock.Left);
        row.Children.Add(key);
        row.Children.Add(new TextBlock { Text = label, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        KeysPanel.Children.Add(new Border
        {
            Style = (Style)FindResource(KeysPanel.Children.Count == 0 ? "RowFirst" : "Row"),
            Padding = new Thickness(10, 7, 10, 7),
            Child = row,
        });
    }

    private void OnBack(object sender, RoutedEventArgs e) => BackRequested?.Invoke();
}
