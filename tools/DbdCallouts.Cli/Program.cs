using DbdCallouts.Core;
using DbdCallouts.Core.Catalog;
using DbdCallouts.Core.Matching;
using DbdCallouts.Core.Packs;
using DbdCallouts.Core.Detection;
using DbdCallouts.Core.Imaging;
using DbdCallouts.Detection;

// Outil de test en ligne de commande (sans jeu, sans interface).
//   dbdcallouts-cli scan   [dossier maps]          -> rapport des packs d'images
//   dbdcallouts-cli match  "ligne 1" "ligne 2" ... -> teste le matching sur du texte
//   dbdcallouts-cli search "coa"                   -> teste la recherche manuelle
// L'étape (b) ajoutera : detect <dossier de captures>

Console.OutputEncoding = System.Text.Encoding.UTF8;

if (args.Length == 0)
{
    Console.WriteLine("Usage : scan [dossier maps] | match \"texte\"... | search \"texte\"");
    return 1;
}

var mapsFolder = MapsFolder.Locate(args[0] == "scan" && args.Length > 1 ? args[1] : null, AppContext.BaseDirectory)
                 ?? MapsFolder.Locate(null, Environment.CurrentDirectory);
if (mapsFolder is null)
{
    Console.Error.WriteLine("Dossier maps introuvable (il doit contenir maps.json).");
    return 2;
}

var catalog = MapCatalog.Load(Path.Combine(mapsFolder, MapsFolder.CatalogFileName));

switch (args[0])
{
    case "scan":
    {
        var index = PackIndex.Scan(Path.Combine(mapsFolder, MapsFolder.PacksFolderName), catalog);
        Console.WriteLine(index.BuildReport(catalog));
        return 0;
    }
    case "match":
    {
        var result = new MapMatcher(catalog).Match(args.Skip(1));
        Console.WriteLine(result);
        if (result.Realm is not null) Console.WriteLine($"royaume : {result.Realm.En} ({result.RealmScore:0.000})");
        foreach (var c in result.Top) Console.WriteLine($"  {c.Score:0.000}  {c.Map.En}  <- « {c.MatchedText} »");
        return result.Accepted ? 0 : 3;
    }
    case "detect":
        return await Detect(catalog, args.Skip(1).ToArray());
    case "bench":
        return await Bench(catalog, args.Skip(1).ToArray());
    case "bg":
    {
        // bg <dossier de sortie> : applique le retrait de fond à toutes les images des packs.
        var output = args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "dbdcallouts-bg");
        var index = PackIndex.Scan(Path.Combine(mapsFolder, MapsFolder.PacksFolderName), catalog);
        foreach (var pack in index.Packs)
        {
            int applied = 0, skipped = 0;
            foreach (var map in catalog.Maps)
            {
                foreach (var img in index.Get(pack, map.Id))
                {
                    var image = await ImageFiles.LoadAsync(img.Path);
                    if (image.Width > 1600) image = image.Scale(1600.0 / image.Width);
                    var result = BackgroundRemover.Process(image);
                    if (result.Applied)
                    {
                        applied++;
                        image = image.Crop(result.CropX, result.CropY, result.CropWidth, result.CropHeight);
                    }
                    else skipped++;
                    Console.WriteLine($"  {pack,-12} {map.En,-40} {(result.Applied ? "OK " : "-- ")} {result.Reason}");
                    await ImageFiles.SavePngAsync(image, Path.Combine(output, pack, $"{map.Id}{(img.IsBase ? "" : "_" + img.Variant)}.png"));
                }
            }
            Console.WriteLine($"== {pack} : {applied} détourées, {skipped} laissées intactes");
        }
        return 0;
    }
    case "search":
    {
        foreach (var hit in new MapSearch(catalog).Search(string.Join(' ', args.Skip(1))))
            Console.WriteLine($"  {hit.Score,5:0.0}  {hit.Map.En}  ({hit.Map.RealmEntry.En})  via « {hit.MatchedName} »");
        return 0;
    }
    default:
        Console.Error.WriteLine($"Commande inconnue : {args[0]}");
        return 1;
}

