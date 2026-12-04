using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace DeskKit.Shell.ContextMenu;

public readonly record struct DesktopMenuVerb(string Name, string Label);

public static partial class DesktopMenuRegistration
{
    public const string CurrentUserClasses = @"Software\Classes";
    public const string ActionSwitch = "--desktop-menu-action";

    private const string DesktopShell = @"DesktopBackground\Shell";
    private const string GroupName = "DeskKit.DesktopMenu";
    private const string Owner = "DeskKitRegistration";
    private const string Disabled = "LegacyDisable";
    private const string CommandsKey = "ExtendedSubCommandsKey";

    public static bool IsEnabled(RegistryKey classes)
    {
        using var group = classes.OpenSubKey($@"{DesktopShell}\{GroupName}");
        return group?.GetValue(Owner) is 1 && group.GetValue(Disabled) is null;
    }

    public static void Enable(RegistryKey classes, string executable, IReadOnlyList<DesktopMenuVerb> verbs)
    {
        if (!Path.IsPathFullyQualified(executable) || executable.Contains('"') ||
            !Path.GetFileName(executable).Equals("DeskKit.exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("桌面菜单必须指向 DeskKit.exe 的绝对路径。", nameof(executable));
        if (verbs.Count == 0 || verbs.Any(verb => !IsVerbName(verb.Name) || string.IsNullOrWhiteSpace(verb.Label)))
            throw new ArgumentException("桌面菜单命令清单无效。", nameof(verbs));

        using var shell = classes.CreateSubKey(DesktopShell);
        using (var existing = shell.OpenSubKey(GroupName))
        {
            if (existing is not null)
                CheckOwner(existing);
        }

        using var group = shell.CreateSubKey(GroupName);
        group.SetValue(Owner, 1, RegistryValueKind.DWord);
        // Keep the group hidden until every command is present.
        group.SetValue(Disabled, string.Empty, RegistryValueKind.String);
        group.SetValue("MUIVerb", "DeskKit 桌匣", RegistryValueKind.String);
        group.DeleteSubKeyTree(CommandsKey, throwOnMissingSubKey: false);
        using var submenu = group.CreateSubKey($@"{CommandsKey}\Shell");
        for (int index = 0; index < verbs.Count; index++)
        {
            DesktopMenuVerb verb = verbs[index];
            using var item = submenu.CreateSubKey($"{index + 1:D2}.{verb.Name}");
            item.SetValue("MUIVerb", verb.Label, RegistryValueKind.String);
            using var command = item.CreateSubKey("command");
            command.SetValue(string.Empty, $"\"{executable}\" {ActionSwitch} {verb.Name}", RegistryValueKind.String);
        }
        group.DeleteValue(Disabled);
    }

    public static void Disable(RegistryKey classes)
    {
        using var shell = classes.OpenSubKey(DesktopShell, writable: true);
        if (shell is null)
            return;
        using (var group = shell.OpenSubKey(GroupName))
        {
            if (group is null)
                return;
            CheckOwner(group);
        }
        shell.DeleteSubKeyTree(GroupName, throwOnMissingSubKey: false);
    }

    public static void NotifyShell() => SHChangeNotify(0x08000000, 0, 0, 0); // SHCNE_ASSOCCHANGED

    private static void CheckOwner(RegistryKey group)
    {
        if (group.GetValue(Owner) is not 1)
            throw new InvalidOperationException("同名桌面菜单不属于当前桌匣注册。");
    }

    private static bool IsVerbName(string name) =>
        !string.IsNullOrEmpty(name) && name.All(character => character is >= 'a' and <= 'z' or '-');

    [LibraryImport("shell32.dll")]
    private static partial void SHChangeNotify(int eventId, uint flags, nint item1, nint item2);
}
