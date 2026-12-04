using DeskKit.Core.Desktop;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal static class FenceMappingPreview
{
    public static int Run(string directory, string? desktopDirectory, bool traceFrames, string? previewWallpaper = null)
    {
        if (!Directory.Exists(directory) || (desktopDirectory is not null && !Directory.Exists(desktopDirectory)))
            return 2;

        using var session = new FenceSession(0, directory, desktopDirectory is null ? [] : [new(DirectorySourceKind.UserDesktop, Path.GetFullPath(desktopDirectory))], traceFrames, previewWallpaper);
        using var tray = new TrayIcon(0, restart: null, session.NewFence, session.MapFolder) { ToggleFences = session.ToggleVisibility, Organize = session.Organize, UndoOrganization = session.UndoOrganization, CanUndoOrganization = session.CanUndoOrganization };
        tray.ConfigureActionHotkeys(directory);
        tray.OpenSettings = owner => SettingsCenter.Show(owner, directory, _ => { }, tray, applyRules: session.ApplyRules,
            applyAppearance: session.ApplyAppearance, layoutRestored: session.ReloadLayout);
        return DesktopFenceWindow.RunPreviewLoop();
    }
}
