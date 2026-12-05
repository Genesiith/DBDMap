using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DbdCallouts.Core;
using DbdCallouts.Core.Catalog;

namespace DbdCallouts.App.Windows;

// The search lives in the DBDMap window: typing in the field swaps the preview for the results.
public partial class HomeWindow
{
    private const int ThumbWidth = 112;
    private const int RecentCount = 5;

    public sealed class SearchResult : INotifyPropertyChanged
    {
        public required MapEntry Map { get; init; }
        public required string Title { get; init; }
        public required string Subtitle { get; init; }
        public required string Badge { get; init; }

        private ImageSource? _thumb;
        public ImageSource? Thumb
        {
            get => _thumb;
            set { _thumb = value; PropertyChanged?.Invoke(this, new(nameof(Thumb))); }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    // Where the window goes back to when a search started from the shortcut ends: you were in the game, not here.
    private enum After { Stay, Minimize, Hide }

    private bool _searching;
    private After _after = After.Stay;

    public bool IsSearching => _searching;

    /// <summary>Called by the search shortcut before the window is shown: remembers what to give back afterwards.</summary>
    public void PrepareShortcutSearch()
    {
        _after = !IsVisible || WindowState == WindowState.Minimized ? After.Hide
               : !IsActive ? After.Minimize
               : After.Stay;
    }

    public void FocusSearch()
    {
        ShowHome();
        QueryBox.Focus();
        Keyboard.Focus(QueryBox);
        QueryBox.SelectAll();
    }

    private void EnterSearch()
    {
        if (_searching) return;
        _searching = true;
        if (HomePanel.ActualHeight <= 0) UpdateLayout();
        ResultsPanel.Height = Math.Max(180, HomePanel.ActualHeight + 22 - 12);
        HomePanel.Visibility = Visibility.Collapsed;
        SearchRow.Margin = new Thickness(0);
        ResultsPanel.Visibility = Visibility.Visible;
        SearchKey.Visibility = Visibility.Collapsed;
        EscKey.Visibility = Visibility.Visible;
        SearchBackButton.Visibility = Visibility.Visible;
        SettingsButton.Visibility = Visibility.Collapsed;
        RefreshResults();
    }

    public void EndSearch()
    {
        if (!_searching) return;
        _searching = false;
        QueryBox.Text = "";
        ResultsPanel.Visibility = Visibility.Collapsed;
        HomePanel.Visibility = Visibility.Visible;
        SearchRow.Margin = new Thickness(0, 22, 0, 0);
        EscKey.Visibility = Visibility.Collapsed;
        SearchBackButton.Visibility = Visibility.Collapsed;
        SettingsButton.Visibility = Visibility.Visible;
        Keyboard.ClearFocus();
        FocusManager.SetFocusedElement(this, this);
        Refresh();

        var after = _after;
        _after = After.Stay;
        if (after == After.Hide) Hide();
        else if (after == After.Minimize) WindowState = WindowState.Minimized;
    }

    private void OnSearchBoxClick(object sender, MouseButtonEventArgs e) => FocusSearch();
    private void OnQueryFocused(object sender, KeyboardFocusChangedEventArgs e) => EnterSearch();
    private void OnEscKey(object sender, MouseButtonEventArgs e) => EndSearch();
    private void OnSearchBack(object sender, RoutedEventArgs e) => EndSearch();

    private void OnHideMap(object sender, RoutedEventArgs e)
    {
        _app.HideMap();
        if (_searching) QueryBox.Focus();
    }
    private void OnQueryChanged(object sender, TextChangedEventArgs e) => RefreshResults();

    private void RefreshResults()
    {
        var typing = QueryBox.Text.Length > 0;
        IdleHint.Visibility = !typing && !_searching ? Visibility.Visible : Visibility.Collapsed;
        TypingHint.Visibility = !typing && _searching ? Visibility.Visible : Visibility.Collapsed;
        if (!_searching) return;

        var query = QueryBox.Text.Trim();
        var maps = query.Length > 0
            ? _app.Search.Search(query).Select(hit => hit.Map).ToList()
            : _app.RecentMaps().Take(RecentCount).ToList();
        var items = maps.Select(ToResult).ToList();

        Results.ItemsSource = items;
        Results.SelectedIndex = items.Count > 0 ? 0 : -1;
        Results.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ResultsHeading.Text = query.Length > 0 ? "Maps" : Loc.T("Recent", "Récentes");
        ResultsCount.Text = query.Length == 0 || items.Count == 0 ? ""
            : items.Count == 1 ? Loc.T("1 result", "1 résultat") : Loc.T($"{items.Count} results", $"{items.Count} résultats");
        ResultsHeading.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        EmptyPanel.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (query.Length > 0)
        {
            EmptyTitle.Text = Loc.T("No map found", "Aucune map trouvée");
            EmptyHint.Text = Loc.T("Check the spelling or try the realm name.", "Vérifie l'orthographe ou essaie le nom du royaume.");
        }
        else
        {
            EmptyTitle.Text = Loc.T("Type a map name", "Tape le nom d'une map");
            EmptyHint.Text = Loc.T("Or a realm: Coldwind, Badham, Hawkins... The maps you open show up here next time.",
                                   "Ou un royaume : Coldwind, Badham, Hawkins... Les maps que tu ouvres s'afficheront ici la prochaine fois.");
        }
    }

    private SearchResult ToResult(MapEntry map)
    {
        var language = _app.Settings.MapNameLanguage;
        var other = language == "fr" ? "en" : "fr";
        var otherName = map.DisplayName(other);
        var showOther = Loc.IsFrench || language == "fr";
        var path = _app.ImagePathFor(map);
        var item = new SearchResult
        {
            Map = map,
            Title = map.DisplayName(language),
            Subtitle = map.RealmEntry.DisplayName(language)
                       + (showOther && otherName != map.DisplayName(language) ? $" / {otherName}" : ""),
            Badge = path is null ? Loc.T("no image", "pas d'image") : "",
        };
        if (path is not null) LoadThumb(item, path);
        return item;
    }

    private async void LoadThumb(SearchResult item, string path)
    {
        item.Thumb = _app.Thumbnails.TryGet(path, ThumbWidth) ?? await _app.Thumbnails.GetAsync(path, ThumbWidth);
    }

    private void OnQueryKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape: EndSearch(); break;
            case Key.Down: MoveSelection(+1); break;
            case Key.Up: MoveSelection(-1); break;
            case Key.Enter: Choose(Results.SelectedItem as SearchResult); break;
            default: return;
        }
        e.Handled = true;
    }

