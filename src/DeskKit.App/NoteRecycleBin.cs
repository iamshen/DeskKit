using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Widgets;

namespace DeskKit.App;

internal static unsafe class NoteRecycleBin
{
    private const ushort ListId = 101;
    private const uint RefreshListHeight = 0x8000;

    internal static int Select(nint owner, IReadOnlyList<DesktopNote> notes, bool deleted = true)
    {
        using var template = new NativeDialogTemplate(deleted ? "便签回收站" : "全部便签", 225, 134, 4);
        const uint child = 0x50000000;
        template.Item(8, 8, 209, 12, 100, 0x82, deleted ? notes.Count == 0 ? "回收站为空" : "已删除的便签" : "本地便签", child);
        // LBS_OWNERDRAWFIXED | LBS_HASSTRINGS preserves full native accessible item names.
        template.Item(8, 23, 209, 78, ListId, 0x83, "", child | 0x210101 | 0x10 | 0x40, 0x200);
        template.Item(110, 109, 49, 17, 1, 0x80, deleted ? "恢复" : "打开", child | 0x10001 | (notes.Count == 0 ? 0x08000000u : 0));
        template.Item(166, 109, 49, 17, 2, 0x80, "关闭", child | 0x10000);
        var state = GCHandle.Alloc(notes);
        try
        {
            fixed (byte* data = template.Bytes())
            {
                int result = (int)DialogBoxIndirectParamW(GetModuleHandleW(null), data, owner, &Dialog, GCHandle.ToIntPtr(state));
                if (result == -1) throw new Win32Exception();
                return result - 1;
            }
        }
        finally { state.Free(); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint Dialog(nint hwnd, uint message, nuint wp, nint lp)
    {
        if (message == 0x110)
        {
            WindowIcon.Apply(hwnd);
            NativeControls.Attach(hwnd);
            SetListHeight(hwnd);
            var notes = (IReadOnlyList<DesktopNote>)GCHandle.FromIntPtr(lp).Target!;
            foreach (var note in notes)
            {
                string snippet = note.Markdown[..Math.Min(note.Markdown.Length, 60)].Replace('\n', ' ').Replace('\r', ' ').Trim();
                string label = snippet.Length == 0 ? note.Title : $"{note.Title} — {snippet}";
                fixed (char* text = label)
                    if (SendDlgItemMessageW(hwnd, ListId, 0x180, 0, (nint)text) < 0)
                    {
                        EndDialog(hwnd, -1);
                        return 1;
                    }
            }
            SendDlgItemMessageW(hwnd, ListId, 0x186, 0, 0);
            return 1;
        }
        if (message == 0x2B && wp == ListId) // WM_DRAWITEM
        {
            DrawListItem(hwnd, in *(DrawItem*)lp);
            return 1;
        }
        if (message == 0x02E0) // Let the native dialog rescale its font before measuring rows.
        {
            PostMessageW(hwnd, RefreshListHeight, 0, 0);
            return 0;
        }
        if (message == RefreshListHeight)
        {
            SetListHeight(hwnd);
            return 1;
        }
        if (message == 0x10 || (message == 0x111 && (ushort)wp == 2))
            EndDialog(hwnd, 0);
        else if (message == 0x111 && ((ushort)wp == 1 || ((ushort)wp == ListId && wp >> 16 == 2)))
        {
            nint index = SendDlgItemMessageW(hwnd, ListId, 0x188, 0, 0);
            if (index >= 0) EndDialog(hwnd, index + 1);
        }
        else return 0;
        return 1;
    }

    private static void SetListHeight(nint dialog)
    {
        var row = new Rect { Bottom = 9 };
        if (MapDialogRect(dialog, ref row))
            SendDlgItemMessageW(dialog, ListId, 0x1A0, 0, row.Bottom); // LB_SETITEMHEIGHT
    }

    private static void DrawListItem(nint dialog, in DrawItem item)
    {
        bool selected = (item.State & 1) != 0;
        FillRect(item.Dc, in item.Bounds, GetSysColorBrush(selected ? 13 : 5));
        if (item.Index != uint.MaxValue)
        {
            int length = (int)SendDlgItemMessageW(dialog, ListId, 0x18A, item.Index, 0); // LB_GETTEXTLEN
            if (length > 0)
            {
                var text = new char[length + 1];
                fixed (char* buffer = text)
                {
                    SendDlgItemMessageW(dialog, ListId, 0x189, item.Index, (nint)buffer); // LB_GETTEXT
                    var bounds = item.Bounds;
                    int padding = (int)((4 * GetDpiForWindow(item.Window) + 48) / 96);
                    bounds.Left += padding;
                    bounds.Right -= padding;
                    nint font = SendDlgItemMessageW(dialog, ListId, 0x31, 0, 0); // WM_GETFONT
                    nint previousFont = font != 0 ? SelectObject(item.Dc, font) : 0;
                    uint previousColor = SetTextColor(item.Dc, GetSysColor(selected ? 14 : 8));
                    int previousMode = SetBkMode(item.Dc, 1);
                    const uint flags = 0x04 | 0x20 | 0x800 | 0x8000; // DT_VCENTER, DT_SINGLELINE, DT_NOPREFIX, DT_END_ELLIPSIS
                    DrawTextW(item.Dc, buffer, length, ref bounds, flags);
                    SetBkMode(item.Dc, previousMode);
                    SetTextColor(item.Dc, previousColor);
                    if (previousFont != 0) SelectObject(item.Dc, previousFont);
                }
            }
        }
        if ((item.State & 0x110) == 0x10) DrawFocusRect(item.Dc, in item.Bounds);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct DrawItem
    {
        public uint Type, Id, Index, Action, State;
        public nint Window, Dc;
        public Rect Bounds;
        public nuint Data;
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint GetModuleHandleW(string? name);
    [DllImport("user32", ExactSpelling = true, SetLastError = true)]
    private static extern nint DialogBoxIndirectParamW(nint module, byte* data, nint owner,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> procedure, nint state);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SendDlgItemMessageW(nint hwnd, int id, uint message, nuint wp, nint lp);
    [DllImport("user32", ExactSpelling = true)] private static extern bool PostMessageW(nint hwnd, uint message, nuint wp, nint lp);
    [DllImport("user32")] private static extern bool MapDialogRect(nint dialog, ref Rect bounds);
    [DllImport("user32")] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32")] private static extern nint GetSysColorBrush(int index);
    [DllImport("user32")] private static extern uint GetSysColor(int index);
    [DllImport("user32")] private static extern int FillRect(nint dc, in Rect bounds, nint brush);
    [DllImport("user32")] private static extern bool DrawFocusRect(nint dc, in Rect bounds);
    [DllImport("user32", ExactSpelling = true)] private static extern int DrawTextW(nint dc, char* text, int length, ref Rect bounds, uint format);
    [DllImport("gdi32")] private static extern uint SetTextColor(nint dc, uint color);
    [DllImport("gdi32")] private static extern int SetBkMode(nint dc, int mode);
    [DllImport("gdi32")] private static extern nint SelectObject(nint dc, nint value);
    [DllImport("user32")] private static extern bool EndDialog(nint hwnd, nint result);
}
