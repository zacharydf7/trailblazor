using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// The color classes a chart's series take, and what marks a series past the theme's eight colors.
public class TbChartColorTests : BunitContext
{
    private static readonly Month[] Months = [new("Jan", 10), new("Feb", 20), new("Mar", 40)];

    public TbChartColorTests() => this.AddTrailblazor();

    private sealed record Month(string Name, int Hikers);

    [Fact]
    public void Render_ShouldMarkSeriesNineAndTenAsRepeats_WhenALineChartHasTenSeries()
    {
        var cut = RenderChart(Enumerable.Range(1, 10).Select(number => Series<TbLineSeries<Month>>($"Hut {number}"))
            .ToArray());

        Assert.Equal([.. Enumerable.Range(1, 8).Select(slot => $"tb-chart__line tb-chart__series--{slot}"),
            "tb-chart__line tb-chart__series--1 tb-chart__series--repeat",
            "tb-chart__line tb-chart__series--2 tb-chart__series--repeat"],
            cut.FindAll("svg.tb-chart__lines > path").Select(line => line.ClassName));
        // The markers and the legend's keys are drawn as their lines are.
        Assert.Equal("tb-chart__series--2 tb-chart__series--repeat",
            cut.FindAll("svg.tb-chart__marks > g:not([data-series])")[9].ClassName);
        Assert.Equal(["tb-chart__line tb-chart__series--8",
            "tb-chart__line tb-chart__series--1 tb-chart__series--repeat"],
            cut.FindAll("[data-part=legend] line").Skip(7).Take(2).Select(key => key.ClassName));
    }

    [Fact]
    public void Render_ShouldMarkTheBarsAndKeyOfTheNinthSeriesAsARepeat_WhenGivenNineBarSeries()
    {
        var cut = RenderChart(Enumerable.Range(1, 9).Select(number => Series<TbBarSeries<Month>>($"Hut {number}"))
            .ToArray());

        const string repeat = "tb-chart__series--1 tb-chart__series--repeat";
        Assert.Equal(repeat, cut.Find("g[data-series='Hut 9']").ClassName);
        Assert.Equal($"tb-chart__key {repeat}", cut.FindAll("[data-part=legend] svg")[8].ClassName);
        Assert.Equal("tb-chart__series--8", cut.Find("g[data-series='Hut 8']").ClassName);
    }

    [Fact]
    public void Render_ShouldNotMarkASeriesAsARepeat_WhenItHasAToneOrAColorOfItsOwn()
    {
        var series = Enumerable.Range(1, 8).Select(number => Series<TbBarSeries<Month>>($"Hut {number}"))
            .Append(Series<TbBarSeries<Month>>("Hut 9", Tone.Info))
            .Append(Series<TbBarSeries<Month>>("Hut 10", color: "var(--tb-chart-sequential-9)")).ToArray();

        var cut = RenderChart(series);

        Assert.Equal(("tb-chart__series--1 tb-chart__tone--info", "tb-chart__series--2"),
            (cut.Find("g[data-series='Hut 9']").ClassName, cut.Find("g[data-series='Hut 10']").ClassName));
        Assert.Empty(cut.FindAll(".tb-chart__series--repeat"));
    }

    [Fact]
    public void Render_ShouldMarkTheNinthScatterSeriesAsARepeat_WhenGiven()
    {
        var cut = RenderChart(Enumerable.Range(1, 9).Select(number => Series<TbScatterSeries<Month>>($"Hut {number}"))
            .ToArray());

        Assert.Equal("tb-chart__series--1 tb-chart__series--repeat", cut.Find("g[data-series='Hut 9']").ClassName);
        Assert.Equal("tb-chart__series--1", cut.Find("g[data-series='Hut 1']").ClassName);
    }

    private IRenderedComponent<TbChart<Month>> RenderChart(RenderFragment[] content) =>
        Render<TbChart<Month>>(parameters => parameters.Add(chart => chart.Items, Months)
            .Add(chart => chart.X, month => month.Name).Add(chart => chart.Title, "Hikers by hut")
            .Add(chart => chart.ChildContent, builder =>
            {
                foreach (var one in content)
                {
                    one(builder);
                }
            }));

    private static readonly Func<Month, object?> Hikers = month => month.Hikers;

    private static RenderFragment Series<TSeries>(string name, Tone? tone = null, string? color = null)
        where TSeries : TbChartSeries<Month> => builder =>
    {
        builder.OpenComponent<TSeries>(0);
        builder.SetKey(name);
        builder.AddComponentParameter(1, nameof(TbChartSeries<Month>.Name), name);
        builder.AddComponentParameter(2, nameof(TbChartSeries<Month>.Value), Hikers);
        builder.AddComponentParameter(3, nameof(TbChartSeries<Month>.Tone), tone);
        builder.AddComponentParameter(4, nameof(TbChartSeries<Month>.Color), color);
        builder.CloseComponent();
    };
}
