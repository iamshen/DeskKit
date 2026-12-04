using System.Text;
using DeskKit.Core.Rules;
using Xunit;

namespace DeskKit.Core.Tests;

public sealed class ClassificationTests
{
    private static DesktopClassifier Read(string text)
    {
        using var data = new MemoryStream(Encoding.UTF8.GetBytes(text));
        return DesktopClassifier.Load(data);
    }

    [Theory]
    [InlineData("notes.md", false, "fence-docs-01")]
    [InlineData("design.PSD", false, "fence-images-02")]
    [InlineData("tools.lnk", false, "fence-apps")]
    [InlineData("project.zip", false, "fence-other")]
    [InlineData("looks.jpg", true, "fence-folders")]
    public void DefaultsPreserveEntryKind(string name, bool directory, string target)
        => Assert.Equal(target, DesktopClassifier.Default.Classify(name, directory).TargetFenceId);

    [Fact]
    public void LowerPriorityNumberWinsAndExclusionsPrecedeRules()
    {
        var rules = Read("""
            {"version":2,"excluded_patterns":["~*"],"auto_organize_new_files":false,"rules":[
            {"id":"docs","target_fence_id":"A","priority":10,"conditions":{"extensions":[".md"]}},
            {"id":"first","target_fence_id":"B","priority":2,"conditions":{"name_patterns":["*计划*"]}},
            {"id":"second","target_fence_id":"C","priority":2,"conditions":{"keywords":["计划"]}}
            ]}
            """);
        Assert.False(rules.AutoOrganizeNewFiles);
        Assert.True(rules.Classify("~计划.md", false).Excluded);
        Assert.Equal(new Classification("B", "first"), rules.Classify("计划.MD", false));
        Assert.Equal(new Classification("A", "docs"), rules.Classify("小记.MD", false));
    }

    [Fact]
    public void CombinedDirectoryAndNamePredicatesMustBothMatch()
    {
        var rules = Read("""
            {"version":2,"rules":[{"id":"src","target_fence_id":"project",
             "conditions":{"is_directory":true,"keywords":["src"],"match_type":"all"}}]}
            """);
        Assert.Equal("project", rules.Classify("SRC-A",true).TargetFenceId);
        Assert.Null(rules.Classify("SRC-A",false).RuleId);
        Assert.Null(rules.Classify("vendor",true).RuleId);
    }

    [Fact]
    public void EmptyOrUnknownMatchersCannotSilentlySelectFiles()
    {
        Assert.Throws<InvalidDataException>(() => Read("""{"version":2,"rules":[{"id":"bad","target_fence_id":"x","conditions":{}}]}"""));
        Assert.Throws<System.Text.Json.JsonException>(() => Read("""{"version":2,"rules":[{"id":"bad","target_fence_id":"x","conditions":{"typo":"pdf"}}]}"""));
    }
}
