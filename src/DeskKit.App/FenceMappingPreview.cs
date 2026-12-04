using DeskKit.Core.Desktop;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal static class FenceMappingPreview
{
    public static int Run(string directory, string? desktopDirectory, bool traceFrames)
    {
        if (!Directory.Exists(directory) || (desktopDirectory is not null && !Directory.Exists(desktopDirectory)))
            return 2;

        using var session = new FenceSession(0, directory, desktopDirectory is null ? [] : [new(DirectorySourceKind.UserDesktop, Path.GetFullPath(desktopDirectory))], traceFrames);
        using var tray = new TrayIcon(0, restart: null, session.NewFence, session.MapFolder) { ToggleFences = session.ToggleVisibility, Organize = session.Organize };
        return DesktopFenceWindow.RunPreviewLoop();
    }
}
