using System.Globalization;
using Bunit;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// The app's text for the tooltip of a chart's points and a pie's slices.
public class TbChartTooltipTests : BunitContext
{
    private static readonly Month[] Months = [new("Jan", 10, 2), new("Feb", null, 0), new("Mar", 40, 6)];

    public TbChartTooltipTests()
    {
        this.AddTrailblazor();
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
    }

    private sealed record Month(string Name, int? Completed, int Failed);

    private sealed record Hike(string Day, string Trail, int Count);

    private sealed record Pass(string Kind, double? Sold);

    private sealed record Reading(DateOnly Day, int Depth);

    [Fact]
    public void TooltipText_ShouldGetEachPointThatHasAValue_WhenGiven()
    {
        List<ChartTooltipContext<Month>> asked = [];
        var cut = RenderChart(point =>
        {
            asked.Add(point);
            return point.Value == 0 ? null : $"{point.Text} jobs in {point.Place}";
        });

        // February has no completed jobs to write, and its text for the failed ones is the app's null.
        Assert.Equal([
            new(Months[0], "Jan", "Jan", "Completed", 10, "10"), new(Months[2], "Mar", "Mar", "Completed", 40, "40"),
            new(Months[0], "Jan", "Jan", "Failed", 2, "2"), new(Months[1], "Feb", "Feb", "Failed", 0, "0"),
            new(Months[2], "Mar", "Mar", "Failed", 6, "6"),
        ], asked.Distinct());
        Assert.Equal("[\"10 jobs in Jan\",null,\"40 jobs in Mar\"]",
            cut.Find("g[data-series='Completed']").GetAttribute("data-tooltips"));
        var chart = cut.Tb().Chart();
        Assert.Equal(["2 jobs in Jan", null, "6 jobs in Mar"], Months.Select(month => chart.TooltipText("Failed",
            month.Name)));
        Assert.Null(chart.TooltipText("Completed", "Feb"));
        // The data table still writes the values.
        Assert.Equal("10", chart.Value("Completed", "Jan"));
    }

    [Fact]
    public void TooltipText_ShouldKeepQuotesTagsAndLineBreaks_WhenTheTextHasThem()
    {
        const string text = "Said \"<b>busy</b>\"\nall month & more";

        var chart = RenderChart(_ => text).Tb().Chart();

        Assert.Equal(text, chart.TooltipText("Completed", "Jan"));
    }

    [Fact]
    public void TooltipText_ShouldGetTheItemsXAsGivenAndItsPlaceAsWritten_WhenXIsADate()
    {
        Reading[] readings = [new(new(2026, 6, 1), 12)];
        List<ChartTooltipContext<Reading>> asked = [];

        Render<TbChart<Reading>>(parameters => parameters.Add(chart => chart.Items, readings)
            .Add(chart => chart.X, reading => reading.Day).Add(chart => chart.Title, "Snow depth")
            .Add(chart => chart.TooltipText, point =>
            {
                asked.Add(point);
                return null;
            })
            .Add(chart => chart.ChildContent, builder =>
            {
                builder.OpenComponent<TbBarSeries<Reading>>(0);
                builder.AddComponentParameter(1, nameof(TbBarSeries<Reading>.Name), "Depth");
                builder.AddComponentParameter(2, nameof(TbBarSeries<Reading>.Value),
                    (Func<Reading, object?>)(reading => reading.Depth));
                builder.CloseComponent();
            }));

        var point = asked.Distinct().Single();
        Assert.Equal(new DateOnly(2026, 6, 1), Assert.IsType<DateOnly>(point.X));
        Assert.Equal("6/1/2026", point.Place);
    }

    [Fact]
    public void TooltipText_ShouldReplaceHalfASurrogatePair_WhenTheTextIsCutInsideAnEmoji()
    {
        var chart = RenderChart(_ => "a\uD83D").Tb().Chart();

        Assert.Equal("a�", chart.TooltipText("Completed", "Jan"));
    }

    [Fact]
    public void TooltipText_ShouldGetTheItemOfEachSplitSeries_WhenASeriesHasASplitBy()
    {
        Hike[] hikes = [new("Mon", "Lake", 3), new("Mon", "Ridge", 5), new("Tue", "Ridge", 7)];
        List<ChartTooltipContext<Hike>> asked = [];

        var cut = Render<TbChart<Hike>>(parameters => parameters.Add(chart => chart.Items, hikes)
            .Add(chart => chart.X, hike => hike.Day).Add(chart => chart.Title, "Hikers by trail")
            .Add(chart => chart.TooltipText, point =>
            {
                asked.Add(point);
                return $"{point.Item.Count} on the {point.Item.Trail} trail";
            })
            .Add(chart => chart.ChildContent, builder =>
            {
                builder.OpenComponent<TbLineSeries<Hike>>(0);
                builder.AddComponentParameter(1, nameof(TbLineSeries<Hike>.SplitBy), (Func<Hike, object?>)(hike =>
                    hike.Trail));
                builder.AddComponentParameter(2, nameof(TbLineSeries<Hike>.Value), (Func<Hike, object?>)(hike =>
                    hike.Count));
                builder.CloseComponent();
            }));

        // Monday's Ridge hike is the second item at its place, and the Lake trail has none on Tuesday.
        Assert.Equal([new(hikes[0], "Mon", "Mon", "Lake", 3, "3"), new(hikes[1], "Mon", "Mon", "Ridge", 5, "5"),
            new(hikes[2], "Tue", "Tue", "Ridge", 7, "7")], asked.Distinct().OrderBy(point => point.Item.Count));
        var chart = cut.Tb().Chart();
        Assert.Equal(("5 on the Ridge trail", null), (chart.TooltipText("Ridge", "Mon"),
            chart.TooltipText("Lake", "Tue")));
    }

