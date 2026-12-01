using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DbdCallouts.App.Native;

namespace DbdCallouts.App.Windows;

/// <summary>Petit message éphémère en haut de l'écran ("Mode édition activé"...), traversable et sans focus.</summary>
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
        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            NativeMethods.SetExtendedStyle(_hwnd,
                NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_LAYERED, 0);
            SetCaptureExclusion(_excludeFromCapture);
        };
        SizeChanged += (_, _) => Reposition();
    }

    public void ShowMessage(string message, double seconds = 2.2)
    {
        MessageText.Text = message;
        if (!IsVisible) Show();
        Reposition();
        if (_hwnd != IntPtr.Zero) NativeMethods.BringToTopNoActivate(_hwnd);
        Fade(1, null);
        _hideTimer.Stop();
        _hideTimer.Interval = TimeSpan.FromSeconds(seconds);
        _hideTimer.Start();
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
        Top = work.Top + 24;
    }

    private void Fade(double to, Action? completed)
    {
        var animation = new DoubleAnimation(to, TimeSpan.FromMilliseconds(to > 0 ? 140 : 260));
        if (completed is not null) animation.Completed += (_, _) => { if (Pill.Opacity == 0) completed(); };
        Pill.BeginAnimation(OpacityProperty, animation);
    }
}
