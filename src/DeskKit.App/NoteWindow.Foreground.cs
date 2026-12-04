using System.ComponentModel;
using DeskKit.Core.Notes;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal sealed unsafe partial class NoteWindow
{
    private const uint ForegroundDefaultCommand = 0x3400, FirstForegroundCommand = 0x3410, LastForegroundCommand = 0x3460;

    private static void AppendForegroundMenu(nint formatMenu)
    {
        nint menu = CreatePopupMenu();
        if (menu == 0) throw new Win32Exception();
        try
        {
            if (!AppendMenuW(menu, 0, ForegroundDefaultCommand, "默认文字色"))
                throw new Win32Exception();
            int index = 0;
            foreach (string preset in NoteColorPresets.All)
            {
                string name = preset == NoteColorPresets.Monochrome ? "黑白" : NoteColorPresets.Name(preset, false);
                if (!AppendMenuW(menu, 0, FirstForegroundCommand + (uint)(index++ * 16), name))
                    throw new Win32Exception();
            }
            if (!AppendMenuW(formatMenu, 0x10, (nuint)menu, "文字颜色"))
                throw new Win32Exception();
        }
        catch { DestroyMenu(menu); throw; }
    }

    private void ApplyForeground(uint command)
    {
        SetBodyPreview(false);
        if (enlarged) Command(ImageId);
        int start = 0, end = 0;
        SendMessageW(editor, 0xb0, (nuint)(&start), (nint)(&end)); // EM_GETSEL
        string source = ReadBody();
        if (start < 0 || end < start || end > source.Length) return;

        int editStart = start, editEnd = end;
        int head = NoteMarkdown.ForegroundOpeningLength, tail = NoteMarkdown.ForegroundClose.Length;
        if (start >= head && source.Length - end >= tail &&
            NoteMarkdown.TryReadForeground(source.AsSpan(start - head, head), out _) && IsForegroundEnd(source, end))
        {
            editStart -= head;
            editEnd += tail;
        }
        else if (end - start >= head + tail &&
            NoteMarkdown.TryReadForeground(source.AsSpan(start, head), out _) && IsForegroundEnd(source, end - tail))
        {
            start += head;
            end -= tail;
        }
        else
        {
            if (command == ForegroundDefaultCommand) return;
            if (start == 0 || source[start - 1] == '\n')
            {
                ReadOnlySpan<char> selected = source.AsSpan(start, end - start);
                int indent = selected.Length - selected.TrimStart(" \t").Length;
                selected = selected[indent..];
                int prefix = ListPrefixLength(selected);
                if (selected.StartsWith("- [ ] ") || selected.StartsWith("- [x] ", StringComparison.OrdinalIgnoreCase))
                    prefix = 6;
                if (prefix > 0)
                    start = editStart += indent + prefix;
            }
        }

        string opening = string.Empty, closing = string.Empty;
        if (command != ForegroundDefaultCommand)
        {
            string preset = NoteColorPresets.All[(int)((command - FirstForegroundCommand) / 16)];
            opening = NoteMarkdown.OpenForeground(NoteColors.Resolve(preset, false).Text);
            closing = NoteMarkdown.ForegroundClose;
        }
        SendMessageW(editor, 0xb1, (nuint)editStart, editEnd);
        ReplaceSelection(opening + source[start..end] + closing, editStart + opening.Length, editStart + opening.Length + end - start);
    }

    private static bool IsForegroundEnd(string source, int start) =>
        source.AsSpan(start).StartsWith(NoteMarkdown.ForegroundClose, StringComparison.OrdinalIgnoreCase);
}
