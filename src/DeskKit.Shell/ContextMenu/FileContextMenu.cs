using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit.Shell.ContextMenu;

public static unsafe partial class FileContextMenu
{
    private static readonly Guid ShellFolder = new("000214E6-0000-0000-C000-000000000046");
    private static readonly Guid ContextMenu = new("000214E4-0000-0000-C000-000000000046");
    private static readonly Guid ContextMenu2 = new("000214F4-0000-0000-C000-000000000046");
    private static readonly Guid ContextMenu3 = new("BCFCE0A0-EC17-11D0-8D10-00A0C90F2719");

    private const int GetUiObjectOfSlot = 10;
    private const int QueryContextMenuSlot = 3;
    private const int InvokeCommandSlot = 4;
    private const int HandleMenuMsgSlot = 6;
    private const int HandleMenuMsg2Slot = 7;
    private const uint FirstCommand = 1, LastCommand = 0x7fff;
    private const uint ItemMenu = 0x80, ExtendedVerbs = 0x100;
    private const uint Unicode = 0x4000, PointInvoke = 0x20000000;
    private const uint ShiftDown = 0x10000000, ControlDown = 0x40000000;
    private const uint ReturnCommand = 0x100, RightButton = 0x2;

    public static void Show(nint owner, string path, int screenX, int screenY)
    {
        Check(OleInitialize(0), "初始化文件菜单");
        nint absolute = 0;
        nint folder = 0;
        nint commands = 0;
        try
        {
            Check(SHParseDisplayName(path, 0, out absolute, 0, 0), "定位文件");
            Guid folderContract = ShellFolder;
            Check(SHBindToParent(absolute, &folderContract, out folder, out nint child), "识别文件所属目录");
            Guid menuContract = ContextMenu;
            var getMenu = (delegate* unmanaged[Stdcall]<nint, nint, uint, nint*, Guid*, nint, nint*, int>)
                Table(folder)[GetUiObjectOfSlot];
            Check(getMenu(folder, owner, 1, &child, &menuContract, 0, &commands), "获取文件菜单");

            ShowNativeMenu(commands, owner, new Point(screenX, screenY));
        }
        finally
        {
            Release(commands);
            Release(folder);
            Marshal.FreeCoTaskMem(absolute);
            OleUninitialize();
        }
    }

