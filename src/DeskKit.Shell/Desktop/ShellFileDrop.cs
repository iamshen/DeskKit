using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace DeskKit.Shell.Desktop;

public sealed unsafe partial class ShellFileDrop : IFolderDropTarget, IDisposable
{
    private readonly nint window;
    private readonly Predicate<string> accepts;
    private readonly Func<IReadOnlyList<string>, bool> import;
    private bool registered, entered;
    private readonly uint effectMask;
    private ShellFileDrop(nint window, Predicate<string> accepts, Func<IReadOnlyList<string>, bool> import, bool move)
        => (this.window, this.accepts, this.import, effectMask) = (window, accepts, import, move ? 2u : 1u);

    public static ShellFileDrop? TryRegister(nint window, Predicate<string> accepts, Func<IReadOnlyList<string>, bool> import, bool move = false)
    {
        var handler = new ShellFileDrop(window, accepts, import, move);
        handler.registered = DropRegistration.TryRegister(window, handler);
        return handler.registered ? handler : null;
    }

    int IFolderDropTarget.DragEnter(nint data, uint keys, DropPoint point, ref uint effect)
    {
        entered = registered && (effect & effectMask) != 0 && ReadPaths(data).Count > 0;
        effect = entered ? effectMask : 0;
        return 0;
    }

    int IFolderDropTarget.DragOver(uint keys, DropPoint point, ref uint effect)
    {
        effect = entered ? effect & effectMask : 0;
        return 0;
    }

    int IFolderDropTarget.DragLeave() { entered = false; return 0; }

    int IFolderDropTarget.Drop(nint data, uint keys, DropPoint point, ref uint effect)
    {
        bool allowed = registered && entered && (effect & effectMask) != 0;
        entered = false;
        effect = 0;
        if (allowed)
        {
            var paths = ReadPaths(data);
            if (paths.Count > 0 && import(paths)) effect = effectMask;
        }
        return 0;
    }

    private List<string> ReadPaths(nint data)
    {
        List<string> paths = [];
        if (data == 0) return paths;
        FORMATETC format = new() { cfFormat = 15, dwAspect = DVASPECT.DVASPECT_CONTENT, lindex = -1, tymed = TYMED.TYMED_HGLOBAL };
        var get = (delegate* unmanaged[Stdcall]<nint, FORMATETC*, Medium*, int>)(*(nint**)data)[3];
        Medium medium;
        if (get(data, &format, &medium) < 0) return paths;
        try
        {
            if (medium.Type != 1 || medium.Handle == 0) return paths;
            uint count = DragQueryFileW(medium.Handle, uint.MaxValue, null, 0);
            for (uint i = 0; i < count; i++)
            {
                uint length = DragQueryFileW(medium.Handle, i, null, 0);
                if (length == 0 || length >= 32768) continue;
                fixed (char* path = new char[length + 1])
                {
                    if (DragQueryFileW(medium.Handle, i, path, length + 1) != length) continue;
                    string value = new(path, 0, (int)length);
                    if (Path.IsPathFullyQualified(value) && accepts(value) && (File.Exists(value) || (effectMask == 2 && Directory.Exists(value)))) paths.Add(value);
                }
            }
            return paths;
        }
        finally { ReleaseStgMedium(&medium); }
    }

    public void Dispose()
    {
        if (!registered) return;
        registered = false;
        entered = false;
        DropRegistration.Revoke(window);
    }

    [StructLayout(LayoutKind.Sequential)] private struct Medium { public uint Type; public nint Handle, Release; }
    [LibraryImport("ole32.dll")] private static partial void ReleaseStgMedium(Medium* medium);
    [LibraryImport("shell32.dll")] private static partial uint DragQueryFileW(nint drop, uint index, char* path, uint capacity);
}
