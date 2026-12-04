using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal sealed unsafe partial class NoteWindow
{
    private const int FirstFontSize = 0x3200, LastFontSize = 0x3280;

    private void AddFontSizeMenu()
    {
        nint menu = CreatePopupMenu();
        if (menu == 0) throw new Win32Exception();
        try
        {
            for (int size = 12; size <= 20; size++)
                if (!AppendMenuW(menu, 0, (nuint)(FirstFontSize + (size - 12) * 16), $"{size} px"))
                    throw new Win32Exception();
            if (!AppendMenuW(GetSystemMenu(window, false), 0x10, (nuint)menu, "正文字号"))
                throw new Win32Exception();
            fontSizeMenu = menu;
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
    }

    private void ApplyBodyFont()
    {
        int size = Math.Clamp(note.FontSize, 12, 20);
        nint previous = bodyFont;
        bodyFont = size == 14 ? 0 : CreateNoteFont(size);
        SendMessageW(editor, 0x30, (nuint)(bodyFont != 0 ? bodyFont : font), 1);
        if (previous != 0) DeleteObject(previous);
        CheckMenuRadioItem(fontSizeMenu, FirstFontSize, LastFontSize, (uint)(FirstFontSize + (size - 12) * 16), 0);
        if (previewBody != 0) InvalidateRect(previewBody, 0, true);
    }

    [DllImport("user32")] private static extern bool CheckMenuRadioItem(nint menu, uint first, uint last, uint selected, uint flags);
}
