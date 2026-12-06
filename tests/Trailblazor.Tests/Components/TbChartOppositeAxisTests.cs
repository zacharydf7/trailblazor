using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// A second value axis, on the side opposite the first, for a count beside its share or one measure in two units.
public class TbChartOppositeAxisTests : BunitContext
{
    private static readonly Cause[] Causes = [new("Late", 30, 0.5), new("Damaged", 15, 0.75), new("Lost", 15, 1)];

    // The first value axis's labels, beside the plot's start.
    private const string FirstColumn = ".tb-chart__y:not(.tb-chart__y--opposite)";

    public TbChartOppositeAxisTests()
    {
        this.AddTrailblazor();
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
    }

    private sealed record Cause(string Name, int Count, double Share);

    [Fact]
    public void Axes_ShouldEachPickTheirOwnRoundValues_WhenASeriesReadsAgainstTheOppositeAxis()
    {
        var cut = RenderPareto();

        Assert.Equal(["0", "5", "10", "15", "20", "25", "30"], Labels(cut, FirstColumn));
        Assert.Equal(["50%", "60%", "70%", "80%", "90%", "100%"], Labels(cut, ".tb-chart__y--opposite"));
        // Grid lines follow the first axis only.
        Assert.Equal(7, cut.FindAll("line.tb-chart__grid").Count);
        // 30 is the first axis's top and 15 its middle; 50% is the second axis's bottom and 100% its top.
        Assert.Equal("1667,0 5000,5000 8333,5000",
            cut.Find("g[data-series='Complaints']").GetAttribute("data-points"));
        Assert.Equal("1667,10000 5000,5000 8333,0",
            cut.Find("path[data-series='Cumulative share']").GetAttribute("data-points"));
        Assert.Contains("tb-chart__body--opposite", cut.Find(".tb-chart__body").ClassName);
    }

    [Fact]
    public void Table_ShouldNameEachSeriesAxisInItsHeading_WhenTheChartHasTwoValueAxes()
    {
        var cut = RenderPareto();

        Assert.Equal(["Cause", "Complaints (Count)", "Cumulative share (Share of complaints)"],
            cut.FindAll("[data-part=table] thead th").Select(heading => heading.TextContent));
        var chart = cut.Tb().Chart("Complaints by cause");
        Assert.Equal(["Complaints", "Cumulative share"], chart.Series);
        Assert.Equal(("30", "75%"), (chart.Value("Complaints", "Late"), chart.Value("Cumulative share", "Damaged")));
    }

    [Fact]
    public void Points_ShouldBeNamedWithTheirSeriesAxisAndFormattedValues_WhenTheChartHasTwoValueAxes()
    {
        var cut = RenderPareto();

        var bars = cut.Find("g[data-series='Complaints']");
        Assert.Equal(("Complaints (Count)", "30\n15\n15"), (bars.GetAttribute("data-heading"),
            bars.GetAttribute("data-values")));
        var line = cut.Find("path[data-series='Cumulative share']");
        Assert.Equal(("Cumulative share (Share of complaints)", "50%\n75%\n100%"), (line.GetAttribute("data-heading"),
            line.GetAttribute("data-values")));
    }

    [Fact]
    public void Render_ShouldKeepTheSeriesNamesAlone_WhenTheChartHasOneValueAxis()
    {
        var cut = RenderChart(builder =>
        {
            Axis(builder, "Count", false);
            Series<TbBarSeries<Cause>>(builder, "Complaints", cause => cause.Count, false);
        });

        Assert.Null(cut.Find("g[data-series='Complaints']").GetAttribute("data-heading"));
        Assert.Equal("Complaints", cut.Find("[data-part=table] thead th:last-child").TextContent);
        Assert.Empty(cut.FindAll("[data-part=opposite-y-title], .tb-chart__y--opposite, .tb-chart__axis-keys"));
    }

    [Fact]
    public void Titles_ShouldShowTheKeysOfTheSeriesThatReadAgainstThem_WhenTheChartHasTwoValueAxes()
    {
        var cut = RenderPareto();

        var first = cut.Find("[data-part=y-title]");
        Assert.Equal("Count", first.TextContent);
        Assert.Contains("tb-chart__series--1", Assert.Single(first.QuerySelectorAll(".tb-chart__key")).ClassName);
        var second = cut.Find("[data-part=opposite-y-title]");
        Assert.Equal("Share of complaints", second.TextContent);
        Assert.Contains("tb-chart__series--2", Assert.Single(second.QuerySelectorAll(".tb-chart__key line"))
            .ClassName);
    }

