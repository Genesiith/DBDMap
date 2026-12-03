using System.Windows;
using System.Windows.Input;
using DbdCallouts.Core.Catalog;
using DbdCallouts.Core.Matching;

namespace DbdCallouts.App.Windows;

/// <summary>Barre de recherche manuelle : quelques lettres, flèches, Entrée.</summary>
public partial class SearchWindow : Window
{
    private const int ThumbWidth = 112; // pixels décodés (affichée en 56 px : nette sur écran 200 %)

    public sealed class ResultItem : System.ComponentModel.INotifyPropertyChanged
    {
        public required MapEntry Map { get; init; }
        public required string Title { get; init; }
        public required string Subtitle { get; init; }
        public required string Badge { get; init; }

        private System.Windows.Media.ImageSource? _thumb;
        public System.Windows.Media.ImageSource? Thumb
        {
            get => _thumb;
            set { _thumb = value; PropertyChanged?.Invoke(this, new(nameof(Thumb))); }
        }

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    private readonly Func<MapSearch> _search;
    private readonly Func<string> _language;
    private readonly Func<MapEntry, string?> _imagePath;
    private readonly Services.ThumbnailCache _thumbnails;
    private bool _closing;

    /// <summary>Map choisie par l'utilisateur.</summary>
    public event Action<MapEntry>? MapChosen;

    public SearchWindow(Func<MapSearch> search, Func<string> language, Func<MapEntry, string?> imagePath,
        Services.ThumbnailCache thumbnails)
    {
        InitializeComponent();
        _search = search;
        _language = language;
        _imagePath = imagePath;
        _thumbnails = thumbnails;
        Deactivated += (_, _) => Dismiss();
    }

    public void Open()
    {
        _closing = false;
        QueryBox.Text = "";
        Refresh();

        var work = SystemParameters.WorkArea;
        Left = work.Left + (work.Width - Width) / 2;
        Top = work.Top + work.Height * 0.16;

        Show();
        Activate();      // la recherche a besoin du clavier : c'est le seul moment où l'appli prend le focus
        QueryBox.Focus();
        Keyboard.Focus(QueryBox);
    }

    private void Dismiss()
    {
        if (_closing || !IsVisible) return;
        _closing = true;
        Hide(); // Windows redonne alors la main à la fenêtre précédente (le jeu)
    }

    private void OnQueryChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        Placeholder.Visibility = QueryBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var language = _language();
        var other = language == "fr" ? "en" : "fr";

        var items = _search().Search(QueryBox.Text).Select(hit =>
        {
            var map = hit.Map;
            var otherName = map.DisplayName(other);
            // Le nom dans l'autre langue n'aide que les francophones (jeu en anglais, ou l'inverse).
            var showOther = Core.Loc.IsFrench || language == "fr";
            var subtitle = map.RealmEntry.DisplayName(language)
                           + (showOther && otherName != map.DisplayName(language) ? $" / {otherName}" : "");
            var path = _imagePath(map);
            var item = new ResultItem
            {
                Map = map,
                Title = map.DisplayName(language),
                Subtitle = subtitle,
                Badge = path is null ? Core.Loc.T("no image", "pas d'image") : "",
            };
            if (path is not null) LoadThumb(item, path);
            return item;
        }).ToList();

        Results.ItemsSource = items;
        Results.SelectedIndex = items.Count > 0 ? 0 : -1;

        var hasQuery = QueryBox.Text.Trim().Length > 0;
        ResultsPanel.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ResultsCount.Text = items.Count == 1
            ? Core.Loc.T("1 result", "1 résultat")
            : Core.Loc.T($"{items.Count} results", $"{items.Count} résultats");
        EmptyPanel.Visibility = hasQuery && items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Separator.Visibility = hasQuery ? Visibility.Visible : Visibility.Collapsed;
        ClearButton.Visibility = QueryBox.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnClear(object sender, RoutedEventArgs e)
    {
        QueryBox.Text = "";
        QueryBox.Focus();
    }

    /// <summary>Vignette tout de suite si elle est prête, sinon dès qu'elle est décodée (sans bloquer la frappe).</summary>
    private async void LoadThumb(ResultItem item, string path)
    {
        item.Thumb = _thumbnails.TryGet(path, ThumbWidth);
        if (item.Thumb is null) item.Thumb = await _thumbnails.GetAsync(path, ThumbWidth);
    }

    private void OnQueryKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                Dismiss();
                e.Handled = true;
                break;
            case Key.Down:
                Move(+1);
                e.Handled = true;
                break;
            case Key.Up:
                Move(-1);
                e.Handled = true;
                break;
            case Key.Enter:
                Choose(Results.SelectedItem as ResultItem);
                e.Handled = true;
                break;
        }
    }

    private void Move(int delta)
    {
        if (Results.Items.Count == 0) return;
        Results.SelectedIndex = (Results.SelectedIndex + delta + Results.Items.Count) % Results.Items.Count;
        Results.ScrollIntoView(Results.SelectedItem);
    }

    private void OnResultClicked(object sender, MouseButtonEventArgs e) => Choose(Results.SelectedItem as ResultItem);

    private void Choose(ResultItem? item)
    {
        if (item is null) return;
        Dismiss();
        MapChosen?.Invoke(item.Map);
    }
}
