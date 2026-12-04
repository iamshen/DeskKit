using DeskKit.Core.Notes;
using Xunit;

namespace DeskKit.Core.Tests;

public sealed class NoteMarkdownTests
{
    [Fact]
    public void ProjectsNestedEmphasisWithUtf16OffsetsAndRetainsLiteralMarkdown()
    {
        const string source = "日 **重_要_🙂** ~~完成~~ A_B \\_未转义_ **开放";
        var note = NoteMarkdown.Render(source);
        Assert.Equal("日 重要🙂 完成 A_B _未转义_ **开放", note.Text);
        Assert.Collection(note.Ranges,
            range => Assert.Equal(new(2, 1, NoteEmphasis.Bold), range),
            range => Assert.Equal(new(3, 1, NoteEmphasis.Bold | NoteEmphasis.Italic), range),
            range => Assert.Equal(new(4, 2, NoteEmphasis.Bold), range),
            range => Assert.Equal(new(7, 2, NoteEmphasis.Strike), range));
    }

    [Fact]
    public void KeepsIndentAndNumberedListWhileProjectingBulletsAndChecklists()
    {
        var result = NoteMarkdown.Render("  - **中文**\r\n1. 编号\r\n - [x] 完成\n- [ ] 未完成");
        Assert.Equal("  • 中文\r\n1. 编号\r\n ☑ 完成\n☐ 未完成", result.Text);
        Assert.Equal(new(4, 2, NoteEmphasis.Bold), Assert.Single(result.Ranges));
    }

    [Fact]
    public void MapsRenderedChecklistMarksToTheirSourceStateAcrossFormattingAndNewlines()
    {
        const string source = "\r\n**标题🙂** ☐ 文字\r\n  - [X] <mark>完成</mark>\n- [ ] **待办**";
        NoteMarkup result = NoteMarkdown.Render(source);

        Assert.Equal("\r\n标题🙂 ☐ 文字\r\n  ☑ 完成\n☐ 待办", result.Text);
        Assert.Collection(result.Checklist,
            item => Assert.Equal(new(result.Text.IndexOf('☑'), source.IndexOf("[X]", StringComparison.Ordinal) + 1), item),
            item => Assert.Equal(new(result.Text.LastIndexOf('☐'), source.IndexOf("[ ]", StringComparison.Ordinal) + 1), item));
        Assert.Empty(NoteMarkdown.Render("☑ 只是字符\r\n- [待] 普通列表").Checklist);
    }

    [Fact]
    public void ExplicitColorsSpanLinesAndComposeWithEmphasisAndOtherColors()
    {
        const uint outer = 0x1E3454, inner = 0x332559;
        var result = NoteMarkdown.Render($"- [x] {NoteMarkdown.OpenForeground(outer)}**甲**\r\n{NoteMarkdown.OpenForeground(inner)}乙</span>丙</span>");
        Assert.Equal("☑ 甲\r\n乙丙", result.Text);
        Assert.Collection(result.Ranges,
            range => Assert.Equal(new(2, 1, NoteEmphasis.Bold, outer), range),
            range => Assert.Equal(new(3, 2, NoteEmphasis.None, outer), range),
            range => Assert.Equal(new(5, 1, NoteEmphasis.None, inner), range),
            range => Assert.Equal(new(6, 1, NoteEmphasis.None, outer), range));
        Assert.Equal("<span style=\"color:#FFFFFF\">", NoteMarkdown.OpenForeground(0xFFFFFF));
        Assert.Empty(NoteMarkdown.Render("<span style=\"color:#xxxxxx\">不支持</span>").Ranges);
        var literal = NoteMarkdown.Render(NoteMarkdown.OpenForeground(outer) + "**仍有颜色</span>");
        Assert.Equal("**仍有颜色", literal.Text);
        Assert.Equal(outer, Assert.Single(literal.Ranges).Foreground);
    }

    [Fact]
    public void CombinesHighlightAndColorAcrossLinesAndPreservesEscapedTags()
    {
        const uint blue = 0x1E3454;
        var result = NoteMarkdown.Render($"<mark>首行\n{NoteMarkdown.OpenForeground(blue)}**重点**</span>末行</mark> \\<mark>原样</mark>");
        Assert.Equal("首行\n重点末行 <mark>原样</mark>", result.Text);
        Assert.Collection(result.Ranges,
            range => Assert.Equal(new(0, 3, NoteEmphasis.None, null, true), range),
            range => Assert.Equal(new(3, 2, NoteEmphasis.Bold, blue, true), range),
            range => Assert.Equal(new(5, 2, NoteEmphasis.None, null, true), range));
        Assert.Empty(NoteMarkdown.Render("<mark>未闭合").Ranges);
    }

