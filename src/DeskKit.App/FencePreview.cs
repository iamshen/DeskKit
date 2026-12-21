using DeskKit.Core.Desktop;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal static class FencePreview
{
    internal static int Run(string[] args)
    {
        string? frame = null;
        string? wallpaper = null;
        FenceMaterial material = FenceMaterial.Solid;
        FencePalette palette = FencePalette.Default;
        int positional = args.Length < 2 ? -1 : Array.FindIndex(args, 2, argument => argument.StartsWith("--", StringComparison.Ordinal));
        if (positional >= 0)
        {
            foreach (string option in args[positional..])
            {
                if (option.StartsWith("--frame=", StringComparison.Ordinal))
                    frame = option["--frame=".Length..];
                else if (option.StartsWith("--wallpaper=", StringComparison.Ordinal))
                    wallpaper = Path.GetFullPath(option["--wallpaper=".Length..]);
                else if (option.StartsWith("--palette=", StringComparison.Ordinal))
                {
                    if (!Enum.TryParse(option["--palette=".Length..], true, out palette) || !Enum.IsDefined(palette))
                        return 2;
                }
                else if (option == "--acrylic")
                    material = FenceMaterial.Acrylic;
                else
                    return 2;
            }
            args = args[..positional];
        }
        if (args.Length < 2 || args.Length > 5 || !Directory.Exists(args[1]))
            return 2;

        FenceTheme theme = FenceTheme.Desktop;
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
            new FenceAppearance(theme, palette, Opacity: opacity, CornerRadius: theme == FenceTheme.Desktop || palette >= FencePalette.DesktopGray ? 0 : 8, Material: material), FenceIconCommand.LoadAsync, list, previewWallpaper: wallpaper);
        if (frame is not null)
        {
            using FileStream output = new(frame, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            window.SavePreview(output);
        }
        Console.WriteLine($"hwnd={window.Hwnd} hardware={window.HardwareTarget}");
        return window.RunPreview();
    }
}
