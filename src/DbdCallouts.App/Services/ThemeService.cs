using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DbdCallouts.Core;

namespace DbdCallouts.App.Services;

/// <summary>
/// The colours of every DBDMap window: a background (black, white or a gradient) and an accent colour.
/// They are application resources read with DynamicResource, so a change shows at once in the open windows.
/// The map drawn over the game keeps its own look; only its frame and reveal take the accent.
/// </summary>
public static class ThemeService
{
    public sealed record Accent(string Id, string En, string Fr, Color Base, Color DarkHot)
    {
        public string Name => Loc.T(En, Fr);
    }

    public sealed record Background(string Id, string En, string Fr, bool Reserved = false, bool Seasonal = false)
    {
        public string Name => Loc.T(En, Fr);
    }

    // No green: it already means "in a match" in the window. Orange is close to the "waiting" amber, it stays on offer.
    public static readonly Accent[] Accents =
    {
        new("red", "Red", "Rouge", Rgb(0xB3, 0x14, 0x1F), Rgb(0xD7, 0x20, 0x2C)),
        new("violet", "Violet", "Violet", Rgb(0x7C, 0x3A, 0xED), Rgb(0x96, 0x63, 0xF5)),
        new("blue", "Blue", "Bleu", Rgb(0x25, 0x63, 0xEB), Rgb(0x4A, 0x86, 0xF7)),
        new("cyan", "Cyan", "Cyan", Rgb(0x08, 0x91, 0xB2), Rgb(0x1F, 0xB5, 0xD4)),
        new("pink", "Pink", "Rose", Rgb(0xDB, 0x27, 0x77), Rgb(0xEC, 0x4C, 0x99)),
        new("orange", "Orange", "Orange", Rgb(0xE0, 0x5A, 0x0F), Rgb(0xF5, 0x7A, 0x26)),
    };

    public static readonly Background[] Backgrounds =
    {
        new("dark", "Black", "Noir"),
        new("light", "White", "Blanc"),
        new("gradient", "Gradient", "Dégradé"),
        new("glass", "Glass", "Verre"),
        new("glass-gradient", "Glass gradient", "Verre dégradé", Reserved: true),
        new("christmas", "Christmas", "Noël", Seasonal: true),
    };

    /// <summary>The Christmas theme is open to everyone from December 1st to January 6th, all year with a code.</summary>
    public static bool InChristmasSeason(DateTime day) => day.Month == 12 || (day.Month == 1 && day.Day <= 6);

    public static bool IsChristmas => BackgroundId == "christmas";

    /// <summary>True once the code of the reserved theme has been typed.</summary>
    public static bool ReservedUnlocked { get; set; }

    /// <summary>The "glass" background is drawn by Windows 11 (22H2 and later); elsewhere it falls back to black.</summary>
    public static bool GlassSupported { get; } = Environment.OSVersion.Version.Build >= 22621;
    public static bool IsGlass => BackgroundId.StartsWith("glass", StringComparison.Ordinal);

    public static bool IsAvailable(Background b) =>
        (!b.Id.StartsWith("glass", StringComparison.Ordinal) || GlassSupported)
        && (!b.Reserved || ReservedUnlocked)
        && (!b.Seasonal || ReservedUnlocked || InChristmasSeason(DateTime.Today));

    public static string BackgroundId { get; private set; } = "dark";
    public static string AccentId { get; private set; } = "red";
    public static bool IsLight => BackgroundId == "light";
    public static Color AccentColor { get; private set; } = Accents[0].Base;
    public static Color AccentHotColor { get; private set; } = Accents[0].DarkHot;

    /// <summary>Raised after the colours changed, for what isn't drawn from resources (tray menu, icons, title bars).</summary>
    public static event Action? Changed;

