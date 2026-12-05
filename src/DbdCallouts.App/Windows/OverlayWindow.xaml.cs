using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DbdCallouts.App.Native;
using DbdCallouts.Core;
using DbdCallouts.Core.Settings;

namespace DbdCallouts.App.Windows;

public partial class OverlayWindow : Window
{
    private readonly OverlaySettings _settings;
    private readonly DispatcherTimer _topmostTimer;
    private IntPtr _hwnd;
    private bool _editMode;
    private bool _excludeFromCapture;
    private int _fadeVersion;
    private bool _dragging;
    private Point _dragStart;

    public event Action? GeometryChanged;

    public bool IsShown { get; private set; }
    public bool IsEditMode => _editMode;

    public OverlayWindow(OverlaySettings settings, bool excludeFromCapture)
    {
        InitializeComponent();
        _settings = settings;
        _excludeFromCapture = excludeFromCapture;

        ApplyGeometry();
        ApplyOpacity();

        _topmostTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
        _topmostTimer.Tick += (_, _) => { if (_hwnd != IntPtr.Zero && IsVisible) NativeMethods.BringToTopNoActivate(_hwnd); };

        SourceInitialized += OnSourceInitialized;
        EditLayer.MouseLeftButtonDown += OnDragStart;
        EditLayer.MouseMove += OnDragMove;
        EditLayer.MouseLeftButtonUp += OnDragEnd;
        EditLayer.MouseWheel += OnWheel;
        ResizeGrip.DragDelta += OnResize;
        ResizeGrip.DragCompleted += (_, _) => SaveGeometry();

        new WindowInteropHelper(this).EnsureHandle();
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.SetExtendedStyle(_hwnd,
            add: NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_LAYERED,
            remove: 0);
        HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
        ApplyCaptureExclusion();
    }

