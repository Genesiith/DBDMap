using System.Runtime.InteropServices;
using DbdCallouts.Core.Imaging;

namespace DbdCallouts.Detection;

/// <summary>
/// Capture d'une zone DE L'ÉCRAN (comme OBS en mode "capture d'écran"), via GDI/BitBlt sur le bureau.
/// On ne touche jamais à la fenêtre ni au processus du jeu : on copie ce qui est affiché sur le moniteur.
/// </summary>
public static class ScreenCapture
{
    public readonly record struct MonitorInfo(string DeviceName, int X, int Y, int Width, int Height, bool IsPrimary)
    {
        public override string ToString() => $"{DeviceName} {Width}x{Height}{(IsPrimary ? " (principal)" : "")}";
    }

    /// <summary>Liste des écrans, en pixels physiques (l'appli est "Per-Monitor DPI aware").</summary>
    public static List<MonitorInfo> Monitors()
    {
        var result = new List<MonitorInfo>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (hMonitor, _, _, _) =>
        {
            var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
            if (GetMonitorInfo(hMonitor, ref info))
            {
                var r = info.rcMonitor;
                result.Add(new MonitorInfo(info.szDevice, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, (info.dwFlags & 1) != 0));
            }
            return true;
        }, IntPtr.Zero);
        return result;
    }

    public static MonitorInfo FindMonitor(string? deviceName)
    {
        var monitors = Monitors();
        return monitors.FirstOrDefault(m => m.DeviceName == deviceName && deviceName is not null) is { DeviceName: not null } found
            ? found
            : monitors.FirstOrDefault(m => m.IsPrimary);
    }

    /// <summary>Copie un rectangle de l'écran (coordonnées physiques du bureau virtuel).</summary>
    public static BgraImage Capture(int x, int y, int width, int height)
    {
        var screenDc = GetDC(IntPtr.Zero);
        var memDc = CreateCompatibleDC(screenDc);
        var bitmap = CreateCompatibleBitmap(screenDc, width, height);
        var old = SelectObject(memDc, bitmap);
        try
        {
            if (!BitBlt(memDc, 0, 0, width, height, screenDc, x, y, SRCCOPY))
                throw new InvalidOperationException("BitBlt a échoué (" + Marshal.GetLastWin32Error() + ").");

            var image = new BgraImage(width, height);
            var header = new BITMAPINFOHEADER
            {
                biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = width,
                biHeight = -height, // de haut en bas
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0,
            };
            SelectObject(memDc, old);
            if (GetDIBits(memDc, bitmap, 0, (uint)height, image.Pixels, ref header, 0) == 0)
                throw new InvalidOperationException("GetDIBits a échoué.");

            // GDI laisse l'alpha à 0 : on le force à opaque.
            for (var i = 3; i < image.Pixels.Length; i += 4) image.Pixels[i] = 255;
            return image;
        }
        finally
        {
            SelectObject(memDc, old);
            DeleteObject(bitmap);
            DeleteDC(memDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private const uint SRCCOPY = 0x00CC0020;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize;
        public int biWidth;
        public int biHeight;
        public short biPlanes;
        public short biBitCount;
        public int biCompression;
        public int biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public int biClrUsed;
        public int biClrImportant;
    }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, IntPtr rect, IntPtr data);

    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int width, int height);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll", SetLastError = true)] private static extern bool BitBlt(IntPtr dest, int x, int y, int w, int h, IntPtr src, int sx, int sy, uint rop);
    [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr hdc, IntPtr bitmap, uint start, uint lines, byte[] bits, ref BITMAPINFOHEADER info, uint usage);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
}
