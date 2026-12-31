using System.Globalization;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace Trailblazor.Tests.Components;

public class TbSliderTests : BunitContext
{
    private int Brightness { get; set; }

    private SliderRange<int> Elevation { get; set; }

    public TbSliderTests()
    {
        this.AddTrailblazor();
    }

    [Fact]
    public void RangeSlider_ShouldNameItsThumbsFromTheFieldsId_WhenGivenAnId()
    {
        var cut = Render<TbRangeSlider<int>>(parameters => parameters.Add(slider => slider.Label, "Distance")
            .AddUnmatched("id", "distance"));

        Assert.Equal(["distance-start", "distance-end"], cut.FindAll("input").Select(input => input.Id));
    }

    [Fact]
    public void Render_ShouldShowTheValueAsItIsWritten_WhenBoundToADouble()
    {
        var cut = Render<TbSlider<double>>(parameters => parameters.Add(field => field.Value, 0.15)
            .Add(field => field.Max, 1m).Add(field => field.Step, 0.05m));

        Assert.Equal("0.15", cut.Find("input").GetAttribute("data-value"));
    }

    [Fact]
    public async Task Slide_ShouldCountTheMoveOnceValueChangedHasFinished_WhenTheHandlerIsSlow()
    {
        var changed = new TaskCompletionSource();
        var cut = Render<TbSlider<int>>(parameters => parameters.Add(field => field.Label, "Brightness")
            .Add(field => field.ValueChanged, (int _) => changed.Task));
        string? Commits() => cut.Find(".tb-slider").GetAttribute("data-commits");

        var sliding = cut.Find("input[type=range]").InputAsync(new ChangeEventArgs { Value = "40" });
        // The app can render the field while its handler runs, which mustn't show the move counted yet.
        cut.Render();
        var pending = Commits();
        await cut.InvokeAsync(changed.SetResult);
        await sliding;

        Assert.Equal(("0", "1"), (pending, Commits()));
    }

    [Fact]
    public async Task Commit_ShouldCountTheLetGoOnceOnValueCommittedHasFinished_WhenTheHandlerIsSlow()
    {
        var committed = new TaskCompletionSource();
        var cut = Render<TbSlider<int>>(parameters => parameters.Add(field => field.Label, "Brightness")
            .Add(field => field.OnValueCommitted, (int _) => committed.Task));
        string? Commits() => cut.Find(".tb-slider").GetAttribute("data-commits");

        var letting = cut.Find("input[type=range]").ChangeAsync(new ChangeEventArgs { Value = "40" });
        cut.Render();
        var pending = Commits();
        await cut.InvokeAsync(committed.SetResult);
        await letting;

        Assert.Equal(("0", "1"), (pending, Commits()));
    }

    [Fact]
    public void Render_ShouldMarkEveryThumbReadOnlyButNotDisabled_WhenReadOnly()
    {
        var slider = Render<TbSlider<int>>(parameters => parameters.Add(field => field.ReadOnly, true));
        var range = Render<TbRangeSlider<int>>(parameters => parameters.Add(field => field.ReadOnly, true));

        var thumbs = slider.FindAll("input").Concat(range.FindAll("input")).ToList();
        Assert.Equal(3, thumbs.Count);
        Assert.All(thumbs, thumb => Assert.Equal("true", thumb.GetAttribute("aria-readonly")));
        Assert.All(thumbs, thumb => Assert.False(thumb.HasAttribute("disabled")));
    }

