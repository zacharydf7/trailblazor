using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Tests.Components;

public class TbMultiSliderTests : BunitContext
{
    private IReadOnlyList<int> Guides { get; set; } = [];

    public TbMultiSliderTests()
    {
        this.AddTrailblazor();
    }

    [Fact]
    public void Render_ShouldDrawAThumbForEachValueNamedByTheLabelAndItsPlace_WhenCalled()
    {
        var cut = RenderSlider([10, 40, 90]);

        var thumbs = cut.FindAll("input[data-part=thumb]");
        Assert.Equal(["10", "40", "90"], thumbs.Select(thumb => thumb.GetAttribute("value")));
        Assert.Equal(["Guides", "Value 2"], thumbs[1].GetAttribute("aria-labelledby")!.Split(' ')
            .Select(id => cut.Find($"#{id}").TextContent.Trim()));
    }

    [Fact]
    public void ThumbLabel_ShouldNameEachThumb_WhenGiven()
    {
        var cut = RenderSlider([10, 90], extra => extra.Add(slider => slider.ThumbLabel,
            index => index == 0 ? "Left edge" : "Right edge"));

        var names = cut.FindAll("input[data-part=thumb]")
            .Select(thumb => cut.Find($"#{thumb.GetAttribute("aria-labelledby")!.Split(' ')[1]}").TextContent);
        Assert.Equal(["Left edge", "Right edge"], names);
    }

    [Fact]
    public void Input_ShouldStopAThumbAtItsNeighbors_WhenCrossingIsOff()
    {
        var cut = RenderSlider([10, 40, 90]);

        cut.FindAll("input[data-part=thumb]")[1].Input("95");
        Assert.Equal([10, 90, 90], Guides);
        cut.FindAll("input[data-part=thumb]")[1].Input("0");

        Assert.Equal([10, 10, 90], Guides);
    }

    [Fact]
    public void Input_ShouldLeaveTheFormClean_WhenAThumbIsMovedBack()
    {
        var dirty = false;
        var cut = Render<TbForm>(parameters => parameters.Add(form => form.IsDirtyChanged, (bool now) => dirty = now)
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbMultiSlider<int>>(0);
                builder.AddComponentParameter(1, nameof(TbMultiSlider<int>.Label), "Guides");
                builder.AddComponentParameter(2, nameof(TbMultiSlider<int>.Value), new[] { 10, 40 });
                builder.CloseComponent();
            })));

        cut.FindAll("input[data-part=thumb]")[1].Input("60");
        Assert.True(dirty);
        cut.FindAll("input[data-part=thumb]")[1].Input("40");

        Assert.False(dirty);
    }

    [Fact]
    public async Task FocusAsync_ShouldDoNothing_WhenTheSliderHasNoValues()
    {
        var cut = RenderSlider([]);

        await cut.InvokeAsync(() => cut.Instance.FocusAsync().AsTask());

        Assert.Empty(cut.FindAll("input[data-part=thumb]"));
    }

    [Fact]
    public void Input_ShouldLetAThumbPassTheOthersAndKeepItsPlaceInTheList_WhenAllowCrossing()
    {
        var cut = RenderSlider([10, 40, 90], extra => extra.Add(slider => slider.AllowCrossing, true));

        cut.FindAll("input[data-part=thumb]")[0].Input("95");

        Assert.Equal([95, 40, 90], Guides);
        Assert.Equal("95", cut.FindAll("input[data-part=thumb]")[0].GetAttribute("value"));
    }

    [Fact]
    public void Render_ShouldDrawTheValuesInOrder_WhenCrossingIsOffAndTheyArentInOrder()
    {
        var cut = RenderSlider([90, 10, 40]);

        Assert.Equal(["10", "40", "90"],
            cut.FindAll("input[data-part=thumb]").Select(thumb => thumb.GetAttribute("value")));
    }

    [Fact]
    public void Render_ShouldAddAndRemoveThumbs_WhenTheListChanges()
    {
        var cut = RenderSlider([10, 90]);

        cut.Render(parameters => parameters.Add(slider => slider.Value, [10, 50, 90]));
        Assert.Equal(3, cut.FindAll("input[data-part=thumb]").Count);
        cut.Render(parameters => parameters.Add(slider => slider.Value, [50]));

        Assert.Equal(["50"], cut.FindAll("input[data-part=thumb]").Select(thumb => thumb.GetAttribute("value")));
        Assert.Empty(cut.FindAll("[data-part=value]"));
    }

    [Fact]
    public void Change_ShouldRaiseOnValueCommittedWithEveryValue_WhenAThumbIsLetGo()
    {
        var committed = new List<IReadOnlyList<int>>();
        var cut = RenderSlider([10, 90], extra => extra.Add(slider => slider.OnValueCommitted,
            (IReadOnlyList<int> values) => committed.Add(values)));

        var thumb = cut.FindAll("input[data-part=thumb]")[1];
        thumb.Input("60");
        cut.FindAll("input[data-part=thumb]")[1].Change("60");

        Assert.Equal([10, 60], Assert.Single(committed));
    }

    [Fact]
    public void Input_ShouldKeepTheValues_WhenReadOnly()
    {
        var cut = RenderSlider([10, 90], extra => extra.Add(slider => slider.ReadOnly, true));

        cut.FindAll("input[data-part=thumb]")[0].Input("50");

        Assert.Equal([10, 90], Guides);
        Assert.All(cut.FindAll("input[data-part=thumb]"),
            thumb => Assert.Equal("true", thumb.GetAttribute("aria-readonly")));
    }

    [Fact]
    public void Render_ShouldDescribeEachThumbWithTheFormatter_WhenGivenOne()
    {
        var cut = RenderSlider([10, 90], extra => extra.Add(slider => slider.ValueFormatter, value => $"{value}%"));

        Assert.Equal(["10%", "90%"],
            cut.FindAll("input[data-part=thumb]").Select(thumb => thumb.GetAttribute("aria-valuetext")));
    }

    [Fact]
    public async Task Sliding_ShouldReachEachThumb_WhenTheSliderRendersBetweenATestReadingItAndRaisingItsEvents()
    {
        var cut = RenderSlider([10, 50, 90]);
        var first = HandlerIds.Read(cut.FindAll("input[data-part=thumb]")[0], "oninput");
        var last = HandlerIds.Read(cut.FindAll("input[data-part=thumb]")[2], "oninput");

        // Stands in for a background continuation rendering the slider after the test has read its handler ids.
        cut.Render();
        await HandlerIds.DispatchAsync(Renderer, first, cut.ComponentId, "5", new ChangeEventArgs { Value = "5" });
        cut.Render();
        await HandlerIds.DispatchAsync(Renderer, last, cut.ComponentId, "95", new ChangeEventArgs { Value = "95" });

        Assert.Equal([5, 50, 95], Guides);
    }

    private IRenderedComponent<TbMultiSlider<int>> RenderSlider(IReadOnlyList<int> values,
        Action<ComponentParameterCollectionBuilder<TbMultiSlider<int>>>? extra = null)
    {
        Guides = values;
        return Render<TbMultiSlider<int>>(parameters =>
        {
            parameters.Add(slider => slider.Label, "Guides").Add(slider => slider.Value, values)
                .Add(slider => slider.ValueChanged, (IReadOnlyList<int> next) => Guides = next)
                .Add(slider => slider.ValueExpression, (Expression<Func<IReadOnlyList<int>>>)(() => Guides));
            extra?.Invoke(parameters);
        });
    }
}
