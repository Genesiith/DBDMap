using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;

namespace DbdCallouts.App.Services;

/// <summary>
/// Changes the theme with a short cross-fade: each open DBDMap window is covered by a picture of itself in the old
/// colours, which then fades away over the new ones.
/// </summary>
public static class ThemeFade
{
    private static readonly Duration Length = TimeSpan.FromMilliseconds(320);

    public static void Apply(string background, string accent)
    {
        var covers = new List<(AdornerLayer Layer, Adorner Cover)>();
        foreach (Window window in Application.Current.Windows)
        {
            if (!window.IsVisible || window.WindowState == WindowState.Minimized || WindowChrome.GetWindowChrome(window) is null) continue;
            if (window.Content is not FrameworkElement root || root.ActualWidth < 1 || AdornerLayer.GetAdornerLayer(root) is not { } layer) continue;
            var cover = new Cover(root, Picture(root));
            layer.Add(cover);
            covers.Add((layer, cover));
        }

        ThemeService.Apply(background, accent);

        foreach (var (layer, cover) in covers)
        {
            var fade = new DoubleAnimation(1, 0, Length) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } };
            fade.Completed += (_, _) => layer.Remove(cover);
            cover.BeginAnimation(UIElement.OpacityProperty, fade);
        }
    }

    // A frozen copy of the window as it looks now, at the screen's real resolution so it stays sharp.
    private static ImageSource Picture(FrameworkElement root)
    {
        var dpi = VisualTreeHelper.GetDpi(root);
        var width = (int)Math.Ceiling(root.ActualWidth * dpi.DpiScaleX);
        var height = (int)Math.Ceiling(root.ActualHeight * dpi.DpiScaleY);
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(width, height, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            dc.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private sealed class Cover : Adorner
    {
        private readonly ImageSource _picture;

        public Cover(UIElement root, ImageSource picture) : base(root)
        {
            _picture = picture;
            IsHitTestVisible = false;
        }

        protected override void OnRender(DrawingContext dc) =>
            dc.DrawImage(_picture, new Rect(AdornedElement.RenderSize));
    }
}
