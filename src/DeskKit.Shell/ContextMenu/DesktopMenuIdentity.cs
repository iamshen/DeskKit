using System.Diagnostics;
using System.Text;
using Microsoft.Win32;

namespace DeskKit.Shell.ContextMenu;

public static class DesktopMenuIdentity
{
    private const string MenuIdentity = "DeskKit.PrimaryMenu";
    private const string Marker = @"Software\DeskKit\DesktopMenuIdentity";
    private const string InstalledPath = "AppPath";
    private const string PackageFullName = "PackageFullName";

    public static void ApplyInstalledPayload(RegistryKey classes, string executable, bool enabled)
    {
        string directory = Path.GetDirectoryName(executable)!;
        string package = Path.Combine(directory, MenuIdentity + ".msix");
        bool installed = false;
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621) &&
            !File.Exists(Path.Combine(directory, "portable.flag")) &&
            File.Exists(package) && File.Exists(Path.Combine(directory, "DeskKit.DesktopPrimaryMenu.dll")))
        {
            using var current = Registry.CurrentUser.OpenSubKey(Marker);
            string? owner = current?.GetValue(InstalledPath) as string;
            if (owner is null || string.Equals(owner, executable, StringComparison.OrdinalIgnoreCase))
            {
                string? previous = current?.GetValue(PackageFullName) as string;
                installed = TryRegister(package, directory, previous, out string? fullName);
                if (installed)
                {
                    using var marker = Registry.CurrentUser.CreateSubKey(Marker);
                    marker.SetValue(InstalledPath, executable, RegistryValueKind.String);
                    marker.SetValue(PackageFullName, fullName!, RegistryValueKind.String);
                }
            }
        }
        if (enabled)
            DesktopMenuRegistration.SetModern(classes, installed);
        if (!installed)
            Remove(executable);
    }

    // Package registration belongs to the MSI lifecycle. The shell asks GetState
    // on each menu construction, so the normal setting can change visibility immediately.
    public static void ApplyVisibility(RegistryKey classes, string executable)
    {
        DesktopMenuRegistration.SetModern(classes, OwnsInstalledIdentity(executable));
    }

    public static bool OwnsInstalledIdentity(string executable)
    {
        using var marker = Registry.CurrentUser.OpenSubKey(Marker);
        return marker is not null &&
            string.Equals(marker.GetValue(InstalledPath) as string, executable, StringComparison.OrdinalIgnoreCase) &&
            marker.GetValue(PackageFullName) is string package && IsOurPackage(package) &&
            File.Exists(Path.Combine(Path.GetDirectoryName(executable)!, MenuIdentity + ".msix"));
    }

    public static void Remove(string executable)
    {
        using var marker = Registry.CurrentUser.OpenSubKey(Marker, writable: true);
        if (marker is null || !string.Equals(marker.GetValue(InstalledPath) as string, executable, StringComparison.OrdinalIgnoreCase))
            return;
        if (marker.GetValue(PackageFullName) is not string fullName || !IsOurPackage(fullName))
            return;
        const string script = """
            $ErrorActionPreference = 'Stop'
            Get-AppxPackage -Name DeskKit.PrimaryMenu |
                Where-Object PackageFullName -eq $env:DESKKIT_MENU_PREVIOUS |
                Remove-AppxPackage
            if (Get-AppxPackage -Name DeskKit.PrimaryMenu |
                Where-Object PackageFullName -eq $env:DESKKIT_MENU_PREVIOUS) { exit 1 }
            """;
        if (RunPowerShell(script, "", "", fullName, out _))
        {
            marker.DeleteValue(PackageFullName, throwOnMissingValue: false);
            marker.DeleteValue(InstalledPath, throwOnMissingValue: false);
            if (marker.ValueCount == 0 && marker.SubKeyCount == 0)
            {
                marker.Close();
                Registry.CurrentUser.DeleteSubKey(Marker, throwOnMissingSubKey: false);
            }
        }
    }

    private static bool TryRegister(string package, string directory, string? previous, out string? fullName)
    {
        fullName = null;
        if (previous is not null && !IsOurPackage(previous))
            return false;
        const string script = """
            $ErrorActionPreference = 'Stop'
            $existing = @(Get-AppxPackage -Name DeskKit.PrimaryMenu)
            if ($existing | Where-Object PackageFullName -ne $env:DESKKIT_MENU_PREVIOUS) { exit 2 }
            Add-AppxPackage -Path $env:DESKKIT_MENU_MSIX -ExternalLocation $env:DESKKIT_MENU_DIRECTORY
            $registered = @(Get-AppxPackage -Name DeskKit.PrimaryMenu)
            if ($registered.Count -ne 1) { exit 3 }
            $registered[0].PackageFullName
            """;
        if (!RunPowerShell(script, package, directory, previous ?? "", out string output))
            return false;
        fullName = output.Trim();
        return IsOurPackage(fullName);
    }

    private static bool IsOurPackage(string name) =>
        name.StartsWith(MenuIdentity + "_", StringComparison.OrdinalIgnoreCase) &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-');

    private static bool RunPowerShell(string script, string package, string directory, string previous, out string output)
    {
        output = "";
        string powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        var start = new ProcessStartInfo(powershell)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (string argument in new[] { "-NoProfile", "-NonInteractive", "-EncodedCommand",
            Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) })
            start.ArgumentList.Add(argument);
        start.Environment["DESKKIT_MENU_MSIX"] = package;
        start.Environment["DESKKIT_MENU_DIRECTORY"] = directory;
        start.Environment["DESKKIT_MENU_PREVIOUS"] = previous;
        try
        {
            using var process = Process.Start(start);
            if (process is null)
                return false;
            Task<string> stdout = process.StandardOutput.ReadToEndAsync();
            Task<string> stderr = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(120_000))
            {
                process.Kill();
                return false;
            }
            output = stdout.GetAwaiter().GetResult();
            if (process.ExitCode == 0)
                return true;
            Debug.WriteLine(stderr.GetAwaiter().GetResult());
            return false;
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            Debug.WriteLine(error.Message);
            return false;
        }
    }
}
