using System.IO;
using DbdCallouts.Core;
using Microsoft.Win32;

namespace DbdCallouts.App.Services;

/// <summary>
/// Inscrit DBDMap dans la liste des applications de Windows (Paramètres > Applications, Programmes et fonctionnalités),
/// pour l'utilisateur seulement (pas besoin de droits admin). Clic droit sur DBDMap dans le menu Démarrer, puis
/// Désinstaller, mène à cette liste ; « Désinstaller » y lance « DBDMap.exe --uninstall ».
/// </summary>
public static class UninstallRegistration
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AppInfo.Name;

    /// <summary>
    /// Crée ou met à jour l'inscription (l'exe a pu être déplacé ou mis à jour). Renvoie true si DBDMap n'était pas
    /// inscrit : première installation, ou réinstallation après une désinstallation.
    /// </summary>
    public static bool Refresh()
    {
        try
        {
            if (Environment.ProcessPath is not { } exe) return false;
            var folder = Path.GetDirectoryName(exe)!;
            var version = typeof(UninstallRegistration).Assembly.GetName().Version?.ToString(3) ?? "";
            var uninstall = $"\"{exe}\" --uninstall";

            bool isNew;
            using (var existing = Registry.CurrentUser.OpenSubKey(KeyPath)) isNew = existing is null;
            using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
            if (key.GetValue("UninstallString") as string == uninstall && key.GetValue("DisplayVersion") as string == version) return false;

            key.SetValue("DisplayName", AppInfo.Name);
            key.SetValue("DisplayVersion", version);
            key.SetValue("Publisher", AppInfo.RepositoryOwner);
            key.SetValue("DisplayIcon", $"\"{exe}\",0");
            key.SetValue("InstallLocation", folder);
            key.SetValue("UninstallString", uninstall);
            key.SetValue("URLInfoAbout", AppInfo.RepositoryUrl);
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            key.SetValue("EstimatedSize", (int)Math.Min(int.MaxValue, Uninstaller.AppFilesSize(folder) / 1024), RegistryValueKind.DWord);
            if (key.GetValue("InstallDate") is null) key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            Log.Info("Inscrit dans la liste des applications : " + uninstall);
            return isNew;
        }
        catch (Exception ex)
        {
            Log.Warn("Inscription dans la liste des applications impossible : " + ex.Message);
            return false;
        }
    }

    public static void Remove() => Registry.CurrentUser.DeleteSubKeyTree(KeyPath, throwOnMissingSubKey: false);
}
