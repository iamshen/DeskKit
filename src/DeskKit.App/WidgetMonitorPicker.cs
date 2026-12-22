using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal static unsafe class WidgetMonitorPicker
{
    private const int DisplayList = 341;

    internal static int? Select(nint owner, string title, WidgetMonitor[] displays, string? currentPin)
    {
        var choices = new List<string> { "取消固定，随窗口位置" };
        choices.AddRange(displays.Select(display => display.Label));
        int initial = 0;
        if (WidgetMonitor.IsPin(currentPin))
        {
            initial = Array.FindIndex(displays, display =>
                string.Equals(display.Pin, currentPin, StringComparison.OrdinalIgnoreCase)) + 1;
            if (initial == 0)
            {
                initial = choices.Count;
                choices.Add("保留原显示器（未连接）");
            }
        }

        using var template = new NativeDialogTemplate(title, 230, 98, 4);
        const uint child = 0x50000000, tab = 0x10000;
        template.Item(8, 8, 214, 12, 340, 0x82, "显示器", child);
        template.Item(8, 22, 214, 44, DisplayList, 0x83, "", child | tab | 0x200101 | NativeControls.ListRows, 0x200);
        template.Actions("确定");

        GCHandle data = GCHandle.Alloc(new Options(choices, initial));
        try
        {
            nint result;
            fixed (byte* bytes = template.Bytes())
                result = DialogBoxIndirectParamW(GetModuleHandleW(null), bytes, owner, &DialogProc, GCHandle.ToIntPtr(data));
            if (result == -1)
                throw new Win32Exception();
            return result > 0 ? (int)result - 1 : null;
        }
        finally { data.Free(); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint DialogProc(nint hwnd, uint message, nuint wp, nint lp)
    {
        if (message == 0x110)
        {
            WindowIcon.Apply(hwnd);
            NativeControls.Attach(hwnd);
            var options = (Options)GCHandle.FromIntPtr(lp).Target!;
            nint list = GetDlgItem(hwnd, DisplayList);
            NativeControls.AttachRows(list);
            foreach (string item in options.Choices)
            {
                fixed (char* text = item)
                    SendMessageW(list, 0x180, 0, (nint)text);
            }
            SendMessageW(list, 0x186, (nuint)options.Initial, 0);
            return 1;
        }

        if (message == 0x10 || message == 0x111 && (wp & 0xffff) == 2)
        {
            EndDialog(hwnd, 0);
            return 1;
        }

        if (message == 0x111 && (wp & 0xffff) == 1)
        {
            nint selected = SendMessageW(GetDlgItem(hwnd, DisplayList), 0x188, 0, 0);
            if (selected >= 0)
                EndDialog(hwnd, selected + 1);
            return 1;
        }

        return 0;
    }

    private sealed record Options(List<string> Choices, int Initial);

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint GetModuleHandleW(string? name);
    [DllImport("user32", ExactSpelling = true, SetLastError = true)]
    private static extern nint DialogBoxIndirectParamW(nint module, byte* template, nint owner,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> proc, nint parameter);
    [DllImport("user32")] private static extern nint GetDlgItem(nint hwnd, int id);
    [DllImport("user32")] private static extern bool EndDialog(nint hwnd, nint result);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SendMessageW(nint hwnd, uint message, nuint wp, nint lp);
}
