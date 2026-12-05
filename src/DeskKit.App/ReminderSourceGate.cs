using System.Buffers.Binary;
using System.Runtime.InteropServices;
using DeskKit.Widgets;
using Microsoft.Win32.SafeHandles;

namespace DeskKit.App;

internal sealed partial class ReminderSourceGate(string database)
{
    private const int FileBasicInfo = 0;
    private const int FileIdInfo = 18;

    private readonly string journal = database + "-journal";
    private readonly string wal = database + "-wal";
    private DatabaseVersion? checkedVersion;
    private long earliestReminder;

    public bool CanSkip(long until)
    {
        try
        {
            if (ReadVersion() is not { } version)
            {
                checkedVersion = null;
                return false;
            }
            if (checkedVersion == version)
                return until < earliestReminder;

            checkedVersion = null;
            long earliest = WidgetReminderSources.EarliestPossibleReminder(database);
            if (ReadVersion() != version)
                return false;

            checkedVersion = version;
            earliestReminder = earliest;
            return until < earliestReminder;
        }
        catch (Exception error) when (TodoPanel.IsOperationError(error))
        {
            checkedVersion = null;
            return false;
        }
    }

    private DatabaseVersion? ReadVersion()
    {
        if (File.Exists(journal) || File.Exists(wal))
            return null;

        using SafeFileHandle handle = File.OpenHandle(database, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        Span<byte> header = stackalloc byte[28];
        // WAL transactions can change reminders without touching this database header.
        if (RandomAccess.Read(handle, header, 0) != header.Length ||
            !header[..16].SequenceEqual("SQLite format 3\0"u8) || header[18] != 1 || header[19] != 1)
            return null;
        if (!ReadIdentity(handle, FileIdInfo, out FileIdentity id, (uint)Marshal.SizeOf<FileIdentity>()) ||
            (id.Low == 0 && id.High == 0) ||
            !ReadTimes(handle, FileBasicInfo, out FileTimes info, (uint)Marshal.SizeOf<FileTimes>()) || info.Changed == 0 ||
            File.Exists(journal) || File.Exists(wal))
            return null;

        return new(id, info.LastWrite, info.Changed, BinaryPrimitives.ReadUInt32BigEndian(header[24..]));
    }

    private readonly record struct DatabaseVersion(FileIdentity Id, long LastWrite, long FileChangeTime, uint ChangeCounter);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct FileIdentity(ulong Volume, ulong Low, ulong High);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTimes
    {
        internal long Created, Accessed, LastWrite, Changed;
        internal uint Attributes;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "GetFileInformationByHandleEx")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReadIdentity(SafeFileHandle handle, int type, out FileIdentity info, uint size);

    [LibraryImport("kernel32.dll", EntryPoint = "GetFileInformationByHandleEx")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReadTimes(SafeFileHandle handle, int type, out FileTimes info, uint size);
}
