using System.Text;
using System.Text.Json;
using DeskKit.Core;
using DeskKit.Cli;

if (args is ["--list-desktop"] or ["--watch-desktop"] or ["--list-directory", _] or ["--watch-directory", _, ..])
{
    return await DirectoryCommand.RunAsync(args);
}

if (args is not ["--ping-host"])
{
    Console.Error.WriteLine("用法：deskkit-cli --ping-host | --list-desktop | --watch-desktop | --list-directory <path> | --watch-directory <path> [<path> ...]");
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
