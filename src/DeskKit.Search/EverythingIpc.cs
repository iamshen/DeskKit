using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DeskKit.Search;

public static unsafe partial class EverythingIpc
{
    private const uint CopyDataMessage = 0x004A, EverythingCommand = 0x0400, DatabaseLoaded = 401, UnicodeQuery = 2;
    private const uint SendTimeout = 60, ReplyTimeout = 220;
    private const uint AbortIfHungOrExited = 0x22;
    private const int UserData = -21, WindowProcedure = -4;
    private const int ResultHeaderLength = 28, ItemLength = 12;

    // Null means unavailable, unlike a valid zero-result reply.
    public static IReadOnlyList<SearchResult>? Find(string query, CancellationToken cancellationToken, string? instance = null)
    {
        if (cancellationToken.IsCancellationRequested || query.Length is 0 or > 256 || query.Contains('\0'))
            return null;
        nint server = FindWindowW(instance is null ? "EVERYTHING_TASKBAR_NOTIFICATION" : $"EVERYTHING_TASKBAR_NOTIFICATION_({instance})", null);
        if (server == 0 && instance is null)
            server = FindWindowW("EVERYTHING_TASKBAR_NOTIFICATION_(1.5a)", null);
        if (server == 0 || GetWindowThreadProcessId(server, out uint pid) == 0 ||
            SendMessageTimeoutW(server, EverythingCommand, DatabaseLoaded, 0, AbortIfHungOrExited, SendTimeout, out var loaded) == 0 || loaded == 0)
            return null;

        nint receiver = CreateWindowExW(0, "STATIC", null, 0, 0, 0, 0, 0, -3, 0, 0, 0); // HWND_MESSAGE
        if (receiver == 0)
            return null;
        var reply = new Reply((uint)RandomNumberGenerator.GetInt32(1, int.MaxValue), pid);
        var handle = GCHandle.Alloc(reply);
        try
        {
            SetWindowLongPtrW(receiver, UserData, GCHandle.ToIntPtr(handle));
            if (SetWindowLongPtrW(receiver, WindowProcedure, (nint)(delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint>)&Receive) == 0)
                return null;
            if (cancellationToken.IsCancellationRequested || !SendQuery(server, receiver, reply.Id, query))
                return null;

            long deadline = Environment.TickCount64 + ReplyTimeout;
            while (reply.Results is null && !cancellationToken.IsCancellationRequested)
            {
                long remaining = deadline - Environment.TickCount64;
                if (remaining <= 0)
                    break;
                MsgWaitForMultipleObjectsEx(0, 0, (uint)Math.Min(remaining, 25), 0x40, 4); // QS_SENDMESSAGE | MWMO_INPUTAVAILABLE
                while (PeekMessageW(out var message, receiver, 0, 0, 1))
                    DispatchMessageW(in message);
            }
            return reply.Results;
        }
        finally
        {
            DestroyWindow(receiver);
            handle.Free();
        }
    }

