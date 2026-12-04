using DeskKit.Core.Settings;

namespace DeskKit.App;

internal sealed partial class SettingsCenter
{
    private const ushort ConflictDetectionSettingId = 150;
    private bool originalConflictDetection;

    private void SaveConflictDetection(nint hwnd)
    {
        bool enabled = IsDlgButtonChecked(hwnd, ConflictDetectionSettingId) == 1;
        if (originalConflictDetection == enabled)
            return;
        DesktopConflictSettings.SetEnabled(directory, enabled);
        originalConflictDetection = enabled;
    }
}
