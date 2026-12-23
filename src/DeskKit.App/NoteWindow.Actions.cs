using System.ComponentModel;
using DeskKit.Core.Notes;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal sealed unsafe partial class NoteWindow
{
    private const uint FirstPaletteCommand = 0x1180, LastPaletteCommand = 0x11D0;
    private static readonly string[] MenuPalettes = [NoteColorPresets.Monochrome, NoteColorPresets.CherryPink,
        NoteColorPresets.WarmYellow, NoteColorPresets.MintGreen, NoteColorPresets.SkyBlue, NoteColorPresets.Lavender];

    private void SetPalette(string preset)
    {
        if (preset == note.ColorPreset || !store.SetColorPreset(note.Id, preset)) return;
        note = note with { ColorPreset = preset };
        ApplyPalette();
    }

    private nint DesktopHit(nint parameter)
    {
        if (!GetWindowRect(window, out Rect bounds)) return 1;
        int x = unchecked((short)parameter) - bounds.Left, y = unchecked((short)(parameter >> 16)) - bounds.Top;
        int edge = Dip(5);
        if (y >= bounds.Bottom - bounds.Top - edge)
            return x < edge ? 16 : x >= bounds.Right - bounds.Left - edge ? 17 : 15;
        if (y < Dip(32)) return 2; // HTCAPTION, preserving drag and native context menu
        if (x < edge) return 10;
        if (x >= bounds.Right - bounds.Left - edge) return 11;
        return 1;
    }

    private void DrawHeaderAction(int id, in DrawItem item)
    {
        drawingIdle.Mark(window);
        int action = id == HeaderNewNoteId ? 0 : id == HeaderPinId ? 1 : 2;
        (header ??= new()).DrawAction(item.Dc, item.Bounds.Right, item.Bounds.Bottom, GetDpiForWindow(window), colors,
            action, (item.State & 1) != 0 || id == HeaderPinId && note.Topmost, (item.State & 0x10) != 0);
    }

    private void ShowNoteActions()
    {
        if (!GetWindowRect(noteActions, out Rect bounds)) throw new Win32Exception();
        nint menu = CreatePopupMenu();
        if (menu == 0) throw new Win32Exception();
        uint command;
        try
        {
            if (!AppendMenuW(menu, 0, NewNoteCommand, "新建便签") || !AppendMenuW(menu, 0, AllNotesCommand, "全部便签…") ||
                !AppendMenuW(menu, note.Topmost ? 8u : 0u, LayerCommand, "便签置顶") ||
                !AppendMenuW(menu, 0x800, 0, "")) throw new Win32Exception();
            for (int i = 0; i < MenuPalettes.Length - 1; i++)
                AddPaletteItem(menu, i);
            nint more = CreatePopupMenu();
            if (more == 0) throw new Win32Exception();
            try
            {
                AddPaletteItem(more, MenuPalettes.Length - 1);
                if (!AppendMenuW(menu, 0x10, (nuint)more, "更多配色")) throw new Win32Exception();
            }
            catch { DestroyMenu(more); throw; }
            if (!AppendMenuW(menu, 0x800, 0, "") || !AppendMenuW(menu, 0, 0xF060, "关闭此便签\tAlt+F4"))
                throw new Win32Exception();
            using var surface = new NativeControls.MenuSurface(window, menu, bounds.Left, bounds.Bottom, MenuSwatch);
            command = TrackPopupMenuEx(menu, 0x0102, bounds.Left, bounds.Bottom, window, 0);
        }
        finally
        {
            DestroyMenu(menu);
        }
        if (command != 0) SendMessageW(window, 0x112, command, 0);
    }

    private void AddPaletteItem(nint menu, int index)
    {
        string preset = MenuPalettes[index];
        uint command = FirstPaletteCommand + (uint)(index * 16);
        if (!AppendMenuW(menu, preset == note.ColorPreset ? 8u : 0u, command, NoteColorPresets.Name(preset, darkPalette)))
            throw new Win32Exception();
    }

    private uint? MenuSwatch(uint command)
    {
        if (command is >= FirstPaletteCommand and <= LastPaletteCommand)
            return NoteColors.Resolve(MenuPalettes[(int)(command - FirstPaletteCommand) / 16], darkPalette).Body;
        if (command is >= FirstForegroundCommand and <= LastForegroundCommand)
            return NoteColors.Resolve(NoteColorPresets.All[(int)(command - FirstForegroundCommand) / 16], false).Text;
        return null;
    }
}
