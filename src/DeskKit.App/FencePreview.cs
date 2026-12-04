using DeskKit.Core.Desktop;
using DeskKit.Host.Rendering;
using DeskKit.Shell.Desktop;

namespace DeskKit.App;

internal static class FencePreview
{
    internal static int Run(string[] args)
    {
        string? frame = null;
        if (args.Length > 2 && args[^1].StartsWith("--frame=", StringComparison.Ordinal))
        {
            frame = args[^1]["--frame=".Length..];
            args = args[..^1];
        }
        if (args.Length < 2 || args.Length > 5 || !Directory.Exists(args[1]))
            return 2;

        FenceTheme theme = FenceTheme.System;
        if (args.Length >= 3 && (!Enum.TryParse(args[2], true, out theme) || !Enum.IsDefined(theme)))
            return 2;
        double? opacity = null;
        if (args.Length >= 4)
        {
            if (!double.TryParse(args[3], System.Globalization.CultureInfo.InvariantCulture, out double value) ||
                !double.IsFinite(value) || value is < 0 or > 1)
                return 2;
            opacity = value;
        }
        bool list = args.Length == 5 && args[4] == "list";
        if (args.Length == 5 && !list)
            return 2;

        string path = Path.GetFullPath(args[1]);
        string title = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        var source = new DirectorySource(DirectorySourceKind.Mapped, path);
        using var window = new DesktopFenceWindow(0, 120, 110, 392, 312, title, FenceSession.ReadItems([source]),
            new FenceAppearance(theme, Opacity: opacity), ShellFileIcon.Load, list);
        if (frame is not null)
        {
            using FileStream output = new(frame, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            window.SavePreview(output);
        }
        Console.WriteLine($"hwnd={window.Hwnd} hardware={window.HardwareTarget}");
        return window.RunPreview();
    }
}
