using System.Diagnostics;
using System.IO;
using DbdCallouts.Core;

namespace DbdCallouts.App.Services;

public static class Uninstaller
{
    private static readonly string[] BundledFiles = { "README.txt", "LICENSE.txt", "THIRD-PARTY-NOTICES.md" };
    private const string BundledMapsFolder = "maps";

    public sealed record Step(string Label, Action Run);

    /// <param name="inApp">Run from the DBDMap window itself: there is no other DBDMap to close.</param>
    public static IReadOnlyList<Step> Steps(bool removeSettings, bool inApp = false)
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
        if (inApp) steps.RemoveAt(0);
        if (removeSettings)
            steps.Add(new(Loc.T("Delete your settings, stats and logs", "Supprimer tes réglages, statistiques et logs"), () => DeleteFolder(AppInfo.DataDirectory)));
        return steps;
    }

    public static void ScheduleFileDeletion()
    {
        if (Environment.ProcessPath is not { } exe) return;
        var folder = Path.GetDirectoryName(exe)!;
        var files = new[] { exe }.Concat(BundledFiles.Select(f => Path.Combine(folder, f)))
            .Concat(Directory.EnumerateFiles(folder, "DBDMap.exe*.old")).Where(File.Exists);
        var commands = new List<string> { "ping -n 4 127.0.0.1 >nul", $"del /f /q {string.Join(" ", files.Select(Quote))}" };

        var maps = Path.Combine(folder, BundledMapsFolder);
        if (File.Exists(Path.Combine(maps, MapsFolder.CatalogFileName))) commands.Add($"rmdir /s /q {Quote(maps)}");
        var extracted = Path.Combine(Path.GetTempPath(), ".net", Path.GetFileNameWithoutExtension(exe));
        if (Directory.Exists(extracted)) commands.Add($"rmdir /s /q {Quote(extracted)}");
        commands.Add($"rmdir {Quote(folder)}");

        Process.Start(new ProcessStartInfo("cmd.exe", "/d /c " + string.Join(" & ", commands))
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Path.GetTempPath(),
        });
    }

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

    public const string QuitEventName = @"Local\DBDMap.Quit";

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
