using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using DeskKit.Core.Layouts;

namespace DeskKit.App;

internal sealed partial class SettingsCenter
{
    private const int SliderId = 246;

    [StructLayout(LayoutKind.Sequential)]
    private struct CommonClasses { public uint Size, Classes; }

    internal static unsafe void InitializeSliderClass()
    {
        CommonClasses controls = new() { Size = (uint)sizeof(CommonClasses), Classes = 4 }; // ICC_BAR_CLASSES
        if (!InitCommonControlsEx(ref controls)) throw new Win32Exception();
    }

    private unsafe void SyncOpacitySlider(nint hwnd)
    {
        if (originalOpacityText is null) return;
        nint field = GetDlgItem(hwnd, 241);
        int length = GetWindowTextLengthW(field);
        double percent;
        if (length == 0)
        {
            int mode = (int)SendMessageW(GetDlgItem(hwnd, ThemeModeId), 0x147, 0, 0);
            int palette = (int)SendMessageW(GetDlgItem(hwnd, PaletteId), 0x147, 0, 0);
            if ((uint)mode >= ThemeModes.Length || (uint)palette >= FenceMenu.Palettes.Length) return;
            percent = FenceSession.Appearance(new LayoutTheme(ThemeModes[mode], FenceMenu.Palettes[palette].Key)).BodyOpacity * 100;
        }
        else
        {
            if (length > 64) return;
            char* buffer = stackalloc char[length + 1];
            int read = GetWindowTextW(field, buffer, length + 1);
            if (!double.TryParse(new ReadOnlySpan<char>(buffer, read), NumberStyles.AllowDecimalPoint,
                CultureInfo.CurrentCulture, out percent) || !double.IsFinite(percent) || percent is < 0 or > 100) return;
        }
        SendMessageW(GetDlgItem(hwnd, SliderId), 0x405, 1, (int)Math.Round(percent)); // TBM_SETPOS
    }

    [DllImport("comctl32", SetLastError = true)] private static extern bool InitCommonControlsEx(ref CommonClasses controls);
}
