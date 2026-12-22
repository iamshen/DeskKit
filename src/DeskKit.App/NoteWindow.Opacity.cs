using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal sealed unsafe partial class NoteWindow
{
    private const uint OpacityCommand = 0x1110;
    private const int OpacityValueId = 321;
    private bool changingOpacity;

    private void ApplyOpacity(double opacity)
    {
        var alpha = (byte)Math.Round(Math.Clamp(opacity, 0, 1) * byte.MaxValue);
        if (!SetLayeredWindowAttributes(window, 0, alpha, 2))
            throw new Win32Exception();
    }

    private void RefreshLayeredSurface()
    {
        // Switching between popup and desktop child can replace the DWM redirection
        // surface. Recreate the layered state on the new parent before the first paint.
        const nint ExLayered = 0x80000;
        nint style = GetWindowLongPtrW(window, -20);
        SetExtendedStyle(style & ~ExLayered);
        SetExtendedStyle(style | ExLayered);
        ApplyOpacity(note.Opacity);
    }

    private void SetExtendedStyle(nint style)
    {
        Marshal.SetLastPInvokeError(0);
        if (SetWindowLongPtrW(window, -20, style) == 0 && Marshal.GetLastPInvokeError() != 0)
            throw new Win32Exception();
    }

    [DllImport("user32")]
    private static extern bool RedrawWindow(nint window, nint rect, nint region, uint flags);

    private void ChangeOpacity()
    {
        using var modal = new WidgetLiveSync.ModalEdit();
        if (changingOpacity)
            return;

        changingOpacity = true;
        try { Try(window, EditOpacity); }
        finally { changingOpacity = false; }
    }

    private void EditOpacity()
    {
        int current = (int)Math.Round(Math.Clamp(note.Opacity, 0, 1) * 100);
        using var template = new NativeDialogTemplate("便签不透明度", 148, 52, 4);
        const uint child = 0x50000000, tab = 0x10000;
        template.Item(8, 11, 78, 13, 320, 0x82, "不透明度（0–100%）", child);
        template.Item(89, 9, 51, 14, OpacityValueId, 0x81,
            current.ToString(CultureInfo.InvariantCulture), child | tab | 0x2000, 0x200);
        template.Item(43, 29, 46, 15, 1, 0x80, "保存", child | tab | 1);
        template.Item(94, 29, 46, 15, 2, 0x80, "取消", child | tab);

        nint result;
        fixed (byte* bytes = template.Bytes())
            result = OpacityDialogBox(module, bytes, window, &OpacityDialog, 0);
        if (result == -1)
            throw new Win32Exception();
        if (result == 0 || result - 1 == current || window == 0)
            return;

        double next = (result - 1) / 100d;
        ApplyOpacity(next);
        bool saved = false;
        try
        {
            saved = store.SetOpacity(note.Id, next);
            if (saved)
                note = note with { Opacity = next };
        }
        finally
        {
            if (!saved)
                ApplyOpacity(note.Opacity);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint OpacityDialog(nint hwnd, uint message, nuint wp, nint lp)
    {
        if (message == 0x110) // WM_INITDIALOG
        {
            WindowIcon.Apply(hwnd);
            SendMessageW(OpacityDialogItem(hwnd, OpacityValueId), 0xC5, 3, 0); // EM_SETLIMITTEXT
            return 1;
        }
        if (message == 0x10 || message == 0x111 && (wp & 0xffff) == 2)
        {
            EndOpacityDialog(hwnd, 0);
            return 1;
        }
        if (message != 0x111 || (wp & 0xffff) != 1)
            return 0;

        nint edit = OpacityDialogItem(hwnd, OpacityValueId);
        if (GetWindowTextLengthW(edit) <= 3)
        {
            char* input = stackalloc char[4];
            int length = GetWindowTextW(edit, input, 4);
            if (int.TryParse(new ReadOnlySpan<char>(input, length), NumberStyles.None, CultureInfo.InvariantCulture, out int value) &&
                value is >= 0 and <= 100)
            {
                EndOpacityDialog(hwnd, value + 1);
                return 1;
            }
        }

        WindowIcon.Message(hwnd, "请输入 0 至 100 的整数。", "便签不透明度", 0x30);
        SetFocus(edit);
        return 1;
    }

    [DllImport("user32", EntryPoint = "DialogBoxIndirectParamW", ExactSpelling = true, SetLastError = true)]
    private static extern nint OpacityDialogBox(nint module, byte* template, nint owner,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> proc, nint parameter);
    [DllImport("user32", EntryPoint = "GetDlgItem")]
    private static extern nint OpacityDialogItem(nint dialog, int id);
    [DllImport("user32", EntryPoint = "EndDialog")]
    private static extern bool EndOpacityDialog(nint dialog, nint result);
}
