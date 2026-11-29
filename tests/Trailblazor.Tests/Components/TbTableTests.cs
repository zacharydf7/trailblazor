using Bunit;

namespace Trailblazor.Tests.Components;

public class TbTableTests : BunitContext
{
    public TbTableTests() => this.AddTrailblazor();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Render_ShouldMarkTheHeaderToStayInViewOnlyWhenAsked_WhenGivenStickyHeader(bool sticky)
    {
        var cut = Render<TbTable>(parameters => parameters.Add(table => table.StickyHeader, sticky));

        Assert.Equal(sticky, cut.Find("table").ClassList.Contains("tb-table--sticky-header"));
    }

    [Theory]
    [InlineData(GridLines.Horizontal, null)]
    [InlineData(GridLines.None, "tb-table--lines-none")]
    [InlineData(GridLines.Vertical, "tb-table--lines-vertical")]
    [InlineData(GridLines.Both, "tb-table--lines-both")]
    public void Render_ShouldSetTheGridLinesClass_WhenGivenGridLines(GridLines lines, string? modifier)
    {
        var cut = Render<TbTable>(parameters => parameters.Add(table => table.GridLines, lines));

        Assert.Equal(modifier, cut.Find("table").ClassList.SingleOrDefault(name => name.StartsWith("tb-table--lines")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Render_ShouldMarkTheRowsToShadeOnHoverOnlyWhenAsked_WhenGivenHover(bool hover)
    {
        var cut = Render<TbTable>(parameters => parameters.Add(table => table.Hover, hover));

        Assert.Equal(hover, cut.Find("table").ClassList.Contains("tb-table--hover"));
    }

    [Theory]
    [InlineData(Breakpoint.Sm, "tb-table-stack--below-sm")]
    [InlineData(Breakpoint.Xl, "tb-table-stack--below-xl")]
    public void Render_ShouldPutTheTableInABoxItsStackedLayoutMeasures_WhenGivenStackBelow(Breakpoint below,
        string modifier)
    {
        var cut = Render<TbTable>(parameters => parameters.Add(table => table.StackBelow, below)
            .AddUnmatched("aria-label", "Trail conditions"));

        var box = cut.Find("div");
        Assert.Equal(["tb-table-stack", modifier], box.ClassList);
        Assert.Equal("Trail conditions", box.QuerySelector(":scope > table.tb-table")?.GetAttribute("aria-label"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Breakpoint.Xs)]
    public void Render_ShouldLeaveTheTableUnwrapped_WhenGivenNoStackBelowOrXs(Breakpoint? below)
    {
        var cut = Render<TbTable>(parameters => parameters.Add(table => table.StackBelow, below));

        Assert.Equal("TABLE", Assert.Single(cut.Nodes.OfType<AngleSharp.Dom.IElement>()).TagName);
    }
}