    [Fact]
    public void CrossingHighlightPreservesBoldAndCanBeRemovedFromTheRetainedSelection()
    {
        const string source = "**中文** 重点";
        var edit = Assert.IsType<NoteInlineEdit>(NoteMarkdown.EditCrossingInlineStyle(source, 3, 9, "<mark>", highlight: true));
        string updated = Apply(source, edit);
        Assert.Equal("**中<mark>文</mark>**<mark> 重点</mark>", updated);

        var preview = NoteMarkdown.Render(updated);
        Assert.Equal("中文 重点", preview.Text);
        Assert.Collection(preview.Ranges,
            range => Assert.Equal(new(0, 1, NoteEmphasis.Bold), range),
            range => Assert.Equal(new(1, 1, NoteEmphasis.Bold, Highlight: true), range),
            range => Assert.Equal(new(2, 3, NoteEmphasis.None, Highlight: true), range));

        var removed = Assert.IsType<NoteInlineEdit>(NoteMarkdown.EditCrossingInlineStyle(updated, edit.SelectionStart,
            edit.SelectionEnd, "<mark>", highlight: true));
        Assert.Equal(source, Apply(updated, removed));
        Assert.Equal((3, 9), (removed.SelectionStart, removed.SelectionEnd));
    }

    [Fact]
    public void CrossingColorCanReplaceAndRemoveTheWholeSelectionWithoutChangingItsBoldSpan()
    {
        const string source = "前缀 **中文**";
        const uint blue = 0x1E3454, green = 0x1C3D31;
        var edit = Assert.IsType<NoteInlineEdit>(NoteMarkdown.EditCrossingInlineStyle(source, 0, 6,
            NoteMarkdown.OpenForeground(blue), highlight: false));
        string colored = Apply(source, edit);
        var recolor = Assert.IsType<NoteInlineEdit>(NoteMarkdown.EditCrossingInlineStyle(colored, edit.SelectionStart,
            edit.SelectionEnd, NoteMarkdown.OpenForeground(green), highlight: false));
        string greenText = Apply(colored, recolor);
        Assert.DoesNotContain("#1E3454", greenText);

        var preview = NoteMarkdown.Render(greenText);
        Assert.Equal("前缀 中文", preview.Text);
        Assert.Collection(preview.Ranges,
            range => Assert.Equal(new(0, 3, NoteEmphasis.None, green), range),
            range => Assert.Equal(new(3, 1, NoteEmphasis.Bold, green), range),
            range => Assert.Equal(new(4, 1, NoteEmphasis.Bold), range));
        var remove = Assert.IsType<NoteInlineEdit>(NoteMarkdown.EditCrossingInlineStyle(greenText,
            recolor.SelectionStart, recolor.SelectionEnd, "", highlight: false));
        Assert.Equal(source, Apply(greenText, remove));
        Assert.Equal((0, 6), (remove.SelectionStart, remove.SelectionEnd));
    }

    [Fact]
    public void CrossingNestedPairsLeavesUnmatchedAndEscapedMarkersInTheMarkdownSource()
    {
        const string source = @"**加_粗体_** 结 \* 未配对~~";
        var edit = Assert.IsType<NoteInlineEdit>(NoteMarkdown.EditCrossingInlineStyle(source, 4, 11, "<mark>", highlight: true));
        string updated = Apply(source, edit);
        Assert.Equal(@"**加_<mark>粗体</mark>_**<mark> 结</mark> \* 未配对~~", updated);
        Assert.Equal("加粗体 结 * 未配对~~", NoteMarkdown.Render(updated).Text);
        Assert.Null(NoteMarkdown.EditCrossingInlineStyle(source, 0, source.Length, "<mark>", highlight: true));
    }

    [Theory]
    [InlineData("A_B_ **中文**")]
    [InlineData(@"A\*B **中文**")]
    public void CrossingStyleDoesNotTurnBoundaryLiteralsIntoMarkup(string source)
    {
        int start = source[1] == '\\' ? 2 : 1;
        int end = source.IndexOf('中') + 1;
        var edit = Assert.IsType<NoteInlineEdit>(NoteMarkdown.EditCrossingInlineStyle(source, start, end, "<mark>", highlight: true));
        string updated = Apply(source, edit);
        Assert.Equal(NoteMarkdown.Render(source).Text, NoteMarkdown.Render(updated).Text);
        var removed = Assert.IsType<NoteInlineEdit>(NoteMarkdown.EditCrossingInlineStyle(updated, edit.SelectionStart,
            edit.SelectionEnd, "<mark>", highlight: true));
        Assert.Equal(source, Apply(updated, removed));
    }

    private static string Apply(string source, NoteInlineEdit edit) =>
        source[..edit.Start] + edit.Replacement + source[edit.End..];
}
