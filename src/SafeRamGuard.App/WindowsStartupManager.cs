using Microsoft.Win32;

namespace SafeRamGuard.App;

public static class WindowsStartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "SafeRamGuard";

    public static bool IsEnabled()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey, false);
        return key?.GetValue(ValueName) is string value && !string.IsNullOrWhiteSpace(value);
    }

    public static void SetEnabled(bool enabled)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey, true);
        if (!enabled)
        {
            key.DeleteValue(ValueName, false);
            return;
        }

        string exe = Environment.ProcessPath ?? throw new InvalidOperationException("Unable to determine executable path.");
        key.SetValue(ValueName, $"\"{exe}\" --background", RegistryValueKind.String);
    }
}
