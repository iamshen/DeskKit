using Microsoft.Win32;

namespace DeskKit.Shell.Desktop;

public static class LoginStartup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DeskKit";

    public static bool IsEnabled(RegistryKey user, string executable)
    {
        using var key = user.OpenSubKey(RunKey);
        return IsCurrent(key?.GetValue(ValueName), executable);
    }

    public static void SetEnabled(RegistryKey user, string executable, bool enabled)
    {
        if (enabled)
        {
            using var key = user.CreateSubKey(RunKey);
            key.SetValue(ValueName, Command(executable), RegistryValueKind.String);
        }
        else
        {
            using var key = user.OpenSubKey(RunKey, writable: true);
            if (key is not null && IsCurrent(key.GetValue(ValueName), executable))
                key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }

    private static bool IsCurrent(object? value, string executable) =>
        value is string command && string.Equals(command, Command(executable), StringComparison.OrdinalIgnoreCase);

    private static string Command(string executable) => $"\"{Path.GetFullPath(executable)}\"";
}
