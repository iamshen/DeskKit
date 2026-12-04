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
}
