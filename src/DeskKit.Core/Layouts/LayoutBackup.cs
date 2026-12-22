using System.Text.Json;
using System.Text.Json.Nodes;
using DeskKit.Core.Rules;

namespace DeskKit.Core.Layouts;

public sealed class LayoutBackup
{
    private const string Format = "DeskKit.LayoutRules";
    private const int Version = 1;

    private readonly JsonObject layout;
    private readonly JsonObject rules;

    private LayoutBackup(JsonObject layout, JsonObject rules)
    {
        LayoutStore.ValidateBackup(layout);
        RulesDocument.Validate(rules);
        this.layout = layout;
        this.rules = rules;
    }

    public static void Export(string directory, string destination)
    {
        destination = Path.GetFullPath(destination);
        var current = CurrentPaths(directory);
        if (SamePath(destination, current.Layout) || SamePath(destination, current.Rules))
            throw new IOException("备份文件不能覆盖正在使用的布局或规则。");
        WithWriters(current, () =>
        {
            var backup = new LayoutBackup(LayoutStore.Load(directory).BackupDocument(), RulesDocument.Read(directory));
            var document = new JsonObject
            {
                ["format"] = Format, ["version"] = Version,
                ["layout"] = backup.layout, ["rules"] = backup.rules
            };
            string pending = TemporaryBeside(destination);
            try
            {
                Write(pending, document);
                File.Move(pending, destination, overwrite: true);
            }
            finally { File.Delete(pending); }
        });
    }

    public static LayoutBackup Read(string source)
    {
        using var stream = File.OpenRead(source);
        if (JsonNode.Parse(stream) is not JsonObject backup ||
            backup["format"] is not JsonValue format || !format.TryGetValue<string>(out string? id) || id != Format ||
            backup["version"] is not JsonValue version || !version.TryGetValue<int>(out int number) || number != Version ||
            backup["layout"] is not JsonObject layout || backup["rules"] is not JsonObject rules)
            throw new InvalidDataException("所选文件不是受支持的 DeskKit 布局与规则备份。");
        return new(layout, rules);
    }

    public void Restore(string directory)
    {
        var current = CurrentPaths(directory);
        WithWriters(current, () => ReplaceDocuments(current));
    }

    private void ReplaceDocuments((string Layout, string Rules) current)
    {
        string newLayout = TemporaryBeside(current.Layout);
        string newRules = TemporaryBeside(current.Rules);
        string previousLayout = TemporaryBeside(current.Layout);
        bool hadLayout = File.Exists(current.Layout);
        bool keepRollback = false;
        try
        {
            Write(newLayout, layout);
            Write(newRules, rules);
            if (hadLayout)
                File.Replace(newLayout, current.Layout, previousLayout);
            else
                File.Move(newLayout, current.Layout);
            try
            {
                if (File.Exists(current.Rules))
                    File.Replace(newRules, current.Rules, destinationBackupFileName: null);
                else
                    File.Move(newRules, current.Rules);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                try
                {
                    if (hadLayout)
                        File.Move(previousLayout, current.Layout, overwrite: true);
                    else
                        File.Delete(current.Layout);
                }
                catch (Exception rollback) when (rollback is IOException or UnauthorizedAccessException)
                {
                    keepRollback = true;
                    throw new IOException(hadLayout ? $"规则恢复失败，原布局保存在“{previousLayout}”。" :
                        "规则恢复失败，且无法移除导入的布局。", new AggregateException(error, rollback));
                }
                throw;
            }
        }
        finally
        {
            File.Delete(newRules);
            File.Delete(newLayout);
            if (!keepRollback)
                File.Delete(previousLayout);
        }
    }

    private static (string Layout, string Rules) CurrentPaths(string directory)
    {
        directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(directory);
        return (Path.Combine(directory, "layout.json"), Path.Combine(directory, "rules.json"));
    }

    private static void WithWriters((string Layout, string Rules) paths, Action action)
    {
        using var layoutWriter = LayoutStore.CreateWriterLock(paths.Layout);
        if (!LayoutStore.AcquireWriter(layoutWriter))
            throw new IOException("布局正在保存，请稍后重试。");
        try
        {
            using var rulesWriter = RulesDocument.OpenWriter(paths.Rules);
            action();
        }
        finally { layoutWriter.ReleaseMutex(); }
    }

    private static bool SamePath(string left, string right) => string.Equals(left, right,
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    private static string TemporaryBeside(string path) => path + "." + Guid.NewGuid().ToString("N") + ".tmp";

    private static void Write(string path, JsonObject document)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using (var writer = new Utf8JsonWriter(stream, new() { Indented = true }))
            document.WriteTo(writer);
        stream.Flush(flushToDisk: true);
    }
}
