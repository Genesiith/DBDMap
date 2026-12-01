using System.Runtime.InteropServices.WindowsRuntime;
using DbdCallouts.Core.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace DbdCallouts.Detection;

/// <summary>OCR intégré à Windows (Windows.Media.Ocr) : rien à installer, tout reste sur le PC.</summary>
public sealed class OcrService
{
    private readonly OcrEngine _engine;

    public string LanguageTag { get; }

    private OcrService(OcrEngine engine)
    {
        _engine = engine;
        LanguageTag = engine.RecognizerLanguage.LanguageTag;
    }

    public static IReadOnlyList<string> AvailableLanguages() =>
        OcrEngine.AvailableRecognizerLanguages.Select(l => l.LanguageTag).ToList();

    /// <summary>
    /// Moteur pour la langue du jeu ("en" / "fr") si elle est installée dans Windows,
    /// sinon celui des langues du profil (les noms de maps sont en alphabet latin : ça marche aussi).
    /// </summary>
    public static OcrService Create(string preferredLanguage)
    {
        var tag = OcrEngine.AvailableRecognizerLanguages
            .FirstOrDefault(l => l.LanguageTag.StartsWith(preferredLanguage, StringComparison.OrdinalIgnoreCase))?.LanguageTag;

        var engine = (tag is not null ? OcrEngine.TryCreateFromLanguage(new Language(tag)) : null)
                     ?? OcrEngine.TryCreateFromUserProfileLanguages()
                     ?? throw new InvalidOperationException(
                         "Aucune langue OCR n'est installée dans Windows. Paramètres > Heure et langue > Langue : ajoute « English » ou « Français ».");
        return new OcrService(engine);
    }

    /// <summary>Lignes de texte lues dans l'image.</summary>
    public async Task<IReadOnlyList<string>> ReadLinesAsync(BgraImage image)
    {
        var max = (int)OcrEngine.MaxImageDimension;
        if (image.Width > max || image.Height > max)
            image = image.Scale(Math.Min((double)max / image.Width, (double)max / image.Height) * 0.99);

        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(
            image.Pixels.AsBuffer(), BitmapPixelFormat.Bgra8, image.Width, image.Height, BitmapAlphaMode.Premultiplied);
        var result = await _engine.RecognizeAsync(bitmap);
        return result.Lines.Select(l => l.Text).ToList();
    }
}
