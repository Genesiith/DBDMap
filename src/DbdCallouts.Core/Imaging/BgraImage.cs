namespace DbdCallouts.Core.Imaging;

/// <summary>Rectangle en coordonnées relatives (0..1), indépendant de la résolution.</summary>
public sealed record RelativeRect(double X, double Y, double Width, double Height)
{
    public (int X, int Y, int Width, int Height) ToPixels(int imageWidth, int imageHeight)
    {
        var x = (int)Math.Round(Math.Clamp(X, 0, 1) * imageWidth);
        var y = (int)Math.Round(Math.Clamp(Y, 0, 1) * imageHeight);
        var w = (int)Math.Round(Math.Clamp(Width, 0, 1) * imageWidth);
        var h = (int)Math.Round(Math.Clamp(Height, 0, 1) * imageHeight);
        w = Math.Max(1, Math.Min(w, imageWidth - x));
        h = Math.Max(1, Math.Min(h, imageHeight - y));
        return (x, y, w, h);
    }
}

/// <summary>Image en mémoire, pixels BGRA 8 bits (4 octets par pixel, sans marge de ligne).</summary>
public sealed class BgraImage
{
    public int Width { get; }
    public int Height { get; }
    public byte[] Pixels { get; }

    public BgraImage(int width, int height, byte[]? pixels = null)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        Width = width;
        Height = height;
        Pixels = pixels ?? new byte[width * height * 4];
        if (Pixels.Length < width * height * 4) throw new ArgumentException("Tampon trop petit.", nameof(pixels));
    }

    public BgraImage Crop(RelativeRect rect)
    {
        var (x, y, w, h) = rect.ToPixels(Width, Height);
        return Crop(x, y, w, h);
    }

    public BgraImage Crop(int x, int y, int width, int height)
    {
        var result = new BgraImage(width, height);
        for (var row = 0; row < height; row++)
            Buffer.BlockCopy(Pixels, ((y + row) * Width + x) * 4, result.Pixels, row * width * 4, width * 4);
        return result;
    }

    /// <summary>Agrandissement bilinéaire (l'OCR lit mieux les petits textes agrandis).</summary>
    public BgraImage Scale(double factor)
    {
        if (Math.Abs(factor - 1) < 0.01) return this;
        var w = Math.Max(1, (int)(Width * factor));
        var h = Math.Max(1, (int)(Height * factor));
        var result = new BgraImage(w, h);
        var src = Pixels;
        var dst = result.Pixels;

        for (var y = 0; y < h; y++)
        {
            var sy = Math.Min(Height - 1.001, (y + 0.5) / factor - 0.5);
            if (sy < 0) sy = 0;
            var y0 = (int)sy;
            var y1 = Math.Min(Height - 1, y0 + 1);
            var fy = sy - y0;

            for (var x = 0; x < w; x++)
            {
                var sx = Math.Min(Width - 1.001, (x + 0.5) / factor - 0.5);
                if (sx < 0) sx = 0;
                var x0 = (int)sx;
                var x1 = Math.Min(Width - 1, x0 + 1);
                var fx = sx - x0;

                var i00 = (y0 * Width + x0) * 4;
                var i01 = (y0 * Width + x1) * 4;
                var i10 = (y1 * Width + x0) * 4;
                var i11 = (y1 * Width + x1) * 4;
                var o = (y * w + x) * 4;
                for (var c = 0; c < 4; c++)
                {
                    var top = src[i00 + c] + (src[i01 + c] - src[i00 + c]) * fx;
                    var bottom = src[i10 + c] + (src[i11 + c] - src[i10 + c]) * fx;
                    dst[o + c] = (byte)(top + (bottom - top) * fy + 0.5);
                }
            }
        }
        return result;
    }

    /// <summary>Petite empreinte en niveaux de gris, pour savoir si une zone a changé depuis la dernière lecture.</summary>
    public byte[] Fingerprint(int columns = 48, int rows = 12)
    {
        var result = new byte[columns * rows];
        for (var r = 0; r < rows; r++)
        {
            for (var c = 0; c < columns; c++)
            {
                int x0 = c * Width / columns, x1 = Math.Max(x0 + 1, (c + 1) * Width / columns);
                int y0 = r * Height / rows, y1 = Math.Max(y0 + 1, (r + 1) * Height / rows);
                long sum = 0;
                var count = 0;
                for (var y = y0; y < y1; y += 2)
                for (var x = x0; x < x1; x += 2)
                {
                    var i = (y * Width + x) * 4;
                    sum += (Pixels[i] + Pixels[i + 1] * 2 + Pixels[i + 2]) >> 2;
                    count++;
                }
                result[r * columns + c] = (byte)(sum / Math.Max(1, count));
            }
        }
        return result;
    }

    /// <summary>Différence moyenne (0..255) entre deux empreintes.</summary>
    public static double FingerprintDistance(byte[]? a, byte[]? b)
    {
        if (a is null || b is null || a.Length != b.Length) return 255;
        long sum = 0;
        for (var i = 0; i < a.Length; i++) sum += Math.Abs(a[i] - b[i]);
        return (double)sum / a.Length;
    }

    /// <summary>
    /// Isole le texte blanc/gris clair du jeu : pixels clairs et peu colorés -> noir, tout le reste -> blanc.
    /// Aide l'OCR quand le texte est posé sur un décor chargé (herbe, bouton rouge...).
    /// </summary>
    public BgraImage ToWhiteTextMask(int minLuminance = 165, int maxSaturation = 70)
    {
        var result = new BgraImage(Width, Height);
        var src = Pixels;
        var dst = result.Pixels;
        for (var i = 0; i < src.Length; i += 4)
        {
            int b = src[i], g = src[i + 1], r = src[i + 2];
            var max = Math.Max(r, Math.Max(g, b));
            var min = Math.Min(r, Math.Min(g, b));
            var luminance = (r * 299 + g * 587 + b * 114) / 1000;
            var isText = luminance >= minLuminance && max - min <= maxSaturation;
            var v = isText ? (byte)0 : (byte)255;
            dst[i] = dst[i + 1] = dst[i + 2] = v;
            dst[i + 3] = 255;
        }
        return result;
    }

    /// <summary>
    /// Part de pixels "texte blanc du jeu" (clairs et peu colorés), sur un échantillon.
    /// Quasi nulle -> aucun texte possible, inutile de lancer l'OCR.
    /// </summary>
    public double WhiteTextRatio(int minLuminance = 165, int maxSaturation = 70)
    {
        var hits = 0;
        var count = 0;
        for (var i = 0; i < Pixels.Length; i += 4 * 3)
        {
            int b = Pixels[i], g = Pixels[i + 1], r = Pixels[i + 2];
            var max = Math.Max(r, Math.Max(g, b));
            var min = Math.Min(r, Math.Min(g, b));
            if ((r * 299 + g * 587 + b * 114) / 1000 >= minLuminance && max - min <= maxSaturation) hits++;
            count++;
        }
        return (double)hits / Math.Max(1, count);
    }

    /// <summary>Luminosité moyenne (0..255) : une image presque noire ne vaut pas la peine d'être lue.</summary>
    public double MeanLuminance()
    {
        long sum = 0;
        var count = 0;
        for (var i = 0; i < Pixels.Length; i += 4 * 7)
        {
            sum += (Pixels[i] + Pixels[i + 1] * 2 + Pixels[i + 2]) >> 2;
            count++;
        }
        return (double)sum / Math.Max(1, count);
    }
}