    private void OnResultsKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Choose(Results.SelectedItem as SearchResult);
        else if (e.Key == Key.Escape) EndSearch();
        else return;
        e.Handled = true;
    }

    private void MoveSelection(int delta)
    {
        if (Results.Items.Count == 0) return;
        Results.SelectedIndex = (Results.SelectedIndex + delta + Results.Items.Count) % Results.Items.Count;
        Results.ScrollIntoView(Results.SelectedItem);
    }

    private void OnResultClicked(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(Results, source) is ListBoxItem)
            Choose(Results.SelectedItem as SearchResult);
    }

    private void Choose(SearchResult? item)
    {
        if (item is null) return;
        _app.ShowMap(item.Map, auto: false, "recherche manuelle");
        _app.RecordSearch(item.Map);
        EndSearch();
    }

    // Typing anywhere in the window starts a search, Ctrl+F too.
    private void OnTypeAnywhere(object sender, TextCompositionEventArgs e)
    {
        if (QueryBox.IsKeyboardFocusWithin || ThemePopup.IsOpen || IsOnPage || e.Text.Length == 0) return;
        var c = e.Text[0];
        if (char.IsControl(c) || char.IsWhiteSpace(c)) return;
        FocusSearch();
        QueryBox.Text = e.Text;
        QueryBox.CaretIndex = QueryBox.Text.Length;
        e.Handled = true;
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            FocusSearch();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && _searching)
        {
            EndSearch();
            e.Handled = true;
        }
        // Esc leaves Settings or the guide, unless a shortcut box or a list is waiting for it.
        else if (e.Key == Key.Escape && IsOnPage && !ThemePopup.IsOpen
                 && PageHost.Content is not SettingsPage { IsEditingHotkey: true }
                 && Keyboard.FocusedElement is not ComboBoxItem && (Keyboard.FocusedElement as ComboBox)?.IsDropDownOpen != true)
        {
            ShowHome();
            e.Handled = true;
        }
    }

    // Left the window without choosing (clicked back in the game): the search that came from the shortcut ends.
    private void OnDeactivatedDuringSearch()
    {
        if (_searching && _after != After.Stay) EndSearch();
    }

    /// <summary>For the screenshots of the interface: opens the search with this text.</summary>
    public void RenderSearch(string text)
    {
        EnterSearch();
        QueryBox.Text = text;
        RefreshResults();
    }
}
