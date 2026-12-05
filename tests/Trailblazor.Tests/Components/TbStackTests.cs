using Bunit;

namespace Trailblazor.Tests.Components;

public class TbStackTests : BunitContext
{
    [Fact]
    public void Render_ShouldBeAColumnWithTheDefaultGap_WhenNoParametersAreSet()
    {
        var cut = Render<TbStack>(parameters => parameters.AddChildContent("Item"));

        var stack = cut.Find(".tb-stack");
        Assert.DoesNotContain("tb-stack--row", stack.ClassList);
        Assert.Contains("tb-stack--align-stretch", stack.ClassList);
        Assert.Contains("tb-stack--justify-start", stack.ClassList);
        Assert.Equal("--_tb-stack-gap: var(--tb-space-3)", stack.GetAttribute("style"));
    }

    [Fact]
    public void Render_ShouldAddLayoutClasses_WhenRowAlignJustifyAndWrapAreSet()
    {
        var cut = Render<TbStack>(parameters => parameters
            .Add(stack => stack.Row, true)
            .Add(stack => stack.Align, Align.Center)
            .Add(stack => stack.Justify, Justify.SpaceBetween)
            .Add(stack => stack.Wrap, true));

        var classes = cut.Find(".tb-stack").ClassList;
        Assert.Contains("tb-stack--row", classes);
        Assert.Contains("tb-stack--align-center", classes);
        Assert.Contains("tb-stack--justify-spacebetween", classes);
        Assert.Contains("tb-stack--wrap", classes);
    }

    [Fact]
    public void Render_ShouldPutTheGapBeforeTheConsumerStyle_WhenBothAreSet()
    {
        var cut = Render<TbStack>(parameters => parameters
            .Add(stack => stack.Gap, 0)
            .Add(stack => stack.Style, "padding: 1rem"));

        Assert.Equal("--_tb-stack-gap: var(--tb-space-0); padding: 1rem", cut.Find(".tb-stack").GetAttribute("style"));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(7)]
    public void Render_ShouldThrow_WhenGivenAGapOffTheSpacingScale(int gap)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => Render<TbStack>(parameters => parameters
            .Add(stack => stack.Gap, gap)));

        Assert.Equal(nameof(TbStack.Gap), exception.ParamName);
    }

    [Fact]
    public void Render_ShouldBeAColumnTurningIntoARowAtTheBreakpoint_WhenRowFromIsSet()
    {
        var cut = Render<TbStack>(parameters => parameters.Add(stack => stack.RowFrom, Breakpoint.Md));

        var stack = cut.Find(".tb-stack");
        Assert.Contains("tb-stack--row-from-md", stack.ClassList);
        Assert.DoesNotContain("tb-stack--row", stack.ClassList);
    }

    [Fact]
    public void Render_ShouldRenderAListWithTheListRole_WhenRenderedAsAList()
    {
        var cut = Render<TbStack>(parameters => parameters.Add(stack => stack.As, LayoutElement.Ul)
            .AddChildContent("<li>One</li>"));

        Assert.Equal("list", cut.Find("ul.tb-stack").GetAttribute("role"));
    }

    [Theory]
    [InlineData(LayoutElement.Div, "toolbar")]
    [InlineData(LayoutElement.Ul, "tablist")]
    public void Render_ShouldKeepTheRoleTheConsumerGives_WhenGivenOne(LayoutElement element, string role)
    {
        var cut = Render<TbStack>(parameters => parameters.Add(stack => stack.As, element)
            .AddUnmatched("role", role));

        Assert.Equal(role, cut.Find(".tb-stack").GetAttribute("role"));
    }

    [Fact]
    public void StackItem_ShouldGrowAsTheGivenElement_WhenGrowAndAsAreSet()
    {
        var cut = Render<TbStackItem>(parameters => parameters.Add(item => item.Grow, true)
            .Add(item => item.As, LayoutElement.Li).AddChildContent("Search"));

        var item = cut.Find("li.tb-stack-item");
        Assert.Contains("tb-stack-item--grow", item.ClassList);
        Assert.Equal("Search", item.TextContent);
    }

    [Fact]
    public void StackItem_ShouldNotGrow_WhenGrowIsNotSet()
    {
        var cut = Render<TbStackItem>(parameters => parameters.AddChildContent("Search"));

        Assert.DoesNotContain("tb-stack-item--grow", cut.Find("div.tb-stack-item").ClassList);
    }
}
