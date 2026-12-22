using DeskKit.Core.Interop;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace DeskKit.Shell.ContextMenu;

public readonly record struct DesktopMenuVerb(string Name, string Label, bool SeparatorAfter = false);

public static partial class DesktopMenuRegistration
{
    public const string CurrentUserClasses = @"Software\Classes";
    public const string ActionSwitch = "--desktop-menu-action";

    private const string DesktopShell = @"DesktopBackground\Shell";
    private const string GroupName = "DeskKit.DesktopMenu";
    private const string Owner = "DeskKitRegistration";
    private const string Disabled = "LegacyDisable";
    private const string Modern = "ModernEnabled";
    private const string CommandsKey = "ExtendedSubCommandsKey";
    private const string CommandsReference = DesktopShell + @"\" + GroupName + @"\" + CommandsKey;

    public static bool IsEnabled(RegistryKey classes)
    {
        using var group = classes.OpenSubKey($@"{DesktopShell}\{GroupName}");
        return group?.GetValue(Owner) is 1 && (group.GetValue(Disabled) is null || group.GetValue(Modern) is 1);
    }

    public static bool EnableNewInstallation(RegistryKey classes, string executable, IReadOnlyList<DesktopMenuVerb> verbs)
    {
        using var existing = classes.OpenSubKey($@"{DesktopShell}\{GroupName}");
        if (existing is not null)
            return false;
        Enable(classes, executable, verbs);
        return true;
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
        group.SetValue("MUIVerb", "DeskKit", RegistryValueKind.String);
        group.SetValue("Icon", IconLocation(executable), RegistryValueKind.String);
        group.SetValue(CommandsKey, CommandsReference, RegistryValueKind.String);
        group.DeleteSubKeyTree(CommandsKey, throwOnMissingSubKey: false);
        using var submenu = group.CreateSubKey($@"{CommandsKey}\Shell");
        for (int index = 0; index < verbs.Count; index++)
        {
            DesktopMenuVerb verb = verbs[index];
            using var item = submenu.CreateSubKey(ItemName(index, verb));
            item.SetValue("MUIVerb", verb.Label, RegistryValueKind.String);
            if (verb.SeparatorAfter)
                item.SetValue("CommandFlags", 0x40, RegistryValueKind.DWord);
            using var command = item.CreateSubKey("command");
            command.SetValue(string.Empty, CommandLine(executable, verb), RegistryValueKind.String);
        }
        if (group.GetValue(Modern) is not 1)
            group.DeleteValue(Disabled);
    }

    public static bool RefreshEnabled(RegistryKey classes, string executable, IReadOnlyList<DesktopMenuVerb> verbs)
    {
        if (!NeedsRefresh(classes, executable, verbs))
            return false;

        Enable(classes, executable, verbs);
        return true;
    }

    private static string IconLocation(string executable) => $"\"{executable}\",0";

    private static bool NeedsRefresh(RegistryKey classes, string executable, IReadOnlyList<DesktopMenuVerb> verbs)
    {
        using var group = classes.OpenSubKey($@"{DesktopShell}\{GroupName}");
        if (group?.GetValue(Owner) is not 1 ||
            group.GetValue(Disabled) is not null && group.GetValue(Modern) is not 1 || verbs.Count == 0)
            return false;

        using var submenu = group.OpenSubKey($@"{CommandsKey}\Shell");
        if (submenu is null)
            return false;
        if (group.GetValue("MUIVerb") as string == "DeskKit" &&
            group.GetValue("Icon") as string == IconLocation(executable) &&
            group.GetValue(CommandsKey) as string == CommandsReference &&
            submenu.SubKeyCount == verbs.Count && HasVerbs(submenu, executable, verbs))
            return false;
        // Earlier versions had a different order. Verify ownership only when a refresh is needed.
        return AllCommandsOwned(submenu, executable, verbs);
    }

    private static bool HasVerbs(RegistryKey submenu, string executable, IReadOnlyList<DesktopMenuVerb> verbs)
    {
        for (int index = 0; index < verbs.Count; index++)
        {
            var verb = verbs[index];
            using var item = submenu.OpenSubKey(ItemName(index, verb));
            using var command = item?.OpenSubKey("command");
            if (item?.GetValue("MUIVerb") as string != verb.Label ||
                (item.GetValue("CommandFlags") is 0x40) != verb.SeparatorAfter || !HasCommand(command, CommandLine(executable, verb)))
                return false;
        }
        return true;
    }

    private static bool HasCommand(RegistryKey? key, string expected) =>
        string.Equals(key?.GetValue(string.Empty) as string, expected, StringComparison.OrdinalIgnoreCase);

    private static string ItemName(int index, DesktopMenuVerb verb) => $"{index + 1:D2}.{verb.Name}";

    private static string CommandLine(string executable, DesktopMenuVerb verb) =>
        $"\"{executable}\" {ActionSwitch} {verb.Name}";

    public static bool EnabledFor(RegistryKey classes, string executable, IReadOnlyList<DesktopMenuVerb> verbs)
    {
        if (!IsEnabled(classes))
            return false;
        using var submenu = classes.OpenSubKey(CommandsReference + @"\Shell");
        return submenu is not null && AllCommandsOwned(submenu, executable, verbs);
    }

    private static bool AllCommandsOwned(RegistryKey submenu, string executable, IReadOnlyList<DesktopMenuVerb> verbs)
    {
        if (submenu.SubKeyCount == 0)
            return false;
        foreach (string name in submenu.GetSubKeyNames())
        {
            using var command = submenu.OpenSubKey($@"{name}\command");
            if (!verbs.Any(verb => HasCommand(command, CommandLine(executable, verb))))
                return false;
        }
        return true;
    }

    public static void SetModern(RegistryKey classes, bool enabled)
    {
        using var group = classes.OpenSubKey($@"{DesktopShell}\{GroupName}", writable: true);
        if (group is null)
            return;
        CheckOwner(group);
        if (enabled)
        {
            group.SetValue(Modern, 1, RegistryValueKind.DWord);
            group.SetValue(Disabled, string.Empty, RegistryValueKind.String);
        }
        else if (group.GetValue(Modern) is 1)
        {
            group.DeleteValue(Modern);
            group.DeleteValue(Disabled, throwOnMissingValue: false);
        }
    }

    public static void HideModern(RegistryKey classes)
    {
        using var group = classes.OpenSubKey($@"{DesktopShell}\{GroupName}", writable: true);
        if (group is null)
            return;
        CheckOwner(group);
        group.SetValue(Disabled, string.Empty, RegistryValueKind.String);
        group.SetValue(Modern, 0, RegistryValueKind.DWord);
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

    public static unsafe void NotifyShell()
    {
        nint shell = SystemShell.Load();
        if (shell == 0)
            throw new IOException("无法通知 Windows 桌面菜单更新。");
        try
        {
            if (!NativeLibrary.TryGetExport(shell, "SHChangeNotify", out nint export))
                throw new IOException("Windows 未提供桌面菜单通知接口。");
            var notify = (delegate* unmanaged[Stdcall]<int, uint, nint, nint, void>)export;
            notify(0x08000000, 0, 0, 0); // SHCNE_ASSOCCHANGED
        }
        finally { SystemShell.Free(shell); }
    }

    private static void CheckOwner(RegistryKey group)
    {
        if (group.GetValue(Owner) is not 1)
            throw new InvalidOperationException("同名桌面菜单不属于当前 DeskKit 注册。");
    }

    private static bool IsVerbName(string name) =>
        !string.IsNullOrEmpty(name) && name.All(character => character is >= 'a' and <= 'z' or '-');
}
