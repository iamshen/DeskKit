using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal static unsafe class FenceOpacityDialog
{
    private const ushort Slider = 300, Value = 301, Inherit = 302;

    internal static bool Show(nint owner, double current, out double? value)
    {
        SettingsCenter.InitializeSliderClass();
        const uint child = 0x50000000, tab = 0x10000;
        using var template = new NativeDialogTemplate("格子不透明度", 185, 67, 6);
        template.Item(8, 6, 100, 12, 303, 0x82, "不透明度", child);
        template.Item(8, 21, 142, 18, Slider, 0, "不透明度", child | tab | 0x10, className: "msctls_trackbar32");
        template.Item(152, 23, 30, 12, Value, 0x82, "", child);
        template.Item(8, 44, 64, 16, Inherit, 0x80, "恢复全局", child | tab);
        template.Item(82, 44, 43, 16, 1, 0x80, "保存", child | tab | 1);
        template.Item(132, 44, 45, 16, 2, 0x80, "取消", child | tab);
        nint result;
        fixed (byte* bytes = template.Bytes())
            result = DialogBoxIndirectParamW(GetModuleHandleW(null), bytes, owner, &OnMessage, (nint)Math.Round(current * 100));
        if (result == -1) throw new Win32Exception();
        value = result > 0 ? (result - 1) / 100d : null;
        return result != 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static nint OnMessage(nint hwnd, uint message, nuint wp, nint lp)
    {
        if (message is 0x110 or 0x114) // WM_INITDIALOG or WM_HSCROLL
        {
            nint slider = GetDlgItem(hwnd, Slider);
            if (message == 0x110)
            {
                WindowIcon.Apply(hwnd);
                SendMessageW(slider, 0x405, 1, lp); // TBM_SETPOS, default range 0..100
            }
            SetDlgItemTextW(hwnd, Value, $"{SendMessageW(slider, 0x400, 0, 0)}%");
            return 1;
        }
        if (message == 0x10 || (message == 0x111 && (ushort)wp == 2)) return EndDialog(hwnd, 0);
        if (message != 0x111) return 0;
        if ((ushort)wp == Inherit) return EndDialog(hwnd, -2);
        if ((ushort)wp == 1) return EndDialog(hwnd, 1 + SendMessageW(GetDlgItem(hwnd, Slider), 0x400, 0, 0));
        return 0;
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandleW(string? name);
    [DllImport("user32", SetLastError = true)] private static extern nint DialogBoxIndirectParamW(nint module, byte* bytes, nint owner, delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> proc, nint param);
    [DllImport("user32")] private static extern nint GetDlgItem(nint hwnd, int id);
    [DllImport("user32")] private static extern nint SendMessageW(nint hwnd, uint message, nuint wp, nint lp);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern bool SetDlgItemTextW(nint hwnd, int id, string text);
    [DllImport("user32")] private static extern int EndDialog(nint hwnd, nint result);
}
