using System.Runtime.InteropServices;

namespace DeskKit.Shell.Desktop;

public static unsafe class ShellFileDrag
{
    private static readonly Guid ShellItem = new("43826D1E-E718-42EE-BC55-A1E261C37BFE");
    private static readonly Guid DataObjectHandler = new("B8C0BD9F-ED24-455C-83E6-D5390C4FE8C4");
    private static readonly Guid DataObject = new("0000010E-0000-0000-C000-000000000046");

    public static bool Start(nint owner, string path)
    {
        Marshal.ThrowExceptionForHR(OleInitialize(0));
        try
        {
            nint data = CreateFileDataObject(path);
            try
            {
                // The Shell supplies IDropSource, the drag image and Escape cancellation.
                int result = SHDoDragDrop(owner, data, 0, 1 | 2 | 4, out uint effect);
                Marshal.ThrowExceptionForHR(result);
                return result == 0x40100 && effect != 0; // DRAGDROP_S_DROP
            }
            finally { Marshal.Release(data); }
        }
        finally { OleUninitialize(); }
    }

    internal static nint CreateFileDataObject(string path)
    {
        Guid itemId = ShellItem;
        nint item;
        Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName(path, 0, &itemId, &item));
        try
        {
            Guid handler = DataObjectHandler, contract = DataObject;
            var bind = (delegate* unmanaged[Stdcall]<nint, nint, Guid*, Guid*, nint*, int>)(*(nint**)item)[3];
            nint data;
            Marshal.ThrowExceptionForHR(bind(item, 0, &handler, &contract, &data));
            return data;
        }
        finally { Marshal.Release(item); }
    }

    [DllImport("shell32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHCreateItemFromParsingName(string path, nint context, Guid* iid, nint* item);
    [DllImport("shell32", ExactSpelling = true)]
    private static extern int SHDoDragDrop(nint owner, nint data, nint source, uint allowed, out uint effect);
    [DllImport("ole32")] private static extern int OleInitialize(nint reserved);
    [DllImport("ole32")] private static extern void OleUninitialize();
}
