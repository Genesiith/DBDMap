using System.Diagnostics;
using System.IO;
using DbdCallouts.Core;

namespace DbdCallouts.App.Services;

/// <summary>
/// Désinstallation de DBDMap, étape par étape. Ne touche qu'à ce que DBDMap a créé : son raccourci, son lancement
/// avec Windows, son inscription dans la liste des applications, ses données et ses propres fichiers
/// (jamais le reste du dossier où l'utilisateur l'a mis).
/// </summary>
public static class Uninstaller
{
    /// <summary>Fichiers livrés dans le zip, à côté de l'exe.</summary>
    private static readonly string[] BundledFiles = { "README.txt", "LICENSE.txt", "THIRD-PARTY-NOTICES.md" };
    private const string BundledMapsFolder = "maps";

    public sealed record Step(string Label, Action Run);

    public static IReadOnlyList<Step> Steps(bool removeSettings)
    {
        var steps = new List<Step>
        {
            new(Loc.T("Close DBDMap", "Fermer DBDMap"), CloseOtherInstances),
            new(Loc.T("Turn off Start with Windows", "Retirer le lancement avec Windows"), () => StartupRegistration.Set(false)),
            new(Loc.T("Remove the Start menu shortcut", "Supprimer le raccourci du menu Démarrer"), () => StartMenuShortcut.Refresh(false)),
            new(Loc.T("Remove DBDMap from the app list", "Retirer DBDMap de la liste des applications"), UninstallRegistration.Remove),
            new(Loc.T("Delete the image cache", "Supprimer le cache des images"),
                () => DeleteFolder(Path.GetDirectoryName(AppInfo.CacheDirectory)!)),
        };
        if (removeSettings)
            steps.Add(new(Loc.T("Delete your settings and logs", "Supprimer tes réglages et les logs"), () => DeleteFolder(AppInfo.DataDirectory)));
        return steps;
    }

    /// <summary>
    /// L'exe ne peut pas se supprimer lui-même : un cmd caché attend la fermeture de DBDMap, puis efface ses fichiers,
    /// le dossier maps livré avec lui et le dossier s'il est vide.
    /// </summary>
    public static void ScheduleFileDeletion()
    {
        if (Environment.ProcessPath is not { } exe) return;
        var folder = Path.GetDirectoryName(exe)!;
        var files = new[] { exe }.Concat(BundledFiles.Select(f => Path.Combine(folder, f))).Where(File.Exists);
        var commands = new List<string> { "ping -n 4 127.0.0.1 >nul", $"del /f /q {string.Join(" ", files.Select(Quote))}" };

        var maps = Path.Combine(folder, BundledMapsFolder);
        if (File.Exists(Path.Combine(maps, MapsFolder.CatalogFileName))) commands.Add($"rmdir /s /q {Quote(maps)}");
        // Bibliothèques natives extraites par l'exe autonome (%TEMP%\.net\DBDMap)
        var extracted = Path.Combine(Path.GetTempPath(), ".net", Path.GetFileNameWithoutExtension(exe));
        if (Directory.Exists(extracted)) commands.Add($"rmdir /s /q {Quote(extracted)}");
        commands.Add($"rmdir {Quote(folder)}"); // seulement s'il est vide

        Process.Start(new ProcessStartInfo("cmd.exe", "/d /c " + string.Join(" & ", commands))
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Path.GetTempPath(), // pas dans le dossier à supprimer
        });
    }

    /// <summary>Taille de l'exe et du dossier maps livré, pour la liste des applications.</summary>
    public static long AppFilesSize(string folder)
    {
        try
        {
            var size = Environment.ProcessPath is { } exe && File.Exists(exe) ? new FileInfo(exe).Length : 0;
            var maps = Path.Combine(folder, BundledMapsFolder);
            if (Directory.Exists(maps))
                size += new DirectoryInfo(maps).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
            return size;
        }
        catch
        {
            return 0;
        }
    }

    /// <summary>Demande à DBDMap lancé de se fermer (son icône part proprement), sinon le ferme de force.</summary>
    private static void CloseOtherInstances()
    {
        if (EventWaitHandle.TryOpenExisting(QuitEventName, out var quit))
            using (quit) quit.Set();

        using var current = Process.GetCurrentProcess();
        foreach (var process in Process.GetProcessesByName(current.ProcessName))
        {
            using (process)
            {
                if (process.Id == current.Id) continue;
                if (process.WaitForExit(4000)) continue;
                process.Kill();
                process.WaitForExit(5000);
            }
        }
    }

    /// <summary>Signal « ferme-toi » écouté par DBDMap lancé (voir App).</summary>
    public const string QuitEventName = @"Local\DBDMap.Quit";

    /// <summary>Supprime un dossier, en réessayant si un fichier est encore ouvert (antivirus, appli qui vient d'être fermée).</summary>
    private static void DeleteFolder(string path)
    {
        for (var attempt = 1; Directory.Exists(path); attempt++)
        {
            try
            {
                Directory.Delete(path, recursive: true);
            }
            catch (IOException) when (attempt < 5) { }
            catch (UnauthorizedAccessException) when (attempt < 5) { }
            if (!Directory.Exists(path)) break;
            if (attempt >= 5) throw new IOException(Loc.T("Some files are still in use: ", "Des fichiers sont encore utilisés : ") + path);
            Thread.Sleep(400);
        }
    }

    private static string Quote(string path) => $"\"{path}\"";
}