    private static bool SendQuery(nint server, nint receiver, uint id, string query)
    {
        // EVERYTHING_IPC_QUERYW followed by a null-terminated UTF-16 query.
        string literal = Regex.Escape(query) + '\0';
        Span<byte> payload = stackalloc byte[20 + Encoding.Unicode.GetByteCount(literal)];
        BinaryPrimitives.WriteUInt32LittleEndian(payload, unchecked((uint)receiver));
        BinaryPrimitives.WriteUInt32LittleEndian(payload[4..], id);
        BinaryPrimitives.WriteUInt32LittleEndian(payload[8..], 8); // EVERYTHING_IPC_REGEX
        BinaryPrimitives.WriteUInt32LittleEndian(payload[12..], 0);
        BinaryPrimitives.WriteUInt32LittleEndian(payload[16..], QuickSearchIndex.ResultLimit);
        Encoding.Unicode.GetBytes(literal, payload[20..]);
        fixed (byte* bytes = payload)
        {
            CopyData copy = new() { Data = UnicodeQuery, Size = payload.Length, Bytes = bytes };
            return SendMessageTimeoutW(server, CopyDataMessage, (nuint)receiver, (nint)(&copy), AbortIfHungOrExited,
                SendTimeout, out var accepted) != 0 && accepted != 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint Receive(nint hwnd, uint message, nuint sender, nint argument)
    {
        if (message == CopyDataMessage && argument != 0)
        {
            nint context = GetWindowLongPtrW(hwnd, UserData);
            if (context != 0 && GCHandle.FromIntPtr(context).Target is Reply reply && reply.Results is null)
            {
                var copy = (CopyData*)argument;
                if (copy->Data == reply.Id && copy->Bytes != null && copy->Size is >= ResultHeaderLength and <= 1024 * 1024 &&
                    (sender == 0 || GetWindowThreadProcessId((nint)sender, out uint pid) != 0 && pid == reply.ProcessId))
                {
                    reply.Results = Decode(new ReadOnlySpan<byte>(copy->Bytes, copy->Size));
                    return reply.Results is null ? 0 : 1;
                }
            }
        }
        return DefWindowProcW(hwnd, message, sender, argument);
    }

    private static IReadOnlyList<SearchResult>? Decode(ReadOnlySpan<byte> bytes)
    {
        uint count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[20..]);
        if (count > QuickSearchIndex.ResultLimit || (bytes.Length & 1) != 0)
            return null;
        int stringsStart = ResultHeaderLength + (int)count * ItemLength;
        if (stringsStart > bytes.Length)
            return null;

        List<SearchResult> results = [];
        for (int index = 0; index < count; index++)
        {
            var item = bytes[(ResultHeaderLength + index * ItemLength)..];
            string? name = ReadString(bytes, BinaryPrimitives.ReadUInt32LittleEndian(item[4..]), stringsStart);
            string? directory = ReadString(bytes, BinaryPrimitives.ReadUInt32LittleEndian(item[8..]), stringsStart);
            if (name is null || directory is null)
                return null;
            // Volume and virtual entries do not have a containing filesystem directory.
            if (!Path.IsPathFullyQualified(directory) || name.Length == 0 || name is "." or ".." || name.AsSpan().ContainsAny("\\/:"))
                continue;
            results.Add(new(SearchCategory.Files, Path.Combine(directory, name), name));
        }
        return results;
    }

    private static string? ReadString(ReadOnlySpan<byte> bytes, uint offset, int stringsStart)
    {
        if (offset < stringsStart || offset >= bytes.Length || (offset & 1) != 0)
            return null;
        var characters = MemoryMarshal.Cast<byte, char>(bytes[(int)offset..]);
        int terminator = characters.IndexOf('\0');
        return terminator < 0 ? null : new string(characters[..terminator]);
    }

    private sealed class Reply(uint id, uint processId)
    {
        internal uint Id { get; } = id;
        internal uint ProcessId { get; } = processId;
        internal IReadOnlyList<SearchResult>? Results { get; set; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CopyData { public nuint Data; public int Size; public byte* Bytes; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Hwnd;
        public uint Id;
        public nuint WParam;
        public nint LParam;
        public uint Time;
        public int X, Y;
        public uint Private;
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowW(string className, string? title);
    [LibraryImport("user32.dll")] private static partial uint GetWindowThreadProcessId(nint window, out uint processId);
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWindowExW(uint exStyle, string className, string? title, uint style, int x, int y,
        int width, int height, nint parent, nint menu, nint instance, nint parameter);
    [LibraryImport("user32.dll")] private static partial nint SetWindowLongPtrW(nint window, int index, nint value);
    [LibraryImport("user32.dll")] private static partial nint GetWindowLongPtrW(nint window, int index);
    [LibraryImport("user32.dll")] private static partial nint DefWindowProcW(nint window, uint message, nuint wParam, nint lParam);
    [LibraryImport("user32.dll")] private static partial nint SendMessageTimeoutW(nint window, uint message, nuint wParam,
        nint lParam, uint flags, uint timeout, out nuint result);
    [LibraryImport("user32.dll")] private static partial uint MsgWaitForMultipleObjectsEx(uint count, nint handles, uint timeout, uint mask, uint flags);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PeekMessageW(out Message message, nint window, uint minimum, uint maximum, uint flags);
    [LibraryImport("user32.dll")] private static partial nint DispatchMessageW(in Message message);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool DestroyWindow(nint window);
}
