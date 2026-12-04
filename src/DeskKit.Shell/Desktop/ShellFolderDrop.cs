using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace DeskKit.Shell.Desktop;

[StructLayout(LayoutKind.Sequential)]
internal struct DropPoint
{
    public int X;
    public int Y;
}

[GeneratedComInterface(Options = ComInterfaceOptions.ManagedObjectWrapper)]
[Guid("00000122-0000-0000-C000-000000000046")]
internal partial interface IFolderDropTarget
{
    [PreserveSig] int DragEnter(nint data, uint keys, DropPoint point, ref uint effect);
    [PreserveSig] int DragOver(uint keys, DropPoint point, ref uint effect);
    [PreserveSig] int DragLeave();
    [PreserveSig] int Drop(nint data, uint keys, DropPoint point, ref uint effect);
}

[GeneratedComClass]
public sealed unsafe partial class ShellFolderDrop : IFolderDropTarget, IDisposable
{
    private static readonly StrategyBasedComWrappers Com = new();
    private static readonly Guid ShellFolderId = new("000214E6-0000-0000-C000-000000000046");
    private static readonly Guid DropTargetId = new("00000122-0000-0000-C000-000000000046");

    private readonly nint window;
    private readonly Func<string?> currentDirectory;
    private bool registered;
    private nint target;
    private string? targetDirectory;

    private ShellFolderDrop(nint window, Func<string?> currentDirectory)
    {
        this.window = window;
        this.currentDirectory = currentDirectory;
    }

    public static ShellFolderDrop? TryRegister(nint window, Func<string?> currentDirectory)
    {
        if (OleInitialize(0) < 0)
            return null;

        var drop = new ShellFolderDrop(window, currentDirectory);
        try
        {
            nint unknown = Com.GetOrCreateComInterfaceForObject(drop, CreateComInterfaceFlags.None);
            try
            {
                if (Marshal.QueryInterface(unknown, DropTargetId, out nint contract) < 0)
                    return null;

                try
                {
                    drop.registered = RegisterDragDrop(window, contract) >= 0;
                    return drop.registered ? drop : null;
                }
                finally { Marshal.Release(contract); }
            }
            finally { Marshal.Release(unknown); }
        }
        finally
        {
            if (!drop.registered)
                OleUninitialize();
        }
    }

    int IFolderDropTarget.DragEnter(nint data, uint keys, DropPoint point, ref uint effect)
    {
        LeaveFolder();
        string? directory = registered ? currentDirectory() : null;
        if (directory is null || !Directory.Exists(directory) || OpenFolderTarget(directory, out nint native) < 0 || native == 0)
            return Reject(ref effect);

        if (!registered || !StringComparer.OrdinalIgnoreCase.Equals(directory, currentDirectory()))
        {
            Marshal.Release(native);
            return Reject(ref effect);
        }

        targetDirectory = directory;
        target = native;
        Marshal.AddRef(native);
        try
        {
            var enter = (delegate* unmanaged[Stdcall]<nint, nint, uint, DropPoint, uint*, int>)Table(native)[3];
            fixed (uint* result = &effect)
                return enter(native, data, keys, point, result);
        }
        finally { Marshal.Release(native); }
    }

    int IFolderDropTarget.DragOver(uint keys, DropPoint point, ref uint effect)
    {
        if (!TargetIsCurrent())
        {
            LeaveFolder();
            return Reject(ref effect);
        }

        nint native = target;
        Marshal.AddRef(native);
        try
        {
            var over = (delegate* unmanaged[Stdcall]<nint, uint, DropPoint, uint*, int>)Table(native)[4];
            fixed (uint* result = &effect)
                return over(native, keys, point, result);
        }
        finally { Marshal.Release(native); }
    }

    int IFolderDropTarget.DragLeave()
    {
        LeaveFolder();
        return 0;
    }

    int IFolderDropTarget.Drop(nint data, uint keys, DropPoint point, ref uint effect)
    {
        if (!TargetIsCurrent())
        {
            LeaveFolder();
            return Reject(ref effect);
        }

        // The Shell may display a conflict dialog and pump messages while the transfer starts.
        nint native = DetachTarget();
        try
        {
            var drop = (delegate* unmanaged[Stdcall]<nint, nint, uint, DropPoint, uint*, int>)Table(native)[6];
            fixed (uint* result = &effect)
                return drop(native, data, keys, point, result);
        }
        finally { Marshal.Release(native); }
    }

    public void Dispose()
    {
        if (!registered)
            return;

        registered = false;
        try
        {
            RevokeDragDrop(window);
            LeaveFolder();
        }
        finally { OleUninitialize(); }
    }

    private bool TargetIsCurrent() => registered && target != 0 &&
        StringComparer.OrdinalIgnoreCase.Equals(targetDirectory, currentDirectory());

    private nint DetachTarget()
    {
        nint previous = target;
        target = 0;
        targetDirectory = null;
        return previous;
    }

    private void LeaveFolder()
    {
        nint previous = DetachTarget();
        if (previous == 0)
            return;

        try
        {
            var leave = (delegate* unmanaged[Stdcall]<nint, int>)Table(previous)[5];
            leave(previous);
        }
        finally { Marshal.Release(previous); }
    }

    private int OpenFolderTarget(string path, out nint native)
    {
        native = 0;
        int status = SHParseDisplayName(path, 0, out nint item, 0, 0);
        if (status < 0)
            return status;

        try
        {
            Guid folderId = ShellFolderId;
            status = SHBindToObject(0, item, 0, &folderId, out nint folder);
            if (status < 0)
                return status;

            try
            {
                Guid targetId = DropTargetId;
                var create = (delegate* unmanaged[Stdcall]<nint, nint, Guid*, out nint, int>)Table(folder)[8];
                return create(folder, window, &targetId, out native);
            }
            finally { Marshal.Release(folder); }
        }
        finally { Marshal.FreeCoTaskMem(item); }
    }

    private static nint* Table(nint value) => *(nint**)value;

    private static int Reject(ref uint effect)
    {
        effect = 0;
        return 0; // S_OK with DROPEFFECT_NONE
    }

    [LibraryImport("ole32.dll")]
    private static partial int OleInitialize(nint reserved);
    [LibraryImport("ole32.dll")]
    private static partial void OleUninitialize();
    [LibraryImport("ole32.dll")]
    private static partial int RegisterDragDrop(nint window, nint target);
    [LibraryImport("ole32.dll")]
    private static partial int RevokeDragDrop(nint window);
    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHParseDisplayName(string path, nint bind, out nint item, uint mask, nint attributes);
    [LibraryImport("shell32.dll")]
    private static partial int SHBindToObject(nint shellFolder, nint item, nint bind, Guid* iid, out nint result);
}
