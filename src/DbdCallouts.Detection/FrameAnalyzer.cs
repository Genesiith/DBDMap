using DbdCallouts.Core.Detection;
using DbdCallouts.Core.Imaging;
using DbdCallouts.Core.Matching;

namespace DbdCallouts.Detection;

/// <summary>D'où viennent les images : l'écran (en jeu) ou un fichier (outil de test).</summary>
public interface IFrameSource
{
    int Width { get; }
    int Height { get; }
    BgraImage Crop(RelativeRect zone);
}

/// <summary>Zones capturées directement sur un écran : seuls les petits rectangles utiles sont copiés.</summary>
public sealed class ScreenFrameSource : IFrameSource
{
    private readonly ScreenCapture.MonitorInfo _monitor;
    public ScreenFrameSource(ScreenCapture.MonitorInfo monitor) => _monitor = monitor;
    public int Width => _monitor.Width;
    public int Height => _monitor.Height;

    public BgraImage Crop(RelativeRect zone)
    {
        var (x, y, w, h) = zone.ToPixels(Width, Height);
        return ScreenCapture.Capture(_monitor.X + x, _monitor.Y + y, w, h);
    }
}

public sealed class ImageFrameSource : IFrameSource
{
    private readonly BgraImage _image;
    public ImageFrameSource(BgraImage image) => _image = image;
    public int Width => _image.Width;
    public int Height => _image.Height;
    public BgraImage Crop(RelativeRect zone) => _image.Crop(zone);
}

public enum OcrMode
{
    /// <summary>OCR sur l'image telle quelle uniquement.</summary>
    Direct,
    /// <summary>OCR sur le texte blanc isolé uniquement.</summary>
    MaskOnly,
    /// <summary>Image telle quelle, puis texte isolé si la première lecture n'a rien donné d'utile.</summary>
    Fallback,
}

public sealed record ZoneReading(string Zone, BgraImage Image, IReadOnlyList<string> Lines, bool FromCache);

public sealed class FrameAnalysis
{
    public required Observation Observation { get; init; }
    public required IReadOnlyList<ZoneReading> Readings { get; init; }
    public TimeSpan Duration { get; init; }
}

/// <summary>Capture les zones utiles, les lit par OCR, et en déduit map / type d'écran.</summary>
public sealed class FrameAnalyzer
{
    private readonly OcrService _ocr;
    private readonly Func<MapMatcher> _matcher;
    private readonly Func<IReadOnlyDictionary<string, RelativeRect>> _zones;
    private readonly Dictionary<string, (byte[] Fingerprint, IReadOnlyList<string> Lines)> _cache = new();

    /// <summary>Écart d'empreinte en dessous duquel une zone est considérée inchangée (pas de nouvel OCR).</summary>
    public double UnchangedThreshold { get; set; } = 2.5;

    public OcrMode Mode { get; set; } = OcrMode.Fallback;

    /// <summary>En dessous de cette part de pixels "texte blanc", la zone n'est pas lue.</summary>
    public double MinWhiteTextRatio { get; set; } = 0.0015;

    public FrameAnalyzer(OcrService ocr, Func<MapMatcher> matcher, Func<IReadOnlyDictionary<string, RelativeRect>> zones)
    {
        _ocr = ocr;
        _matcher = matcher;
        _zones = zones;
    }

    public void ClearCache() => _cache.Clear();

    /// <summary>Nombre d'appels OCR depuis la création (pour mesurer le coût de la détection).</summary>
    public int OcrCalls { get; private set; }

    /// <summary>Agrandissement imposé avant l'OCR (tests) ; sinon <see cref="ScaleFor"/>.</summary>
    public double? ScaleOverride { get; set; }

    /// <summary>Lecture de secours (texte isolé) une fois sur deux quand la 1re lecture n'est pas prometteuse.</summary>
    public bool ThrottleRescue { get; set; } = true;

    private long _frame;