    [Fact]
    public void Value_ShouldBeShownAndSpokenInTheUsersCulture_WhenGivenNoFormatter()
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
        try
        {
            var slider = Render<TbSlider<double>>(parameters => parameters.Add(field => field.Value, 2.5)
                .Add(field => field.Step, 0.5m).Add(field => field.ShowValue, true));
            var range = Render<TbRangeSlider<double>>(parameters => parameters.Add(field => field.Value, new(3.5, 7))
                .Add(field => field.Step, 0.5m).Add(field => field.ShowValue, true));
            var several = Render<TbMultiSlider<double>>(parameters => parameters.Add(field => field.Value, [1.5])
                .Add(field => field.Step, 0.5m).Add(field => field.ShowValue, true));
            IRenderedComponent<IComponent>[] sliders = [slider, range, several];

            var thumbs = sliders.SelectMany(cut => cut.FindAll("input")).ToList();
            Assert.Equal(["2,5", "3,5", "7", "1,5"], thumbs.Select(thumb => thumb.GetAttribute("aria-valuetext")));
            Assert.Equal(["2,5", "3,5", "7", "1,5"],
                sliders.SelectMany(cut => cut.FindAll("[data-part=value]")).Select(value => value.TextContent.Trim()));
            Assert.Equal(["2.5", "3.5", "7", "1.5"], thumbs.Select(thumb => thumb.GetAttribute("value")));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Render_ShouldMarkEveryThumbReadyOrStaticWithItsValue_WhenTheRendererIsOrIsntInteractive(
        bool interactive)
    {
        SetRendererInfo(new RendererInfo(interactive ? "Server" : "Static", interactive));
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
        List<AngleSharp.Dom.IElement> thumbs;
        try
        {
            var slider = Render<TbSlider<double>>(parameters => parameters.Add(field => field.Value, 2.5)
                .Add(field => field.Step, 0.5m));
            var range = Render<TbRangeSlider<int>>(parameters => parameters.Add(field => field.Value, new(20, 70)));
            thumbs = [.. slider.FindAll("input").Concat(range.FindAll("input"))];
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }

        Assert.Equal(["2.5", "20", "70"], thumbs.Select(thumb => thumb.GetAttribute("data-value")));
        Assert.All(thumbs, thumb => Assert.Equal([interactive, !interactive],
            [thumb.HasAttribute("data-ready"), thumb.HasAttribute("data-static")]));
    }

    [Fact]
    public void Input_ShouldKeepTheValueAndCommitNothing_WhenReadOnly()
    {
        var committed = new List<int>();
        var single = RenderSlider(40, onCommit: committed.Add);
        single.Render(parameters => parameters.Add(slider => slider.ReadOnly, true));
        var changes = new List<SliderRange<int>>();
        var range = Render<TbRangeSlider<int>>(parameters => parameters.Add(slider => slider.ReadOnly, true)
            .Add(slider => slider.Value, new(20, 60))
            .Add(slider => slider.ValueChanged, (SliderRange<int> next) => changes.Add(next)));

        single.Find("input").Input("75");
        single.Find("input").Change("75");
        range.Find("[data-part=start-thumb]").Input("30");
        range.Find("[data-part=end-thumb]").Input("90");

        Assert.Equal(40, Brightness);
        Assert.Empty(committed);
        Assert.Empty(changes);
    }

    [Fact]
    public void Render_ShouldBeARangeInputNamedByItsLabel_WhenCalled()
    {
        var cut = RenderSlider(40);

        var input = cut.Find("input[type=range]");
        Assert.Equal(input.Id, cut.Find("label").GetAttribute("for"));
        Assert.Equal(["0", "100", "5", "40"],
            new[] { "min", "max", "step", "value" }.Select(name => input.GetAttribute(name)));
        Assert.Equal("Brightness", input.GetAttribute("name"));
    }

    [Fact]
    public void Input_ShouldSetTheValueAsTheThumbMoves_WhenItStaysInRange()
    {
        var cut = RenderSlider(40);

        cut.Find("input").Input("75");

        Assert.Equal(75, Brightness);
        Assert.Contains("--_tb-slider-to: 0.75", cut.Find(".tb-slider__control").GetAttribute("style"));
    }

    [Fact]
    public void Change_ShouldRaiseOnValueCommitted_WhenTheUserLetsGo()
    {
        var committed = new List<int>();
        var cut = RenderSlider(40, onCommit: committed.Add);

        cut.Find("input").Input("60");
        cut.Find("input").Change("60");

        Assert.Equal([60], committed);
    }

    [Fact]
    public void Render_ShouldShowAndReadTheFormattedValue_WhenGivenAFormatter()
    {
        var cut = RenderSlider(40, formatter: value => $"{value}%");

        Assert.Equal("40%", cut.Find("input").GetAttribute("aria-valuetext"));
        Assert.Equal("40%", cut.Find("[data-part=value]").TextContent);
    }

    [Fact]
    public void Render_ShouldPlaceAnEmptyValueAtTheStart_WhenTheValueIsNull()
    {
        var cut = Render<TbSlider<int?>>(parameters => parameters.Add(slider => slider.Min, 10)
            .Add(slider => slider.Value, null));

        Assert.Equal("10", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void Render_ShouldPutAMarkUnderTheTrack_WhenGivenMarks()
    {
        var cut = Render<TbSlider<int>>(parameters => parameters.Add(slider => slider.Max, 30)
            .Add(slider => slider.Marks,
                [new SliderMark { Value = 0, Label = "Flat" }, new SliderMark { Value = 30, Label = "Scramble" }]));

        var marks = cut.FindAll("[data-part=mark]");
        Assert.Equal(["Flat", "Scramble"], marks.Select(mark => mark.TextContent));
        Assert.Contains("--_tb-slider-at: 1", marks[1].GetAttribute("style"));
    }

    [Theory]
    [InlineData(11, 10, 1, Range)]
    [InlineData(0, 10, 0, Range)]
    [InlineData(0, 10, 0.5, Whole)]
    [InlineData(0.5, 10, 1, Whole)]
    public void Render_ShouldThrow_WhenTheLimitsOrStepDontFitTheType(decimal min, decimal max, decimal step,
        string rule)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbSlider<int>>(parameters => parameters
            .Add(slider => slider.Label, "Distance").Add(slider => slider.Min, min).Add(slider => slider.Max, max)
            .Add(slider => slider.Step, step)));

        Assert.Equal(string.Create(CultureInfo.InvariantCulture,
            $"TbSlider \"Distance\" has a Min of {min}, a Max of {max} and a Step of {step}; {rule}"), error.Message);
    }

    private const string Range =
        "Min can't be above Max, both have to fit in Int32, and Step has to be more than 0.";

    private const string Whole = "for Int32, all three have to be whole numbers.";

    [Fact]
    public void Render_ShouldShowTheOneValueDisabled_WhenMinEqualsMax()
    {
        var cut = Render<TbSlider<int>>(parameters => parameters.Add(slider => slider.Label, "Price")
            .Add(slider => slider.Min, 40).Add(slider => slider.Max, 40).Add(slider => slider.Value, 0));

        var input = cut.Find("input[type=range]");
        Assert.True(input.HasAttribute("disabled"));
        Assert.Equal("40", input.GetAttribute("value"));
        Assert.Contains("tb-slider--disabled", cut.Find(".tb-slider").ClassName);
    }

    [Fact]
    public void Render_ShouldShowBothThumbsDisabled_WhenARangeSlidersMinEqualsMax()
    {
        var cut = Render<TbRangeSlider<int>>(parameters => parameters.Add(slider => slider.Label, "Price")
            .Add(slider => slider.Min, 40).Add(slider => slider.Max, 40));

        Assert.All(cut.FindAll("input[type=range]"), input => Assert.True(input.HasAttribute("disabled")));
    }

    [Fact]
    public void Validate_ShouldNotAskForTheOneValue_WhenARequiredSlidersMinEqualsMax()
    {
        var editContext = new EditContext(this);
        Render<EditForm>(parameters => parameters.Add(form => form.EditContext, editContext)
            .Add(form => form.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
            {
                builder.OpenComponent<TbSlider<int?>>(0);
                builder.AddAttribute(1, nameof(TbSlider<int?>.Label), "Price");
                builder.AddAttribute(2, nameof(TbSlider<int?>.ValueExpression), (Expression<Func<int?>>)(() => Price));
                builder.AddAttribute(3, nameof(TbSlider<int?>.Required), true);
                builder.AddAttribute(4, nameof(TbSlider<int?>.Min), 40m);
                builder.AddAttribute(5, nameof(TbSlider<int?>.Max), 40m);
                builder.CloseComponent();
            })));

        Assert.True(editContext.Validate());
    }

