using System.Text.Json;
using System.Text.Json.Nodes;

namespace DeskKit.Core.Settings;

public static class SettingsDocument
{
    public static JsonObject Read(string dataDirectory)
    {
        string path = Path.Combine(dataDirectory, "settings.json");
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, bufferSize: 1);
            return JsonNode.Parse(stream) as JsonObject ?? throw new InvalidDataException("设置文件的根节点必须为对象。");
        }
        catch (FileNotFoundException) { return new(); }
        catch (DirectoryNotFoundException) { return new(); }
        catch (JsonException error) { throw new InvalidDataException("设置文件格式无效。", error); }
    }

    public static void Update(string dataDirectory, Action<JsonObject> edit)
    {
        Directory.CreateDirectory(dataDirectory);
        string path = Path.Combine(dataDirectory, "settings.json");
        using var writer = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        var document = Read(dataDirectory);
        edit(document);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var json = new Utf8JsonWriter(stream, new() { Indented = true }))
                document.WriteTo(json);
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
    }
}
