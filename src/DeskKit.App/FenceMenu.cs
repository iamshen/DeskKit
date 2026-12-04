using System.Runtime.InteropServices;

namespace DeskKit.App;

internal enum FenceMenuCommand : uint
{
    None,
    Back,
    Unmap
}

internal static partial class FenceMenu
{
    public static void Show(nint owner, int screenX, int screenY, bool canGoBack, bool mapped)
    {
        if (!canGoBack && !mapped)
            return;

        nint menu = CreatePopupMenu();
        if (menu == 0)
            return;

        try
        {
            if (canGoBack)
                AppendMenu(menu, 0, (nuint)FenceMenuCommand.Back, "返回上一级");
            if (mapped)
                AppendMenu(menu, 0, (nuint)FenceMenuCommand.Unmap, "取消映射");
            SetForegroundWindow(owner);
            TrackPopupMenu(menu, 0x0002, screenX, screenY, 0, owner, 0);
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    public static bool ConfirmUnmap(nint owner) =>
        MessageBox(owner, "取消映射后，原文件夹和其中的文件会保留。", "取消映射", 0x0124) == 6;

    public static void ShowError(nint owner, string message) => MessageBox(owner, message, "格子操作失败", 0x10);

    [LibraryImport("user32.dll")]
    private static partial nint CreatePopupMenu();

    [LibraryImport("user32.dll", EntryPoint = "AppendMenuW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AppendMenu(nint menu, uint flags, nuint command, string name);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint owner, nint rect);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyMenu(nint menu);

    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBox(nint owner, string text, string caption, uint flags);
}
