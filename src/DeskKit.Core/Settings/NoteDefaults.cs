using System.Text.Json.Nodes;
using DeskKit.Core.Notes;

namespace DeskKit.Core.Settings;

public readonly record struct NoteDefaults(string ColorPreset, int FontSize)
{
    public static NoteDefaults Default => new(NoteColorPresets.WarmYellow, NoteFontSizes.Default);

    public static NoteDefaults Read(string directory) => FromDocument(SettingsDocument.Read(directory));

    public static NoteDefaults FromDocument(JsonObject document)
    {
        var widgets = document["widgets"] as JsonObject;
        string color = widgets?["note_color_preset"] is JsonValue colorValue &&
            colorValue.TryGetValue<string>(out var preset) && preset is not null && NoteColorPresets.Contains(preset)
                ? preset : Default.ColorPreset;
        int size = widgets?["note_font_size"] is JsonValue sizeValue &&
            sizeValue.TryGetValue<int>(out int fontSize) && NoteFontSizes.IsSupported(fontSize)
                ? fontSize : Default.FontSize;
        return new(color, size);
    }

    public void Save(string directory)
    {
        string color = ColorPreset;
        int size = FontSize;
        if (!NoteColorPresets.Contains(color) || !NoteFontSizes.IsSupported(size))
            throw new InvalidDataException("默认便签配色或字号无效。");
        SettingsDocument.Update(directory, document =>
        {
            if (document["widgets"] is null) document["widgets"] = new JsonObject();
            if (document["widgets"] is not JsonObject widgets)
                throw new InvalidDataException("轻办公设置必须为对象。");
            widgets["note_color_preset"] = color;
            widgets["note_font_size"] = size;
        });
    }
}