    private static void ShowNativeMenu(nint commands, nint owner, Point location)
    {
        nint menu = CreatePopupMenu();
        if (menu == 0)
            throw new Win32Exception();

        try
        {
            bool shift = GetKeyState(0x10) < 0;
            bool control = GetKeyState(0x11) < 0;
            var query = (delegate* unmanaged[Stdcall]<nint, nint, uint, uint, uint, uint, int>)Table(commands)[QueryContextMenuSlot];
            int result = query(commands, menu, 0, FirstCommand, LastCommand, ItemMenu | (shift ? ExtendedVerbs : 0));
            Check(result, "读取文件菜单命令");
            uint commandCount = (ushort)result;
            if (commandCount == 0 || GetMenuItemCount(menu) <= 0)
                return;

            uint id = Track(commands, owner, menu, location);
            if (id < FirstCommand || id > LastCommand || id - FirstCommand >= commandCount || IsWindow(owner) == 0)
                return;

            nint verb = (nint)(id - FirstCommand);
            var command = new InvokeCommandInfo
            {
                Size = (uint)sizeof(InvokeCommandInfo),
                Mask = Unicode | PointInvoke | (shift ? ShiftDown : 0) | (control ? ControlDown : 0),
                Owner = owner,
                Verb = verb,
                VerbW = verb,
                Show = 1,
                Point = location
            };
            var invoke = (delegate* unmanaged[Stdcall]<nint, InvokeCommandInfo*, int>)Table(commands)[InvokeCommandSlot];
            Check(invoke(commands, &command), "执行文件菜单命令");
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    private static uint Track(nint commands, nint owner, nint menu, Point location)
    {
        nint handler = QueryInterface(commands, ContextMenu3);
        bool menu3 = handler != 0;
        if (!menu3)
            handler = QueryInterface(commands, ContextMenu2);

        var forward = new MenuMessages(handler, menu3);
        nuint key = (nuint)(&forward);
        try
        {
            if (!SetWindowSubclass(owner, &Forward, key, key))
                throw new InvalidOperationException("无法接收文件菜单消息。");
            try
            {
                SetForegroundWindow(owner);
                return TrackPopupMenuEx(menu, ReturnCommand | RightButton, location.X, location.Y, owner, 0);
            }
            finally
            {
                RemoveWindowSubclass(owner, &Forward, key);
            }
        }
        finally
        {
            Release(handler);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint Forward(nint window, uint message, nuint wParam, nint lParam, nuint key, nuint data)
    {
        if (message == 0x0082) // WM_NCDESTROY
            RemoveWindowSubclass(window, &Forward, key);
        else if (message == 0x007B) // The active popup already owns this context-menu gesture.
            return 0;

        bool menuMessage = message == 0x0117 || message == 0x0120 || // WM_INITMENUPOPUP | WM_MENUCHAR
            (message is 0x002B or 0x002C && wParam == 0); // WM_DRAWITEM | WM_MEASUREITEM for a menu
        MenuMessages forward = *(MenuMessages*)data;
        if (menuMessage && forward.Handler != 0)
        {
            nint* table = Table(forward.Handler);
            if (forward.Menu3)
            {
                nint result = 0;
                var handle = (delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint*, int>)table[HandleMenuMsg2Slot];
                if (handle(forward.Handler, message, wParam, lParam, &result) == 0)
                    return result;
            }
            else if (message != 0x0120)
            {
                var handle = (delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, int>)table[HandleMenuMsgSlot];
                if (handle(forward.Handler, message, wParam, lParam) == 0)
                    return message is 0x002B or 0x002C ? 1 : 0;
            }
        }
        return DefSubclassProc(window, message, wParam, lParam);
    }

    private static nint QueryInterface(nint instance, Guid contract)
    {
        nint result;
        var query = (delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)Table(instance)[0];
        return query(instance, &contract, &result) >= 0 ? result : 0;
    }

    private static nint* Table(nint instance) => *(nint**)instance;

    private static void Release(nint instance)
    {
        if (instance != 0)
            ((delegate* unmanaged[Stdcall]<nint, uint>)Table(instance)[2])(instance);
    }

    private static void Check(int result, string operation)
    {
        if (result < 0)
            throw new COMException($"无法{operation}（0x{result:X8}）。", result);
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct MenuMessages(nint Handler, bool Menu3);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Point(int X, int Y);

    [StructLayout(LayoutKind.Sequential)]
    private struct InvokeCommandInfo
    {
        public uint Size, Mask;
        public nint Owner, Verb, Parameters, Directory;
        public int Show;
        public uint HotKey;
        public nint Icon, Title, VerbW, ParametersW, DirectoryW, TitleW;
        public Point Point;
    }

    [LibraryImport("ole32.dll")] private static partial int OleInitialize(nint reserved);
    [LibraryImport("ole32.dll")] private static partial void OleUninitialize();
    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHParseDisplayName(string path, nint bindContext, out nint pidl, uint requiredAttributes, nint attributes);
    [LibraryImport("shell32.dll")]
    private static partial int SHBindToParent(nint pidl, Guid* contract, out nint parent, out nint child);

    [LibraryImport("user32.dll", SetLastError = true)] private static partial nint CreatePopupMenu();
    [LibraryImport("user32.dll")] private static partial int GetMenuItemCount(nint menu);
    [LibraryImport("user32.dll")] private static partial int DestroyMenu(nint menu);
    [LibraryImport("user32.dll")] private static partial int SetForegroundWindow(nint window);
    [LibraryImport("user32.dll")] private static partial int IsWindow(nint window);
    [LibraryImport("user32.dll")] private static partial short GetKeyState(int key);
    [LibraryImport("user32.dll")]
    private static partial uint TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint owner, nint parameters);

    [LibraryImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowSubclass(nint window,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nuint, nuint, nint> callback, nuint id, nuint data);
    [LibraryImport("comctl32.dll")]
    private static partial int RemoveWindowSubclass(nint window,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nuint, nuint, nint> callback, nuint id);
    [LibraryImport("comctl32.dll")] private static partial nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);
}