    [Fact]
    public void Titles_ShouldLeaveOutTheKeyOfAHiddenSeries_WhenTheChartHasTwoValueAxes()
    {
        var cut = RenderPareto(hideShare: true);

        Assert.Empty(cut.FindAll("[data-part=opposite-y-title] .tb-chart__key"));
        Assert.Single(cut.FindAll("[data-part=y-title] .tb-chart__key"));
    }

    [Fact]
    public void Axis_ShouldRunBetweenItsOwnEnds_WhenNoSeriesReadsAgainstIt()
    {
        // One measure in two units: 0 to 40 °C is 32 to 104 °F.
        var cut = RenderChart(builder =>
        {
            Axis(builder, "°C", false, min: 0, max: 40);
            Axis(builder, "°F", true, min: 32, max: 104);
            Series<TbLineSeries<Cause>>(builder, "High", cause => cause.Count, false);
        });

        Assert.Equal(["40", "60", "80", "100"], Labels(cut, ".tb-chart__y--opposite"));
        // 50 °F is 10 °C, a quarter of the way up the plot.
        Assert.Equal("top: 75%", cut.FindAll($"{FirstColumn} > span:not(.tb-chart__y-sizer)")[1].GetAttribute("style"));
        Assert.Empty(cut.FindAll("[data-part=opposite-y-title] .tb-chart__key"));
        Assert.Equal("High (°C)", cut.Find("[data-part=table] thead th:last-child").TextContent);
    }

    [Theory]
    [InlineData(null, "Share")]
    [InlineData("Count", null)]
    [InlineData("Count", " ")]
    public void Chart_ShouldThrow_WhenEitherOfTwoValueAxesHasNoTitle(string? first, string? second)
    {
        var error = Assert.Throws<InvalidOperationException>(() => RenderChart(builder =>
        {
            Axis(builder, first, false);
            Axis(builder, second, true);
            Series<TbBarSeries<Cause>>(builder, "Complaints", cause => cause.Count, false);
            Series<TbLineSeries<Cause>>(builder, "Cumulative share", cause => cause.Share, true);
        }));

        Assert.Contains("needs a TbYAxis on each side, each with a Title", error.Message);
    }

    [Fact]
    public void Chart_ShouldThrow_WhenAnOppositeAxisHasNoFirstAxisBesideIt()
    {
        var error = Assert.Throws<InvalidOperationException>(() => RenderChart(builder =>
        {
            Axis(builder, "Share", true);
            Series<TbBarSeries<Cause>>(builder, "Complaints", cause => cause.Count, false);
            Series<TbLineSeries<Cause>>(builder, "Cumulative share", cause => cause.Share, true);
        }));

        Assert.Contains("needs a TbYAxis on each side", error.Message);
    }

