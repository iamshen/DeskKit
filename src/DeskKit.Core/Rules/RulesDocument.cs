using System.Text.Json;
using System.Text.Json.Nodes;

namespace DeskKit.Core.Rules;

public static class RulesDocument
{
    public static JsonObject Read(string directory)
    {
        try
        {
            using var file = new FileStream(Path.Combine(directory, "rules.json"), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            return JsonNode.Parse(file) as JsonObject ?? throw new InvalidDataException("规则文件的根节点必须为对象。");
        }
        catch (FileNotFoundException) { return Empty(); }
        catch (DirectoryNotFoundException) { return Empty(); }
    }

    private static JsonObject Empty() => new() { ["version"] = 2, ["rules"] = new JsonArray() };

    public static DesktopClassifier Validate(JsonObject document)
    {
        using var contents = new MemoryStream();
        using (var json = new Utf8JsonWriter(contents))
            document.WriteTo(json);
        contents.Position = 0;
        return DesktopClassifier.Load(contents);
    }

    internal static FileStream OpenWriter(string path) =>
        new(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);

    public static DesktopClassifier Update(string directory, Action<JsonObject> edit)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "rules.json");
        using var writer = OpenWriter(path);
        var document = Read(directory);
        Validate(document);
        edit(document);
        DesktopClassifier classifier = Validate(document);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var json = new Utf8JsonWriter(stream, new() { Indented = true }))
                document.WriteTo(json);
            File.Move(temp, path, overwrite: true);
            return classifier;
        }
        finally { File.Delete(temp); }
    }
}
