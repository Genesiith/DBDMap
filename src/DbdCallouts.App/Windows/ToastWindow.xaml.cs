using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DbdCallouts.App.Native;

namespace DbdCallouts.App.Windows;

public partial class ToastWindow : Window
{
    private readonly DispatcherTimer _hideTimer = new();
    private IntPtr _hwnd;
    private bool _excludeFromCapture;

    public ToastWindow(bool excludeFromCapture)
    {
        InitializeComponent();
        _excludeFromCapture = excludeFromCapture;
        _hideTimer.Tick += (_, _) => { _hideTimer.Stop(); Fade(0, () => Hide()); };
        IsVisibleChanged += (_, _) => { if (!IsVisible) _shown = false; };
        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            NativeMethods.SetExtendedStyle(_hwnd,
                NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_LAYERED, 0);
            SetCaptureExclusion(_excludeFromCapture);
        };
        SizeChanged += (_, _) => Reposition();
    }

    public void ShowMessage(Services.Note kind, string title, string? detail, double seconds)
    {
        var (glyph, color) = Services.Notes.Look(kind);
        // Plain information wears the theme colour; good news and problems keep their own.
        if (Services.Notes.IsNeutral(kind)) color = Services.ThemeService.AccentHotColor;
        IconText.Text = glyph;
        IconText.Foreground = new SolidColorBrush(color);
        IconTile.Background = new SolidColorBrush(Color.FromArgb(0x2A, color.R, color.G, color.B));
        IconTile.BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, color.R, color.G, color.B));
        TimeLine.Background = new SolidColorBrush(color);
        TitleText.Text = title;
        DetailText.Text = detail ?? "";
        DetailText.Visibility = string.IsNullOrEmpty(detail) ? Visibility.Collapsed : Visibility.Visible;
        if (!IsVisible) Show();
        Reposition();
        if (_hwnd != IntPtr.Zero) NativeMethods.BringToTopNoActivate(_hwnd);
        Fade(1, null);
        _hideTimer.Stop();
        _hideTimer.Interval = TimeSpan.FromSeconds(seconds);
        _hideTimer.Start();
        TimeLeft.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 0, TimeSpan.FromSeconds(seconds)));
    }

    public void SetCaptureExclusion(bool exclude)
    {
        _excludeFromCapture = exclude;
        if (_hwnd != IntPtr.Zero)
            NativeMethods.SetWindowDisplayAffinity(_hwnd, exclude ? NativeMethods.WDA_EXCLUDEFROMCAPTURE : NativeMethods.WDA_NONE);
    }

    private void Reposition()
    {
        var work = SystemParameters.WorkArea;
        Left = work.Left + (work.Width - ActualWidth) / 2;
        Top = work.Top + 10;
    }

    private bool _shown;

    // In: drops down a little and settles. Out: fades while going back up. A new message over a shown one only gets a small bump.
    private void Fade(double to, Action? completed)
    {
        var showing = to > 0;
        var time = TimeSpan.FromMilliseconds(showing ? 320 : 240);
        var ease = new CubicEase { EasingMode = showing ? EasingMode.EaseOut : EasingMode.EaseIn };
        var animation = new DoubleAnimation(to, TimeSpan.FromMilliseconds(showing ? 180 : 240));
        if (completed is not null) animation.Completed += (_, _) => { if (Pill.Opacity == 0) completed(); };
        Pill.BeginAnimation(OpacityProperty, animation);

        if (showing && _shown)
        {
            var bump = new DoubleAnimation(1.025, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            PillScale.BeginAnimation(ScaleTransform.ScaleXProperty, bump);
            PillScale.BeginAnimation(ScaleTransform.ScaleYProperty, bump);
            return;
        }
        _shown = showing;
        PillSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(showing ? -14 : 0, showing ? 0 : -10, time) { EasingFunction = showing ? new BackEase { Amplitude = 0.3, EasingMode = EasingMode.EaseOut } : ease });
        var scale = new DoubleAnimation(showing ? 0.96 : 1, showing ? 1 : 0.98, time) { EasingFunction = ease };
        PillScale.BeginAnimation(ScaleTransform.ScaleXProperty, scale);
        PillScale.BeginAnimation(ScaleTransform.ScaleYProperty, scale);
    }
}
