namespace DeskKit.App;

internal sealed partial class SettingsCenter
{
    private const ushort DesktopMenuSettingId = 148;
    private bool? originalDesktopMenu;

    private void InitializeDesktopMenu(nint hwnd)
    {
        if (tray?.HasDesktopMenu != true || originalDesktopMenu.HasValue)
            return;
        try
        {
            bool enabled = tray.DesktopMenuEnabled();
            originalDesktopMenu = enabled;
            CheckDlgButton(hwnd, DesktopMenuSettingId, enabled ? 1u : 0u);
        }
        catch (Exception error) when (IsSettingsError(error))
        {
            EnableWindow(GetDlgItem(hwnd, DesktopMenuSettingId), false);
        }
    }

    private void SaveDesktopMenu(nint hwnd)
    {
        if (tray is null || originalDesktopMenu is not bool original)
            return;
        bool enabled = IsDlgButtonChecked(hwnd, DesktopMenuSettingId) == 1;
        if (enabled == original)
            return;

        tray.SetDesktopMenuEnabled(enabled);
        originalDesktopMenu = enabled;
    }
}
