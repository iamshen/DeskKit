using DeskKit.Core.Layouts;

namespace DeskKit.App;

internal sealed partial class SettingsCenter
{
    private const ushort DesktopDoubleClickId = 147;
    private const ushort DoubleClickWidgetsId = 155;
    private bool? originalDesktopDoubleClick;
    private bool originalDoubleClickWidgets;

    private void InitializeDesktopDoubleClick(nint hwnd)
    {
        if (originalDesktopDoubleClick.HasValue)
            return;
        try
        {
            var layout = LayoutStore.Load(directory);
            bool enabled = layout.DoubleClickHideIcons;
            originalDoubleClickWidgets = layout.DoubleClickHideWidgets;
            EnableWindow(GetDlgItem(hwnd, DoubleClickWidgetsId), enabled);
            CheckDlgButton(hwnd, DoubleClickWidgetsId, originalDoubleClickWidgets ? 1u : 0u);
            originalDesktopDoubleClick = enabled;
            CheckDlgButton(hwnd, DesktopDoubleClickId, enabled ? 1u : 0u);
        }
        catch (Exception error) when (IsSettingsError(error))
        {
            EnableWindow(GetDlgItem(hwnd, DesktopDoubleClickId), false);
            EnableWindow(GetDlgItem(hwnd, DoubleClickWidgetsId), false);
        }
    }

    private void SaveDesktopDoubleClick(nint hwnd)
    {
        bool enabled = IsDlgButtonChecked(hwnd, DesktopDoubleClickId) == 1;
        bool widgets = IsDlgButtonChecked(hwnd, DoubleClickWidgetsId) == 1;
        if (originalDesktopDoubleClick is not bool original || (original == enabled && originalDoubleClickWidgets == widgets))
            return;

        var next = LayoutStore.Load(directory);
        if (enabled != original) next.SetDoubleClickHideIcons(enabled);
        if (widgets != originalDoubleClickWidgets) next.SetDoubleClickHideWidgets(widgets);
        try
        {
            applyDesktopDoubleClick?.Invoke(enabled, widgets);
            next.Save();
        }
        catch (Exception error) when (IsSettingsError(error))
        {
            applyDesktopDoubleClick?.Invoke(original, originalDoubleClickWidgets);
            throw;
        }
        originalDesktopDoubleClick = enabled;
        originalDoubleClickWidgets = widgets;
    }
}
