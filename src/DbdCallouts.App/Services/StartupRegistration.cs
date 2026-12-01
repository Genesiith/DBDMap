using Microsoft.Win32;
using DbdCallouts.Core;

namespace DbdCallouts.App.Services;

/// <summary>"Lancer avec Windows" via la clé Run de l'utilisateur (pas besoin de droits admin).</summary>
public static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = AppInfo.Name;


    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string;
    }

    public static void Set(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            foreach (var legacy in AppInfo.LegacyNames) key.DeleteValue(legacy, throwOnMissingValue: false);
            if (enabled && Environment.ProcessPath is { } exe)
                key.SetValue(ValueName, $"\"{exe}\" --startup");
            else
                key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
        catch (Exception ex)
        {
            Log.Error("Impossible de modifier le lancement avec Windows", ex);
        }
    }

    /// <summary>
    /// Au démarrage : si le lancement avec Windows est activé, la clé pointe vers l'exe actuel
    /// (l'exe a pu être déplacé, ou une version portant un ancien nom était inscrite).
    /// </summary>
    public static void Refresh(bool wanted)
    {
        if (wanted) Set(true);
        else
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKey);
                foreach (var legacy in AppInfo.LegacyNames) key.DeleteValue(legacy, throwOnMissingValue: false);
            }
            catch { /* ignoré */ }
        }
    }
}
