using DeskKit.Core.Layouts;

namespace DeskKit.App;

internal sealed partial class SettingsCenter
{
    private const ushort DesktopDoubleClickId = 147;
    private bool? originalDesktopDoubleClick;

    private void InitializeDesktopDoubleClick(nint hwnd)
    {
        if (originalDesktopDoubleClick.HasValue)
            return;
        try
        {
            bool enabled = LayoutStore.Load(directory).DoubleClickHideIcons;
            originalDesktopDoubleClick = enabled;
            CheckDlgButton(hwnd, DesktopDoubleClickId, enabled ? 1u : 0u);
        }
        catch (Exception error) when (IsSettingsError(error))
        {
            EnableWindow(GetDlgItem(hwnd, DesktopDoubleClickId), false);
        }
    }

    private void SaveDesktopDoubleClick(nint hwnd)
    {
        bool enabled = IsDlgButtonChecked(hwnd, DesktopDoubleClickId) == 1;
        if (originalDesktopDoubleClick is not bool original || original == enabled)
            return;

        var next = LayoutStore.Load(directory);
        next.SetDoubleClickHideIcons(enabled);
        try
        {
            applyDesktopDoubleClick?.Invoke(enabled);
            next.Save();
        }
        catch (Exception error) when (IsSettingsError(error))
        {
            applyDesktopDoubleClick?.Invoke(original);
            throw;
        }
        originalDesktopDoubleClick = enabled;
    }
}
