using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DbdCallouts.App.Services;
using DbdCallouts.Core;

namespace DbdCallouts.App.Windows;

// The "Theme" button of the footer: background (black, white, gradient) and accent colour, applied at once and saved.
public partial class HomeWindow
{
    private DateTime _themeClosedAt;
    private bool _themeBuilt;

    private void OnThemeButton(object sender, RoutedEventArgs e)
    {
        // The click that closed the popup (outside it, on this button) must not open it again.
        if (DateTime.UtcNow - _themeClosedAt < TimeSpan.FromMilliseconds(250)) return;
        BuildThemeChoices();
        ThemePopup.IsOpen = true;
        Dispatcher.BeginInvoke(() => CheckedChoice()?.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void OnThemePopupClosed(object? sender, EventArgs e) => _themeClosedAt = DateTime.UtcNow;

    private void OnThemePopupKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        ThemePopup.IsOpen = false;
        ThemeButton.Focus();
        e.Handled = true;
    }

    private RadioButton? CheckedChoice() =>
        AccentChoices.Children.OfType<RadioButton>().FirstOrDefault(r => r.IsChecked == true);

    private void BuildThemeChoices()
    {
        if (!_themeBuilt)
        {
            _themeBuilt = true;
            foreach (var background in ThemeService.Backgrounds)
            {
                if (background.Id.StartsWith("glass") && !ThemeService.GlassSupported) continue;
                var choice = new RadioButton { Tag = background.Id, GroupName = "ThemeBackground", Style = (Style)FindResource("ThemeTile") };
                AutomationProperties.SetName(choice, background.Name);
                choice.Checked += (_, _) =>
                {
                    if (_syncingTheme) return;
                    // Still locked: ask for the code instead, the current background stays chosen.
                    if (!ThemeService.IsAvailable(background))
                    {
                        BuildThemeChoices();
                        _unlockTarget = background.Id;
                        ShowUnlock();
                        return;
                    }
                    SetTheme(background.Id, ThemeService.AccentId);
                };
                BackgroundChoices.Children.Add(choice);
            }
            foreach (var accent in ThemeService.Accents)
            {
                var choice = new RadioButton
                {
                    Tag = accent.Id,
                    GroupName = "ThemeAccent",
                    Style = (Style)FindResource("Swatch"),
                    Background = new SolidColorBrush(accent.Base),
                    ToolTip = accent.Name,
                };
                AutomationProperties.SetName(choice, accent.Name);
                choice.Checked += (_, _) => SetTheme(ThemeService.BackgroundId, accent.Id);
                AccentChoices.Children.Add(choice);
            }
        }
        _syncingTheme = true;
        foreach (var r in BackgroundChoices.Children.OfType<RadioButton>())
        {
            r.IsChecked = (string)r.Tag == ThemeService.BackgroundId;
            var b = ThemeService.Backgrounds.First(x => x.Id == (string)r.Tag);
            var locked = !ThemeService.IsAvailable(b);
            r.Content = locked ? Locked(Thumbnail(b.Id)) : Thumbnail(b.Id);
            r.ToolTip = (locked, b.Seasonal) switch
            {
                (true, true) => Loc.T("Christmas theme: open to everyone from December 1st to January 6th, or with a code",
                                      "Thème de Noël : ouvert à tous du 1er décembre au 6 janvier, ou avec un code"),
                (true, false) => Loc.T("Reserved theme: unlock it with a code", "Thème réservé : à débloquer avec un code"),
                (false, true) => Loc.T("Christmas theme, with falling snow", "Thème de Noël, avec de la neige qui tombe"),
                _ => null,
            };
        }
        foreach (var r in AccentChoices.Children.OfType<RadioButton>()) r.IsChecked = (string)r.Tag == ThemeService.AccentId;
        AccentName.Text = ThemeService.Accents.First(a => a.Id == ThemeService.AccentId).Name;
        _syncingTheme = false;
    }

    // A reserved background not unlocked yet: its thumbnail dimmed, with a padlock.
    private static FrameworkElement Locked(FrameworkElement thumbnail)
    {
        var grid = new Grid();
        grid.Children.Add(thumbnail);
        grid.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(7), Background = new SolidColorBrush(Color.FromArgb(0x8C, 0x08, 0x08, 0x0A)),
            Child = new TextBlock
            {
                Text = "", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 16,
                Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        });
        return grid;
    }

    private string _unlockTarget = "glass-gradient";

    private void ShowUnlock()
    {
        UnlockPanel.Visibility = Visibility.Visible;
        UnlockError.Visibility = Visibility.Collapsed;
        CodeBox.Focus();
    }