    public static void Apply(string? background, string? accent)
    {
        BackgroundId = Backgrounds.FirstOrDefault(b => b.Id == background) is { } chosen && IsAvailable(chosen) ? chosen.Id : "dark";
        AccentId = Accents.Any(a => a.Id == accent) ? accent! : "red";
        var a = Accents.First(x => x.Id == AccentId);

        var p = PaletteOf(BackgroundId);
        AccentColor = a.Base;
        AccentHotColor = IsLight ? Mix(a.Base, Colors.Black, 0.14) : a.DarkHot;
        var soft = IsLight ? Mix(a.Base, Colors.White, 0.86) : Mix(a.Base, Rgb(0x13, 0x13, 0x16), 0.70);
        if (AccentId == "red" && !IsLight) soft = Rgb(0x3B, 0x0E, 0x12);

        var r = Application.Current.Resources;
        void Color(string key, Color c) => r[key] = c;
        void Brush(string key, Color c) => r[key] = Frozen(new SolidColorBrush(c));

        Color("BgColor", p.Bg); Brush("BgBrush", p.Bg);
        Color("SurfaceColor", p.Surface); Brush("SurfaceBrush", p.Surface);
        Color("Surface2Color", p.Surface2); Brush("Surface2Brush", p.Surface2);
        Color("BorderColor", p.Border); Brush("BorderBrush", p.Border);
        Color("TextColor", p.Text); Brush("TextBrush", p.Text);
        Color("MutedColor", p.Muted); Brush("MutedBrush", p.Muted);
        Color("AccentColor", AccentColor); Brush("AccentBrush", AccentColor);
        Color("AccentHotColor", AccentHotColor); Brush("AccentHotBrush", AccentHotColor);
        Color("AccentSoftColor", soft); Brush("AccentSoftBrush", soft);
        Brush("AccentEdgeBrush", Mix(AccentColor, p.Field, 0.55));

        Brush("FaintBrush", p.Faint);
        Brush("FieldBrush", p.Field);
        Brush("FieldHoverBrush", p.FieldHover);
        Brush("FieldBorderBrush", p.FieldBorder);
        Brush("SunkenBrush", p.Sunken);
        Brush("StripBrush", p.Strip);
        Brush("DividerBrush", p.Divider);
        Brush("HoverSoftBrush", p.HoverSoft);
        Brush("HoverBrush", p.Hover);
        Brush("HoverStrongBrush", p.HoverStrong);
        Brush("RowHoverBrush", p.RowHover);
        Brush("SelectedBrush", p.Selected);
        Brush("EdgeBrush", p.Edge);
        Brush("EdgeStrongBrush", p.EdgeStrong);
        Brush("EdgeHoverBrush", p.EdgeHover);
        Brush("SwitchOffBrush", p.SwitchOff);
        Brush("SwitchEdgeBrush", p.SwitchEdge);
        Brush("KnobOffBrush", p.KnobOff);
        Brush("KnobOnBrush", Colors.White);
        Brush("FocusRingBrush", p.FocusRing);
        Brush("PillBrush", p.Pill);
        Brush("PillHoverBrush", p.PillHover);
        Brush("VeilBrush", p.Veil);
        Brush("ToastBrush", p.Toast);
        Brush("TooltipBrush", p.Tooltip);
        Brush("StepTodoBrush", p.StepTodo);

        // The window background: flat, or a gradient that starts from the accent in the top left corner.
        r["PanelBrush"] = PanelBrushFor(BackgroundId, AccentColor);

        r["SoftShadow"] = new System.Windows.Media.Effects.DropShadowEffect
        {
            BlurRadius = 24, ShadowDepth = 0, Color = Colors.Black, Opacity = IsLight ? 0.18 : 0.55,
        };

        r["LogoImage"] = Logo(IsLight ? "DBDMap.png" : "DBDMap-light.png", 128);
        _windowIcon = null;

        Changed?.Invoke();
        foreach (Window window in Application.Current.Windows)
            if (window.Icon is not null)
                window.Icon = AccentId == "red" ? BitmapFrame.Create(new Uri("pack://application:,,,/Assets/DBDMap.ico")) : WindowIcon;
    }

