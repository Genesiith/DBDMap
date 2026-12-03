using DbdCallouts.Core.Detection;
using DbdCallouts.Core.Imaging;
using DbdCallouts.Core.Matching;

namespace DbdCallouts.Detection;

public interface IFrameSource
{
    int Width { get; }
    int Height { get; }
    BgraImage Crop(RelativeRect zone);
}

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
    Direct,
    MaskOnly,
    Fallback,
}

public sealed record ZoneReading(string Zone, BgraImage Image, IReadOnlyList<string> Lines, bool FromCache);

public sealed class FrameAnalysis
{
    public required Observation Observation { get; init; }
    public required IReadOnlyList<ZoneReading> Readings { get; init; }
    public TimeSpan Duration { get; init; }
}

public sealed class FrameAnalyzer
{
    private readonly OcrService _ocr;
    private readonly Func<MapMatcher> _matcher;
    private readonly Func<IReadOnlyDictionary<string, RelativeRect>> _zones;
    private readonly Dictionary<string, (byte[] Fingerprint, IReadOnlyList<string> Lines)> _cache = new();

    public double UnchangedThreshold { get; set; } = 2.5;

    public OcrMode Mode { get; set; } = OcrMode.Fallback;

    public double MinWhiteTextRatio { get; set; } = 0.0015;

    public FrameAnalyzer(OcrService ocr, Func<MapMatcher> matcher, Func<IReadOnlyDictionary<string, RelativeRect>> zones)
    {
        _ocr = ocr;
        _matcher = matcher;
        _zones = zones;
    }

    public void ClearCache() => _cache.Clear();

    public int OcrCalls { get; private set; }

    public double? ScaleOverride { get; set; }

    public bool ThrottleRescue { get; set; } = true;

    private long _frame;

    public async Task<FrameAnalysis> AnalyzeAsync(IFrameSource source, bool readIntro, bool readEscMenu, bool readBottomRight,
        bool readRoleCue = false)
    {
        var started = DateTime.UtcNow;
        var zones = _zones();
        var readings = new List<ZoneReading>();

        _frame++;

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
            if (crop.MeanLuminance() >= 4 && crop.WhiteTextRatio() >= MinWhiteTextRatio)
            {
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
            screen = ScreenClassifier.Classify(await Read(Zones.BottomRight, l => ScreenClassifier.Classify(l) != ScreenKind.Unknown,
                l => l.Count == 0));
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

        var escTitle = esc is { Accepted: true } || UnknownMapDetector.LooksLikeEscMenuTitle(escLines);
        if (!readBottomRight && escTitle)
            screen = ScreenClassifier.Classify(await Read(Zones.BottomRight, l => ScreenClassifier.Classify(l) != ScreenKind.Unknown,
                l => l.Count == 0));
        if (screen == ScreenKind.InGameMenu && esc is not null)
            unknownMap ??= UnknownMapDetector.FromEscMenu(escLines, esc);

        var killerCue = false;
        if (readRoleCue)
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

    public static double ScaleFor(int frameHeight) => frameHeight switch
    {
        <= 800 => 2.0,
        <= 1200 => 1.5,
        <= 1600 => 1.25,
        _ => 1.0,
    };
}
