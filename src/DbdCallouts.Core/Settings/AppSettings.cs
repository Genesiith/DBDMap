using System.Text.Json;
using System.Text.Json.Serialization;

namespace DbdCallouts.Core.Settings;

public enum PlayerRole
{
    /// <summary>Pas encore de détection fiable du rôle : la map s'affiche (comme en Survivant).</summary>
    Auto,
    Survivor,
    Killer,
}

public sealed class OverlaySettings
{
    /// <summary>Position en pixels logiques (DIP) ; null = position par défaut à droite de l'écran.</summary>
    public double? Left { get; set; }
    public double? Top { get; set; }
    public double Width { get; set; } = 460;
    public double Height { get; set; } = 500;
    /// <summary>Opacité de l'image (0.2 à 1).</summary>
    public double Opacity { get; set; } = 0.92;
    /// <summary>Retire le fond uni autour des cartes (fond bleu à croix de Hens333, gris de KaiserAleex...).</summary>
    public bool RemoveImageBackground { get; set; } = true;
    /// <summary>À l'apparition, la map arrive au centre de l'écran puis glisse jusqu'à sa place.</summary>
    public bool AnimateReveal { get; set; } = true;
    /// <summary>Cacher la map quand une autre fenêtre que le jeu est au premier plan (navigateur, Discord...).</summary>
    public bool HideWhenGameInBackground { get; set; } = true;
}

public sealed class DetectionSettings
{
    public bool Enabled { get; set; } = true;
    /// <summary>Écran où tourne le jeu (nom Windows, ex. \\.\DISPLAY1). Null = écran principal.</summary>
    public string? Monitor { get; set; }
    /// <summary>Intervalle entre deux lectures en cherchant la map (ms).</summary>
    public int SearchIntervalMs { get; set; } = 500;
    /// <summary>Intervalle entre deux lectures pendant la partie (ms).</summary>
    public int InMatchIntervalMs { get; set; } = 1000;
    /// <summary>Intervalle quand un menu est affiché (lobby, boutique...) : l'intro ne peut pas y apparaître (ms).</summary>
    public int MenuIntervalMs { get; set; } = 1500;
    /// <summary>Zones lues (coordonnées relatives). Vide = valeurs par défaut.</summary>
    public Dictionary<string, Imaging.RelativeRect> Zones { get; set; } = new();
}

public sealed class HotkeySettings
{
    public string ToggleOverlay { get; set; } = "Alt+M";
    public string EditMode { get; set; } = "Alt+E";
    public string Search { get; set; } = "Alt+S";
    public string NextVariant { get; set; } = "Alt+V";
    // Alt+R est souvent pris par l'overlay AMD Radeon, Alt+Z par NVIDIA : on les évite.
    public string Redetect { get; set; } = "Alt+D";
    public string ToggleRole { get; set; } = "Alt+K";
}

public sealed class AppSettings
{
    public int Version { get; set; } = 1;

    /// <summary>Dossier "maps" (contient maps.json et packs/). Null = recherche automatique à côté de l'exe.</summary>
    public string? MapsFolder { get; set; }
    public string PreferredPack { get; set; } = "Hens333";
    /// <summary>Langue des noms de maps affichés : "en" ou "fr" (idéalement celle du jeu).</summary>
    public string MapNameLanguage { get; set; } = "en";
    /// <summary>Langue de l'interface : "en" ou "fr". Null = pas encore choisie (écran de choix au lancement).</summary>
    public string? UiLanguage { get; set; }
    public PlayerRole Role { get; set; } = PlayerRole.Auto;
    /// <summary>Rend l'overlay invisible aux captures d'écran (nécessaire pour l'OCR ; le cache aussi d'OBS/Discord).</summary>
    public bool ExcludeOverlayFromCapture { get; set; } = true;
    public bool StartWithWindows { get; set; }
    /// <summary>Raccourci "DBDMap" dans le menu Démarrer (recherche Windows).</summary>
    public bool StartMenuShortcut { get; set; } = true;
    /// <summary>Au lancement, demander à GitHub s'il existe une version plus récente.</summary>
    public bool CheckForUpdates { get; set; } = true;
    public bool DebugMode { get; set; }
    public bool FirstRunCompleted { get; set; }

    public OverlaySettings Overlay { get; set; } = new();
    public HotkeySettings Hotkeys { get; set; } = new();
    public DetectionSettings Detection { get; set; } = new();

    /// <summary>Dernière variante choisie par map (ex. étage de Midwich).</summary>
    public Dictionary<string, string> LastVariants { get; set; } = new();
}

/// <summary>Lecture/écriture de settings.json dans %AppData%\DbdCallouts.</summary>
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
            // Fichier corrompu : on le garde de côté et on repart des valeurs par défaut.
            try { File.Copy(Path, Path + ".bad", overwrite: true); } catch { /* ignoré */ }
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