    /// <summary>The window background: flat, or a gradient that starts from the accent in the top left corner.</summary>
    public static Brush PanelBrushFor(string background, Color accent)
    {
        var panel = PaletteOf(background).Panel;
        if (background == "glass") return Frozen(new SolidColorBrush(Colors.Transparent));
        // Reserved theme: the glass, tinted by the accent from the top left corner.
        if (background == "glass-gradient")
            return Frozen(new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(accent with { A = 0x70 }, 0),
                    new(accent with { A = 0x2A }, 0.5),
                    new(accent with { A = 0x00 }, 1),
                }, new Point(0, 0), new Point(1, 1)));
        // Christmas: a deep fir green from the top left, warming to the accent in the bottom right corner.
        if (background == "christmas")
            return Frozen(new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(Mix(Rgb(0x1E, 0x5C, 0x3A), panel, 0.45), 0),
                    new(Mix(Rgb(0x1E, 0x5C, 0x3A), panel, 0.82), 0.55),
                    new(Mix(accent, panel, 0.8), 1),
                }, new Point(0, 0), new Point(1, 1)));
        return background == "gradient"
            ? Frozen(new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(Mix(accent, panel, 0.62), 0),
                    new(Mix(accent, panel, 0.86), 0.45),
                    new(panel, 1),
                }, new Point(0, 0), new Point(1, 1)))
            : Frozen(new SolidColorBrush(panel));
    }

    /// <summary>A few colours of a background, to draw its thumbnail in the theme picker.</summary>
    public static (Color Surface, Color Line, Color Edge) PreviewColors(string background)
    {
        var p = background == "light" ? LightPalette() : DarkPalette();
        return (p.Surface2, p.EdgeStrong, p.Edge);
    }

    /// <summary>A resource colour made opaque over the window colour, for what can't draw see-through colours (tray menu, title bar).</summary>
    public static Color Solid(string key)
    {
        var c = Resource(key);
        if (c.A == 255) return c;
        var under = IsLight ? Colors.White : Rgb(0x1C, 0x1C, 0x20);
        return Mix(under, Color.FromRgb(c.R, c.G, c.B), c.A / 255.0) with { A = 255 };
    }

    // ---- Palettes ----

    private sealed record Palette(
        Color Bg, Color Panel, Color Surface, Color Surface2, Color Border, Color Text, Color Muted, Color Faint,
        Color Field, Color FieldHover, Color FieldBorder, Color Sunken, Color Strip, Color Divider,
        Color HoverSoft, Color Hover, Color HoverStrong, Color RowHover, Color Selected,
        Color Edge, Color EdgeStrong, Color EdgeHover, Color SwitchOff, Color SwitchEdge, Color KnobOff,
        Color FocusRing, Color Pill, Color PillHover, Color Veil, Color Toast, Color Tooltip, Color StepTodo);

    private static Palette DarkPalette() => new(
        Bg: Rgb(0x0D, 0x0D, 0x0F), Panel: Rgb(0x13, 0x13, 0x16), Surface: Rgb(0x15, 0x15, 0x18), Surface2: Rgb(0x1D, 0x1D, 0x21),
        Border: Rgb(0x2A, 0x2A, 0x30), Text: Rgb(0xEC, 0xE8, 0xE4), Muted: Rgb(0x8E, 0x8C, 0x93), Faint: Rgb(0x6E, 0x6C, 0x73),
        Field: Rgb(0x0C, 0x0C, 0x0F), FieldHover: Rgb(0x10, 0x10, 0x14), FieldBorder: Rgb(0x34, 0x34, 0x3B),
        Sunken: Rgb(0x0A, 0x0A, 0x0C), Strip: Rgb(0x10, 0x10, 0x13), Divider: Rgb(0x23, 0x23, 0x28),
        HoverSoft: Argb(0x0C, 0xFF, 0xFF, 0xFF), Hover: Argb(0x14, 0xFF, 0xFF, 0xFF), HoverStrong: Argb(0x24, 0xFF, 0xFF, 0xFF),
        RowHover: Rgb(0x1A, 0x1A, 0x1E), Selected: Rgb(0x22, 0x22, 0x27),
        Edge: Rgb(0x2E, 0x2E, 0x35), EdgeStrong: Rgb(0x3A, 0x3A, 0x42), EdgeHover: Rgb(0x6A, 0x6A, 0x74),
        SwitchOff: Rgb(0x1D, 0x1D, 0x21), SwitchEdge: Rgb(0x55, 0x55, 0x5E), KnobOff: Rgb(0xB5, 0xB3, 0xBA),
        FocusRing: Argb(0xD0, 0xEC, 0xE8, 0xE4), Pill: Argb(0xEE, 0x0A, 0x0A, 0x0C), PillHover: Argb(0xF2, 0x14, 0x14, 0x18),
        Veil: Argb(0x8C, 0x0A, 0x0A, 0x0C), Toast: Argb(0xF5, 0x0F, 0x0F, 0x12), Tooltip: Rgb(0x23, 0x23, 0x28),
        StepTodo: Rgb(0x4A, 0x4A, 0x52));

    private static Palette PaletteOf(string background) => background switch
    {
        "light" => LightPalette(),
        "glass" or "glass-gradient" => GlassPalette(),
        _ => DarkPalette(),
    };

    // Windows draws a blurred, darkened view of what is behind the window: the panels let it show through,
    // the fields and cards keep enough of a dark veil for the text to read on any wallpaper.
    private static Palette GlassPalette() => DarkPalette() with
    {
        Bg = Argb(0x59, 0x08, 0x08, 0x0A), Panel = Colors.Transparent,
        Surface = Argb(0x99, 0x15, 0x15, 0x18), Surface2 = Argb(0xB3, 0x1D, 0x1D, 0x21),
        Border = Argb(0x38, 0xFF, 0xFF, 0xFF), Muted = Rgb(0xA3, 0xA1, 0xA8),
        Field = Argb(0x8C, 0x0C, 0x0C, 0x0F), FieldHover = Argb(0xA6, 0x10, 0x10, 0x14), FieldBorder = Argb(0x40, 0xFF, 0xFF, 0xFF),
        Sunken = Argb(0x99, 0x0A, 0x0A, 0x0C), Strip = Argb(0x66, 0x10, 0x10, 0x13), Divider = Argb(0x26, 0xFF, 0xFF, 0xFF),
        RowHover = Argb(0x1A, 0xFF, 0xFF, 0xFF), Selected = Argb(0x26, 0xFF, 0xFF, 0xFF),
        Edge = Argb(0x30, 0xFF, 0xFF, 0xFF), EdgeStrong = Argb(0x45, 0xFF, 0xFF, 0xFF),
        SwitchOff = Argb(0x99, 0x1D, 0x1D, 0x21),
    };

    private static Palette LightPalette() => new(
        Bg: Rgb(0xF1, 0xF0, 0xEE), Panel: Rgb(0xFA, 0xF9, 0xF8), Surface: Rgb(0xFF, 0xFF, 0xFF), Surface2: Rgb(0xEC, 0xEB, 0xE8),
        Border: Rgb(0xDD, 0xDB, 0xD7), Text: Rgb(0x1C, 0x1B, 0x1F), Muted: Rgb(0x66, 0x64, 0x6B), Faint: Rgb(0x8C, 0x8A, 0x91),
        Field: Rgb(0xFF, 0xFF, 0xFF), FieldHover: Rgb(0xFF, 0xFF, 0xFF), FieldBorder: Rgb(0xCF, 0xCD, 0xC8),
        Sunken: Rgb(0xEE, 0xED, 0xEA), Strip: Rgb(0xF3, 0xF2, 0xF0), Divider: Rgb(0xE6, 0xE4, 0xE0),
        HoverSoft: Argb(0x08, 0, 0, 0), Hover: Argb(0x0F, 0, 0, 0), HoverStrong: Argb(0x1A, 0, 0, 0),
        RowHover: Rgb(0xF0, 0xEF, 0xEC), Selected: Rgb(0xE7, 0xE5, 0xE1),
        Edge: Rgb(0xD6, 0xD4, 0xCF), EdgeStrong: Rgb(0xC4, 0xC2, 0xBD), EdgeHover: Rgb(0x9E, 0x9C, 0x97),
        SwitchOff: Rgb(0xE4, 0xE2, 0xDE), SwitchEdge: Rgb(0x9A, 0x98, 0x9F), KnobOff: Rgb(0x6B, 0x69, 0x70),
        FocusRing: Argb(0xC0, 0x1C, 0x1B, 0x1F), Pill: Argb(0xF2, 0xFF, 0xFF, 0xFF), PillHover: Rgb(0xFF, 0xFF, 0xFF),
        Veil: Argb(0x99, 0xFA, 0xF9, 0xF8), Toast: Argb(0xF7, 0xFF, 0xFF, 0xFF), Tooltip: Rgb(0xFF, 0xFF, 0xFF),
        StepTodo: Rgb(0xBD, 0xBB, 0xB6));

    // ---- Logo and icons: the red of the logo takes the accent colour ----

    private static readonly Color LogoRed = Rgb(0xD0, 0x02, 0x1B);

    public static BitmapSource Logo(string file, int width)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri($"pack://application:,,,/Assets/{file}");
        image.DecodePixelWidth = width;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return Recolor(image);
    }

    private static BitmapSource? _windowIcon;

    /// <summary>The window and taskbar icon, in the accent colour.</summary>
    public static BitmapSource WindowIcon => _windowIcon ??= Recolor(LargestIconFrame());

    private static BitmapSource LargestIconFrame()
    {
        var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/DBDMap.ico"))!.Stream;
        var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        return decoder.Frames.OrderByDescending(f => f.PixelWidth).First();
    }

    public static BitmapSource Recolor(BitmapSource source)
    {
        var target = IsLight ? AccentColor : AccentHotColor;
        if (AccentId == "red") return source;
        var bgra = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int w = bgra.PixelWidth, h = bgra.PixelHeight, stride = w * 4;
        var pixels = new byte[h * stride];
        bgra.CopyPixels(pixels, stride, 0);
        RecolorPixels(pixels, target);
        var result = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        result.Freeze();
        return result;
    }

    /// <summary>Same recolouring for a System.Drawing bitmap (tray icon and menu logo).</summary>
    public static System.Drawing.Bitmap Recolor(System.Drawing.Bitmap source)
    {
        var copy = new System.Drawing.Bitmap(source.Width, source.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = System.Drawing.Graphics.FromImage(copy)) g.DrawImage(source, 0, 0, source.Width, source.Height);
        if (AccentId == "red") return copy;
        var rect = new System.Drawing.Rectangle(0, 0, copy.Width, copy.Height);
        var data = copy.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadWrite, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        var pixels = new byte[data.Stride * copy.Height];
        Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
        RecolorPixels(pixels, IsLight ? AccentColor : AccentHotColor);
        Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
        copy.UnlockBits(data);
        return copy;
    }

    // A pixel of the logo is the red mixed with white or black: move its red share to the new colour.
    private static void RecolorPixels(byte[] bgra, Color target)
    {
        for (var i = 0; i < bgra.Length; i += 4)
        {
            int b = bgra[i], g = bgra[i + 1], r = bgra[i + 2];
            var share = Math.Clamp((r - Math.Max(g, b) - 6) / 170.0, 0, 1);
            if (share <= 0) continue;
            bgra[i] = Clamp(b + share * (target.B - LogoRed.B));
            bgra[i + 1] = Clamp(g + share * (target.G - LogoRed.G));
            bgra[i + 2] = Clamp(r + share * (target.R - LogoRed.R));
        }
    }

    // ---- Helpers ----

    public static Color Mix(Color a, Color b, double amountOfB) => Color.FromArgb(
        (byte)Math.Round(a.A + (b.A - a.A) * amountOfB),
        (byte)Math.Round(a.R + (b.R - a.R) * amountOfB),
        (byte)Math.Round(a.G + (b.G - a.G) * amountOfB),
        (byte)Math.Round(a.B + (b.B - a.B) * amountOfB));

    public static Color Resource(string key) => Application.Current.TryFindResource(key) switch
    {
        Color c => c,
        SolidColorBrush b => b.Color,
        _ => Colors.Magenta,
    };

    public static Brush BrushOf(string key) => (Brush)Application.Current.FindResource(key);

    private static byte Clamp(double v) => (byte)Math.Clamp(Math.Round(v), 0, 255);
    private static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);
    private static Color Argb(byte a, byte r, byte g, byte b) => Color.FromArgb(a, r, g, b);
    private static T Frozen<T>(T freezable) where T : Freezable { freezable.Freeze(); return freezable; }
}
