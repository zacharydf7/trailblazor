using Bunit;
using Trailblazor.Docs.Shared;

namespace Trailblazor.Tests.Docs;

public class DocsTextTests : DocsTest
{
    [Fact]
    public void Blocks_ShouldRenderEachParagraphAsText_WhenGivenParagraphsSeparatedByABlankLine()
    {
        var cut = Render(DocsText.Blocks("Set `Value` first.\n\nSee the [select](components/select)."));

        Assert.Equal(["Set <code>Value</code> first.", "See the <a href=\"components/select\">select</a>."],
            cut.FindAll("p.tb-text").Select(paragraph => paragraph.InnerHtml));
    }

    [Fact]
    public void Blocks_ShouldRenderABulletListAfterItsLead_WhenGivenLinesThatStartWithADash()
    {
        var cut = Render(DocsText.Blocks(
            "From code:\n- `ReturnAsync` brings it back.\n- See [dialog](components/dialog)."));

        Assert.Equal(["P", "UL"], cut.FindAll("p, ul").Select(block => block.TagName));
        Assert.Equal("From code:", cut.Find("p.tb-text").InnerHtml);
        Assert.Equal(["<code>ReturnAsync</code> brings it back.", "See <a href=\"components/dialog\">dialog</a>."],
            cut.FindAll("ul.docs-list > li").Select(item => item.InnerHtml));
    }

    [Fact]
    public void Blocks_ShouldRenderATableHeadedByItsFirstRow_WhenGivenRowsBetweenPipes()
    {
        var cut = Render(DocsText.Blocks("| When | Then |\n| `a | b` is set | See [tabs](components/tabs). |\n"
            + "| `Open` | It opens. |"));

        Assert.Equal(["When", "Then"],
            cut.FindAll(".docs-text-table thead th[scope=col]").Select(cell => cell.InnerHtml));
        Assert.Equal(2, cut.FindAll(".docs-text-table tbody tr").Count);
        Assert.Equal(["<code>a | b</code> is set", "See <a href=\"components/tabs\">tabs</a>.", "<code>Open</code>",
            "It opens."], cut.FindAll(".docs-text-table tbody td").Select(cell => cell.InnerHtml));
    }

    [Fact]
    public void Render_ShouldRenderInlineWithNoParagraph_WhenGivenOneParagraph()
    {
        var cut = Render(DocsText.Render("Set `Value` or see the [select](components/select)."));

        cut.MarkupMatches("Set <code>Value</code> or see the <a href=\"components/select\">select</a>.");
    }

    [Fact]
    public void Render_ShouldRenderBlocks_WhenGivenMoreThanOneParagraph()
    {
        var cut = Render(DocsText.Render("Two ways:\n- `One`.\n- Two.\n\nThat's all."));

        Assert.Equal(["P", "UL", "P"], cut.FindAll("p, ul").Select(block => block.TagName));
        Assert.Equal(["<code>One</code>.", "Two."], cut.FindAll("ul.docs-list > li").Select(item => item.InnerHtml));
    }
}
