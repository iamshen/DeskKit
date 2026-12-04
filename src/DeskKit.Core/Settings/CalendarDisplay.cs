using System.Text.Json.Nodes;

namespace DeskKit.Core.Settings;

public readonly record struct CalendarDisplay(bool Lunar, bool Holidays)
{
    public static CalendarDisplay Read(string directory) => FromDocument(SettingsDocument.Read(directory));

    public static CalendarDisplay FromDocument(JsonObject document)
    {
        var section = document["calendar"];
        return new(ReadFlag("show_lunar"), ReadFlag("show_holidays"));

        bool ReadFlag(string name) =>
            section?[name] is not JsonValue value || !value.TryGetValue<bool>(out bool flag) || flag;
    }

    public void Save(string directory)
    {
        var display = this;
        SettingsDocument.Update(directory, document =>
        {
            if (document["calendar"] is null) document["calendar"] = new JsonObject();
            if (document["calendar"] is not JsonObject section)
                throw new InvalidDataException("月历设置必须为对象。");
            section["show_lunar"] = display.Lunar;
            section["show_holidays"] = display.Holidays;
        });
    }
}
