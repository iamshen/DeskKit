using System.Text.Json.Nodes;

namespace DeskKit.Core.Settings;

public readonly record struct TodoDisplay(bool AutoCollapseCompleted)
{
    public static TodoDisplay Read(string directory) => FromDocument(SettingsDocument.Read(directory));

    public static TodoDisplay FromDocument(JsonObject document)
    {
        var widgets = document["widgets"] as JsonObject;
        return new(widgets?["todo_auto_collapse"] is JsonValue value && value.TryGetValue<bool>(out bool enabled) && enabled);
    }

    public void Save(string directory)
    {
        bool enabled = AutoCollapseCompleted;
        SettingsDocument.Update(directory, document =>
        {
            if (document["widgets"] is null) document["widgets"] = new JsonObject();
            if (document["widgets"] is not JsonObject widgets)
                throw new InvalidDataException("轻办公设置必须为对象。");
            widgets["todo_auto_collapse"] = enabled;
        });
    }
}
