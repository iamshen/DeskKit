using DeskKit.Core.Settings;

namespace DeskKit.App;

internal sealed partial class SettingsCenter
{
    private const ushort ConflictDetectionSettingId = 150;
    private bool? originalConflictDetection;

    private void InitializeConflictDetection(nint hwnd)
    {
        if (originalConflictDetection.HasValue)
            return;
        bool enabled = DesktopConflictSettings.IsEnabled(directory);
        originalConflictDetection = enabled;
        CheckDlgButton(hwnd, ConflictDetectionSettingId, enabled ? 1u : 0u);
    }

    private void SaveConflictDetection(nint hwnd)
    {
        bool enabled = IsDlgButtonChecked(hwnd, ConflictDetectionSettingId) == 1;
        if (originalConflictDetection is not bool original || original == enabled)
            return;
        DesktopConflictSettings.SetEnabled(directory, enabled);
        originalConflictDetection = enabled;
    }
}
