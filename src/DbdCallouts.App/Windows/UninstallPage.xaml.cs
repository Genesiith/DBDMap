using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Shapes = System.Windows.Shapes;
using DbdCallouts.App.Services;
using DbdCallouts.Core;

namespace DbdCallouts.App.Windows;

/// <summary>
/// Uninstalling DBDMap: in the DBDMap window (from Settings), or in a window of its own when started from the
/// Windows app list while DBDMap isn't running.
/// </summary>
public partial class UninstallPage : UserControl
{
    private static readonly Brush DoneBrush = Frozen(Color.FromRgb(0x3F, 0xB9, 0x50));

    private readonly bool _inApp;
    private readonly bool _preview;
    private readonly Action? _prepare;
    private bool _running;

    /// <summary>"Cancel" or back: nothing was done.</summary>
    public event Action? Cancelled;

    /// <summary>Uninstalled and "Close" clicked: the files are deleted once DBDMap has quit.</summary>
    public event Action? Finished;

    public bool IsFinished { get; private set; }
    public bool IsRunning => _running;

    /// <param name="inApp">Shown in the running DBDMap window.</param>
    /// <param name="prepare">Called first, in the DBDMap window: stops detection, shortcuts and saving.</param>
    public UninstallPage(bool inApp, Action? prepare = null, bool preview = false)
    {
        InitializeComponent();
        _inApp = inApp;
        _prepare = prepare;
        _preview = preview;

        BackButton.Visibility = inApp ? Visibility.Visible : Visibility.Collapsed;
        Heading.Text = Loc.T("Uninstall DBDMap?", "Désinstaller DBDMap ?");
        Intro.Text = Loc.T("DBDMap will be removed from this PC: its shortcut, Start with Windows and its files.",
                           "DBDMap va être retiré de ce PC : son raccourci, le lancement avec Windows et ses fichiers.");
        DoneButton.Content = inApp ? Loc.T("Close DBDMap", "Fermer DBDMap") : Loc.T("Close", "Fermer");
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        if (_running || IsFinished) return;
        Cancelled?.Invoke();
    }

    private void OnDone(object sender, RoutedEventArgs e) => Finished?.Invoke();

    private async void OnUninstall(object sender, RoutedEventArgs e) => await RunAsync();

    public async Task RunAsync()
    {
        if (_running || IsFinished) return;
        _running = true;
        Heading.Text = Loc.T("Uninstalling...", "Désinstallation...");
        BackButton.Visibility = Visibility.Collapsed;
        Intro.Visibility = Visibility.Collapsed;
        ConfirmPanel.Visibility = Visibility.Collapsed;
        CancelButton.Visibility = Visibility.Collapsed;
        UninstallButton.Visibility = Visibility.Collapsed;
        StepsGroup.Visibility = Visibility.Visible;

        if (!_preview) _prepare?.Invoke();
        var steps = Uninstaller.Steps(RemoveSettingsBox.IsChecked == true, _inApp).ToList();
        var rows = steps.Select(s => AddRow(s.Label)).ToList();
        rows.Add(AddRow(Loc.T("Delete the DBDMap files", "Supprimer les fichiers de DBDMap")));
        var failures = 0;

        for (var i = 0; i < steps.Count; i++)
        {
            rows[i].SetRunning();
            await Task.Delay(250);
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

        rows[^1].SetDone(_inApp
            ? Loc.T("When DBDMap closes.", "À la fermeture de DBDMap.")
            : Loc.T("When you close this window.", "À la fermeture de cette fenêtre."));

        _running = false;
        IsFinished = true;
        Heading.Text = failures == 0
            ? Loc.T("DBDMap is uninstalled", "DBDMap est désinstallé")
            : Loc.T("Uninstall finished with errors", "Désinstallation terminée avec des erreurs");
        DoneNote.Text = failures == 0
            ? Loc.T("Thanks for using DBDMap.", "Merci d'avoir utilisé DBDMap.")
            : Loc.T("The steps marked in red could not be done. You can do them by hand or try again.",
                    "Les étapes en rouge n'ont pas pu être faites. Tu peux les faire à la main ou réessayer.");
        DoneNote.Visibility = Visibility.Visible;
        DoneButton.Visibility = Visibility.Visible;
        DoneButton.Focus();
    }

    private StepRow AddRow(string label)
    {
        var row = new StepRow(label, (Style)FindResource(StepsPanel.Children.Count == 0 ? "RowFirst" : "Row"),
                              (Style)FindResource("MutedText"), (Brush)FindResource("BorderBrush"), (Brush)FindResource("AccentHotBrush"));
        StepsPanel.Children.Add(row.Element);
        return row;
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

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
