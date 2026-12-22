using System.Text;
using DeskKit.Shell.ContextMenu;

namespace DeskKit.App;

internal enum DesktopMenuAction
{
    Organize,
    NewFence,
    MapFolder,
    NewNote,
    ToggleVisibility,
    OpenSearch,
    OpenRecent,
    OpenCalendar,
    OpenSettings,
    Exit
}

internal static class DesktopMenuActions
{
    private const string CommandPrefix = "DESKTOP 1 ";
    internal const string MapFolderLabel = "映射文件夹到桌面", ToggleVisibilityLabel = "隐藏或显示桌面格子",
        ExitLabel = "退出并恢复原生桌面";

    private static readonly (DesktopMenuAction Action, DesktopMenuVerb Verb)[] Commands =
    [
        (DesktopMenuAction.NewFence, new("new-fence", "新建格子")),
        (DesktopMenuAction.NewNote, new("new-note", "新建桌面便签")),
        (DesktopMenuAction.MapFolder, new("map-folder", MapFolderLabel)),
        (DesktopMenuAction.OpenRecent, new("recent", "最近文档", SeparatorAfter: true)),
        (DesktopMenuAction.Organize, new("organize", "一键整理桌面")),
        (DesktopMenuAction.ToggleVisibility, new("toggle-visibility", ToggleVisibilityLabel)),
        (DesktopMenuAction.OpenSearch, new("search", "快捷搜索")),
        (DesktopMenuAction.OpenCalendar, new("calendar", "月历", SeparatorAfter: true)),
        (DesktopMenuAction.OpenSettings, new("settings", "设置中心", SeparatorAfter: true)),
        (DesktopMenuAction.Exit, new("exit", ExitLabel))
    ];

    internal static IReadOnlyList<DesktopMenuVerb> Verbs { get; } = Commands.Select(command => command.Verb).ToArray();

    internal static bool TryParse(string name, out DesktopMenuAction action)
    {
        foreach (var command in Commands)
        {
            if (command.Verb.Name != name)
                continue;
            action = command.Action;
            return true;
        }
        action = default;
        return false;
    }

    internal static ReadOnlyMemory<byte> Request(DesktopMenuAction action) =>
        Encoding.ASCII.GetBytes(CommandPrefix + Commands.First(command => command.Action == action).Verb.Name + "\n");

    internal static bool TryParseRequest(ReadOnlySpan<byte> request, out DesktopMenuAction action)
    {
        action = default;
        return request.StartsWith("DESKTOP 1 "u8) &&
            TryParse(Encoding.ASCII.GetString(request[CommandPrefix.Length..]), out action);
    }
}
