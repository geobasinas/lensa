using Microsoft.Win32;

namespace Lensa;

internal static class StartupManager
{
    private const string StartupRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupAppName = "Lensa";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(StartupRegistryKey, writable: false);
        return key?.GetValue(StartupAppName) is string;
    }

    public static void SetEnabled(bool enable)
    {
        using var key = Registry.CurrentUser.OpenSubKey(StartupRegistryKey, writable: true);
        if (key == null)
            return;

        if (enable)
        {
            var exePath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exePath))
                key.SetValue(StartupAppName, $"\"{exePath}\"");
        }
        else
        {
            key.DeleteValue(StartupAppName, throwOnMissingValue: false);
        }
    }
}
