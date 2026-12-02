using Bunit;

namespace Trailblazor.Tests.Components;

public class TbHideTests : BunitContext
{
    [Theory]
    [InlineData(Breakpoint.Sm, "tb-hide-below-sm")]
    [InlineData(Breakpoint.Md, "tb-hide-below-md")]
    [InlineData(Breakpoint.Lg, "tb-hide-below-lg")]
    [InlineData(Breakpoint.Xl, "tb-hide-below-xl")]
    public void Render_ShouldAddTheHideBelowClass_WhenGivenBelow(Breakpoint below, string expected)
    {
        var cut = Render<TbHide>(parameters => parameters.Add(hide => hide.Below, below).AddChildContent("Call"));

        Assert.Equal(["tb-hide", expected], cut.Find("div").ClassList);
    }

    [Theory]
    [InlineData(Breakpoint.Sm, "tb-hide-from-sm")]
    [InlineData(Breakpoint.Md, "tb-hide-from-md")]
    [InlineData(Breakpoint.Lg, "tb-hide-from-lg")]
    [InlineData(Breakpoint.Xl, "tb-hide-from-xl")]
    public void Render_ShouldAddTheHideFromClass_WhenGivenFrom(Breakpoint from, string expected)
    {
        var cut = Render<TbHide>(parameters => parameters.Add(hide => hide.From, from).AddChildContent("Call"));

        Assert.Equal(["tb-hide", expected], cut.Find("div").ClassList);
    }

    [Fact]
    public void Render_ShouldAddBothClassesAndTheContent_WhenGivenBelowAndFrom()
    {
        var cut = Render<TbHide>(parameters => parameters.Add(hide => hide.Below, Breakpoint.Sm)
            .Add(hide => hide.From, Breakpoint.Lg).AddChildContent("<button>Call</button>"));

        cut.MarkupMatches("""<div class="tb-hide tb-hide-below-sm tb-hide-from-lg"><button>Call</button></div>""");
    }

    [Fact]
    public void Render_ShouldHideNothing_WhenGivenNoBreakpointOrBelowXs()
    {
        var cut = Render<TbHide>(parameters => parameters.Add(hide => hide.Below, Breakpoint.Xs)
            .AddChildContent("Call"));

        cut.MarkupMatches("""<div class="tb-hide">Call</div>""");
        cut.Render(parameters => parameters.Add(hide => hide.Below, null));
        cut.MarkupMatches("""<div class="tb-hide">Call</div>""");
    }

    [Fact]
    public void Render_ShouldLeaveOutTheContent_WhenGivenFromXs()
    {
        var cut = Render<TbHide>(parameters => parameters.Add(hide => hide.From, Breakpoint.Xs)
            .AddChildContent("Call"));

        cut.MarkupMatches("""<div class="tb-hide"></div>""");
    }
}
