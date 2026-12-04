using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit.Shell.Desktop;

internal static unsafe partial class DropRegistration
{
    private const int InvalidPointer = unchecked((int)0x80004003);
    private const int UnsupportedInterface = unchecked((int)0x80004002);
    private static readonly Guid UnknownId = new("00000000-0000-0000-C000-000000000046");
    private static readonly Guid DropTargetId = new("00000122-0000-0000-C000-000000000046");
    private static readonly Table* Methods = CreateTable();

    internal static bool TryRegister(nint window, IFolderDropTarget handler)
    {
        if (OleInitialize(0) < 0)
            return false;

        bool registered = false;
        try
        {
            Target* target = (Target*)CreateTarget(handler);
            try
            {
                registered = RegisterDragDrop(window, (nint)target) >= 0;
                return registered;
            }
            finally
            {
                // OLE takes its own reference only after a successful registration.
                ReleaseReference(target);
            }
        }
        finally
        {
            if (!registered)
                OleUninitialize();
        }
    }

    internal static nint CreateTarget(IFolderDropTarget handler)
    {
        Target* target = (Target*)NativeMemory.Alloc((nuint)sizeof(Target));
        try
        {
            *target = new Target { Handler = GCHandle.Alloc(handler), Methods = Methods, References = 1 };
            return (nint)target;
        }
        catch
        {
            NativeMemory.Free(target);
            throw;
        }
    }

    internal static void Revoke(nint window)
    {
        RevokeDragDrop(window);
        OleUninitialize();
    }

    private static Table* CreateTable()
    {
        var table = (Table*)RuntimeHelpers.AllocateTypeAssociatedMemory(typeof(DropRegistration), sizeof(Table));
        *table = new()
        {
            QueryInterface = &QueryInterface, AddRef = &AddRef, Release = &Release,
            DragEnter = &DragEnter, DragOver = &DragOver, DragLeave = &DragLeave, Drop = &Drop
        };
        return table;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int QueryInterface(Target* target, Guid* type, nint* result)
    {
        if (result == null)
            return InvalidPointer;
        *result = 0;
        if (type == null)
            return InvalidPointer;
        if (*type != UnknownId && *type != DropTargetId)
            return UnsupportedInterface;
        Interlocked.Increment(ref target->References);
        *result = (nint)target;
        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint AddRef(Target* target) => (uint)Interlocked.Increment(ref target->References);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint Release(Target* target) => ReleaseReference(target);

    private static uint ReleaseReference(Target* target)
    {
        int remaining = Interlocked.Decrement(ref target->References);
        if (remaining == 0)
        {
            if (target->Handler.IsAllocated)
                target->Handler.Free();
            NativeMemory.Free(target);
        }
        return (uint)remaining;
    }

    private static IFolderDropTarget Handler(Target* target) => (IFolderDropTarget)target->Handler.Target!;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int DragEnter(Target* target, nint data, uint keys, DropPoint point, uint* effect)
    {
        if (effect == null) return InvalidPointer;
        try { return Handler(target).DragEnter(data, keys, point, ref *effect); }
        catch (Exception error) { *effect = 0; return error.HResult; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int DragOver(Target* target, uint keys, DropPoint point, uint* effect)
    {
        if (effect == null) return InvalidPointer;
        try { return Handler(target).DragOver(keys, point, ref *effect); }
        catch (Exception error) { *effect = 0; return error.HResult; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int DragLeave(Target* target)
    {
        try { return Handler(target).DragLeave(); }
        catch (Exception error) { return error.HResult; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static int Drop(Target* target, nint data, uint keys, DropPoint point, uint* effect)
    {
        if (effect == null) return InvalidPointer;
        try { return Handler(target).Drop(data, keys, point, ref *effect); }
        catch (Exception error) { *effect = 0; return error.HResult; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Target
    {
        public Table* Methods;
        public GCHandle Handler;
        public int References;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Table
    {
        public delegate* unmanaged[Stdcall]<Target*, Guid*, nint*, int> QueryInterface;
        public delegate* unmanaged[Stdcall]<Target*, uint> AddRef;
        public delegate* unmanaged[Stdcall]<Target*, uint> Release;
        public delegate* unmanaged[Stdcall]<Target*, nint, uint, DropPoint, uint*, int> DragEnter;
        public delegate* unmanaged[Stdcall]<Target*, uint, DropPoint, uint*, int> DragOver;
        public delegate* unmanaged[Stdcall]<Target*, int> DragLeave;
        public delegate* unmanaged[Stdcall]<Target*, nint, uint, DropPoint, uint*, int> Drop;
    }

    [LibraryImport("ole32.dll")]
    private static partial int OleInitialize(nint reserved);
    [LibraryImport("ole32.dll")]
    private static partial void OleUninitialize();
    [LibraryImport("ole32.dll")]
    private static partial int RegisterDragDrop(nint window, nint target);
    [LibraryImport("ole32.dll")]
    private static partial int RevokeDragDrop(nint window);
}
