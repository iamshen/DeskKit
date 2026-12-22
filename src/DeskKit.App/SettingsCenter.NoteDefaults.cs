using DeskKit.Core.Notes;
using DeskKit.Core.Settings;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal sealed partial class SettingsCenter
{
    private const int NoteDefaultColorLabelId = 207, NoteDefaultColorId = 208;
    private const int NoteDefaultSizeLabelId = 209, NoteDefaultSizeId = 210;
    private NoteDefaults noteDefaults;

    private void InitializeNoteDefaults(nint hwnd)
    {
        nint colors = GetDlgItem(hwnd, NoteDefaultColorId), sizes = GetDlgItem(hwnd, NoteDefaultSizeId);
        bool dark = NoteColors.UsesDarkTheme;
        foreach (string preset in NoteColorPresets.All)
            SendListText(colors, 0x143, 0, NoteColorPresets.Name(preset, dark)); // CB_ADDSTRING
        for (int size = NoteFontSizes.Minimum; size <= NoteFontSizes.Maximum; size++)
            SendListText(sizes, 0x143, 0, $"{size} DIP");
        int presetIndex = NoteColorPresets.All.IndexOf(noteDefaults.ColorPreset);
        SendMessageW(colors, 0x14e, (nuint)presetIndex, 0); // CB_SETCURSEL
        SendMessageW(sizes, 0x14e, (nuint)(noteDefaults.FontSize - NoteFontSizes.Minimum), 0);
    }

    private void SaveNoteDefaults(nint hwnd)
    {
        int index = (int)SendMessageW(GetDlgItem(hwnd, NoteDefaultColorId), 0x147, 0, 0); // CB_GETCURSEL
        int size = (int)SendMessageW(GetDlgItem(hwnd, NoteDefaultSizeId), 0x147, 0, 0) + NoteFontSizes.Minimum;
        if ((uint)index >= NoteColorPresets.All.Length || !NoteFontSizes.IsSupported(size))
            return;
        var next = new NoteDefaults(NoteColorPresets.All[index], size);
        if (next == noteDefaults)
            return;
        next.Save(directory);
        noteDefaults = next;
    }
}
