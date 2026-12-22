using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Widgets;

namespace DeskKit.App;

internal static unsafe class NoteRecycleBin
{
    private const ushort ListId = 101;

    internal static int Select(nint owner, IReadOnlyList<DesktopNote> notes, bool deleted = true)
    {
        using var template = new NativeDialogTemplate(deleted ? "便签回收站" : "全部便签", 225, 134, 4);
        const uint child = 0x50000000;
        template.Item(8, 8, 209, 12, 100, 0x82, deleted ? notes.Count == 0 ? "回收站为空" : "已删除的便签" : "本地便签", child);
        // LBS_OWNERDRAWFIXED | LBS_HASSTRINGS preserves full native accessible item names.
        template.Item(8, 23, 209, 78, ListId, 0x83, "", child | 0x210101 | NativeControls.ListRows, 0x200);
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
            NativeControls.AttachRows(GetDlgItem(hwnd, ListId));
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

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint GetModuleHandleW(string? name);
    [DllImport("user32", ExactSpelling = true, SetLastError = true)]
    private static extern nint DialogBoxIndirectParamW(nint module, byte* data, nint owner,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> procedure, nint state);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SendDlgItemMessageW(nint hwnd, int id, uint message, nuint wp, nint lp);
    [DllImport("user32")] private static extern nint GetDlgItem(nint hwnd, int id);
    [DllImport("user32")] private static extern bool EndDialog(nint hwnd, nint result);
}
