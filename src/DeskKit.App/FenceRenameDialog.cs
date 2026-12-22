using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal sealed unsafe class FenceRenameDialog
{
    private const ushort Field = 310;
    private string? title;
    private bool allowEmpty;

    internal static string? Show(nint owner, string original, bool search = false)
    {
        const uint child = 0x50000000, tab = 0x10000;
        using var template = new NativeDialogTemplate(search ? "格内搜索" : "重命名格子", 185, 65, 4);
        template.Item(8, 6, 169, 12, 311, 0x82, search ? "文件名（留空显示全部）" : "格子名称", child);
        template.Item(8, 20, 169, 16, Field, 0x81, original, child | tab | 0x80, 0x200);
        template.Item(82, 43, 44, 16, 1, 0x80, search ? "搜索" : "保存", child | tab | 1);
        template.Item(133, 43, 44, 16, 2, 0x80, "取消", child | tab);
        var dialog = new FenceRenameDialog { allowEmpty = search };
        var state = GCHandle.Alloc(dialog);
        try
        {
            fixed (byte* bytes = template.Bytes())
                if (DialogBoxIndirectParamW(GetModuleHandleW(null), bytes, owner, &OnMessage, GCHandle.ToIntPtr(state)) == -1)
                    throw new Win32Exception();
            return dialog.title;
        }
        finally { state.Free(); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static nint OnMessage(nint hwnd, uint message, nuint wp, nint lp)
    {
        int offset = 2 * IntPtr.Size;
        if (message == 0x110)
        {
            WindowIcon.Apply(hwnd);
            SetWindowLongPtrW(hwnd, offset, lp);
            return 1;
        }
        if (message == 0x10 || (message == 0x111 && wp == 2)) return EndDialog(hwnd, 0);
        if (message != 0x111 || !(wp == 1 || wp == ((0x300u << 16) | Field))) return 0;
        nint state = GetWindowLongPtrW(hwnd, offset);
        if (state == 0) return 0; // Initial EDIT notifications can precede WM_INITDIALOG.
        nint field = GetDlgItem(hwnd, Field);
        char[] buffer = new char[GetWindowTextLengthW(field) + 1];
        string value;
        fixed (char* text = buffer) value = new string(text, 0, GetWindowTextW(field, text, buffer.Length)).Trim();
        var dialog = (FenceRenameDialog)GCHandle.FromIntPtr(state).Target!;
        bool valid = dialog.allowEmpty || value.Length != 0;
        EnableWindow(GetDlgItem(hwnd, 1), valid);
        if (wp == 1 && valid)
        {
            dialog.title = value;
            return EndDialog(hwnd, 1);
        }
        return 1;
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandleW(string? name);
    [DllImport("user32", SetLastError = true)] private static extern nint DialogBoxIndirectParamW(nint module, byte* bytes, nint owner, delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> proc, nint param);
    [DllImport("user32")] private static extern nint GetDlgItem(nint hwnd, int id);
    [DllImport("user32")] private static extern nint SetWindowLongPtrW(nint hwnd, int index, nint value);
    [DllImport("user32")] private static extern nint GetWindowLongPtrW(nint hwnd, int index);
    [DllImport("user32")] private static extern int GetWindowTextLengthW(nint hwnd);
    [DllImport("user32")] private static extern int GetWindowTextW(nint hwnd, char* text, int count);
    [DllImport("user32")] private static extern int EndDialog(nint hwnd, nint result);
    [DllImport("user32")] private static extern bool EnableWindow(nint hwnd, bool enabled);
}
