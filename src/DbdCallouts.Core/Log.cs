namespace DbdCallouts.Core;

/// <summary>Journal texte minimal (fichier app.log), sans dépendance.</summary>
public static class Log
{
    private static readonly object Gate = new();
    private static string? _path;

    public static void Init(string directory)
    {
        Directory.CreateDirectory(directory);
        _path = Path.Combine(directory, "app.log");
        try
        {
            // On garde le fichier petit : au-delà de 2 Mo, on repart de zéro (l'ancien devient app.old.log).
            if (File.Exists(_path) && new FileInfo(_path).Length > 2_000_000)
                File.Move(_path, Path.Combine(directory, "app.old.log"), overwrite: true);
        }
        catch { /* ignoré */ }
    }

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message, Exception? ex = null) => Write("ERROR", ex is null ? message : $"{message}\n{ex}");

    private static void Write(string level, string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";
        System.Diagnostics.Debug.WriteLine(line);
        if (_path is null) return;
        lock (Gate)
        {
            try { File.AppendAllText(_path, line + Environment.NewLine); } catch { /* ignoré */ }
        }
    }
}
