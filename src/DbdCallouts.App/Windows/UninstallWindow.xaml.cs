using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Shapes = System.Windows.Shapes;
using DbdCallouts.App.Services;
using DbdCallouts.Core;

namespace DbdCallouts.App.Windows;

/// <summary>
/// Désinstallation (« DBDMap.exe --uninstall », lancé depuis la liste des applications de Windows) :
/// une confirmation, puis chaque étape s'affiche avec une coche quand elle est faite.
/// </summary>
public partial class UninstallWindow : Window
{
    private static readonly Brush DoneBrush = Frozen(Color.FromRgb(0x3F, 0xB9, 0x50));

    private readonly bool _preview;
    private bool _running;
    private bool _finished;

    /// <param name="preview">Outil de dev (captures) : montre les étapes sans rien supprimer.</param>
    public UninstallWindow(bool preview = false)
    {
        InitializeComponent();
        _preview = preview;

        WindowTitle.Text = Loc.T("Uninstall DBDMap", "Désinstaller DBDMap");
        Heading.Text = Loc.T("Uninstall DBDMap?", "Désinstaller DBDMap ?");
        Intro.Text = Loc.T("DBDMap will be removed from this PC: its shortcut, Start with Windows and its files.",
                           "DBDMap va être retiré de ce PC : son raccourci, le lancement avec Windows et ses fichiers.");
        RemoveSettingsLabel.Text = Loc.T("Also delete my settings", "Supprimer aussi mes réglages");
        RemoveSettingsHint.Text = Loc.T("Keep them if you plan to install DBDMap again later.",
                                        "Garde-les si tu comptes réinstaller DBDMap plus tard.");
        CancelButton.Content = Loc.T("Cancel", "Annuler");
        UninstallButton.Content = Loc.T("Uninstall", "Désinstaller");
        DoneButton.Content = Loc.T("Close", "Fermer");
    }

    private async void OnUninstall(object sender, RoutedEventArgs e) => await RunAsync();

    /// <summary>Lance les étapes une par une, avec leur état à l'écran.</summary>
    public async Task RunAsync()
    {
        if (_running || _finished) return;
        _running = true;
        Heading.Text = Loc.T("Uninstalling...", "Désinstallation...");
        Intro.Visibility = Visibility.Collapsed;
        ConfirmPanel.Visibility = Visibility.Collapsed;
        CancelButton.Visibility = Visibility.Collapsed;
        UninstallButton.Visibility = Visibility.Collapsed;
        CloseButton.Visibility = Visibility.Collapsed;
        StepsGroup.Visibility = Visibility.Visible;

        var steps = Uninstaller.Steps(RemoveSettingsBox.IsChecked == true).ToList();
        var filesLabel = Loc.T("Delete the DBDMap files", "Supprimer les fichiers de DBDMap");
        var rows = steps.Select(s => AddRow(s.Label)).ToList();
        rows.Add(AddRow(filesLabel));
        var failures = 0;

        for (var i = 0; i < steps.Count; i++)
        {
            rows[i].SetRunning();
            await Task.Delay(250); // pour qu'on voie chaque étape passer
            try
            {
                if (!_preview)
                {
                    var step = steps[i];
                    await Task.Run(step.Run);
                    Log.Info("Désinstallation OK : " + step.Label);
                }
                rows[i].SetDone();
            }
            catch (Exception ex)
            {
                Log.Error("Désinstallation échec : " + steps[i].Label, ex);
                failures++;
                rows[i].SetFailed(ex.Message);
            }
        }

        // L'exe ne peut pas s'effacer lui-même : ses fichiers partent quand cette fenêtre se ferme.
        rows[^1].SetDone(Loc.T("When you close this window.", "À la fermeture de cette fenêtre."));

        _running = false;
        _finished = true;
        Heading.Text = failures == 0
            ? Loc.T("DBDMap is uninstalled", "DBDMap est désinstallé")
            : Loc.T("Uninstall finished with errors", "Désinstallation terminée avec des erreurs");
        DoneNote.Text = failures == 0
            ? Loc.T("Thanks for using DBDMap.", "Merci d'avoir utilisé DBDMap.")
            : Loc.T("The steps marked in red could not be done. You can do them by hand or try again.",
                    "Les étapes en rouge n'ont pas pu être faites. Tu peux les faire à la main ou réessayer.");
        DoneNote.Visibility = Visibility.Visible;
        DoneButton.Visibility = Visibility.Visible;
        CloseButton.Visibility = Visibility.Visible;
        DoneButton.Focus();
    }

