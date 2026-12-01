using DbdCallouts.Core.Imaging;

namespace DbdCallouts.Tests;

public class BackgroundRemoverTests
{
    private static BgraImage Filled(int w, int h, (byte R, byte G, byte B) color)
    {
        var img = new BgraImage(w, h);
        for (var i = 0; i < w * h; i++)
        {
            img.Pixels[i * 4] = color.B;
            img.Pixels[i * 4 + 1] = color.G;
            img.Pixels[i * 4 + 2] = color.R;
            img.Pixels[i * 4 + 3] = 255;
        }
        return img;
    }

    private static void Rect(BgraImage img, int x0, int y0, int x1, int y1, (byte R, byte G, byte B) color)
    {
        for (var y = y0; y < y1; y++)
        for (var x = x0; x < x1; x++)
        {
            var i = (y * img.Width + x) * 4;
            img.Pixels[i] = color.B; img.Pixels[i + 1] = color.G; img.Pixels[i + 2] = color.R;
        }
    }

    private static byte Alpha(BgraImage img, int x, int y) => img.Pixels[(y * img.Width + x) * 4 + 3];

    [Fact]
    public void PatternedBackground_IsRemoved_AndMapKept()
    {
        // Fond bleu nuit avec des "croix" plus claires (comme Hens333), carte claire cernée de noir.
        var img = Filled(200, 200, (38, 42, 68));
        for (var k = 0; k < 200; k += 25) Rect(img, k, k / 2, k + 8, k / 2 + 3, (78, 84, 130));
        Rect(img, 48, 48, 152, 152, (0, 0, 0));
        Rect(img, 50, 50, 150, 150, (140, 150, 230));

        var result = BackgroundRemover.Process(img);

        Assert.True(result.Applied, result.Reason);
        Assert.Equal(0, Alpha(img, 5, 190));
        Assert.Equal(255, Alpha(img, 100, 100));
        Assert.Equal(255, Alpha(img, 49, 100)); // contour conservé
        Assert.InRange(result.CropX, 40, 48);
        Assert.InRange(result.CropWidth, 104, 120);
    }

    [Fact]
    public void ImageWithoutUniformBorder_IsLeftUntouched()
    {
        // Rendu "3D" : chaque pixel du bord a une couleur différente.
        var img = new BgraImage(120, 120);
        var rng = new Random(1);
        rng.NextBytes(img.Pixels);
        for (var i = 3; i < img.Pixels.Length; i += 4) img.Pixels[i] = 255;

        var result = BackgroundRemover.Process(img);

        Assert.False(result.Applied);
        Assert.All(Enumerable.Range(0, 120 * 120), i => Assert.Equal(255, img.Pixels[i * 4 + 3]));
    }

    [Fact]
    public void MapFillingTheWholeImage_IsNotErased()
    {
        var img = Filled(100, 100, (120, 120, 120));
        var result = BackgroundRemover.Process(img);
        Assert.False(result.Applied);
        Assert.Equal(255, Alpha(img, 50, 50));
    }
}