    /// <param name="readRoleCue">
    /// Lire l'indice Tueur en haut à droite. Il est de toute façon lu quand le nom de map de l'intro
    /// vient d'être reconnu (les deux s'affichent en même temps), ce qui évite de le lire en continu.
    /// </param>
    public async Task<FrameAnalysis> AnalyzeAsync(IFrameSource source, bool readIntro, bool readEscMenu, bool readBottomRight,
        bool readRoleCue = false)
    {
        var started = DateTime.UtcNow;
        var zones = _zones();
        var readings = new List<ZoneReading>();

        _frame++;

        // Lecture d'une zone : OCR direct, puis si ça n'a rien donné d'utile, OCR sur le texte blanc isolé.
        // Cette 2e lecture est faite à chaque fois si la 1re est prometteuse (rien lu, ou un nom presque reconnu),
        // sinon une fois sur deux seulement : c'est elle qui coûte le plus dans les menus et en partie.
        async Task<IReadOnlyList<string>> Read(string zone, Func<IReadOnlyList<string>, bool> isUseful,
            Func<IReadOnlyList<string>, bool>? isPromising = null)
        {
            if (!zones.TryGetValue(zone, out var rect)) return Array.Empty<string>();
            var crop = source.Crop(rect);
            var fingerprint = crop.Fingerprint();

            if (_cache.TryGetValue(zone, out var cached) &&
                BgraImage.FingerprintDistance(cached.Fingerprint, fingerprint) < UnchangedThreshold)
            {
                readings.Add(new ZoneReading(zone, crop, cached.Lines, FromCache: true));
                return cached.Lines;
            }

            var lines = new List<string>();
            // Écran noir ou aucun pixel de texte blanc : rien à lire, on économise l'OCR.
            if (crop.MeanLuminance() >= 4 && crop.WhiteTextRatio() >= MinWhiteTextRatio)
            {
                // Le texte du menu Échap est 2 fois plus petit que celui de l'intro : on l'agrandit un peu plus.
                var scale = (ScaleOverride ?? ScaleFor(source.Height)) * (zone == Zones.EscMenu ? 4.0 / 3 : 1);
                var scaled = crop.Scale(scale);
                if (Mode != OcrMode.MaskOnly)
                {
                    OcrCalls++;
                    lines.AddRange(await _ocr.ReadLinesAsync(scaled));
                }
                var rescue = Mode == OcrMode.Fallback && !isUseful(lines) &&
                             (!ThrottleRescue || (isPromising?.Invoke(lines) ?? false) || _frame % 2 == 0);
                if (Mode == OcrMode.MaskOnly || rescue)
                {
                    OcrCalls++;
                    lines.AddRange(await _ocr.ReadLinesAsync(scaled.ToWhiteTextMask()));
                }
            }

            _cache[zone] = (fingerprint, lines);
            readings.Add(new ZoneReading(zone, crop, lines, FromCache: false));
            return lines;
        }

        var matcher = _matcher();
        MatchResult? intro = null, esc = null;
        var screen = ScreenKind.Unknown;

        if (readBottomRight)
            // Rien lu sur le bouton : il est peut-être rouge (PLAY du lobby tueur), la lecture du texte isolé est utile.
            screen = ScreenClassifier.Classify(await Read(Zones.BottomRight, l => ScreenClassifier.Classify(l) != ScreenKind.Unknown,
                l => l.Count == 0));
        // Une lecture de nom de map n'est "suffisante" que si elle est quasi certaine ; sinon la 2e lecture
        // (texte isolé) peut faire mieux, et le matcher garde la meilleure des deux.
        bool Certain(IReadOnlyList<string> l) => matcher.Match(l) is { Accepted: true, Score: >= 0.95 };
        bool NearlyAName(IReadOnlyList<string> l) => matcher.Match(l).Top.FirstOrDefault()?.Score >= 0.6;
        var menuVisible = false;
        string? unknownMap = null;
        if (readIntro)
        {
            var lines = await Read(Zones.Intro, Certain, NearlyAName);
            intro = matcher.Match(lines);
            menuVisible = ScreenClassifier.HasBackButton(lines);
            if (!menuVisible) unknownMap = UnknownMapDetector.FromIntro(lines, intro);
        }
        IReadOnlyList<string> escLines = Array.Empty<string>();
        if (readEscMenu)
        {
            escLines = await Read(Zones.EscMenu, Certain, NearlyAName);
            esc = matcher.Match(escLines);
        }

        // Un nom lu dans la zone du menu Échap ne vaut que si le menu est ouvert (QUIT en bas à droite) :
        // on vérifie le bouton, même quand il n'était pas prévu de le lire.
        var escTitle = esc is { Accepted: true } || UnknownMapDetector.LooksLikeEscMenuTitle(escLines);
        if (!readBottomRight && escTitle)
            screen = ScreenClassifier.Classify(await Read(Zones.BottomRight, l => ScreenClassifier.Classify(l) != ScreenKind.Unknown,
                l => l.Count == 0));
        if (screen == ScreenKind.InGameMenu && esc is not null)
            unknownMap ??= UnknownMapDetector.FromEscMenu(escLines, esc);

        var killerCue = false;
        if (readRoleCue || intro is { Accepted: true })
            killerCue = RoleClassifier.IsKillerCue(await Read(Zones.RoleCue, RoleClassifier.IsKillerCue));

        return new FrameAnalysis
        {
            Observation = new Observation
            {
                Intro = intro, EscMenu = esc, Screen = screen, KillerCue = killerCue, MenuVisible = menuVisible,
                UnknownMapName = unknownMap,
            },
            Readings = readings,
            Duration = DateTime.UtcNow - started,
        };
    }

    /// <summary>
    /// L'OCR de Windows lit bien un texte d'environ 30-60 px de haut : on agrandit sous la 4K.
    /// (1080p : ×1,5 lit aussi bien que ×2 sur toutes les captures de test, pour ~35 % de calcul en moins.)
    /// </summary>
    public static double ScaleFor(int frameHeight) => frameHeight switch
    {
        <= 800 => 2.0,
        <= 1200 => 1.5,
        <= 1600 => 1.25,
        _ => 1.0,
    };
}
