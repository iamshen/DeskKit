using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal sealed unsafe partial class NoteWindow
{
    private const uint BoldCommand = 0x3000, ItalicCommand = 0x3010, StrikeCommand = 0x3020;

    private const uint BulletCommand = 0x3030, NumberCommand = 0x3040, ChecklistCommand = 0x3050, ToggleCheckCommand = 0x3060;

    private void AddFormatMenu()
    {
        nint menu = CreatePopupMenu();
        if (menu == 0) throw new Win32Exception();
        try
        {
            if (!AppendMenuW(menu, 0, BoldCommand, "加粗") ||
                !AppendMenuW(menu, 0, ItalicCommand, "斜体") ||
                !AppendMenuW(menu, 0, StrikeCommand, "删除线") ||
                !AppendMenuW(menu, 0, BulletCommand, "无序列表") ||
                !AppendMenuW(menu, 0, NumberCommand, "编号列表") ||
                !AppendMenuW(menu, 0, ChecklistCommand, "勾选清单") ||
                !AppendMenuW(menu, 0, ToggleCheckCommand, "切换勾选状态"))
                throw new Win32Exception();
            AppendForegroundMenu(menu);
            if (!AppendMenuW(GetSystemMenu(window, false), 0x10, (nuint)menu, "正文格式"))
                throw new Win32Exception();
        }
        catch { DestroyMenu(menu); throw; }
    }

    private void ApplyFormat(uint command)
    {
        SetBodyPreview(false);
        if (enlarged)
            Command(ImageId);
        int start = 0, end = 0;
        SendMessageW(editor, 0xb0, (nuint)(&start), (nint)(&end)); // EM_GETSEL
        var buffer = new char[GetWindowTextLengthW(editor) + 1];
        fixed (char* body = buffer)
        {
            int length = GetWindowTextW(editor, body, buffer.Length);
            if (start < 0 || end < start || end > length) return;
            if (command >= BulletCommand)
            {
                ApplyList(command, new string(body, 0, length), start, end);
                return;
            }
            string marker = command switch { BoldCommand => "**", ItalicCommand => "_", StrikeCommand => "~~",
                _ => throw new ArgumentOutOfRangeException(nameof(command)) };
            ReplaceSelection(marker + new string(body + start, 0, end - start) + marker, start + marker.Length, end + marker.Length);
        }
    }

    private void ReplaceSelection(string replacement, int start, int end)
    {
        fixed (char* insertion = replacement)
            SendMessageW(editor, 0xc2, 1, (nint)insertion); // EM_REPLACESEL, retain undo
        SetFocus(editor);
        SendMessageW(editor, 0xb1, (nuint)start, end);
    }

    private void ApplyList(uint command, string text, int start, int end)
    {
        int first = start;
        while (first > 0 && text[first - 1] != '\n') first--;
        int last = end;
        if (end > start && text[end - 1] == '\n')
        {
            last--;
            if (last > first && text[last - 1] == '\r') last--;
        }
        else
            while (last < text.Length && text[last] is not ('\r' or '\n')) last++;

        string original = text[first..last];
        var lines = original.Split('\n');
        int caret = start;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            int indent = line.Length - line.TrimStart(' ', '\t').Length;
            string content = line[indent..];
            bool checkedItem = content.StartsWith("- [x] ", StringComparison.OrdinalIgnoreCase);
            bool task = checkedItem || content.StartsWith("- [ ] ", StringComparison.Ordinal);
            if (command == ToggleCheckCommand && !task) continue;
            int skip = task ? 6 : ListPrefixLength(content);
            string prefix = command switch
            {
                BulletCommand => "- ",
                NumberCommand => $"{i + 1}. ",
                ChecklistCommand when checkedItem => "- [x] ",
                ToggleCheckCommand when !checkedItem => "- [x] ",
                _ => "- [ ] "
            };
            lines[i] = line[..indent] + prefix + content[skip..];
            if (i == 0 && start == end)
                caret = first + indent + prefix.Length + Math.Max(0, start - first - indent - skip);
        }
        string replacement = string.Join('\n', lines);
        if (original == replacement) return;
        SendMessageW(editor, 0xb1, (nuint)first, last);
        ReplaceSelection(replacement, start == end ? caret : first, start == end ? caret : first + replacement.Length);
    }

    private static int ListPrefixLength(ReadOnlySpan<char> text)
    {
        if (text.StartsWith("- ", StringComparison.Ordinal) || text.StartsWith("* ", StringComparison.Ordinal) ||
            text.StartsWith("+ ", StringComparison.Ordinal)) return 2;
        int digits = 0;
        while (digits < text.Length && char.IsAsciiDigit(text[digits])) digits++;
        return digits > 0 && text[digits..].StartsWith(". ", StringComparison.Ordinal) ? digits + 2 : 0;
    }

    [DllImport("user32", SetLastError = true)] private static extern nint CreatePopupMenu();
    [DllImport("user32")] private static extern bool DestroyMenu(nint menu);
}
