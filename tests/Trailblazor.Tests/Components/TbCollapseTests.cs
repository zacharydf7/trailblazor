using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Tests.Components;

public class TbCollapseTests : BunitContext
{
    public TbCollapseTests() => this.AddTrailblazor();

    [Theory]
    [InlineData(true, "open")]
    [InlineData(false, "closed")]
    public void Render_ShouldStartOpenOrClosedWithoutMoving_WhenFirstRendered(bool expanded, string state)
    {
        var cut = RenderCollapse(expanded);

        var collapse = cut.Find("[data-part=collapse]");
        Assert.Equal(state, collapse.GetAttribute("data-state"));
        Assert.Equal(expanded, collapse.ClassList.Contains("tb-collapse--expanded"));
    }

    [Fact]
    public void Render_ShouldMakeItsContentInert_WhenClosed()
    {
        var cut = RenderCollapse(expanded: false);

        Assert.True(cut.Find("#more-filters").HasAttribute("inert"));
        cut.Render(parameters => parameters.Add(collapse => collapse.Expanded, true));
        Assert.False(cut.Find("#more-filters").HasAttribute("inert"));
    }

    [Fact]
    public void Render_ShouldKeepItsContentRendered_WhenClosed()
    {
        var cut = RenderCollapse(expanded: true);

        cut.Render(parameters => parameters.Add(collapse => collapse.Expanded, false));

        Assert.Equal("Difficulty", cut.Find("[data-part=content]").TextContent.Trim());
    }

    [Fact]
    public void Render_ShouldMarkItselfOpeningOrClosing_WhenExpandedChanges()
    {
        var cut = RenderCollapse(expanded: false);
        var collapse = cut.Find("[data-part=collapse]");

        cut.Render(parameters => parameters.Add(state => state.Expanded, true));
        Assert.Equal("opening", collapse.GetAttribute("data-state"));
        cut.Render(parameters => parameters.Add(state => state.Expanded, false));

        // accordion.js marks it open or closed once it stops, which bUnit has no browser to do.
        Assert.Equal("closing", collapse.GetAttribute("data-state"));
        Assert.False(collapse.ClassList.Contains("tb-collapse--expanded"));
    }

    [Fact]
    public void Render_ShouldNotMoveAgain_WhenTheParentRendersWithTheSameValue()
    {
        var cut = RenderCollapse(expanded: true);

        cut.Render(parameters => parameters.Add(state => state.Expanded, true));

        Assert.Equal("open", cut.Find("[data-part=collapse]").GetAttribute("data-state"));
    }

    private IRenderedComponent<TbCollapse> RenderCollapse(bool expanded) => Render<TbCollapse>(parameters => parameters
        .Add(collapse => collapse.Expanded, expanded).AddUnmatched("id", "more-filters")
        .Add(collapse => collapse.ChildContent, (RenderFragment)(builder => builder.AddContent(0, "Difficulty"))));
}
