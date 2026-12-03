using Microsoft.Win32;
using DbdCallouts.Core;

namespace DbdCallouts.App.Services;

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
            catch {  }
        }
    }
}