    [Fact]
    public void TooltipText_ShouldGiveNoText_WhenTheChartHasNoTooltipTextOrTheSeriesIsHidden()
    {
        var plain = RenderChart(null);
        var hidden = RenderChart(point => point.Text, hidden: true);

        Assert.Empty(plain.FindAll("[data-tooltips]"));
        Assert.Null(plain.Tb().Chart().TooltipText("Completed", "Jan"));
        Assert.Null(hidden.Tb().Chart().TooltipText("Completed", "Jan"));
        Assert.Equal("2", hidden.Tb().Chart().TooltipText("Failed", "Jan"));
        Assert.Throws<InvalidOperationException>(() => plain.Tb().Chart().TooltipText("Completed", "Apr"));
    }

    [Fact]
    public void TooltipText_ShouldGetEachSliceWithItsValueAndShare_WhenGivenOnAPie()
    {
        Pass[] passes = [new("Day", 500), new("Week", 300), new("Hut", 0), new("Season", 200)];
        List<ChartTooltipContext<Pass>> asked = [];

        var cut = Render<TbPieChart<Pass>>(parameters => parameters.Add(chart => chart.Items, passes)
            .Add(chart => chart.Label, pass => pass.Kind).Add(chart => chart.Value, pass => pass.Sold)
            .Add(chart => chart.Title, "Passes sold").Add(chart => chart.TooltipText, slice =>
            {
                asked.Add(slice);
                return $"{slice.Value:N0} {slice.Place} passes";
            }));

        // A hut pass sold none, so it has no slice and no text.
        Assert.Equal([new(passes[0], "Day", "Day", "Day", 500, "500 (50%)"),
            new(passes[1], "Week", "Week", "Week", 300, "300 (30%)"),
            new(passes[3], "Season", "Season", "Season", 200, "200 (20%)")], asked.Distinct());
        var pie = cut.Tb().PieChart();
        Assert.Equal(["500 Day passes", "300 Week passes", null, "200 Season passes"],
            passes.Select(pass => pie.TooltipText(pass.Kind)));
        Assert.Equal("500", pie.Value("Day"));
    }

    [Fact]
    public void TooltipText_ShouldGiveNoText_WhenThePieHasNoTooltipText()
    {
        var cut = Render<TbPieChart<Pass>>(parameters => parameters.Add(chart => chart.Items, [new Pass("Day", 5)])
            .Add(chart => chart.Label, pass => pass.Kind).Add(chart => chart.Value, pass => pass.Sold)
            .Add(chart => chart.Title, "Passes sold"));

        Assert.Empty(cut.FindAll("[data-tooltips]"));
        Assert.Null(cut.Tb().PieChart().TooltipText("Day"));
    }

    private IRenderedComponent<TbChart<Month>> RenderChart(Func<ChartTooltipContext<Month>, string?>? text,
        bool hidden = false) =>
        Render<TbChart<Month>>(parameters => parameters.Add(chart => chart.Items, Months)
            .Add(chart => chart.X, month => month.Name).Add(chart => chart.Title, "Jobs by month")
            .Add(chart => chart.TooltipText, text).Add(chart => chart.ChildContent, builder =>
            {
                builder.OpenComponent<TbBarSeries<Month>>(0);
                builder.AddComponentParameter(1, nameof(TbBarSeries<Month>.Name), "Completed");
                builder.AddComponentParameter(2, nameof(TbBarSeries<Month>.Value),
                    (Func<Month, object?>)(month => month.Completed));
                builder.AddComponentParameter(3, nameof(TbBarSeries<Month>.Hidden), hidden);
                builder.CloseComponent();
                builder.OpenComponent<TbLineSeries<Month>>(4);
                builder.AddComponentParameter(5, nameof(TbLineSeries<Month>.Name), "Failed");
                builder.AddComponentParameter(6, nameof(TbLineSeries<Month>.Value),
                    (Func<Month, object?>)(month => month.Failed));
                builder.CloseComponent();
            }));
}
