using System.Globalization;
using DeskKit.Core.Layouts;
using DeskKit.Core.Storage;

namespace DeskKit.Cli;

internal static class LayoutCommands
{
    public const string Usage = """
        deskkit-cli --check-layout
        deskkit-cli --set-fence-bounds <设备 ID> <分辨率宽> <分辨率高> <格子 ID> <X> <Y> <宽> <高>
        """;

    public static int Run(string[] args)
    {
        try
        {
            if (args is ["--check-layout"])
            {
                var layout = Load();
                Console.WriteLine($"snapshots={layout.SnapshotCount}");
                return 0;
            }

            if (args is not ["--set-fence-bounds", var device, var width, var height, var fence,
                var x, var y, var rectWidth, var rectHeight] ||
                !int.TryParse(width, NumberStyles.None, CultureInfo.InvariantCulture, out int pixelWidth) || pixelWidth <= 0 ||
                !int.TryParse(height, NumberStyles.None, CultureInfo.InvariantCulture, out int pixelHeight) || pixelHeight <= 0 ||
                !TryCoordinate(x, out double left) || !TryCoordinate(y, out double top) ||
                !TryCoordinate(rectWidth, out double logicalWidth) || logicalWidth <= 0 ||
                !TryCoordinate(rectHeight, out double logicalHeight) || logicalHeight <= 0)
            {
                Console.Error.WriteLine(Usage);
                return 1;
            }

            var editable = Load();
            if (!editable.SetFenceBounds(device, pixelWidth, pixelHeight, fence, new(left, top, logicalWidth, logicalHeight)))
            {
                Console.Error.WriteLine("指定的显示器分辨率快照或格子不存在。");
                return 2;
            }

            editable.Save();
            Console.WriteLine($"saved={fence}");
            return 0;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine(exception.Message);
            return 2;
        }
    }

    private static LayoutStore Load() => LayoutStore.Load(PathResolver.Initialize().DataDirectory);

    private static bool TryCoordinate(string text, out double number) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number);
}
