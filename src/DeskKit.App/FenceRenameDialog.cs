using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal sealed unsafe class FenceRenameDialog
{
    private const ushort Field = 310;
    private string? title;
    private bool allowEmpty;
    private int? selectionLength;

    internal static string? Show(nint owner, string original, bool search = false, int? selectionLength = null)
    {
        const uint child = 0x50000000, tab = 0x10000;
        using var template = new NativeDialogTemplate(selectionLength.HasValue ? "重命名" : search ? "格内搜索" : "重命名格子", 185, 68, 4);
        template.Item(8, 8, 169, 12, 311, 0x82, selectionLength.HasValue ? "新名称" : search ? "文件名（留空显示全部）" : "格子名称", child);
        template.Item(8, 21, 169, 16, Field, 0x81, original, child | tab | 0x80, 0x200);
        template.Actions(search ? "搜索" : "保存");
        var dialog = new FenceRenameDialog { allowEmpty = search, selectionLength = selectionLength };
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
            NativeControls.Attach(hwnd);
            SetWindowLongPtrW(hwnd, offset, lp);
            if (((FenceRenameDialog)GCHandle.FromIntPtr(lp).Target!).selectionLength is int length)
            {
                nint edit = GetDlgItem(hwnd, Field);
                SetFocus(edit);
                SendMessageW(edit, 0xB1, 0, length); // EM_SETSEL
                return 0;
            }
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

    [DllImport("user32")] private static extern nint SetFocus(nint hwnd);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SendMessageW(nint hwnd, uint message, nuint wp, nint lp);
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
