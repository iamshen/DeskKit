using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DeskKit.Core;

public readonly record struct HostWindowStatus(nint WindowHandle, string ParentClass, bool IsWindow, bool BottomLayer);

public static class HostProtocol
{
    private const int Version = 1;
    private const int MaxLineBytes = 1024;

    public const int TimeoutMilliseconds = 1000;
    public static ReadOnlyMemory<byte> ActivateRequest { get; } = "ACTIVATE 1\n"u8.ToArray();
    public static ReadOnlyMemory<byte> PingRequest { get; } = "PING 1\n"u8.ToArray();
    public static ReadOnlyMemory<byte> ActivationReply { get; } = "OK 1\n"u8.ToArray();

    public static byte[] EncodeStatus(HostWindowStatus status)
    {
        var response = new HostStatusResponse(Version, $"0x{(nuint)status.WindowHandle:X}",
            status.ParentClass, status.IsWindow, status.BottomLayer);
        byte[] line = JsonSerializer.SerializeToUtf8Bytes(response, HostProtocolJsonContext.Default.HostStatusResponse);
        Array.Resize(ref line, line.Length + 1);
        line[^1] = (byte)'\n';
        return line;
    }

    public static bool IsHealthyStatus(ReadOnlySpan<byte> payload)
    {
        HostStatusResponse? status = JsonSerializer.Deserialize(payload, HostProtocolJsonContext.Default.HostStatusResponse);
        if (status is null || status.Version != Version || status.ParentClass is null ||
            status.Hwnd is null || !status.Hwnd.StartsWith("0x", StringComparison.Ordinal) ||
            !nuint.TryParse(status.Hwnd.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out nuint handle))
            throw new InvalidDataException("Invalid host status.");

        return status.IsWindow && status.BottomLayer && handle != 0 && status.ParentClass.Length != 0;
    }

    public static async Task<byte[]?> ReadLineAsync(Stream stream, CancellationToken token)
    {
        byte[] buffer = new byte[MaxLineBytes];
        int length = 0;
        while (length < buffer.Length)
        {
            int count = await stream.ReadAsync(buffer.AsMemory(length), token).ConfigureAwait(false);
            if (count == 0 && length == 0)
                return null;
            if (count == 0)
                break;

            int end = Array.IndexOf(buffer, (byte)'\n', length, count);
            if (end >= 0)
                return buffer[..end];

            length += count;
        }

        throw new InvalidDataException("Incomplete or oversized host protocol line.");
    }
}

internal sealed record HostStatusResponse(int Version, string Hwnd, string ParentClass, bool IsWindow, bool BottomLayer);

[JsonSerializable(typeof(HostStatusResponse))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectRequiredConstructorParameters = true)]
internal partial class HostProtocolJsonContext : JsonSerializerContext;
