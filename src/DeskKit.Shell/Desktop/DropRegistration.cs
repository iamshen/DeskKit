using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace DeskKit.Shell.Desktop;

internal static partial class DropRegistration
{
    private static readonly StrategyBasedComWrappers Com = new();
    private static readonly Guid DropTargetId = new("00000122-0000-0000-C000-000000000046");

    internal static bool TryRegister(nint window, IFolderDropTarget handler)
    {
        if (OleInitialize(0) < 0)
            return false;

        bool registered = false;
        try
        {
            nint unknown = Com.GetOrCreateComInterfaceForObject(handler, CreateComInterfaceFlags.None);
            try
            {
                if (Marshal.QueryInterface(unknown, DropTargetId, out nint contract) < 0)
                    return false;

                try
                {
                    registered = RegisterDragDrop(window, contract) >= 0;
                    return registered;
                }
                finally { Marshal.Release(contract); }
            }
            finally { Marshal.Release(unknown); }
        }
        finally
        {
            if (!registered)
                OleUninitialize();
        }
    }

    internal static void Revoke(nint window)
    {
        RevokeDragDrop(window);
        OleUninitialize();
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
