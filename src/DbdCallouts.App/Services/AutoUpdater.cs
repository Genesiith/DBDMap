using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using DbdCallouts.Core;
using DbdCallouts.Core.Updates;

namespace DbdCallouts.App.Services;

/// <summary>
/// Automatic updates. A new version is downloaded in the background and checked (size and SHA-256) into
/// %LocalAppData%\DBDMap\update. It is put in place when DBDMap starts: the running exe is renamed (Windows allows it),
/// the new one takes its name, the changed maps files are copied, and the new version starts.
/// Only DBDMap's own files are touched, never the game.
/// </summary>
public static class AutoUpdater
{
    private const string ReadyFileName = "ready.json";
    private const int MaxAttempts = 3;

    private sealed class Ready
    {
        public string Version { get; set; } = "";
        /// <summary>The exe this update is for: another copy of DBDMap on the PC must not take it.</summary>
        public string Target { get; set; } = "";
        public int Attempts { get; set; }
    }

    private static string Folder => Path.Combine(Path.GetDirectoryName(AppInfo.CacheDirectory)!, "update");
    private static string ReadyPath => Path.Combine(Folder, ReadyFileName);
    private static string? ExePath => Environment.ProcessPath;
    private static string? ExeFolder => ExePath is { } exe ? Path.GetDirectoryName(exe) : null;

    /// <summary>
    /// True for the published DBDMap.exe in a folder it can write to. Not for a build run from the sources
    /// (several files), nor for a copy in a protected folder: those get the "download" notice instead.
    /// </summary>
    public static bool CanInstall
    {
        get
        {
            if (!string.IsNullOrEmpty(typeof(AutoUpdater).Assembly.Location) || ExeFolder is not { } folder) return false;
            try
            {
                var probe = Path.Combine(folder, $".dbdmap-write-test-{Environment.ProcessId}");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch { return false; }
        }
    }

    /// <summary>The version downloaded and waiting to be installed, if any.</summary>
    public static Version? StagedVersion
    {
        get
        {
            var ready = ReadReady();
            return ready is not null && SameFile(ready.Target, ExePath) && Version.TryParse(ready.Version, out var v)
                   && v > UpdateChecker.CurrentVersion ? v : null;
        }
    }

    /// <summary>Downloads and checks the release. True when it is ready to be installed.</summary>
    public static async Task<bool> PrepareAsync(UpdateChecker.Release release, CancellationToken cancel = default)
    {
        if (StagedVersion == release.Version) return true;
        var exe = ExePath ?? throw new InvalidOperationException("exe introuvable");
        if (!release.Assets.TryGetValue(UpdateManifest.FileName, out var manifestUrl)
            || !release.Assets.TryGetValue(UpdateManifest.ExeAssetName, out var exeUrl))
        {
            Log.Info($"Mise à jour {release.Version} : pas de fichiers de mise à jour automatique dans la release.");
            return false;
        }

        DeleteFolder();
        var staging = Path.Combine(Folder, release.Version.ToString(3));
        Directory.CreateDirectory(staging);
        using var http = UpdateChecker.NewClient(TimeSpan.FromMinutes(15));

        var manifest = UpdateManifest.Parse(await ReadTextAsync(http, manifestUrl, cancel));
        if (manifest.Version != release.Version.ToString(3))
            throw new InvalidDataException($"update.json annonce {manifest.Version} au lieu de {release.Version.ToString(3)}");

        var newExe = Path.Combine(staging, UpdateManifest.ExeAssetName);
        await DownloadAsync(http, exeUrl, newExe, cancel);
        if (!await Task.Run(() => manifest.Exe.Matches(newExe), cancel)) throw new InvalidDataException("exe téléchargé incomplet ou modifié");

        // The images only when one of them changed, and only those.
        var maps = Path.Combine(Path.GetDirectoryName(exe)!, "maps");
        var missing = await Task.Run(() => manifest.MissingMapsFiles(Directory.Exists(maps) ? maps : null), cancel);
        if (missing.Count > 0)
        {
            if (!release.Assets.TryGetValue(UpdateManifest.MapsAssetName, out var mapsUrl))
                throw new InvalidDataException("zip des maps absent de la release");
            var zip = Path.Combine(staging, UpdateManifest.MapsAssetName);
            await DownloadAsync(http, mapsUrl, zip, cancel);
            if (!await Task.Run(() => manifest.Maps.Matches(zip), cancel)) throw new InvalidDataException("zip des maps incomplet ou modifié");
            await Task.Run(() => ExtractMaps(zip, Path.Combine(staging, "maps"), missing), cancel);
            File.Delete(zip);
        }

        WriteReady(new Ready { Version = manifest.Version, Target = exe });
        Log.Info($"Mise à jour {manifest.Version} prête : exe vérifié, {missing.Count} fichier(s) de maps.");
        return true;
    }

    /// <summary>
    /// At startup, before anything else: puts a downloaded update in place and starts it.
    /// True if the new version was started (this one must quit right away).
    /// </summary>
    public static bool TryApplyAtStartup(string[] args)
    {
        try
        {
            var ready = ReadReady();
            var exe = ExePath;
            if (ready is null || exe is null || !SameFile(ready.Target, exe)) return false;
            if (!Version.TryParse(ready.Version, out var version) || version <= UpdateChecker.CurrentVersion || ready.Attempts >= MaxAttempts)
            {
                if (ready.Attempts >= MaxAttempts) Log.Warn($"Mise à jour {ready.Version} abandonnée après {MaxAttempts} essais.");
                DeleteFolder();
                return false;
            }
            ready.Attempts++;
            WriteReady(ready);

            var staging = Path.Combine(Folder, ready.Version);
            var newExe = Path.Combine(staging, UpdateManifest.ExeAssetName);
            if (!File.Exists(newExe)) { DeleteFolder(); return false; }

            // The running exe can be renamed but not overwritten: it steps aside, the new one takes its name.
            var old = exe + ".old";
            try { if (File.Exists(old)) File.Delete(old); }
            catch { old = $"{exe}.{Guid.NewGuid():N}.old"; }
            File.Move(exe, old);
            try { File.Move(newExe, exe); }
            catch
            {
                File.Move(old, exe);
                throw;
            }

            var stagedMaps = Path.Combine(staging, "maps");
            if (Directory.Exists(stagedMaps))
            {
                var maps = Path.Combine(Path.GetDirectoryName(exe)!, "maps");
                foreach (var file in Directory.EnumerateFiles(stagedMaps, "*", SearchOption.AllDirectories))
                {
                    var target = Path.Combine(maps, Path.GetRelativePath(stagedMaps, file));
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        File.Copy(file, target, overwrite: true);
                    }
                    catch (Exception ex) { Log.Warn($"Fichier de maps non mis à jour ({target}) : {ex.Message}"); }
                }
            }

            DeleteFolder();
            var from = UpdateChecker.CurrentVersion.ToString(3);
            var startup = args.Contains("--startup") ? " --startup" : "";
            Log.Info($"Mise à jour installée : {from} -> {ready.Version}. Lancement de la nouvelle version.");
            Process.Start(new ProcessStartInfo(exe, $"--restart --updated {from}{startup}") { UseShellExecute = false });
            return true;
        }
        catch (Exception ex)
        {
            Log.Error("Installation de la mise à jour impossible", ex);
            return false;
        }
    }

