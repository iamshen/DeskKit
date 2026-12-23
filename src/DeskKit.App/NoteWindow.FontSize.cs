using System.ComponentModel;
using System.Runtime.InteropServices;
using DeskKit.Core.Notes;

namespace DeskKit.App;

internal sealed unsafe partial class NoteWindow
{
    private const int FirstFontSize = 0x3200, LastFontSize = FirstFontSize + (NoteFontSizes.Maximum - NoteFontSizes.Minimum) * 16;

    private static nint AddFontSizeMenu(nint parent)
    {
        nint menu = CreatePopupMenu();
        if (menu == 0) throw new Win32Exception();
        try
        {
            for (int size = NoteFontSizes.Minimum; size <= NoteFontSizes.Maximum; size++)
                if (!AppendMenuW(menu, 0, (nuint)(FirstFontSize + (size - NoteFontSizes.Minimum) * 16), $"{size} DIP"))
                    throw new Win32Exception();
            if (!AppendMenuW(parent, 0x10, (nuint)menu, "正文字号"))
                throw new Win32Exception();
            return menu;
        }
        catch { DestroyMenu(menu); throw; }
    }

    private nint CreateNoteFont(int size)
    {
        nint handle = CreateFontW(-Dip(size), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 0, 0, "Segoe UI Variable Text");
        return handle != 0 ? handle : throw new Win32Exception();
    }

    private void SetFontSize(int size)
    {
        if (note.FontSize == size || !store.SetFontSize(note.Id, size)) return;
        note = note with { FontSize = size };
        ApplyBodyFont();
        if (ActiveBody == editor) SendMessageW(editor, 0xB7, 0, 0); // EM_SCROLLCARET after reflow.
    }

    private void ApplyBodyFont()
    {
        int size = Math.Clamp(note.FontSize, NoteFontSizes.Minimum, NoteFontSizes.Maximum);
        nint previous = bodyFont;
        bodyFont = size == NoteFontSizes.Default ? 0 : CreateNoteFont(size);
        SendMessageW(editor, 0x30, (nuint)(bodyFont != 0 ? bodyFont : font), 1);
        if (previous != 0) DeleteObject(previous);
        CheckFontSize(fontSizeMenu, size);
        if (previewBody != 0) InvalidateRect(previewBody, 0, true);
    }

    private static void CheckFontSize(nint menu, int size) =>
        CheckMenuRadioItem(menu, FirstFontSize, LastFontSize, (uint)(FirstFontSize + (size - NoteFontSizes.Minimum) * 16), 0);

    [DllImport("user32")] private static extern bool CheckMenuRadioItem(nint menu, uint first, uint last, uint selected, uint flags);
}
