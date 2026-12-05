using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// A value axis turned over, with its low end at the top, for measures where lower is better.
public class TbChartReversedTests : BunitContext
{
    public TbChartReversedTests()
    {
        this.AddTrailblazor();
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
    }

    [Fact]
    public void Axis_ShouldPutItsLowEndAtTheTopAndKeepItsValues_WhenReversed()
    {
        var cut = RenderChart([2, 8], min: 0, max: 10, step: 5);

        Assert.Equal(["0 0%", "5 50%", "10 100%"], Ticks(cut));
        // 2 is a fifth of the way down the plot, and 8 four fifths.
        Assert.Equal(["2000", "8000"], cut.Find("path.tb-chart__line").GetAttribute("data-points")!.Split(' ')
            .Select(point => point.Split(',')[1]));
        var chart = cut.Tb().Chart("Times");
        Assert.Equal(["2", "8"], chart.Places.Select(place => chart.Value("Time", place)));
    }

    [Fact]
    public void Bar_ShouldHangFromZeroWithItsValueUnderIt_WhenReversed()
    {
        var cut = RenderChart([5, 10], bars: true, showValues: true);

        Assert.Equal([("0%", "50%"), ("0%", "100%")], Bars(cut, "Time").Select(bar => (bar.Y, bar.Height)));
        Assert.All(Bars(cut, "Time"), bar => Assert.Equal("tb-chart__bar tb-chart__bar--bottom", bar.Class));
        Assert.All(cut.FindAll(".tb-chart__values > span"), label => Assert.Equal("below", label.GetAttribute("data-side")));
        Assert.Contains("tb-chart__body--values-low", cut.Find(".tb-chart__body").ClassName);
    }

    [Fact]
    public void Bar_ShouldRiseFromZero_WhenItsValueIsBelowZeroOnAReversedAxis()
    {
        var cut = RenderChart([-5, 5], bars: true, min: -10, max: 10);

        Assert.Equal([("25%", "25%", "tb-chart__bar tb-chart__bar--top"),
            ("50%", "25%", "tb-chart__bar tb-chart__bar--bottom")],
            Bars(cut, "Time").Select(bar => (bar.Y, bar.Height, bar.Class)));
    }

    [Fact]
    public void Area_ShouldBeFilledDownFromZero_WhenReversed()
    {
        var cut = RenderChart([5, 10], area: true, min: 0, max: 10);

        // The fill runs along the line, up to zero at the top of the plot, and back along it.
        Assert.Equal("M2500 5000l5000 5000v-10000l-5000 0z", cut.Find("path.tb-chart__area").GetAttribute("d"));
    }

    [Fact]
    public void Stack_ShouldRoundOnlyItsLowestBarAndPartTheOthers_WhenReversed()
    {
        var cut = RenderChart([2, 4], bars: true, stacked: true);

        // The stacks reach 4 and 8 on an axis from 0 to 8, so the first series ends a quarter and halfway down.
        Assert.All(Bars(cut, "Time"), bar => Assert.Equal("tb-chart__bar", bar.Class));
        Assert.All(Bars(cut, "Wait"), bar => Assert.Equal("tb-chart__bar tb-chart__bar--bottom", bar.Class));
        Assert.Equal(["25%", "50%"], cut.FindAll("line.tb-chart__gap").Select(gap => gap.GetAttribute("y1")));
    }

    [Fact]
    public void Bar_ShouldHangFromTheAxisLowEnd_WhenReversedAndLogarithmic()
    {
        var cut = RenderChart([100, 1000], bars: true, log: true);

        Assert.Equal(["10 0%", "100 50%", "1,000 100%"], Ticks(cut));
        Assert.Equal([("0%", "50%"), ("0%", "100%")], Bars(cut, "Time").Select(bar => (bar.Y, bar.Height)));
    }

    [Fact]
    public void Band_ShouldCoverTheValuesBetweenItsEnds_WhenReversed()
    {
        var cut = RenderChart([2, 8], min: 0, max: 10, references: builder => Band(builder, 2, 4));

        var band = cut.Find("rect.tb-chart__band");
        Assert.Equal(("20%", "20%"), (band.GetAttribute("y"), band.GetAttribute("height")));
    }