    [Fact]
    public void Chart_ShouldThrow_WhenASeriesIsOnTheOppositeAxisAndThereIsNone()
    {
        var error = Assert.Throws<InvalidOperationException>(() => RenderChart(builder =>
            Series<TbLineSeries<Cause>>(builder, "Cumulative share", cause => cause.Share, true)));

        Assert.Equal("\"Cumulative share\" is OnOppositeAxis, and the chart has no TbYAxis that is Opposite.",
            error.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Chart_ShouldThrow_WhenAnAxisNoSeriesReadsAgainstHasNoEnds(bool opposite)
    {
        var error = Assert.Throws<InvalidOperationException>(() => RenderChart(builder =>
        {
            Axis(builder, "Count", false, max: opposite ? null : 40);
            Axis(builder, "Share", true);
            Series<TbLineSeries<Cause>>(builder, "Line", cause => cause.Share, !opposite);
        }));

        Assert.Equal($"The TbYAxis \"{(opposite ? "Share" : "Count")}\" has no series that reads against it, so it "
            + "needs a Min and a Max.", error.Message);
    }

    [Fact]
    public void Chart_ShouldThrow_WhenItStacksAndHasBarsOnTheOppositeAxis()
    {
        var error = Assert.Throws<InvalidOperationException>(() => RenderChart(builder =>
        {
            Axis(builder, "Count", false);
            Axis(builder, "Share", true);
            Series<TbBarSeries<Cause>>(builder, "Complaints", cause => cause.Count, false);
            Series<TbBarSeries<Cause>>(builder, "Share", cause => cause.Share, true);
        }, stacked: true));

        Assert.Equal("A TbChart that stacks its series keeps its bars and areas on its first axis, so \"Share\" can't "
            + "be OnOppositeAxis.", error.Message);
    }

    [Fact]
    public void HorizontalChart_ShouldPutTheOppositeAxisInARowOverThePlot_WhenItHasTwoValueAxes()
    {
        var cut = RenderChart(builder =>
        {
            Axis(builder, "Count", false);
            Axis(builder, "Share", true, format: "P0");
            Series<TbBarSeries<Cause>>(builder, "Complaints", cause => cause.Count, false);
            Series<TbBarSeries<Cause>>(builder, "Cumulative share", cause => cause.Share, true);
        }, horizontal: true);

        Assert.Equal(["0%", "20%", "40%", "60%", "80%", "100%"],
            cut.FindAll(".tb-chart__x-row--opposite .tb-chart__x > span").Select(label => label.TextContent.Trim()));
        Assert.Equal("0", cut.FindAll(".tb-chart__x-row:not(.tb-chart__x-row--opposite) .tb-chart__x > span")[0]
            .TextContent.Trim());
        // Each bar runs along its own axis: 30 is the first axis's end, and 75% three quarters along the second.
        Assert.Equal(("100%", "75%"), (cut.FindAll("g[data-series='Complaints'] rect")[0].GetAttribute("width"),
            cut.FindAll("g[data-series='Cumulative share'] rect")[1].GetAttribute("width")));
        Assert.Equal(("Share", "Count"), (cut.Find("[data-part=opposite-y-title]").TextContent,
            cut.Find("[data-part=y-title]").TextContent));
        Assert.Single(cut.FindAll("[data-part=y-title] .tb-chart__key"));
    }

    [Fact]
    public void Axes_ShouldLeaveAGapOnlyOnTheLogarithmicOne_WhenAValueIsZero()
    {
        var cut = RenderChart(builder =>
        {
            Axis(builder, "Count", false);
            Axis(builder, "Count, logarithmic", true, log: true);
            Series<TbLineSeries<Cause>>(builder, "Linear", cause => cause.Name == "Late" ? 0 : cause.Count, false);
            Series<TbLineSeries<Cause>>(builder, "Logarithmic", cause => cause.Name == "Late" ? 0 : cause.Count, true);
        });

        // The zero keeps its place at the bottom of the first axis, and has none on the logarithmic second axis.
        Assert.Equal(("1667,10000", "-"), (Points(cut, "Linear")[0], Points(cut, "Logarithmic")[0]));
    }

    [Fact]
    public void OppositeAxis_ShouldRunFromTheTopDown_WhenItIsReversed()
    {
        var cut = RenderChart(builder =>
        {
            Axis(builder, "Count", false);
            Axis(builder, "Share of complaints", true, format: "P0", reversed: true);
            Series<TbBarSeries<Cause>>(builder, "Complaints", cause => cause.Count, false);
            Series<TbLineSeries<Cause>>(builder, "Cumulative share", cause => cause.Share, true);
        });

        Assert.Equal(("top: 0%", "top: 100%"), (Tops(cut, ".tb-chart__y--opposite")[0], Tops(cut, FirstColumn)[0]));
        // 50% is the reversed axis's top and 100% its bottom.
        Assert.Equal("1667,0 5000,5000 8333,10000", string.Join(' ', Points(cut, "Cumulative share")));
    }

    [Fact]
    public void Chart_ShouldDrawOneValueAxis_WhenItsOppositeAxisMovesToTheFirstSide()
    {
        var moved = false;
        var cut = RenderChart(builder =>
        {
            Axis(builder, "Count", false);
            Axis(builder, "Share", !moved, min: 0, max: 1);
            Series<TbBarSeries<Cause>>(builder, "Complaints", cause => cause.Count, false);
        });

        moved = true;
        cut.Render();

        Assert.Empty(cut.FindAll("[data-part=opposite-y-title], .tb-chart__y--opposite"));
        Assert.Equal("Share", cut.Find("[data-part=y-title]").TextContent);
        Assert.Null(cut.Find("g[data-series='Complaints']").GetAttribute("data-heading"));
    }

    [Fact]
    public void Headings_ShouldUseTheAppsWording_WhenItRewordsSeriesOnAxis()
    {
        var cut = RenderPareto();

        cut.Render(parameters => parameters.Add(chart => chart.Labels, new ChartLabels { SeriesOnAxis = "{1}: {0}" }));

        Assert.Equal("Count: Complaints", cut.Find("[data-part=table] thead th:nth-child(2)").TextContent);
        Assert.Equal("Share of complaints: Cumulative share",
            cut.Find("path[data-series='Cumulative share']").GetAttribute("data-heading"));
    }

    [Fact]
    public void StackedChart_ShouldDrawALineAgainstTheOppositeAxis_WhenItsBarsStayOnTheFirst()
    {
        var cut = RenderChart(builder =>
        {
            Axis(builder, "Count", false);
            Axis(builder, "Share of complaints", true, format: "P0");
            Series<TbBarSeries<Cause>>(builder, "Complaints", cause => cause.Count, false);
            Series<TbBarSeries<Cause>>(builder, "Returns", cause => cause.Count, false);
            Series<TbLineSeries<Cause>>(builder, "Cumulative share", cause => cause.Share, true);
        }, stacked: true);

        Assert.Equal(["0", "10", "20", "30", "40", "50", "60"], Labels(cut, FirstColumn));
        Assert.Equal("1667,10000 5000,5000 8333,0", string.Join(' ', Points(cut, "Cumulative share")));
    }

    private static List<string> Labels(IRenderedComponent<TbChart<Cause>> cut, string column) =>
        [.. cut.FindAll($"{column} > span:not(.tb-chart__y-sizer)").Select(label => label.TextContent)];

    private static List<string> Tops(IRenderedComponent<TbChart<Cause>> cut, string column) =>
        [.. cut.FindAll($"{column} > span:not(.tb-chart__y-sizer)").Select(label => label.GetAttribute("style")!)];

    private static string[] Points(IRenderedComponent<TbChart<Cause>> cut, string series) =>
        cut.Find($"[data-series='{series}']").GetAttribute("data-points")!.Split(' ');

    private IRenderedComponent<TbChart<Cause>> RenderPareto(bool hideShare = false) => RenderChart(builder =>
    {
        Axis(builder, "Count", false, format: "N0");
        Axis(builder, "Share of complaints", true, format: "P0");
        Series<TbBarSeries<Cause>>(builder, "Complaints", cause => cause.Count, false);
        Series<TbLineSeries<Cause>>(builder, "Cumulative share", cause => cause.Share, true, hideShare);
    });

    private IRenderedComponent<TbChart<Cause>> RenderChart(RenderFragment content, bool stacked = false,
        bool horizontal = false) =>
        Render<TbChart<Cause>>(parameters => parameters.Add(chart => chart.Items, Causes)
            .Add(chart => chart.X, cause => cause.Name).Add(chart => chart.Title, "Complaints by cause")
            .Add(chart => chart.Horizontal, horizontal)
            .Add(chart => chart.Stacking, stacked ? ChartStacking.Stacked : ChartStacking.None)
            .Add(chart => chart.ChildContent, builder =>
            {
                builder.OpenComponent<TbXAxis>(0);
                builder.AddComponentParameter(1, nameof(TbXAxis.Title), "Cause");
                builder.CloseComponent();
                builder.AddContent(2, content);
            }));

    private static void Axis(RenderTreeBuilder builder, string? title, bool opposite, string? format = null,
        double? min = null, double? max = null, bool log = false, bool reversed = false)
    {
        builder.OpenComponent<TbYAxis>(10);
        builder.AddComponentParameter(11, nameof(TbYAxis.Title), title);
        builder.AddComponentParameter(12, nameof(TbYAxis.Opposite), opposite);
        builder.AddComponentParameter(13, nameof(TbYAxis.Format), format);
        builder.AddComponentParameter(14, nameof(TbYAxis.Min), min);
        builder.AddComponentParameter(15, nameof(TbYAxis.Max), max);
        builder.AddComponentParameter(16, nameof(TbYAxis.Logarithmic), log);
        builder.AddComponentParameter(17, nameof(TbYAxis.Reversed), reversed);
        builder.CloseComponent();
    }

    private static void Series<TSeries>(RenderTreeBuilder builder, string name, Func<Cause, object?> value,
        bool opposite, bool hidden = false) where TSeries : TbChartSeries<Cause>
    {
        builder.OpenComponent<TSeries>(20);
        builder.SetKey(name);
        builder.AddComponentParameter(21, nameof(TbChartSeries<Cause>.Name), name);
        builder.AddComponentParameter(22, nameof(TbChartSeries<Cause>.Value), value);
        builder.AddComponentParameter(23, nameof(TbChartSeries<Cause>.OnOppositeAxis), opposite);
        builder.AddComponentParameter(24, nameof(TbChartSeries<Cause>.Hidden), hidden);
        builder.CloseComponent();
    }
}
