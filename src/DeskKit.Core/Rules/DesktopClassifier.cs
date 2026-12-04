using System.IO.Enumeration;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DeskKit.Core.Rules;

public readonly record struct Classification(string? TargetFenceId, string? RuleId)
{
    public bool Excluded => TargetFenceId is null;
}

public sealed class DesktopClassifier
{
    private static readonly HashSet<string> Documents = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".doc", ".docx", ".odt", ".rtf", ".pdf", ".xls", ".xlsx", ".ods", ".csv",
        ".ppt", ".pptx", ".odp", ".vsdx", ".cs", ".cpp", ".c", ".h", ".js", ".ts", ".py", ".json", ".xml",
        ".sln", ".slnx", ".csproj", ".html", ".css", ".yaml", ".yml"
    };
    private static readonly HashSet<string> Images = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp", ".svg", ".bmp", ".tif", ".tiff", ".heic",
        ".psd", ".ai", ".sketch", ".rp", ".ico"
    };
    private static readonly HashSet<string> Applications = new(StringComparer.OrdinalIgnoreCase)
    {
        ".lnk", ".url", ".exe", ".msi", ".msix", ".appref-ms", ".bat", ".cmd"
    };

    private readonly Rule[] rules;
    private readonly string[] excluded;
    public IEnumerable<string> TargetIds => rules.Select(rule => rule.TargetFenceId!).Distinct(StringComparer.Ordinal);
    public bool AutoOrganizeNewFiles { get; }
    public static DesktopClassifier Default { get; } = new([], [], true);

    private DesktopClassifier(Rule[] rules, string[] excluded, bool automatic)
    {
        this.rules = rules;
        this.excluded = excluded;
        AutoOrganizeNewFiles = automatic;
    }

    public static DesktopClassifier Load(Stream source)
    {
        var settings = JsonSerializer.Deserialize(source, RulesJsonContext.Default.RuleFile)
            ?? throw new InvalidDataException("规则文件为空。");
        if (settings.Version != 2 || settings.Rules is null)
            throw new InvalidDataException("规则文件需要 version 2 和 rules 数组。");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rule in settings.Rules)
        {
            if (rule is null || string.IsNullOrWhiteSpace(rule.Id) || !ids.Add(rule.Id) ||
                string.IsNullOrWhiteSpace(rule.TargetFenceId) || rule.Conditions is null)
                throw new InvalidDataException("规则缺少唯一 ID、目标格子或匹配条件。");
            var condition = rule.Conditions;
            ValidateStrings(condition.Extensions);
            ValidateStrings(condition.NamePatterns);
            ValidateStrings(condition.Keywords);
            bool valid = condition.MatchType switch
            {
                "extension" => condition.Extensions.Length != 0,
                "name" => condition.NamePatterns.Length != 0 || condition.Keywords.Length != 0,
                "directory" => condition.IsDirectory.HasValue,
                "any" or "all" => condition.Extensions.Length + condition.NamePatterns.Length +
                    condition.Keywords.Length != 0 || condition.IsDirectory.HasValue,
                _ => false
            };
            if (!valid)
                throw new InvalidDataException($"规则 {rule.Id} 缺少对应的条件或匹配类型无效。");
        }
        ValidateStrings(settings.ExcludedPatterns);
        return new(settings.Rules.OrderBy(rule => rule.Priority).ToArray(), settings.ExcludedPatterns, settings.AutoOrganizeNewFiles);
    }

    private static void ValidateStrings(string[]? values)
    {
        if (values is null || values.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("规则中的模式或扩展名无效。");
    }

    public Classification Classify(string name, bool isDirectory)
    {
        if (excluded.Any(pattern => FileSystemName.MatchesSimpleExpression(pattern, name, true)))
            return new(null, null);
        string extension = Path.GetExtension(name);
        foreach (var rule in rules)
        {
            if (Matches(rule.Conditions!, name, extension, isDirectory))
                return new(rule.TargetFenceId, rule.Id);
        }
        string fallback = isDirectory ? "fence-folders" :
            Images.Contains(extension) ? "fence-images-02" :
            Documents.Contains(extension) ? "fence-docs-01" :
            Applications.Contains(extension) ? "fence-apps" : "fence-other";
        return new(fallback, null);
    }

    private static bool Matches(Conditions condition, string name, string extension, bool isDirectory)
    {
        bool byExtension = !isDirectory && condition.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
        bool byName = condition.NamePatterns.Any(pattern => FileSystemName.MatchesSimpleExpression(pattern, name, true));
        bool byKeyword = condition.Keywords.Any(word => name.Contains(word, StringComparison.OrdinalIgnoreCase));
        bool byDirectory = condition.IsDirectory == isDirectory;
        return condition.MatchType switch
        {
            "extension" => byExtension,
            "name" => byName || byKeyword,
            "directory" => byDirectory,
            "all" => (condition.Extensions.Length == 0 || byExtension) &&
                     (condition.NamePatterns.Length == 0 || byName) &&
                     (condition.Keywords.Length == 0 || byKeyword) &&
                     (!condition.IsDirectory.HasValue || byDirectory),
            _ => byExtension || byName || byKeyword || byDirectory
        };
    }
}

internal sealed class RuleFile
{
    public int Version { get; set; }
    public bool AutoOrganizeNewFiles { get; set; } = true;
    public string[] ExcludedPatterns { get; set; } = [];
    public Rule[]? Rules { get; set; }
}

internal sealed class Rule
{
    public string? Id { get; set; }
    public string? TargetFenceId { get; set; }
    public int Priority { get; set; }
    public Conditions? Conditions { get; set; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed class Conditions
{
    public string[] Extensions { get; set; } = [];
    public string[] NamePatterns { get; set; } = [];
    public string[] Keywords { get; set; } = [];
    public bool? IsDirectory { get; set; }
    public string MatchType { get; set; } = "any";
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(RuleFile))]
internal partial class RulesJsonContext : JsonSerializerContext;
