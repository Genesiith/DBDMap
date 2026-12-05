using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using DbdCallouts.App.Services;

namespace DbdCallouts.App.Windows;

// The Christmas theme: a light snow falls behind the window's content. It only moves while the window is on screen.
public partial class HomeWindow
{
    private sealed class Flake
    {
        public required Ellipse Shape;
        public double X, Y, Speed, Drift, Phase;
    }

    private const int FlakeCount = 28;
    private readonly List<Flake> _flakes = new();
    private readonly Random _snowRandom = new();
    private bool _snowRunning;
    private TimeSpan _lastSnowFrame;

    private void InitSnow()
    {
        ThemeService.Changed += UpdateSnow;
        Closed += (_, _) => { ThemeService.Changed -= UpdateSnow; StopSnow(); };
        IsVisibleChanged += (_, _) => UpdateSnow();
        StateChanged += (_, _) => UpdateSnow();
        Activated += (_, _) => UpdateSnow();
        Deactivated += (_, _) => UpdateSnow();
        SnowLayer.SizeChanged += (_, _) =>
        {
            if (_flakes.Count == 0) { UpdateSnow(); return; }
            // The window changed size (a page): flakes spread over the new area.
            foreach (var flake in _flakes)
            {
                if (flake.X > SnowLayer.ActualWidth || flake.Y > SnowLayer.ActualHeight || _snowRandom.NextDouble() < 0.3)
                {
                    flake.X = _snowRandom.NextDouble() * SnowLayer.ActualWidth;
                    flake.Y = _snowRandom.NextDouble() * SnowLayer.ActualHeight;
                    Place(flake);
                }
            }
        };
        UpdateSnow();
    }

    private void UpdateSnow()
    {
        var christmas = ThemeService.IsChristmas;
        SnowLayer.Visibility = christmas ? Visibility.Visible : Visibility.Collapsed;
        if (!christmas)
        {
            StopSnow();
            SnowLayer.Children.Clear();
            _flakes.Clear();
            return;
        }
        if (_flakes.Count == 0 && SnowLayer.ActualWidth > 0) MakeFlakes();

        // Still snow when Windows animations are off, when nobody can see it, and while another window (the game) is in front:
        // nothing runs every frame behind a match.
        var moving = IsVisible && IsActive && WindowState != WindowState.Minimized && SystemParameters.ClientAreaAnimation;
        if (moving && !_snowRunning)
        {
            _snowRunning = true;
            _lastSnowFrame = TimeSpan.Zero;
            CompositionTarget.Rendering += OnSnowFrame;
        }
        else if (!moving) StopSnow();
    }

    private void StopSnow()
    {
        if (!_snowRunning) return;
        _snowRunning = false;
        CompositionTarget.Rendering -= OnSnowFrame;
    }

    private void MakeFlakes()
    {
        for (var i = 0; i < FlakeCount; i++)
        {
            var size = 1.5 + _snowRandom.NextDouble() * 2;
            var flake = new Flake
            {
                Shape = new Ellipse
                {
                    Width = size, Height = size, Fill = Brushes.White,
                    Opacity = 0.25 + _snowRandom.NextDouble() * 0.45,
                },
                X = _snowRandom.NextDouble() * SnowLayer.ActualWidth,
                Y = _snowRandom.NextDouble() * SnowLayer.ActualHeight,
                // Bigger flakes are closer, so they fall a bit faster.
                Speed = 10 + size * 6 + _snowRandom.NextDouble() * 8,
                Drift = 4 + _snowRandom.NextDouble() * 8,
                Phase = _snowRandom.NextDouble() * Math.PI * 2,
            };
            Place(flake);
            _flakes.Add(flake);
            SnowLayer.Children.Add(flake.Shape);
        }
    }

    private void OnSnowFrame(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (now == _lastSnowFrame) return;
        var step = _lastSnowFrame == TimeSpan.Zero ? 0 : Math.Min((now - _lastSnowFrame).TotalSeconds, 0.1);
        _lastSnowFrame = now;

        var width = SnowLayer.ActualWidth;
        var height = SnowLayer.ActualHeight;
        foreach (var flake in _flakes)
        {
            flake.Y += flake.Speed * step;
            flake.Phase += step * 0.9;
            if (flake.Y > height + 4)
            {
                flake.Y = -4;
                flake.X = _snowRandom.NextDouble() * width;
            }
            Place(flake);
        }
    }

    private static void Place(Flake flake)
    {
        Canvas.SetLeft(flake.Shape, flake.X + Math.Sin(flake.Phase) * flake.Drift);
        Canvas.SetTop(flake.Shape, flake.Y);
    }
}
