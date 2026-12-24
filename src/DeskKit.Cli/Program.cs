using System.Text;
using System.Text.Json;
using DeskKit.Cli;
using DeskKit.Core;

if (args is ["--check-update", var pid, var hwnd, "manual" or "auto"])
    return await ReleaseUpdater.Run(pid, hwnd, args[3] == "manual");

if (args is ["--event", ..])
    return CalendarCommand.Run(args);
if (args is ["--note", ..])
    return NoteCommand.Run(args);

if (args is ["--todo", ..])
    return TodoCommand.Run(args);

if (args is ["--list-desktop"] or ["--watch-desktop"] or ["--list-directory", _] or ["--watch-directory", _, ..])
{
    return await DirectoryCommand.RunAsync(args);
}

if (args is ["--check-layout" or "--set-fence-bounds", ..])
    return LayoutCommands.Run(args);
if (args is ["--preview-classification", var folder])
    return ClassificationCommand.Preview(folder, null);
if (args is ["--preview-classification", var target, "--rules", var rules])
    return ClassificationCommand.Preview(target, rules);

if (args is not ["--ping-host"])
{
    Console.Error.WriteLine("用法：deskkit-cli --ping-host | --list-desktop | --watch-desktop | --list-directory <path> | --watch-directory <path> [<path> ...]");
    Console.Error.WriteLine(LayoutCommands.Usage);
    Console.Error.WriteLine(TodoCommand.Usage);
    Console.Error.WriteLine(CalendarCommand.Usage);
    Console.Error.WriteLine(NoteCommand.Usage);
    Console.Error.WriteLine("deskkit-cli --preview-classification <目录> [--rules <规则文件>]");
    return 1;
}

try
{
    byte[]? payload = await new HostPipeEndpoint().RequestAsync(HostProtocol.PingRequest);
    if (payload is null)
    {
        Console.Error.WriteLine("桌面宿主未应答。");
        return 2;
    }

    bool healthy = HostProtocol.IsHealthyStatus(payload);
    Console.WriteLine(Encoding.UTF8.GetString(payload));
    return healthy ? 0 : 3;
}
catch (Exception exception) when (exception is JsonException or InvalidDataException)
{
    Console.Error.WriteLine("桌面宿主返回了无效的响应。");
    return 3;
}
catch (Exception exception) when (exception is IOException or TimeoutException or UnauthorizedAccessException or OperationCanceledException)
{
    Console.Error.WriteLine("无法连接桌面宿主或等待应答超时。");
    return 2;
}
