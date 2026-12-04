using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal sealed unsafe partial class NoteWindow
{
    private const uint BoldCommand = 0x3000, ItalicCommand = 0x3010, StrikeCommand = 0x3020;

    private void AddFormatMenu()
    {
        nint menu = CreatePopupMenu();
        if (menu == 0) throw new Win32Exception();
        if (AppendMenuW(menu, 0, BoldCommand, "加粗") &&
            AppendMenuW(menu, 0, ItalicCommand, "斜体") &&
            AppendMenuW(menu, 0, StrikeCommand, "删除线") &&
            AppendMenuW(GetSystemMenu(window, false), 0x10, (nuint)menu, "正文格式"))
            return;
        var failure = new Win32Exception();
        DestroyMenu(menu);
        throw failure;
    }

    private void ApplyFormat(uint command)
    {
        string marker = command switch { BoldCommand => "**", ItalicCommand => "_", StrikeCommand => "~~",
            _ => throw new ArgumentOutOfRangeException(nameof(command)) };
        if (enlarged)
            Command(ImageId);
        int start = 0, end = 0;
        SendMessageW(editor, 0xb0, (nuint)(&start), (nint)(&end)); // EM_GETSEL
        var buffer = new char[GetWindowTextLengthW(editor) + 1];
        fixed (char* body = buffer)
        {
            int length = GetWindowTextW(editor, body, buffer.Length);
            if (start < 0 || end < start || end > length) return;
            string replacement = marker + new string(body + start, 0, end - start) + marker;
            fixed (char* insertion = replacement)
                SendMessageW(editor, 0xc2, 1, (nint)insertion); // EM_REPLACESEL, retain undo
        }
        SetFocus(editor);
        SendMessageW(editor, 0xb1, (nuint)(start + marker.Length), end + marker.Length);
    }

    [DllImport("user32", SetLastError = true)] private static extern nint CreatePopupMenu();
    [DllImport("user32")] private static extern bool DestroyMenu(nint menu);
}
