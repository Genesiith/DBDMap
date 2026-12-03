using System.Collections.Concurrent;
using System.Windows.Media.Imaging;

namespace DbdCallouts.App.Services;

public sealed class ThumbnailCache
{
    private readonly ConcurrentDictionary<string, Task<BitmapSource?>> _cache = new();

    public Task<BitmapSource?> GetAsync(string path, int pixelWidth) =>
        _cache.GetOrAdd($"{pixelWidth}|{path}", _ => Task.Run(() => Load(path, pixelWidth)));

    public BitmapSource? TryGet(string path, int pixelWidth) =>
        _cache.TryGetValue($"{pixelWidth}|{path}", out var task) && task.IsCompletedSuccessfully ? task.Result : null;

    public void Clear() => _cache.Clear();

    private static BitmapSource? Load(string path, int pixelWidth)
    {
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(path);
            bitmap.DecodePixelWidth = pixelWidth;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }
}
