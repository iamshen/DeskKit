using System.Text.Json;
using DeskKit.Core.Rules;

internal static class ClassificationCommand
{
    public static int Preview(string folder, string? rulesFile)
    {
        try
        {
            using var stream = rulesFile is null ? null : File.OpenRead(rulesFile);
            var classifier = stream is null ? DesktopClassifier.Default : DesktopClassifier.Load(stream);
            using var writer = new Utf8JsonWriter(Console.OpenStandardOutput());
            writer.WriteStartArray();
            foreach (var item in new DirectoryInfo(folder).EnumerateFileSystemInfos()
                         .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
            {
                var decision = classifier.Classify(item.Name, (item.Attributes & FileAttributes.Directory) != 0);
                writer.WriteStartObject();
                writer.WriteString("name", item.Name);
                writer.WriteString("targetFenceId", decision.TargetFenceId);
                writer.WriteString("ruleId", decision.RuleId);
                writer.WriteBoolean("excluded", decision.Excluded);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.Flush();
            return 0;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }
}