    private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(NativeMethods.MA_NOACTIVATE);
        }
        return IntPtr.Zero;
    }

    public void SetImage(ImageSource? image, string? message = null)
    {
        MapImage.Source = image;
        MessageText.Text = message ?? "";
        MessageBox.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
    }

    public void FadeIn()
    {
        IsShown = true;
        _fadeVersion++;
        if (_suppressed)
        {
            Root.BeginAnimation(OpacityProperty, null);
            Root.Opacity = 1;
            return;
        }
        if (!IsVisible) Show();
        if (_hwnd != IntPtr.Zero) NativeMethods.BringToTopNoActivate(_hwnd);
        _topmostTimer.Start();
        Animate(1, 160, () => { });
    }

    public void Reveal()
    {
        if (_editMode || _suppressed || _hwnd == IntPtr.Zero || MapImage.Source is null)
        {
            FadeIn();
            return;
        }

        IsShown = true;
        var version = ++_fadeVersion;
        SnapToPlace();
        var target = new Rect(Left, Top, Width, Height);

        var dpi = VisualTreeHelper.GetDpi(this);
        var physical = new System.Drawing.Rectangle((int)(target.X * dpi.DpiScaleX), (int)(target.Y * dpi.DpiScaleY),
            (int)(target.Width * dpi.DpiScaleX), (int)(target.Height * dpi.DpiScaleY));
        var area = System.Windows.Forms.Screen.FromRectangle(physical).WorkingArea;
        var screen = new Rect(area.X / dpi.DpiScaleX, area.Y / dpi.DpiScaleY, area.Width / dpi.DpiScaleX, area.Height / dpi.DpiScaleY);

        var zoom = Math.Max(1, Math.Min(1.7, Math.Min(screen.Height * 0.7 / target.Height, screen.Width * 0.6 / target.Width)));
        var center = new Rect(screen.X + (screen.Width - target.Width * zoom) / 2, screen.Y + (screen.Height - target.Height * zoom) / 2,
                              target.Width * zoom, target.Height * zoom);

        var blur = new BlurEffect { Radius = 18, KernelType = KernelType.Gaussian };
        var wipe = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        wipe.GradientStops.Add(new GradientStop(Colors.Black, 0));
        wipe.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
        var sweep = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        foreach (var color in new[] { Colors.Transparent, Color.FromArgb(0xC0, RevealRed.R, RevealRed.G, RevealRed.B),
                                      Color.FromRgb(0xFF, 0xEC, 0xE6), Color.FromArgb(0xC0, RevealRed.R, RevealRed.G, RevealRed.B),
                                      Colors.Transparent })
            sweep.GradientStops.Add(new GradientStop(color, 0));

        var pad = new Vector(center.Width * 0.04, center.Height * 0.04);
        var bounds = Rect.Union(new Rect(center.X - pad.X, center.Y - pad.Y, center.Width + 2 * pad.X, center.Height + 2 * pad.Y), target);
        var pixels = new System.Drawing.Rectangle((int)Math.Floor(bounds.X * dpi.DpiScaleX), (int)Math.Floor(bounds.Y * dpi.DpiScaleY), 0, 0);
        pixels.Width = (int)Math.Ceiling(bounds.Right * dpi.DpiScaleX) - pixels.X;
        pixels.Height = (int)Math.Ceiling(bounds.Bottom * dpi.DpiScaleY) - pixels.Y;
        var origin = new Point(pixels.X / dpi.DpiScaleX, pixels.Y / dpi.DpiScaleY);

        var stage = new RevealWindow(MapImage.Source, MapImage.Opacity, _excludeFromCapture);
        var transform = new MatrixTransform();
        stage.Stage.Width = center.Width;
        stage.Stage.Height = center.Height;
        stage.Stage.RenderTransform = transform;
        stage.Stage.Opacity = 0;
        stage.Map.Effect = blur;
        stage.Map.OpacityMask = wipe;
        stage.Sweep.Fill = sweep;
        _stage = stage;

        Root.BeginAnimation(OpacityProperty, null);
        Root.Opacity = 0;
        if (!IsVisible) Show();
        NativeMethods.BringToTopNoActivate(_hwnd);
        _topmostTimer.Start();

        const double appear = 560, hold = 680, travel = 560;
        Draw(Scale(center, 0.86));
        stage.ShowAt(new Rect(origin, new Size(pixels.Width / dpi.DpiScaleX, pixels.Height / dpi.DpiScaleY)), pixels);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var landed = -1;

        _revealFrame = (_, _) =>
        {
            if (version != _fadeVersion)
            {
                StopReveal();
                return;
            }

            var t = clock.Elapsed.TotalMilliseconds;
            if (t < appear)
            {
                var p = t / appear;
                stage.Stage.Opacity = Math.Min(1, t / 110);
                Draw(Scale(center, 0.86 + 0.14 * EaseOutBack(p)));
                blur.Radius = 18 * (1 - EaseOut(Math.Min(1, p * 1.25)));

                var front = -0.2 + 1.45 * EaseInOutSine(p);
                SetStops(wipe, front - 0.07, front + 0.05);
                SetStops(sweep, front - 0.11, front - 0.035, front, front + 0.035, front + 0.09);
            }
            else if (t < appear + hold)
            {
                if (stage.Sweep.Visibility == Visibility.Visible)
                {
                    stage.Sweep.Visibility = Visibility.Collapsed;
                    stage.Map.OpacityMask = null;
                    stage.Map.Effect = null;
                    stage.Stage.Opacity = 1;
                    stage.Stage.CacheMode = new BitmapCache { RenderAtScale = dpi.DpiScaleX, SnapsToDevicePixels = false };
                    Draw(center);
                }
            }
            else if (t < appear + hold + travel)
            {
                Draw(Lerp(center, target, EaseInOut((t - appear - hold) / travel)));
            }
            else if (landed < 0)
            {
                Draw(target);
                stage.Stage.CacheMode = null;
                Root.Opacity = 1;
                landed = 0;
            }
            else if (++landed >= 3)
            {
                StopReveal();
            }
        };
        CompositionTarget.Rendering += _revealFrame;

        void Draw(Rect r)
        {
            var k = r.Width / center.Width;
            transform.Matrix = new Matrix(k, 0, 0, k, r.X - origin.X, r.Y - origin.Y);
        }
    }

    private RevealWindow? _stage;

    // The light that sweeps over the map when it appears: the accent colour of the theme.
    private static Color RevealRed => Services.ThemeService.AccentHotColor;

    private static void SetStops(GradientBrush brush, params double[] offsets)
    {
        for (var i = 0; i < offsets.Length; i++) brush.GradientStops[i].Offset = offsets[i];
    }

    private EventHandler? _revealFrame;
    private bool _suppressed;

    public void SetSuppressed(bool suppressed)
    {
        if (suppressed == _suppressed) return;
        _suppressed = suppressed;
        if (!IsShown) return;

        if (suppressed)
        {
            _fadeVersion++;
            SnapToPlace();
            Root.BeginAnimation(OpacityProperty, null);
            Root.Opacity = 1;
            _topmostTimer.Stop();
            Hide();
        }
        else
        {
            Root.BeginAnimation(OpacityProperty, null);
            Root.Opacity = 0;
            if (!IsVisible) Show();
            if (_hwnd != IntPtr.Zero) NativeMethods.BringToTopNoActivate(_hwnd);
            _topmostTimer.Start();
            Animate(1, 120, () => { });
        }
    }

    private void SnapToPlace()
    {
        StopReveal();
        ApplyGeometry();
        if (_hwnd == IntPtr.Zero) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        NativeMethods.MoveResizeNoActivate(_hwnd,
            (int)Math.Round(Left * dpi.DpiScaleX), (int)Math.Round(Top * dpi.DpiScaleY),
            (int)Math.Round(Width * dpi.DpiScaleX), (int)Math.Round(Height * dpi.DpiScaleY));
    }

    private void StopReveal()
    {
        if (_revealFrame is not null) CompositionTarget.Rendering -= _revealFrame;
        _revealFrame = null;
        _stage?.Close();
        _stage = null;
    }

    private static Rect Scale(Rect r, double k) =>
        new(r.X + r.Width * (1 - k) / 2, r.Y + r.Height * (1 - k) / 2, r.Width * k, r.Height * k);

    private static Rect Lerp(Rect a, Rect b, double p) =>
        new(a.X + (b.X - a.X) * p, a.Y + (b.Y - a.Y) * p, a.Width + (b.Width - a.Width) * p, a.Height + (b.Height - a.Height) * p);

    private static double EaseOut(double p) => 1 - Math.Pow(1 - p, 3);
    private static double EaseInOutSine(double p) => -(Math.Cos(Math.PI * p) - 1) / 2;
    private static double EaseOutBack(double p)
    {
        const double c1 = 1.1, c3 = c1 + 1;
        return 1 + c3 * Math.Pow(p - 1, 3) + c1 * Math.Pow(p - 1, 2);
    }
    private static double EaseInOut(double p) => p < 0.5 ? 4 * p * p * p : 1 - Math.Pow(-2 * p + 2, 3) / 2;

    public void FadeOut()
    {
        if (_editMode) SetEditMode(false);
        IsShown = false;
        var version = ++_fadeVersion;
        Animate(0, 220, () =>
        {
            if (version != _fadeVersion) return;
            _topmostTimer.Stop();
            Hide();
        });
    }

    private void Animate(double to, int milliseconds, Action completed)
    {
        var animation = new DoubleAnimation(to, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        animation.Completed += (_, _) => completed();
        Root.BeginAnimation(OpacityProperty, animation);
    }

    public void SetEditMode(bool enabled)
    {
        if (enabled && _revealFrame is not null)
        {
            StopReveal();
            Root.BeginAnimation(OpacityProperty, null);
            Root.Opacity = 1;
        }
        _editMode = enabled;
        EditLayer.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        ResizeGrip.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        UpdateEditHint();

        if (_hwnd != IntPtr.Zero)
        {
            if (enabled) NativeMethods.SetExtendedStyle(_hwnd, 0, NativeMethods.WS_EX_TRANSPARENT);
            else NativeMethods.SetExtendedStyle(_hwnd, NativeMethods.WS_EX_TRANSPARENT, 0);
        }

        if (!enabled) SaveGeometry();
    }

    private void UpdateEditHint() =>
        EditHint.Text = Loc.T($"Drag to move, corner to resize\nMouse wheel: opacity {Math.Round(_settings.Opacity * 100)} %",
                             $"Glisse pour déplacer, coin pour redimensionner\nMolette : opacité {Math.Round(_settings.Opacity * 100)} %");

    private void OnDragStart(object sender, MouseButtonEventArgs e)
    {
        _dragging = true;
        _dragStart = e.GetPosition(this);
        EditLayer.CaptureMouse();
    }

    private void OnDragMove(object sender, MouseEventArgs e)
    {
        if (!_dragging) return;
        var position = e.GetPosition(this);
        Left += position.X - _dragStart.X;
        Top += position.Y - _dragStart.Y;
    }

    private void OnDragEnd(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        EditLayer.ReleaseMouseCapture();
        SaveGeometry();
    }

    private void OnResize(object sender, DragDeltaEventArgs e)
    {
        Width = Math.Max(MinWidth, Width + e.HorizontalChange);
        Height = Math.Max(MinHeight, Height + e.VerticalChange);
    }

    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        _settings.Opacity = Math.Clamp(Math.Round(_settings.Opacity + (e.Delta > 0 ? 0.05 : -0.05), 2), 0.2, 1.0);
        ApplyOpacity();
        UpdateEditHint();
        GeometryChanged?.Invoke();
    }

    private void SaveGeometry()
    {
        _settings.Left = Left;
        _settings.Top = Top;
        _settings.Width = Width;
        _settings.Height = Height;
        GeometryChanged?.Invoke();
    }

    public void ApplyGeometry()
    {
        var target = TargetBounds();
        Width = target.Width;
        Height = target.Height;
        Left = target.Left;
        Top = target.Top;
    }

    /// <summary>Where the map goes on screen (DIPs), from the settings: the saved spot, or the top right corner.</summary>
    public Rect TargetBounds()
    {
        var width = Math.Max(MinWidth, _settings.Width);
        var height = Math.Max(MinHeight, _settings.Height);

        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                              SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        var work = SystemParameters.WorkArea;
        var left = _settings.Left ?? work.Right - width - 24;
        var top = _settings.Top ?? work.Top + 90;

        if (!screen.IntersectsWith(new Rect(left, top, width, height)) || left + 60 > screen.Right || top + 40 > screen.Bottom)
        {
            left = work.Right - width - 24;
            top = work.Top + 90;
        }
        return new Rect(left, top, width, height);
    }

    public void ApplyOpacity()
    {
        MapImage.Opacity = Math.Clamp(_settings.Opacity, 0.2, 1.0);
    }

    public void SetCaptureExclusion(bool exclude)
    {
        _excludeFromCapture = exclude;
        ApplyCaptureExclusion();
    }

    private void ApplyCaptureExclusion()
    {
        if (_hwnd == IntPtr.Zero) return;
        var ok = NativeMethods.SetWindowDisplayAffinity(_hwnd,
            _excludeFromCapture ? NativeMethods.WDA_EXCLUDEFROMCAPTURE : NativeMethods.WDA_NONE);
        if (!ok) Log.Warn("SetWindowDisplayAffinity a échoué : l'overlay restera visible dans les captures.");
    }
}
