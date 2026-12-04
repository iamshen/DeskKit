using System.Text.Json.Nodes;

namespace DeskKit.Core.Settings;

public static class DesktopConflictSettings
{
    public static bool IsEnabled(string directory)
    {
        try
        {
            var desktop = SettingsDocument.Read(directory)["desktop"] as JsonObject;
            return desktop?["detect_conflicts"] is not JsonValue value || !value.TryGetValue<bool>(out bool enabled) || enabled;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or System.Security.SecurityException)
        {
            return true;
        }
    }

    public static void SetEnabled(string directory, bool enabled) => SettingsDocument.Update(directory, document =>
    {
        if (document["desktop"] is null)
            document["desktop"] = new JsonObject();
        if (document["desktop"] is not JsonObject desktop)
            throw new InvalidDataException("桌面设置必须为对象。");
        desktop["detect_conflicts"] = enabled;
    });
}