    private void OnCodeKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        OnUnlock(sender, e);
        e.Handled = true;
    }

    private void OnUnlock(object sender, RoutedEventArgs e)
    {
        if (!ThemeUnlock.IsValid(CodeBox.Text))
        {
            UnlockError.Visibility = Visibility.Visible;
            CodeBox.SelectAll();
            CodeBox.Focus();
            return;
        }
        ThemeService.ReservedUnlocked = true;
        _app.Settings.ThemeCode = CodeBox.Text.Trim();
        UnlockPanel.Visibility = Visibility.Collapsed;
        CodeBox.Text = "";
        Log.Info("Thème réservé débloqué.");
        SetTheme(_unlockTarget, ThemeService.AccentId);
        BuildThemeChoices();
    }

    // The DBDMap window drawn small in this background and the current colour: a map card with its switch, a text column, the search bar.
    private static FrameworkElement Thumbnail(string background)
    {
        var (surface, line, edge) = ThemeService.PreviewColors(background);
        var accent = ThemeService.AccentColor;
        Brush B(Color c) => new SolidColorBrush(c);
        Border Bar(double width, double height, Color c, double radius = 1.5) =>
            new() { Width = width, Height = height, Background = B(c), CornerRadius = new CornerRadius(radius), HorizontalAlignment = HorizontalAlignment.Left };

        var card = new Border
        {
            Width = 30, Height = 24, CornerRadius = new CornerRadius(3), Background = B(surface),
            BorderBrush = B(edge), BorderThickness = new Thickness(0.75),
            Child = new Border
            {
                Width = 9, Height = 5, CornerRadius = new CornerRadius(2.5), Background = B(accent),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(3, 0, 0, 3),
            },
        };
        var text = new StackPanel { Margin = new Thickness(6, 2, 0, 0) };
        text.Children.Add(Bar(8, 3, accent));
        text.Children.Add(Bar(24, 4, line));
        text.Children.Add(Bar(18, 3, line));
        foreach (FrameworkElement bar in text.Children) bar.Margin = new Thickness(0, 0, 0, 3);

        var top = new StackPanel { Orientation = Orientation.Horizontal };
        top.Children.Add(card);
        top.Children.Add(text);

        var content = new StackPanel { Margin = new Thickness(7, 7, 7, 0) };
        content.Children.Add(top);
        content.Children.Add(new Border
        {
            Height = 8, Margin = new Thickness(0, 5, 0, 0), CornerRadius = new CornerRadius(2.5), Background = B(surface),
            BorderBrush = B(edge), BorderThickness = new Thickness(0.75),
        });
        if (background == "christmas")
        {
            // A few snowflakes over the drawing.
            var snow = new Canvas { IsHitTestVisible = false };
            foreach (var (x, y, d) in new[] { (8.0, 6.0, 2.5), (30, 3, 2), (52, 9, 3), (66, 2, 2), (19, 30, 2), (60, 26, 2.5), (42, 38, 2) })
            {
                var flake = new System.Windows.Shapes.Ellipse { Width = d, Height = d, Fill = new SolidColorBrush(Color.FromArgb(0xD0, 0xFF, 0xFF, 0xFF)) };
                Canvas.SetLeft(flake, x);
                Canvas.SetTop(flake, y);
                snow.Children.Add(flake);
            }
            var layered = new Grid();
            layered.Children.Add(content);
            layered.Children.Add(snow);
            return Frame(layered);
        }
        return Frame(content);

        Border Frame(UIElement inside) => new()
        {
            Width = 78, Height = 54, CornerRadius = new CornerRadius(7), ClipToBounds = true,
            Background = background.StartsWith("glass") ? GlassSample(accent, background == "glass-gradient") : ThemeService.PanelBrushFor(background, accent),
            BorderBrush = B(line), BorderThickness = new Thickness(1),
            Child = inside,
        };
    }

    // What the glass looks like over a wallpaper: soft blurred colours under a dark veil.
    private static Brush GlassSample(Color accent, bool tinted = false)
    {
        var veil = Color.FromRgb(0x1C, 0x1C, 0x22);
        if (tinted)
            return new LinearGradientBrush(new GradientStopCollection
            {
                new(ThemeService.Mix(accent, veil, 0.3), 0),
                new(ThemeService.Mix(accent, veil, 0.65), 0.5),
                new(ThemeService.Mix(Color.FromRgb(0x4A, 0x6F, 0x9E), veil, 0.6), 1),
            }, new System.Windows.Point(0, 0), new System.Windows.Point(1, 1));
        return new LinearGradientBrush(new GradientStopCollection
        {
            new(ThemeService.Mix(Color.FromRgb(0x4A, 0x6F, 0x9E), veil, 0.55), 0),
            new(ThemeService.Mix(accent, veil, 0.7), 0.5),
            new(ThemeService.Mix(Color.FromRgb(0x5E, 0x8C, 0x7A), veil, 0.6), 1),
        }, new System.Windows.Point(0, 1), new System.Windows.Point(1, 0));
    }

    private bool _syncingTheme;

    private void SetTheme(string background, string accent)
    {
        if (_syncingTheme || (background == ThemeService.BackgroundId && accent == ThemeService.AccentId)) return;
        // A colour change alone keeps the saved background, even one not open right now (Christmas after the season).
        var backgroundChanged = background != ThemeService.BackgroundId;
        ThemeFade.Apply(background, accent);
        if (backgroundChanged) _app.Settings.ThemeBackground = ThemeService.BackgroundId;
        _app.Settings.ThemeAccent = ThemeService.AccentId;
        _app.SettingsChanged();
        BuildThemeChoices();
        Refresh();
    }

    /// <summary>For the screenshots of the interface: the theme picker, laid out on its own.</summary>
    public FrameworkElement RenderThemePicker()
    {
        BuildThemeChoices();
        ThemePanel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        ThemePanel.Arrange(new Rect(ThemePanel.DesiredSize));
        ThemePanel.UpdateLayout();
        return ThemePanel;
    }
}