    /// <summary>After an update: the old exe left next to the new one is deleted.</summary>
    public static void DeleteOldExe()
    {
        if (ExeFolder is not { } folder) return;
        foreach (var old in Directory.EnumerateFiles(folder, "DBDMap.exe*.old"))
        {
            try { File.Delete(old); } catch { }
        }
    }

    public static void Discard() => DeleteFolder();

    private static void ExtractMaps(string zip, string destination, IReadOnlyList<MapsFile> wanted)
    {
        var paths = wanted.Select(f => f.Path).ToHashSet(StringComparer.Ordinal);
        var root = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
        using var archive = ZipFile.OpenRead(zip);
        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName.Replace('\\', '/');
            if (entry.Name.Length == 0 || !paths.Contains(name)) continue;
            var target = Path.GetFullPath(Path.Combine(destination, name));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue; // never outside the folder
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, overwrite: true);
        }
    }

    private static async Task<string> ReadTextAsync(HttpClient http, string address, CancellationToken cancel) =>
        IsLocal(address) ? await File.ReadAllTextAsync(LocalPath(address), cancel) : await http.GetStringAsync(address, cancel);

    private static async Task DownloadAsync(HttpClient http, string address, string path, CancellationToken cancel)
    {
        var part = path + ".part";
        if (IsLocal(address)) File.Copy(LocalPath(address), part, overwrite: true);
        else
        {
            using var response = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, cancel);
            response.EnsureSuccessStatusCode();
            await using var input = await response.Content.ReadAsStreamAsync(cancel);
            await using var output = File.Create(part);
            await input.CopyToAsync(output, cancel);
        }
        File.Move(part, path, overwrite: true);
    }

    private static bool IsLocal(string address) => !address.StartsWith("http", StringComparison.OrdinalIgnoreCase);
    private static string LocalPath(string address) => address.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ? new Uri(address).LocalPath : address;

    private static bool SameFile(string? a, string? b) =>
        a is not null && b is not null && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    private static Ready? ReadReady()
    {
        try { return File.Exists(ReadyPath) ? JsonSerializer.Deserialize<Ready>(File.ReadAllText(ReadyPath)) : null; }
        catch { return null; }
    }

    private static void WriteReady(Ready ready)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(ReadyPath, JsonSerializer.Serialize(ready));
    }

    private static void DeleteFolder()
    {
        try { if (Directory.Exists(Folder)) Directory.Delete(Folder, recursive: true); }
        catch (Exception ex) { Log.Warn("Dossier de mise à jour non supprimé : " + ex.Message); }
    }
}
