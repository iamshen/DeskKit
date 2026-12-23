using System.ComponentModel;
using System.Runtime.InteropServices;
using DeskKit.Core.Notes;

namespace DeskKit.App;

internal sealed unsafe partial class NoteWindow
{
    private const uint BoldCommand = 0x3000, ItalicCommand = 0x3010, StrikeCommand = 0x3020;

    private const uint BulletCommand = 0x3030, NumberCommand = 0x3040, ChecklistCommand = 0x3050, ToggleCheckCommand = 0x3060;
    private const uint HighlightCommand = 0x3470;
    private delegate bool MatchesInlineOpening(ReadOnlySpan<char> opening);

    private static void AddFormatMenu(nint parent)
    {
        nint menu = CreatePopupMenu();
        if (menu == 0) throw new Win32Exception();
        try
        {
            if (!AppendMenuW(menu, 0, BoldCommand, "加粗") ||
                !AppendMenuW(menu, 0, ItalicCommand, "斜体") ||
                !AppendMenuW(menu, 0, StrikeCommand, "删除线") ||
                !AppendMenuW(menu, 0x800, 0, "") ||
                !AppendMenuW(menu, 0, BulletCommand, "无序列表") ||
                !AppendMenuW(menu, 0, NumberCommand, "编号列表") ||
                !AppendMenuW(menu, 0, ChecklistCommand, "勾选清单") ||
                !AppendMenuW(menu, 0, ToggleCheckCommand, "切换勾选状态") ||
                !AppendMenuW(menu, 0x800, 0, ""))
                throw new Win32Exception();
            AppendForegroundMenu(menu);
            if (!AppendMenuW(menu, 0, HighlightCommand, "切换高亮") ||
                !AppendMenuW(parent, 0x10, (nuint)menu, "正文格式"))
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

    private void ToggleHighlight() =>
        EditInlineMarkup(NoteMarkdown.HighlightOpen, NoteMarkdown.HighlightClose, NoteMarkdown.HighlightOpen.Length,
            static tag => tag.Equals(NoteMarkdown.HighlightOpen, StringComparison.OrdinalIgnoreCase), toggle: true);

    private void EditInlineMarkup(string opening, string closing, int openingLength, MatchesInlineOpening matches, bool toggle = false)
    {
        SetBodyPreview(false);
        if (enlarged) Command(ImageId);
        int start = 0, end = 0;
        SendMessageW(editor, 0xb0, (nuint)(&start), (nint)(&end)); // EM_GETSEL
        string source = ReadBody();
        if (start < 0 || end < start || end > source.Length) return;
        int contentStart = InlineContentStart(source, start, end);
        if (NoteMarkdown.EditCrossingInlineStyle(source, contentStart, end, opening, highlight: toggle) is { } crossing)
        {
            SendMessageW(editor, 0xb1, (nuint)crossing.Start, crossing.End);
            ReplaceSelection(crossing.Replacement, crossing.SelectionStart, crossing.SelectionEnd);
            return;
        }

        int editStart = start, editEnd = end;
        int tail = closing.Length;
        bool tagged = true;
        if (start >= openingLength && source.Length - end >= tail &&
            matches(source.AsSpan(start - openingLength, openingLength)) && IsInlineEnd(source, end, closing))
        {
            editStart -= openingLength;
            editEnd += tail;
        }
        else if (end - start >= openingLength + tail &&
            matches(source.AsSpan(start, openingLength)) && IsInlineEnd(source, end - tail, closing))
        {
            start += openingLength;
            end -= tail;
        }
        else
        {
            tagged = false;
            if (opening.Length == 0) return;
            start = editStart = contentStart;
        }

        if (opening.Length == 0 || (tagged && toggle))
            opening = closing = string.Empty;
        SendMessageW(editor, 0xb1, (nuint)editStart, editEnd);
        int newStart = editStart + opening.Length;
        ReplaceSelection(opening + source[start..end] + closing, newStart, newStart + end - start);
    }

    private static int InlineContentStart(string source, int start, int end)
    {
        if (start != 0 && source[start - 1] != '\n')
            return start;

        ReadOnlySpan<char> selected = source.AsSpan(start, end - start);
        int indent = selected.Length - selected.TrimStart(" \t").Length;
        selected = selected[indent..];
        int prefix = ListPrefixLength(selected);
        if (selected.StartsWith("- [ ] ") || selected.StartsWith("- [x] ", StringComparison.OrdinalIgnoreCase))
            prefix = 6;
        return prefix > 0 ? start + indent + prefix : start;
    }

    private static bool IsInlineEnd(string source, int start, string closing) =>
        source.AsSpan(start).StartsWith(closing, StringComparison.OrdinalIgnoreCase);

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
