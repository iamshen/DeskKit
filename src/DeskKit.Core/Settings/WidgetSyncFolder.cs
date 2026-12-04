using System.Text.Json.Nodes;

namespace DeskKit.Core.Settings;

public static class WidgetSyncFolder
{
    public static string? Read(string directory) => FromDocument(SettingsDocument.Read(directory));

    public static string? FromDocument(JsonObject document)
    {
        return document["widgets"] is JsonObject widgets && widgets["sync_directory"] is JsonValue value &&
            value.TryGetValue<string>(out string? path) ? path : null;
    }

    public static void Save(string directory, string? path) => SettingsDocument.Update(directory, document =>
    {
        if (document["widgets"] is not JsonObject widgets)
        {
            widgets = new JsonObject();
            document["widgets"] = widgets;
        }
        if (path is null)
            widgets.Remove("sync_directory");
        else
            widgets["sync_directory"] = path;
    });
}
