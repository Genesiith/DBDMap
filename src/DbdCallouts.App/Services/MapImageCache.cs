using System.Collections.Concurrent;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DbdCallouts.Core;
using DbdCallouts.Core.Imaging;

namespace DbdCallouts.App.Services;

/// <summary>
/// Prépare les images de maps : décodage, retrait du fond (option), recadrage.
/// Le résultat détouré est mis en cache sur disque (%LocalAppData%\DbdCallouts\cache) :
/// le calcul n'est fait qu'une fois par image.
/// </summary>
public sealed class MapImageCache
{
    private const int MaxPixelWidth = 1600;

    private readonly string _folder = AppInfo.CacheDirectory;
    private const int MemoryEntries = 8;

    private readonly ConcurrentDictionary<string, Task<BitmapSource>> _memory = new();
    private readonly ConcurrentQueue<string> _memoryOrder = new();

    /// <summary>Charge l'image (en arrière-plan). Lève une exception si le fichier est illisible.</summary>
    public Task<BitmapSource> GetAsync(string path, bool removeBackground)
    {
        var key = Key(path, removeBackground);
        var added = false;
        var task = _memory.GetOrAdd(key, _ =>
        {
            added = true;
            return Task.Run(() => Load(path, removeBackground));
        });

        if (added)
        {
            // Seules les dernières images restent en mémoire ; les autres sont relues depuis le cache disque.
            _memoryOrder.Enqueue(key);
            while (_memoryOrder.Count > MemoryEntries && _memoryOrder.TryDequeue(out var old))
                _memory.TryRemove(old, out _);
        }
        return task;
    }

    /// <summary>
    /// Prépare à l'avance le détourage des images (écrit sur disque, ne garde rien en mémoire),
    /// pour que l'affichage soit instantané en partie.
    /// </summary>
    public void Prewarm(IEnumerable<string> paths, bool removeBackground)
    {
        if (!removeBackground) return;
        var list = paths.ToList();
        _ = Task.Run(() =>
        {
            foreach (var path in list)
            {
                try
                {
                    if (!File.Exists(Path.Combine(_folder, Key(path, true) + ".png"))) Load(path, true);
                }
                catch { /* signalé au moment de l'affichage */ }
            }
            GC.Collect(); // libère tout de suite les gros tampons temporaires
        });
    }

    private BitmapSource Load(string path, bool removeBackground)
    {
        if (!removeBackground) return Decode(path);

        var cacheFile = Path.Combine(_folder, Key(path, true) + ".png");
        if (File.Exists(cacheFile))
        {
            try { return Decode(cacheFile); }
            catch { /* cache abîmé : on recalcule */ }
        }

        var source = new FormatConvertedBitmap(Decode(path), PixelFormats.Bgra32, null, 0);
        var image = new BgraImage(source.PixelWidth, source.PixelHeight);
        source.CopyPixels(image.Pixels, source.PixelWidth * 4, 0);

        var started = DateTime.UtcNow;
        var result = BackgroundRemover.Process(image);
        Log.Info($"Fond : {Path.GetFileName(path)} -> {result.Reason} ({result.RemovedFraction:P0}, {(DateTime.UtcNow - started).TotalMilliseconds:0} ms)");

        var final = result.Applied ? image.Crop(result.CropX, result.CropY, result.CropWidth, result.CropHeight) : image;
        var bitmap = BitmapSource.Create(final.Width, final.Height, 96, 96, PixelFormats.Bgra32, null, final.Pixels, final.Width * 4);
        bitmap.Freeze();

        try
        {
            Directory.CreateDirectory(_folder);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(cacheFile);
            encoder.Save(stream);
        }
        catch (Exception ex)
        {
            Log.Warn("Cache d'image non écrit : " + ex.Message);
        }
        return bitmap;
    }

    private static BitmapSource Decode(string path)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.UriSource = new Uri(path);
        bitmap.CacheOption = BitmapCacheOption.OnLoad;   // le fichier n'est pas verrouillé
        bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        bitmap.EndInit();
        bitmap.Freeze();

        if (bitmap.PixelWidth <= MaxPixelWidth) return bitmap;

        // Très grandes images : on réduit pour limiter la mémoire.
        var scale = (double)MaxPixelWidth / bitmap.PixelWidth;
        var scaled = new TransformedBitmap(bitmap, new ScaleTransform(scale, scale));
        scaled.Freeze();
        return scaled;
    }

    private static string Key(string path, bool removeBackground)
    {
        var info = new FileInfo(path);
        var raw = $"{path}|{info.Length}|{info.LastWriteTimeUtc.Ticks}|{removeBackground}|{BackgroundRemover.Version}|{MaxPixelWidth}";
        return Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(raw)))[..16];
    }
}
