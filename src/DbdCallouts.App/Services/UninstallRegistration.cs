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

    /// <summary>Crée ou met à jour l'inscription (l'exe a pu être déplacé ou mis à jour).</summary>
    public static void Refresh()
    {
        try
        {
            if (Environment.ProcessPath is not { } exe) return;
            var folder = Path.GetDirectoryName(exe)!;
            var version = typeof(UninstallRegistration).Assembly.GetName().Version?.ToString(3) ?? "";
            var uninstall = $"\"{exe}\" --uninstall";

            using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
            if (key.GetValue("UninstallString") as string == uninstall && key.GetValue("DisplayVersion") as string == version) return;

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
        }
        catch (Exception ex)
        {
            Log.Warn("Inscription dans la liste des applications impossible : " + ex.Message);
        }
    }

    public static void Remove() => Registry.CurrentUser.DeleteSubKeyTree(KeyPath, throwOnMissingSubKey: false);
}
