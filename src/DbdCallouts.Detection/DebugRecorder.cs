using System.Text;
using DbdCallouts.Core;

namespace DbdCallouts.Detection;

/// <summary>
/// Mode debug : enregistre chaque zone lue (image), le texte reconnu, la map choisie et son score,
/// dans logs\debug\&lt;date&gt;\. Les anciennes sessions sont supprimées (on en garde 5).
/// </summary>
public sealed class DebugRecorder
{
    private const int MaxImagesPerSession = 600;
    private const int SessionsToKeep = 5;

    private readonly string _folder;
    private readonly string _logPath;
    private int _images;

    public string Folder => _folder;

    public DebugRecorder(string debugRoot)
    {
        Directory.CreateDirectory(debugRoot);
        foreach (var old in Directory.GetDirectories(debugRoot).OrderByDescending(d => d).Skip(SessionsToKeep - 1))
        {
            try { Directory.Delete(old, recursive: true); } catch { /* ignoré */ }
        }
        _folder = Path.Combine(debugRoot, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"));
        Directory.CreateDirectory(_folder);
        _logPath = Path.Combine(_folder, "detection.log");
    }

    public async Task RecordAsync(FrameAnalysis analysis, string state, string? decision)
    {
        var stamp = DateTime.Now.ToString("HH-mm-ss.fff");
        var sb = new StringBuilder();
        sb.AppendLine($"[{stamp}] état={state} durée={analysis.Duration.TotalMilliseconds:0} ms écran={analysis.Observation.Screen}");

        foreach (var reading in analysis.Readings)
        {
            var text = reading.Lines.Count == 0 ? "(rien)" : string.Join(" | ", reading.Lines);
            sb.AppendLine($"  {reading.Zone}{(reading.FromCache ? " (inchangé)" : "")} : {text}");

            if (!reading.FromCache && reading.Lines.Count > 0 && _images < MaxImagesPerSession)
            {
                _images++;
                try { await ImageFiles.SavePngAsync(reading.Image, Path.Combine(_folder, $"{stamp}_{reading.Zone}.png")); }
                catch (Exception ex) { Log.Warn("Debug : image non enregistrée : " + ex.Message); }
            }
        }

        if (analysis.Observation.Intro is { } intro) sb.AppendLine("  intro -> " + intro);
        if (analysis.Observation.EscMenu is { } esc) sb.AppendLine("  échap -> " + esc);
        if (decision is not null) sb.AppendLine("  >>> " + decision);

        try { await File.AppendAllTextAsync(_logPath, sb.ToString()); }
        catch { /* ignoré */ }
    }
}
