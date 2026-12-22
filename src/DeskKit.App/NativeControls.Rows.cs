using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal static unsafe partial class NativeControls
{
    internal const uint ListRows = 0x50, ComboRows = 0x210; // OWNERDRAWFIXED | HASSTRINGS

    [StructLayout(LayoutKind.Sequential)]
    private struct Row
    {
        public uint Type, Id, Index, Action, State;
        public nint Window, Dc;
        public Rect Bounds;
        public nuint Data;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ComboInfo
    {
        public uint Size;
        public Rect Item, Button;
        public uint ButtonState;
        public nint Window, Editor, List;
    }

    internal static void AttachRows(nint hwnd, bool combo = false)
    {
        if (hwnd == 0) return;
        SetWindowSubclass(GetParent(hwnd), &DrawRowProc, StyleId, 0);
        SetWindowSubclass(hwnd, &RowProc, StyleId, combo ? 1u : 0u);
        SizeRows(hwnd, combo);
        if (combo)
        {
            var info = new ComboInfo { Size = (uint)sizeof(ComboInfo) };
            if (GetComboBoxInfo(hwnd, ref info)) AttachScrollbar(info.List);
        }
    }

    internal static void SizeRows(nint hwnd, bool combo)
    {
        int dpi = (int)GetDpiForWindow(hwnd);
        int height = Dip(28, dpi);
        if (!combo)
        {
            // DLU containers rarely fit an exact multiple of the DIP row height.
            // Distribute the client height across whole rows to avoid a clipped last label.
            if (GetClientRect(hwnd, out Rect client) && client.Bottom >= height)
            {
                int rows = (client.Bottom + height / 2) / height;
                height = client.Bottom / rows;
            }
            if (SendMessageW(hwnd, 0x1A1, 0, 0) != height) // LB_GETITEMHEIGHT
                SendMessageW(hwnd, 0x1A0, 0, height);
            return;
        }
        SendMessageW(hwnd, 0x153, 0, height);
        // Fixed owner draw otherwise keeps a 16 px selection field even at higher DPI.
        SendMessageW(hwnd, 0x153, nuint.MaxValue, Dip(18, dpi));
        SendMessageW(hwnd, 0x160, (nuint)Dip(120, dpi), 0); // CB_SETDROPPEDWIDTH (minimum)
        SendMessageW(hwnd, 0x1701, 8, 0); // CB_SETMINVISIBLE
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint RowProc(nint hwnd, uint msg, nuint wp, nint lp, nuint id, nuint combo)
    {
        if (msg == 0x82) RemoveWindowSubclass(hwnd, &RowProc, id);
        nint result = DefSubclassProc(hwnd, msg, wp, lp);
        if (msg is 0x2E3 or 0x30 || msg == 5 && combo == 0) SizeRows(hwnd, combo != 0);
        if (combo == 0 && (GetWindowLongW(hwnd, -20) & 0x200) != 0)
        {
            if (msg == 0x85 && !SystemDrawing()) FrameEdit(hwnd, false);
            if (msg is 7 or 8 or 10 or 0x1A) RedrawWindow(hwnd, 0, 0, 0x401);
        }
        return result;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint DrawRowProc(nint hwnd, uint msg, nuint wp, nint lp, nuint id, nuint data)
    {
        if (msg == 0x82) RemoveWindowSubclass(hwnd, &DrawRowProc, id);
        if (msg == 0x2B && lp != 0)
        {
            ref Row row = ref *(Row*)lp;
            // Navigation and desktop widgets have their own WM_DRAWITEM handlers.
            if (row.Type is 2 or 3 && GetWindowSubclass(row.Window, &RowProc, StyleId, out _))
            {
                int saved = SaveDC(row.Dc);
                PaintRow(in row);
                RestoreDC(row.Dc, saved);
                return 1;
            }
        }
        return DefSubclassProc(hwnd, msg, wp, lp);
    }

    private static void PaintRow(in Row row)
    {
        nint dc = row.Dc, hwnd = row.Window;
        int dpi = (int)GetDpiForWindow(hwnd);
        bool combo = row.Type == 3, field = (row.State & 0x1000) != 0;
        bool selected = (row.State & 1) != 0, system = SystemDrawing();
        bool disabled = (row.State & 6) != 0 || !IsWindowEnabled(hwnd);
        Rect rect = row.Bounds;
        FillRect(dc, in rect, GetSysColorBrush(system && selected ? 13 : 5));
        if (!field && !system && selected)
        {
            rect.Left += Dip(3, dpi);
            rect.Right -= Dip(3, dpi);
            rect.Top += Dip(2, dpi);
            rect.Bottom -= Dip(2, dpi);
            Box(dc, rect, Dip(5, dpi), 0xFCE6DC, 0xFCE6DC);
        }
        if ((row.State & 0x110) == 0x10) Focus(dc, rect);
        if (row.Index == uint.MaxValue) return;
        int length = (int)SendMessageW(hwnd, combo ? 0x149u : 0x18Au, row.Index, 0);
        if (length <= 0) return;
        Span<char> label = length < 256 ? stackalloc char[256] : new char[length + 1];
        fixed (char* text = label)
        {
            length = (int)SendMessageW(hwnd, combo ? 0x148u : 0x189u, row.Index, (nint)text);
            if (length <= 0) return;
            uint color = system ? GetSysColor(disabled ? 17 : selected ? 14 : 8)
                : disabled ? Muted : selected && !field ? AccentPressed : Ink;
            rect = row.Bounds;
            if (!field)
            {
                rect.Left += Dip(10, dpi);
                rect.Right -= Dip(8, dpi);
                if (selected)
                {
                    Rect check = rect;
                    check.Left = check.Right - Dip(16, dpi);
                    PaintCheckMark(dc, check, dpi, color);
                }
                rect.Right -= Dip(20, dpi);
            }
            SelectObject(dc, SendMessageW(hwnd, 0x31, 0, 0));
            SetTextColor(dc, color);
            SetBkMode(dc, 1);
            DrawTextW(dc, text, length, ref rect, 0x8824);
        }
    }

    [DllImport("user32", ExactSpelling = true)] private static extern uint GetSysColor(int color);
    [DllImport("user32", ExactSpelling = true)] private static extern bool GetComboBoxInfo(nint hwnd, ref ComboInfo info);
    [DllImport("comctl32", ExactSpelling = true)] private static extern bool GetWindowSubclass(nint hwnd,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nuint, nuint, nint> proc, nuint id, out nuint data);
}
