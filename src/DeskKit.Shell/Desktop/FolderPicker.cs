using System.Runtime.InteropServices;

namespace DeskKit.Shell.Desktop;

public static unsafe partial class FolderPicker
{
    private static readonly Guid FileOpenDialog = new("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7");
    private static readonly Guid FileOpenDialogInterface = new("D57C7288-D4AD-4768-BE02-9D969532D960");
    private static readonly Guid ShellItemInterface = new("43826D1E-E718-42EE-BC55-A1E261C37BFE");

    private const uint ApartmentThreadedWithoutDde = 0x06;
    private const uint InProcessServer = 1;
    private const uint PickFileSystemFolder = 0x20 | 0x40 | 0x800 | 0x02000000;
    private const int Cancelled = unchecked((int)0x800704C7);
    private const uint FileSystemPath = 0x80058000;

    // IModalWindow, IFileDialog and IShellItem slots inherit the IUnknown entries.
    private const int ReleaseSlot = 2;
    private const int ShowSlot = 3;
    private const int SetOptionsSlot = 9;
    private const int GetOptionsSlot = 10;
    private const int SetFolderSlot = 12;
    private const int SetTitleSlot = 17;
    private const int GetResultSlot = 20;
    private const int GetDisplayNameSlot = 5;

    public static string? Pick(nint owner, string? initialDirectory = null, string title = "映射文件夹")
    {
        Check(CoInitializeEx(0, ApartmentThreadedWithoutDde), "初始化 Windows 选择器");
        try
        {
            Guid type = FileOpenDialog;
            Guid contract = FileOpenDialogInterface;
            nint dialog;
            Check(CoCreateInstance(&type, 0, InProcessServer, &contract, &dialog), "创建 Windows 选择器");
            try
            {
                return Show(dialog, owner, initialDirectory, title);
            }
            finally
            {
                Release(dialog);
            }
        }
        finally
        {
            CoUninitialize();
        }
    }

    private static string? Show(nint dialog, nint owner, string? initialDirectory, string title)
    {
        var table = *(nint**)dialog;
        uint options;
        Check(((delegate* unmanaged[Stdcall]<nint, uint*, int>)table[GetOptionsSlot])(dialog, &options), "读取选择器选项");
        Check(((delegate* unmanaged[Stdcall]<nint, uint, int>)table[SetOptionsSlot])(dialog, options | PickFileSystemFolder), "设置选择器选项");
        fixed (char* caption = title)
        {
            Check(((delegate* unmanaged[Stdcall]<nint, char*, int>)table[SetTitleSlot])(dialog, caption), "设置选择器标题");
        }
        if (initialDirectory is not null)
        {
            Guid itemContract = ShellItemInterface;
            nint item;
            Check(SHCreateItemFromParsingName(initialDirectory, 0, &itemContract, &item), "识别初始目录");
            try
            {
                Check(((delegate* unmanaged[Stdcall]<nint, nint, int>)table[SetFolderSlot])(dialog, item), "设置初始目录");
            }
            finally
            {
                Release(item);
            }
        }

        int result = ((delegate* unmanaged[Stdcall]<nint, nint, int>)table[ShowSlot])(dialog, owner);
        if (result == Cancelled)
            return null;
        Check(result, "显示文件夹选择器");

        nint selected;
        Check(((delegate* unmanaged[Stdcall]<nint, nint*, int>)table[GetResultSlot])(dialog, &selected), "读取选定目录");
        try
        {
            nint path;
            var itemTable = *(nint**)selected;
            Check(((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)itemTable[GetDisplayNameSlot])(selected, FileSystemPath, &path),
                "读取选定目录路径");
            try
            {
                return Marshal.PtrToStringUni(path);
            }
            finally
            {
                Marshal.FreeCoTaskMem(path);
            }
        }
        finally
        {
            Release(selected);
        }
    }

    private static void Release(nint value) =>
        ((delegate* unmanaged[Stdcall]<nint, uint>)(*(nint**)value)[ReleaseSlot])(value);

    private static void Check(int result, string operation)
    {
        if (result < 0)
            throw new COMException($"无法{operation}（0x{result:X8}）。", result);
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoInitializeEx(nint reserved, uint flags);

    [LibraryImport("ole32.dll")]
    private static partial void CoUninitialize();

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(Guid* type, nint outer, uint context, Guid* contract, nint* value);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHCreateItemFromParsingName(string path, nint bindContext, Guid* contract, nint* item);
}
