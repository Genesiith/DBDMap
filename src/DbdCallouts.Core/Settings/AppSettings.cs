using System.Text.Json;
using System.Text.Json.Serialization;

namespace DbdCallouts.Core.Settings;

public enum PlayerRole
{
    Auto,
    Survivor,
    Killer,
}

public sealed class OverlaySettings
{
    public double? Left { get; set; }
    public double? Top { get; set; }
    public double Width { get; set; } = 460;
    public double Height { get; set; } = 500;
    public double Opacity { get; set; } = 0.92;
    public bool RemoveImageBackground { get; set; } = true;
    public bool AnimateReveal { get; set; } = true;
    public bool HideWhenGameInBackground { get; set; } = true;
}

public sealed class DetectionSettings
{
    public bool Enabled { get; set; } = true;
    public string? Monitor { get; set; }
    public int SearchIntervalMs { get; set; } = 500;
    public int InMatchIntervalMs { get; set; } = 1000;
    public int MenuIntervalMs { get; set; } = 1500;
    public Dictionary<string, Imaging.RelativeRect> Zones { get; set; } = new();
}

public sealed class HotkeySettings
{
    public string ToggleOverlay { get; set; } = "Alt+M";
    public string EditMode { get; set; } = "Alt+E";
    public string Search { get; set; } = "Alt+S";
    public string NextVariant { get; set; } = "Alt+V";
    public string Redetect { get; set; } = "Alt+D";
    public string ToggleRole { get; set; } = "Alt+K";
}

public sealed class AppSettings
{
    public int Version { get; set; } = 1;

    public string? MapsFolder { get; set; }
    public string PreferredPack { get; set; } = "Hens333";
    public string MapNameLanguage { get; set; } = "en";
    public string? UiLanguage { get; set; }
    public PlayerRole Role { get; set; } = PlayerRole.Auto;
    public bool ExcludeOverlayFromCapture { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public bool StartMenuShortcut { get; set; } = true;
    public bool CheckForUpdates { get; set; } = true;
    public bool DebugMode { get; set; }
    public bool FirstRunCompleted { get; set; }

    public OverlaySettings Overlay { get; set; } = new();
    public HotkeySettings Hotkeys { get; set; } = new();
    public DetectionSettings Detection { get; set; } = new();

    public Dictionary<string, string> LastVariants { get; set; } = new();
}

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public string Path { get; }

    public SettingsStore(string path) => Path = path;

    public static string DefaultDirectory => AppInfo.DataDirectory;

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(Path))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(Path), Options) ?? new AppSettings();
        }
        catch (Exception ex)
        {
            try { File.Copy(Path, Path + ".bad", overwrite: true); } catch {  }
            Log.Warn($"settings.json illisible, valeurs par défaut utilisées : {ex.Message}");
        }
        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        var temp = Path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options));
        File.Move(temp, Path, overwrite: true);
    }
}
