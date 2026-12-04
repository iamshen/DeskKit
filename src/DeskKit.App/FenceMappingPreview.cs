using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal static class FenceMappingPreview
{
    public static int Run(string directory)
    {
        if (!Directory.Exists(directory))
            return 2;

        using var session = new FenceSession(0, directory, []);
        using var tray = new TrayIcon(0, restart: null, session.NewFence, session.MapFolder) { ToggleFences = session.ToggleVisibility };
        return DesktopFenceWindow.RunPreviewLoop();
    }
}
