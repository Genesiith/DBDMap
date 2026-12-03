using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using DbdCallouts.App.Native;

namespace DbdCallouts.App.Windows;

internal sealed class RevealWindow : Window
{
    private readonly bool _excludeFromCapture;

    public Grid Stage { get; }
    public Image Map { get; }
    public Rectangle Sweep { get; }
    public IntPtr Handle { get; private set; }

    public RevealWindow(ImageSource source, double opacity, bool excludeFromCapture)
    {
        _excludeFromCapture = excludeFromCapture;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;

        Map = new Image { Source = source, Stretch = Stretch.Uniform, Opacity = opacity };
        RenderOptions.SetBitmapScalingMode(Map, BitmapScalingMode.HighQuality);
        Sweep = new Rectangle
        {
            IsHitTestVisible = false,
            Opacity = opacity,
            OpacityMask = new ImageBrush(source) { Stretch = Stretch.Uniform },
        };
        Stage = new Grid { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
        Stage.Children.Add(Map);
        Stage.Children.Add(Sweep);
        Content = Stage;

        SourceInitialized += (_, _) =>
        {
            Handle = new WindowInteropHelper(this).Handle;
            NativeMethods.SetExtendedStyle(Handle,
                add: NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_LAYERED,
                remove: 0);
            if (_excludeFromCapture) NativeMethods.SetWindowDisplayAffinity(Handle, NativeMethods.WDA_EXCLUDEFROMCAPTURE);
        };
    }

    public void ShowAt(Rect bounds, System.Drawing.Rectangle pixels)
    {
        Left = bounds.X;
        Top = bounds.Y;
        Width = bounds.Width;
        Height = bounds.Height;
        new WindowInteropHelper(this).EnsureHandle();
        NativeMethods.MoveResizeNoActivate(Handle, pixels.X, pixels.Y, pixels.Width, pixels.Height);
        Show();
        NativeMethods.MoveResizeNoActivate(Handle, pixels.X, pixels.Y, pixels.Width, pixels.Height);
        NativeMethods.BringToTopNoActivate(Handle);
    }
}