    private StepRow AddRow(string label)
    {
        var row = new StepRow(label, (Style)FindResource(StepsPanel.Children.Count == 0 ? "RowFirst" : "Row"),
                              (Style)FindResource("MutedText"), (Brush)FindResource("BorderBrush"), (Brush)FindResource("AccentHotBrush"));
        StepsPanel.Children.Add(row.Element);
        return row;
    }

    private void OnClose(object sender, RoutedEventArgs e)
    {
        if (_running) return;
        if (_finished && !_preview)
        {
            try { Uninstaller.ScheduleFileDeletion(); }
            catch (Exception ex) { Log.Error("Suppression des fichiers impossible", ex); }
        }
        Close();
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    /// <summary>Une ligne d'étape : un rond (à faire), un rond rouge (en cours), une coche (fait) ou une croix (échec).</summary>
    private sealed class StepRow
    {
        private readonly Grid _icon = new() { Width = 16, Height = 16, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top };
        private readonly TextBlock _label;
        private readonly TextBlock _detail;
        private readonly Brush _pending;
        private readonly Brush _running;

        public Border Element { get; }

        public StepRow(string label, Style rowStyle, Style mutedStyle, Brush pending, Brush running)
        {
            _pending = pending;
            _running = running;
            _label = new TextBlock { Text = label, FontSize = 13, Foreground = (Brush)Application.Current.FindResource("MutedBrush") };
            _detail = new TextBlock { Style = mutedStyle, Margin = new Thickness(0, 2, 0, 0), Visibility = Visibility.Collapsed };
            var text = new StackPanel();
            text.Children.Add(_label);
            text.Children.Add(_detail);
            var line = new DockPanel();
            DockPanel.SetDock(_icon, Dock.Left);
            line.Children.Add(_icon);
            line.Children.Add(text);
            Element = new Border { Style = rowStyle, Padding = new Thickness(16, 10, 16, 10), Child = line };
            SetIcon(Circle(_pending));
        }

        public void SetRunning()
        {
            _label.Foreground = (Brush)Application.Current.FindResource("TextBrush");
            SetIcon(Circle(_running));
        }

        public void SetDone(string? detail = null)
        {
            _label.Foreground = (Brush)Application.Current.FindResource("TextBrush");
            SetIcon(Mark("M 2.5,8.5 L 6.5,12.5 L 13.5,4", DoneBrush));
            ShowDetail(detail);
        }

        public void SetFailed(string message)
        {
            _label.Foreground = (Brush)Application.Current.FindResource("TextBrush");
            SetIcon(Mark("M 4,4 L 12,12 M 12,4 L 4,12", (Brush)Application.Current.FindResource("AccentHotBrush")));
            ShowDetail(message);
        }

        private void ShowDetail(string? detail)
        {
            _detail.Text = detail ?? "";
            _detail.Visibility = string.IsNullOrEmpty(detail) ? Visibility.Collapsed : Visibility.Visible;
        }

        private void SetIcon(UIElement shape)
        {
            _icon.Children.Clear();
            _icon.Children.Add(shape);
        }

        private static Shapes.Ellipse Circle(Brush stroke) =>
            new() { Width = 12, Height = 12, Stroke = stroke, StrokeThickness = 1.6, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

        private static Shapes.Path Mark(string data, Brush stroke) => new()
        {
            Data = Geometry.Parse(data), Stroke = stroke, StrokeThickness = 1.9,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
        };
    }
}
