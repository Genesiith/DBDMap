using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DbdCallouts.App.Services;
using DbdCallouts.Core;

namespace DbdCallouts.App.Windows;

/// <summary>Maps played on this PC, shown in the DBDMap window in place of the home view.</summary>
public partial class StatsPage : UserControl
{
    private const int TopCount = 6;

    private readonly AppController _app;
    private bool _confirmReset;

    public event Action? BackRequested;

    public StatsPage(AppController app)
    {
        InitializeComponent();
        _app = app;
        _app.StatsChanged += OnStatsChanged;
        Fill();
    }

    /// <summary>The page is closed: stop following the numbers.</summary>
    public void Leave() => _app.StatsChanged -= OnStatsChanged;

    private void OnStatsChanged() => Dispatcher.BeginInvoke(Fill);

    private CultureInfo Culture => Loc.IsFrench ? CultureInfo.GetCultureInfo("fr-FR") : CultureInfo.GetCultureInfo("en-GB");

    private void Fill()
    {
        var stats = _app.Stats;
        var language = _app.Settings.MapNameLanguage;

        SinceText.Text = Loc.T($"Since {stats.Since.ToString("d MMMM yyyy", Culture)}", $"Depuis le {stats.Since.ToString("d MMMM yyyy", Culture)}");
        PlayedValue.Text = stats.MatchesPlayed.ToString(Culture);
        PlayedLabel.Text = Loc.T(stats.MatchesPlayed == 1 ? "match counted" : "matches counted",
                                 stats.MatchesPlayed > 1 ? "parties comptées" : "partie comptée");
        SeenValue.Text = stats.MapsSeen.ToString(Culture);
        SeenLabel.Text = Loc.T(stats.MapsSeen == 1 ? "different map" : "different maps",
                               stats.MapsSeen > 1 ? "maps différentes" : "map différente");
        SearchedValue.Text = stats.Searches.ToString(Culture);
        SearchedLabel.Text = Loc.T(stats.Searches == 1 ? "map searched" : "maps searched",
                                   stats.Searches > 1 ? "maps cherchées" : "map cherchée");

        TopPanel.Children.Clear();
        var top = stats.TopPlayed(TopCount);
        EmptyPanel.Visibility = top.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (top.Count == 0)
        {
            EmptyTitle.Text = Loc.T("No match counted yet", "Aucune partie comptée pour l'instant");
            EmptyHint.Text = _app.Settings.Detection.Enabled
                ? Loc.T("Play a match: the map read at the start will show up here.",
                        "Lance une partie : la map lue au début apparaîtra ici.")
                : Loc.T("Automatic detection is off, so matches aren't counted. Turn it on in Settings.",
                        "La détection automatique est désactivée, donc les parties ne sont pas comptées. Réactive-la dans les Réglages.");
        }
        var most = top.Count > 0 ? top[0].Count.Played : 1;
        foreach (var (id, count) in top)
        {
            var map = _app.Catalog.FindMap(id);
            TopPanel.Children.Add(Row(map?.DisplayName(language) ?? id, map?.RealmEntry?.DisplayName(language) ?? "",
                                      count.Played, most, count.LastPlayed));
        }

        _confirmReset = false;
        ResetButton.Content = Loc.T("Reset", "Remettre à zéro");
        ResetButton.IsEnabled = stats.MatchesPlayed + stats.Searches > 0;
    }

    // One map: its name and realm, a bar as long as its share of the most played map, the number at the end.
    private FrameworkElement Row(string name, string realm, int played, int most, DateTime? last)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 10), Background = Brushes.Transparent };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });

        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 12, 0) };
        names.Children.Add(new TextBlock { Text = name, FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        if (realm.Length > 0)
        {
            var realmText = new TextBlock { Text = realm, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis };
            realmText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            names.Children.Add(realmText);
        }
        grid.Children.Add(names);

        // The bar: a quiet track, the filled part in the accent colour, rounded ends.
        var track = new Border { Height = 8, CornerRadius = new CornerRadius(4), VerticalAlignment = VerticalAlignment.Center };
        track.SetResourceReference(Border.BackgroundProperty, "SunkenBrush");
        var fill = new Border { Height = 8, CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left };
        fill.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
        var bar = new Grid { VerticalAlignment = VerticalAlignment.Center };
        bar.Children.Add(track);
        bar.Children.Add(fill);
        var share = (double)played / most;
        bar.SizeChanged += (_, e) => fill.Width = Math.Max(8, e.NewSize.Width * share);
        Grid.SetColumn(bar, 1);
        grid.Children.Add(bar);

        var value = new TextBlock
        {
            Text = played.ToString(Culture), FontSize = 13, FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(value, 2);
        grid.Children.Add(value);

        var matches = Loc.T(played == 1 ? "1 match" : $"{played} matches", played == 1 ? "1 partie" : $"{played} parties");
        grid.ToolTip = last is { } day
            ? Loc.T($"{name}: {matches}, last on {day.ToString("d MMMM", Culture)}", $"{name} : {matches}, la dernière le {day.ToString("d MMMM", Culture)}")
            : Loc.T($"{name}: {matches}", $"{name} : {matches}");
        return grid;
    }

    // Two clicks: the first asks, the second clears everything.
    private void OnReset(object sender, RoutedEventArgs e)
    {
        if (!_confirmReset)
        {
            _confirmReset = true;
            ResetButton.Content = Loc.T("Click again to reset", "Clique encore pour confirmer");
            return;
        }
        _app.ResetStats();
    }

    private void OnBack(object sender, RoutedEventArgs e) => BackRequested?.Invoke();
}
