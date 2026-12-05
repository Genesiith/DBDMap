using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace DbdCallouts.App.Native;

/// <summary>
/// Turns a borderless DBDMap window into a real Windows window: rounded corners and shadow drawn by Windows 11,
/// dark border, snapping, and the minimize/restore animations. Replaces the old transparent window with a
/// hand-drawn shadow (AllowsTransparency), which is slower to draw and has none of these.
/// </summary>
internal static class ModernChrome
{
    private const int ShadowMargin = 16;

    public static void Apply(Window window)
    {
        window.AllowsTransparency = false;
        window.WindowStyle = WindowStyle.SingleBorderWindow;

        if (window.Content is Border root)
        {
            if (root.Margin == new Thickness(ShadowMargin))
            {
                if (!double.IsNaN(window.Width)) window.Width -= 2 * ShadowMargin;
                if (!double.IsNaN(window.Height)) window.Height -= 2 * ShadowMargin;
            }
            // Follows the root's background, which follows the theme (a gradient included).
            window.SetBinding(Control.BackgroundProperty, new System.Windows.Data.Binding(nameof(Border.Background)) { Source = root });
            root.Margin = new Thickness(0);
            root.Effect = null;
            root.CornerRadius = new CornerRadius(0);
            root.BorderThickness = new Thickness(0);
        }

        SetChrome(window, Services.ThemeService.IsGlass);

        window.SourceInitialized += (_, _) => Style(window, new WindowInteropHelper(window).Handle);
        // Title bar, border and taskbar icon follow the theme too, also while the window is open.
        void Restyle()
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd != IntPtr.Zero) Style(window, hwnd);
        }
        Services.ThemeService.Changed += Restyle;
        window.Closed += (_, _) => Services.ThemeService.Changed -= Restyle;
        if (Services.ThemeService.AccentId != "red") window.Icon = Services.ThemeService.WindowIcon;
        window.MouseRightButtonUp += (_, e) => ShowWindowMenu(window, e);
        NameControls(window);
    }

    // Right click on the title area opens the usual Windows menu (move, minimize, close), like any window.
    private const double TitleArea = 56;

    private static void ShowWindowMenu(Window window, MouseButtonEventArgs e)
    {
        var p = e.GetPosition(window);
        if (p.Y > TitleArea || e.OriginalSource is not DependencyObject source || Ancestor<ButtonBase>(source) is not null) return;
        SystemCommands.ShowSystemMenu(window, new Point(window.Left + p.X, window.Top + p.Y));
        e.Handled = true;
    }

    /// <summary>
    /// Gives switches and buttons whose content is a layout (not plain text) the name a screen reader reads:
    /// their first line of text, or their tooltip.
    /// </summary>
    public static void NameControls(Window window)
    {
        window.Loaded += (_, _) => NameAll(window);
        window.IsVisibleChanged += (_, _) => { if (window.IsVisible) NameAll(window); };
    }

    private static void NameAll(DependencyObject root)
    {
        foreach (var control in Descendants(root).OfType<ContentControl>())
        {
            if (control is not ButtonBase || control.Content is string) continue;
            var name = FirstText(control) ?? control.ToolTip as string;
            if (!string.IsNullOrWhiteSpace(name) && string.IsNullOrEmpty(AutomationProperties.GetName(control)))
                AutomationProperties.SetName(control, name);
        }
    }

    private static string? FirstText(DependencyObject root) =>
        Descendants(root).OfType<TextBlock>()
            .Where(t => !string.IsNullOrWhiteSpace(t.Text) && !t.FontFamily.Source.Contains("Icons") && !t.FontFamily.Source.Contains("MDL2"))
            .Select(t => t.Text)
            .FirstOrDefault();

    // Logical tree: it also holds the pages of a window that are collapsed and never drawn yet.
    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            yield return child;
            foreach (var deeper in Descendants(child)) yield return deeper;
        }
    }

    private static T? Ancestor<T>(DependencyObject? node) where T : DependencyObject
    {
        while (node is not null and not T)
            node = node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
        return node as T;
    }

    // The glass background: the window's frame covers all of it, so Windows draws its blurred backdrop behind the content.
    private static void SetChrome(Window window, bool glass)
    {
        var current = WindowChrome.GetWindowChrome(window);
        var frame = glass ? new Thickness(-1) : new Thickness(0, 0, 0, 1);
        if (current is not null && current.GlassFrameThickness == frame) return;
        WindowChrome.SetWindowChrome(window, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(0),
            GlassFrameThickness = frame,
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false,
        });
    }

    private static void Style(Window window, IntPtr hwnd)
    {
        var glass = Services.ThemeService.IsGlass;
        Set(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, Services.ThemeService.IsLight ? 0 : 1);
        Set(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, DWMWCP_ROUND);
        Set(hwnd, DWMWA_BORDER_COLOR, ColorRef(Services.ThemeService.Solid("EdgeBrush")));
        Set(hwnd, DWMWA_CAPTION_COLOR, glass ? DWMWA_COLOR_DEFAULT : ColorRef(Services.ThemeService.Solid("SurfaceColor")));
        if (Services.ThemeService.GlassSupported)
        {
            SetChrome(window, glass);
            if (HwndSource.FromHwnd(hwnd)?.CompositionTarget is { } target)
                target.BackgroundColor = glass ? Colors.Transparent : Services.ThemeService.Solid("SurfaceColor");
            Set(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, glass ? DWMSBT_TRANSIENTWINDOW : DWMSBT_NONE);
            // With the glass, Windows would draw its own title, icon and minimize/maximize/close buttons
            // behind DBDMap's: they are turned off, the window keeps drawing its own.
            HideNativeCaption(hwnd, glass);
            SetSystemMenuStyle(hwnd, !glass);
        }
    }

    private static int ColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);

    // Older Windows versions don't know some attributes: the call fails and the window keeps its default look.
    private static void Set(IntPtr hwnd, int attribute, int value)
    {
        try { DwmSetWindowAttribute(hwnd, attribute, ref value, sizeof(int)); }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWA_BORDER_COLOR = 34;
    private const int DWMWA_CAPTION_COLOR = 35;
    private const int DWMWCP_ROUND = 2;
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

    private static void HideNativeCaption(IntPtr hwnd, bool hide)
    {
        var options = new WTA_OPTIONS
        {
            Flags = hide ? WTNCA_NODRAWCAPTION | WTNCA_NODRAWICON | WTNCA_NOSYSMENU : 0,
            Mask = WTNCA_NODRAWCAPTION | WTNCA_NODRAWICON | WTNCA_NOSYSMENU,
        };
        try { SetWindowThemeAttribute(hwnd, WTA_NONCLIENT, ref options, (uint)Marshal.SizeOf<WTA_OPTIONS>()); }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    // Without the WS_SYSMENU style Windows draws no caption buttons at all in the glass; DBDMap draws its own anyway.
    private static void SetSystemMenuStyle(IntPtr hwnd, bool on)
    {
        var style = GetWindowLong(hwnd, GWL_STYLE);
        var wanted = on ? style | WS_SYSMENU : style & ~WS_SYSMENU;
        if (wanted == style) return;
        SetWindowLong(hwnd, GWL_STYLE, wanted);
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
    }

    private const int GWL_STYLE = -16;
    private const int WS_SYSMENU = 0x00080000;
    private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_FRAMECHANGED = 0x20;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct WTA_OPTIONS
    {
        public uint Flags;
        public uint Mask;
    }

    private const int WTA_NONCLIENT = 1;
    private const uint WTNCA_NODRAWCAPTION = 0x1;
    private const uint WTNCA_NODRAWICON = 0x2;
    private const uint WTNCA_NOSYSMENU = 0x4;

    [DllImport("uxtheme.dll")]
    private static extern int SetWindowThemeAttribute(IntPtr hwnd, int attribute, ref WTA_OPTIONS options, uint size);
    private const int DWMSBT_NONE = 1;
    private const int DWMSBT_TRANSIENTWINDOW = 3;   // acrylic: blurred view of what is behind
    private const int DWMWA_COLOR_DEFAULT = unchecked((int)0xFFFFFFFF);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