// bench <fichiers...> : coût d'un tick de détection "recherche de map" (comme dans le lobby / les menus),
// écran supposé animé (pas de cache). Affiche le temps moyen, le temps CPU et le nombre d'OCR par tick.
static async Task<int> Bench(MapCatalog catalog, string[] files)
{
    const int Iterations = 12;
    var ocr = OcrService.Create("en");
    var matcher = new MapMatcher(catalog);
    var analyzer = new FrameAnalyzer(ocr, () => matcher, Zones.Defaults);
    var scaleIndex = Array.IndexOf(files, "--scale");
    if (scaleIndex >= 0)
    {
        analyzer.ScaleOverride = double.Parse(files[scaleIndex + 1], System.Globalization.CultureInfo.InvariantCulture);
        files = files.Where((_, i) => i != scaleIndex && i != scaleIndex + 1).ToArray();
    }
    var process = System.Diagnostics.Process.GetCurrentProcess();

    Console.WriteLine($"{"capture",-40} {"ms/tick",8} {"CPU ms",8} {"OCR/tick",9}  menu");
    foreach (var file in files)
    {
        var image = await ImageFiles.LoadAsync(file);
        if (image.Height > 1080) image = image.Scale(1080.0 / image.Height);
        var source = new ImageFrameSource(image);

        analyzer.ClearCache();
        await analyzer.AnalyzeAsync(source, true, true, false); // échauffement

        var calls = analyzer.OcrCalls;
        process.Refresh();
        var cpu = process.TotalProcessorTime;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var menu = false;
        for (var i = 0; i < Iterations; i++)
        {
            analyzer.ClearCache();
            menu = (await analyzer.AnalyzeAsync(source, readIntro: true, readEscMenu: true, readBottomRight: false)).Observation.MenuVisible;
        }
        watch.Stop();
        process.Refresh();
        var cpuMs = (process.TotalProcessorTime - cpu).TotalMilliseconds / Iterations;
        Console.WriteLine($"{Path.GetFileName(file),-40} {watch.ElapsedMilliseconds / (double)Iterations,8:0} {cpuMs,8:0} {(analyzer.OcrCalls - calls) / (double)Iterations,9:0.0}  {(menu ? "oui" : "-")}");
    }
    return 0;
}

// detect <dossier ou fichier> [--crops <dossier>] [--lang en|fr]
// Lance la même analyse que l'appli sur des captures d'écran, sans jouer.
static async Task<int> Detect(MapCatalog catalog, string[] args)
{
    if (args.Length == 0)
    {
        Console.Error.WriteLine("Usage : detect <dossier ou fichier> [--crops <dossier>] [--lang en|fr]");
        return 1;
    }

    string? cropsFolder = null;
    var language = "en";
    var mode = OcrMode.Fallback;
    double? scale = null;
    int? height = null;
    for (var i = 1; i < args.Length - 1; i++)
    {
        if (args[i] == "--crops") cropsFolder = args[i + 1];
        if (args[i] == "--lang") language = args[i + 1];
        if (args[i] == "--mode") mode = Enum.Parse<OcrMode>(args[i + 1], ignoreCase: true);
        if (args[i] == "--scale") scale = double.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture);
        if (args[i] == "--height") height = int.Parse(args[i + 1]);
    }

    var files = Directory.Exists(args[0])
        ? Directory.GetFiles(args[0]).Where(f => new[] { ".png", ".jpg", ".jpeg", ".webp", ".bmp" }
            .Contains(Path.GetExtension(f).ToLowerInvariant())).OrderBy(f => f).ToArray()
        : new[] { args[0] };

    var ocr = OcrService.Create(language);
    Console.WriteLine($"OCR : {ocr.LanguageTag} (installées : {string.Join(", ", OcrService.AvailableLanguages())})");
    var matcher = new MapMatcher(catalog);
    var analyzer = new FrameAnalyzer(ocr, () => matcher, Zones.Defaults) { Mode = mode, ThrottleRescue = false, ScaleOverride = scale };
    var summary = new List<string>();

    foreach (var file in files)
    {
        BgraImage image;
        try { image = await ImageFiles.LoadAsync(file); }
        catch (Exception ex)
        {
            Console.WriteLine($"\n## {Path.GetFileName(file)} : illisible ({ex.Message})");
            continue;
        }

        // --height 1080 : simule une autre résolution (les captures 4K réduites en 1080p, par exemple).
        if (height is not null && image.Height != height) image = image.Scale((double)height / image.Height);
        analyzer.ClearCache();
        var analysis = await analyzer.AnalyzeAsync(new ImageFrameSource(image), readIntro: true, readEscMenu: true, readBottomRight: true, readRoleCue: true);
        var o = analysis.Observation;

        Console.WriteLine($"\n## {Path.GetFileName(file)}  ({image.Width}x{image.Height}, {analysis.Duration.TotalMilliseconds:0} ms)");
        foreach (var r in analysis.Readings)
            Console.WriteLine($"   {r.Zone,-12} : {(r.Lines.Count == 0 ? "(rien)" : string.Join(" | ", r.Lines))}");
        Console.WriteLine($"   écran        -> {o.Screen}");
        Console.WriteLine($"   intro        -> {o.Intro}");
        Console.WriteLine($"   menu Échap   -> {o.EscMenu}");
        Console.WriteLine($"   rôle         -> {(o.KillerCue ? "Tueur" : "-")}");

        if (cropsFolder is not null)
            foreach (var r in analysis.Readings)
                await ImageFiles.SavePngAsync(r.Image, Path.Combine(cropsFolder, $"{Path.GetFileNameWithoutExtension(file)}_{r.Zone}.png"));

        var map = new[] { o.Intro, o.EscMenu }.Where(m => m is { Accepted: true }).OrderByDescending(m => m!.Score).FirstOrDefault();
        summary.Add($"{Path.GetFileName(file),-48} {o.Screen,-11} {(map is null ? "-" : $"{map.Map!.En} ({map.Score:0.00})"),-40} {(o.KillerCue ? "Tueur" : "-"),-6} {analysis.Duration.TotalMilliseconds,5:0} ms");
    }

    Console.WriteLine($"\n===== Résumé (mode {mode}) =====");
    foreach (var line in summary) Console.WriteLine(line);
    return 0;
}