    [Fact]
    public void References_ShouldStartAtTheTopOrBeListedOnly_WhenAtZeroOrBelowOnAReversedLogarithmicAxis()
    {
        var cut = RenderChart([10, 1000], log: true, references: builder =>
        {
            Band(builder, 0, 100);
            builder.OpenComponent<TbReferenceLine>(30);
            builder.AddComponentParameter(31, nameof(TbReferenceLine.Name), "Floor");
            builder.AddComponentParameter(32, nameof(TbReferenceLine.Value), 0d);
            builder.CloseComponent();
        });

        // On an axis from 10 at the top to 1,000 at the bottom, a band from 0 to 100 runs from the top to halfway.
        var band = cut.Find("rect.tb-chart__band");
        Assert.Equal(("0%", "50%"), (band.GetAttribute("y"), band.GetAttribute("height")));
        Assert.Empty(cut.FindAll("line.tb-chart__reference"));
        Assert.Contains("Floor: 0", cut.Tb().Chart("Times").References);
    }

    [Fact]
    public void HorizontalBar_ShouldRunFromTheEnd_WhenReversed()
    {
        var cut = RenderChart([5, 10], bars: true, horizontal: true);

        var bar = cut.FindAll("g[data-series='Time'] rect")[0];
        Assert.Equal(("50%", "50%", "tb-chart__bar tb-chart__bar--start"),
            (bar.GetAttribute("x"), bar.GetAttribute("width"), bar.ClassName));
        var labels = cut.FindAll(".tb-chart__x > span");
        Assert.Equal([("0", "end"), ("10", "start")], new[] { labels[0], labels[^1] }
            .Select(label => (label.TextContent.Trim(), label.GetAttribute("data-edge"))));
    }

    private static List<string> Ticks(IRenderedComponent<TbChart<double>> cut) =>
        [.. cut.FindAll(".tb-chart__y > span:not(.tb-chart__y-sizer)")
            .Select(tick => $"{tick.TextContent} {tick.GetAttribute("style")!["top: ".Length..]}")];

    private static List<(string? Y, string? Height, string? Class)> Bars(IRenderedComponent<TbChart<double>> cut,
        string series) => [.. cut.FindAll($"g[data-series='{series}'] rect")
            .Select(bar => (bar.GetAttribute("y"), bar.GetAttribute("height"), bar.ClassName))];

    private static void Band(RenderTreeBuilder builder, double from, double to)
    {
        builder.OpenComponent<TbReferenceBand>(20);
        builder.AddComponentParameter(21, nameof(TbReferenceBand.Name), "Target");
        builder.AddComponentParameter(22, nameof(TbReferenceBand.From), from);
        builder.AddComponentParameter(23, nameof(TbReferenceBand.To), to);
        builder.CloseComponent();
    }

    private IRenderedComponent<TbChart<double>> RenderChart(double[] values, bool bars = false, double? min = null,
        double? max = null, double? step = null, bool log = false, bool stacked = false, bool horizontal = false,
        bool showValues = false, RenderFragment? references = null, bool area = false) =>
        Render<TbChart<double>>(parameters => parameters.Add(chart => chart.Items, values)
            .Add(chart => chart.X, value => Array.IndexOf(values, value).ToString(CultureInfo.InvariantCulture))
            .Add(chart => chart.Title, "Times").Add(chart => chart.Horizontal, horizontal)
            .Add(chart => chart.Stacking, stacked ? ChartStacking.Stacked : ChartStacking.None)
            .Add(chart => chart.ChildContent, builder =>
            {
                builder.OpenComponent<TbYAxis>(0);
                builder.AddComponentParameter(1, nameof(TbYAxis.Reversed), true);
                builder.AddComponentParameter(2, nameof(TbYAxis.Logarithmic), log);
                builder.AddComponentParameter(3, nameof(TbYAxis.Min), min);
                builder.AddComponentParameter(4, nameof(TbYAxis.Max), max);
                builder.AddComponentParameter(5, nameof(TbYAxis.Step), step);
                builder.CloseComponent();
                builder.AddContent(6, references);
                Series(builder, "Time", bars, showValues, area);
                if (stacked)
                {
                    Series(builder, "Wait", bars, showValues, area);
                }
            }));

    private static void Series(RenderTreeBuilder builder, string name, bool bars, bool showValues, bool area)
    {
        if (bars)
        {
            builder.OpenComponent<TbBarSeries<double>>(10);
            builder.AddComponentParameter(11, nameof(TbBarSeries<double>.ShowValues), showValues);
        }
        else if (area)
        {
            builder.OpenComponent<TbAreaSeries<double>>(10);
        }
        else
        {
            builder.OpenComponent<TbLineSeries<double>>(10);
        }

        builder.AddComponentParameter(12, nameof(TbLineSeries<double>.Name), name);
        builder.AddComponentParameter(13, nameof(TbLineSeries<double>.Value), (Func<double, object?>)(value => value));
        builder.CloseComponent();
    }
}
