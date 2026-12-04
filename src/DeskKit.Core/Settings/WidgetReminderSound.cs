using System.Text.Json.Nodes;

namespace DeskKit.Core.Settings;

public readonly record struct WidgetReminderSound(bool Enabled)
{
    public static WidgetReminderSound Read(string directory) => FromDocument(SettingsDocument.Read(directory));

    public static WidgetReminderSound FromDocument(JsonObject document)
    {
        var widgets = document["widgets"] as JsonObject;
        return new(widgets?["reminder_sound"] is not JsonValue value || !value.TryGetValue<bool>(out bool enabled) || enabled);
    }

    public void Save(string directory)
    {
        bool enabled = Enabled;
        SettingsDocument.Update(directory, document =>
        {
            if (document["widgets"] is null) document["widgets"] = new JsonObject();
            if (document["widgets"] is not JsonObject widgets)
                throw new InvalidDataException("轻办公设置必须为对象。");
            widgets["reminder_sound"] = enabled;
        });
    }
}