    public int? Price { get; set; }

    [Fact]
    public void Render_ShouldThrow_WhenTheMaxIsPastTheTypesRange()
    {
        Assert.Throws<InvalidOperationException>(() => Render<TbSlider<byte>>(parameters => parameters
            .Add(slider => slider.Max, 300)));
    }

    [Fact]
    public void Render_ShouldThrow_WhenTheValueIsntANumber()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbSlider<string>>(parameters => parameters
            .Add(slider => slider.AriaLabel, "Distance")));

        Assert.Equal("TbSlider \"Distance\" needs a number type, not String.", error.Message);
    }

    [Fact]
    public void Render_ShouldDescribeTheValueTheThumbShows_WhenTheValueIsOutOfRangeOrEmpty()
    {
        var past = RenderSlider(150, formatter: value => $"{value}%");
        var empty = Render<TbSlider<int?>>(parameters => parameters.Add(slider => slider.Min, 10)
            .Add(slider => slider.ValueFormatter, value => $"{value}%"));

        Assert.Equal("100%", past.Find("input").GetAttribute("aria-valuetext"));
        Assert.Equal("10%", empty.Find("input").GetAttribute("aria-valuetext"));
    }

    [Fact]
    public void Render_ShouldDescribeEachThumbWithTheFormatter_WhenARangeSliderHasOne()
    {
        var cut = Render<TbRangeSlider<int>>(parameters => parameters.Add(slider => slider.Max, 4000)
            .Add(slider => slider.Value, new SliderRange<int>(800, 2400))
            .Add(slider => slider.ValueFormatter, value => $"{value} m"));

        Assert.Equal(["800 m", "2400 m"], cut.FindAll("input").Select(input => input.GetAttribute("aria-valuetext")));
    }

    [Fact]
    public void Change_ShouldRaiseOnValueCommittedWithTheWholeRange_WhenAThumbIsLetGo()
    {
        var committed = new List<SliderRange<int>>();
        var cut = Render<TbRangeSlider<int>>(parameters => parameters.Add(slider => slider.Max, 4000)
            .Add(slider => slider.Value, new SliderRange<int>(800, 2400))
            .Add(slider => slider.OnValueCommitted, (SliderRange<int> range) => committed.Add(range)));

        cut.Find("[data-part=end-thumb]").Input("3000");
        cut.Find("[data-part=end-thumb]").Change("3000");

        Assert.Equal([new SliderRange<int>(800, 3000)], committed);
    }

    [Fact]
    public void Render_ShouldNameEachThumbByTheLabelAndItsEnd_WhenARangeSlider()
    {
        var cut = RenderRange(new(800, 2400));

        var start = cut.Find("[data-part=start-thumb]");
        var end = cut.Find("[data-part=end-thumb]");
        Assert.Equal(["800", "2400"], new[] { start, end }.Select(input => input.GetAttribute("value")));
        Assert.Equal(["Elevation", "Minimum"], start.GetAttribute("aria-labelledby")!.Split(' ')
            .Select(id => cut.Find($"#{id}").TextContent.Trim()));
        Assert.Equal(["Elevation.Start", "Elevation.End"],
            new[] { start, end }.Select(input => input.GetAttribute("name")));
    }

    [Fact]
    public void Labels_ShouldNameTheThumbs_WhenGiven()
    {
        var cut = Render<TbRangeSlider<int>>(parameters => parameters.Add(slider => slider.Label, "Price")
            .Add(slider => slider.Labels, new RangeSliderLabels { Start = "From", End = "To" }));

        var start = cut.Find("[data-part=start-thumb]");
        var end = cut.Find("[data-part=end-thumb]");
        Assert.Equal("From", cut.Find($"#{start.GetAttribute("aria-labelledby")!.Split(' ')[1]}").TextContent);
        Assert.Equal("To", cut.Find($"#{end.GetAttribute("aria-labelledby")!.Split(' ')[1]}").TextContent);
    }

    [Fact]
    public void Input_ShouldStopAThumbAtTheOther_WhenItIsDraggedPastIt()
    {
        var cut = RenderRange(new(800, 2400));

        cut.Find("[data-part=start-thumb]").Input("3000");
        Assert.Equal(new SliderRange<int>(2400, 2400), Elevation);
        cut.Find("[data-part=end-thumb]").Input("100");

        Assert.Equal(new SliderRange<int>(2400, 2400), Elevation);
    }

    [Fact]
    public void Render_ShouldLeaveThePointerToTheScript_WhenBothThumbsShareAValue()
    {
        var cut = RenderRange(new(2000, 2000));

        Assert.Contains("tb-slider__input--shared", cut.Find("[data-part=start-thumb]").ClassList);
        Assert.Contains("tb-slider__input--shared", cut.Find("[data-part=end-thumb]").ClassList);
    }

    [Theory]
    [InlineData(Size.Small, "tb-slider--small")]
    [InlineData(Size.Large, "tb-slider--large")]
    public void Render_ShouldMarkTheSize_WhenGivenASize(Size size, string modifier)
    {
        var cut = RenderSlider(50);
        var range = RenderRange(new(500, 1500));

        cut.Render(parameters => parameters.Add(slider => slider.Size, size));
        range.Render(parameters => parameters.Add(slider => slider.Size, size));

        Assert.Contains(modifier, cut.Find(".tb-slider").ClassList);
        Assert.Contains(modifier, range.Find(".tb-slider").ClassList);
    }

    [Fact]
    public void Render_ShouldMarkEveryThumbVertical_WhenVertical()
    {
        var cut = RenderSlider(50);
        var range = RenderRange(new(500, 1500));
        Assert.Null(cut.Find("input").GetAttribute("aria-orientation"));

        cut.Render(parameters => parameters.Add(slider => slider.Vertical, true));
        range.Render(parameters => parameters.Add(slider => slider.Vertical, true));

        Assert.Equal(["vertical", "vertical", "vertical"], cut.FindAll("input").Concat(range.FindAll("input"))
            .Select(input => input.GetAttribute("aria-orientation")));
        Assert.Contains("tb-slider--vertical", cut.Find(".tb-slider").ClassList);
        Assert.Contains("tb-slider--vertical", range.Find(".tb-slider").ClassList);
    }

    [Fact]
    public async Task Sliding_ShouldReachTheSlider_WhenItRendersBetweenATestReadingTheThumbAndRaisingItsEvents()
    {
        var committed = new List<int>();
        var cut = RenderSlider(40, onCommit: committed.Add);
        var input = cut.Find("input");
        var slid = HandlerIds.Read(input, "oninput");
        var changed = HandlerIds.Read(input, "onchange");

        // Stands in for a background continuation rendering the slider after the test has read its handler ids.
        cut.Render();
        await HandlerIds.DispatchAsync(Renderer, slid, cut.ComponentId, "75", new ChangeEventArgs { Value = "75" });
        cut.Render();
        await HandlerIds.DispatchAsync(Renderer, changed, cut.ComponentId, "75", new ChangeEventArgs { Value = "75" });

        Assert.Equal(75, Brightness);
        Assert.Equal([75], committed);
    }

    [Fact]
    public async Task Sliding_ShouldReachEachThumb_WhenTheRangeSliderRendersBetweenATestReadingItAndRaisingItsEvents()
    {
        var cut = RenderRange(new(1000, 3000));
        var start = HandlerIds.Read(cut.Find("[data-part=start-thumb]"), "oninput");
        var end = HandlerIds.Read(cut.Find("[data-part=end-thumb]"), "oninput");

        // Stands in for a background continuation rendering the slider after the test has read its handler ids.
        cut.Render();
        await HandlerIds.DispatchAsync(Renderer, start, cut.ComponentId, "500", new ChangeEventArgs { Value = "500" });
        cut.Render();
        await HandlerIds.DispatchAsync(Renderer, end, cut.ComponentId, "3500", new ChangeEventArgs { Value = "3500" });

        Assert.Equal(new SliderRange<int>(500, 3500), Elevation);
    }

    private IRenderedComponent<TbSlider<int>> RenderSlider(int value, Action<int>? onCommit = null,
        Func<int, string>? formatter = null)
    {
        Brightness = value;
        return Render<TbSlider<int>>(parameters => parameters
            .Add(slider => slider.Label, "Brightness")
            .Add(slider => slider.Step, 5)
            .Add(slider => slider.ShowValue, true)
            .Add(slider => slider.ValueFormatter, formatter)
            .Add(slider => slider.Value, value)
            .Add(slider => slider.ValueChanged, (int next) => Brightness = next)
            .Add(slider => slider.OnValueCommitted, (int next) => onCommit?.Invoke(next))
            .Add(slider => slider.ValueExpression, (Expression<Func<int>>)(() => Brightness)));
    }

    private IRenderedComponent<TbRangeSlider<int>> RenderRange(SliderRange<int> value)
    {
        Elevation = value;
        return Render<TbRangeSlider<int>>(parameters => parameters
            .Add(slider => slider.Label, "Elevation")
            .Add(slider => slider.Max, 4000)
            .Add(slider => slider.Step, 100)
            .Add(slider => slider.Value, value)
            .Add(slider => slider.ValueChanged, (SliderRange<int> next) => Elevation = next)
            .Add(slider => slider.ValueExpression, (Expression<Func<SliderRange<int>>>)(() => Elevation)));
    }
}
