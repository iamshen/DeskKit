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
        string opening = string.Empty;
        if (command != ForegroundDefaultCommand)
        {
            string preset = NoteColorPresets.All[(int)((command - FirstForegroundCommand) / 16)];
            opening = NoteMarkdown.OpenForeground(NoteColors.Resolve(preset, false).Text);
        }
        EditInlineMarkup(opening, NoteMarkdown.ForegroundClose, NoteMarkdown.ForegroundOpeningLength,
            static tag => NoteMarkdown.TryReadForeground(tag, out _));
    }
}
