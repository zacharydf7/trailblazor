using System.Diagnostics.Metrics;
using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbStatisticTests : BunitContext
{
    public TbStatisticTests()
    {
        this.AddTrailblazor();
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
    }

    [Fact]
    public void Render_ShouldPutTheLabelOverTheValueInADescriptionList_WhenGivenAValue()
    {
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Hikers")
            .Add(statistic => statistic.Value, 12450.5));

        var list = cut.Find("dl.tb-statistic");
        Assert.Equal(["dt", "dd"], list.Children.Select(part => part.LocalName));
        Assert.Equal("Hikers", cut.Find("dt[data-part=label]").TextContent);
        // Group separators and up to two decimals, as the culture writes them.
        Assert.Equal("12,450.5", cut.Tb().Statistic("Hikers").Value);
        Assert.Null(list.GetAttribute("aria-busy"));
    }

    [Fact]
    public void Render_ShouldWriteTheValueAsTheCurrentCultureDoes_WhenGivenNoCulture()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Hikers")
            .Add(statistic => statistic.Value, 12450.5).Add(statistic => statistic.Delta, 0.125));

        Assert.Equal("12.450,5", cut.Tb().Statistic("Hikers").Value);
        Assert.Equal("up 12,5%", cut.Tb().Statistic("Hikers").Delta);
    }

    [Fact]
    public void Render_ShouldWriteTheValueAndChangeInTheirFormatsAndCulture_WhenGivenThem()
    {
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Permit sales")
            .Add(statistic => statistic.Value, 18240).Add(statistic => statistic.Format, "C0")
            .Add(statistic => statistic.Culture, CultureInfo.GetCultureInfo("de-DE"))
            .Add(statistic => statistic.Delta, -1200).Add(statistic => statistic.DeltaFormat, "C0"));

        var sales = cut.Tb().Statistic("Permit sales");
        Assert.Equal("18.240 €", sales.Value);
        // The arrow says which way it went, so the change shows without its sign.
        Assert.Equal(1200d.ToString("C0", CultureInfo.GetCultureInfo("de-DE")),
            cut.Find(".tb-statistic__change").TextContent.Trim());
        Assert.Equal("down 1.200 €", sales.Delta);
    }

    [Fact]
    public void Render_ShouldShowTextInPlaceOfTheValue_WhenGivenText()
    {
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Average hike")
            .Add(statistic => statistic.Value, 3.2).Add(statistic => statistic.Text, "3 h 12 min"));

        Assert.Equal("3 h 12 min", cut.Tb().Statistic("Average hike").Value);
    }

    [Fact]
    public void Render_ShouldShowStartAndEndAroundTheValue_WhenGivenThem()
    {
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Average rating")
            .Add(statistic => statistic.Value, 4.6).Add(statistic => statistic.Start, "about")
            .Add(statistic => statistic.End, "/ 5"));

        Assert.Equal(["start", null, "end"],
            cut.Find("[data-part=value]").Children.Select(part => part.GetAttribute("data-part")));
        Assert.Equal("about 4.6 / 5", cut.Tb().Statistic("Average rating").Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Render_ShouldShowADashThatScreenReadersHearAsNotSet_WhenItHasNoValue(double? value)
    {
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Rescue calls")
            .Add(statistic => statistic.Value, value).Add(statistic => statistic.Start, "about")
            .Add(statistic => statistic.End, "a day"));

        var shown = cut.Find("[data-part=value]");
        Assert.Equal(("—", "Not set"), (shown.QuerySelector("[aria-hidden=true]")!.TextContent,
            shown.QuerySelector(".tb-visually-hidden")!.TextContent));
        // A unit or an icon beside a dash would say nothing.
        Assert.Empty(cut.FindAll("[data-part=start], [data-part=end]"));
        Assert.Equal("", cut.Tb().Statistic("Rescue calls").Value);
    }

    [Theory]
    [InlineData(0.12, true, "up", "success", "12%", "up 12% from last month")]
    [InlineData(-0.034, true, "down", "danger", "3.4%", "down 3.4% from last month")]
    [InlineData(0.12, false, "up", "danger", "12%", "up 12% from last month")]
    [InlineData(-0.034, false, "down", "success", "3.4%", "down 3.4% from last month")]
    [InlineData(0d, true, "none", "neutral", "0%", "no change from last month")]
    [InlineData(-0.0004, false, "none", "neutral", "0%", "no change from last month")]
    public void Delta_ShouldShowItsDirectionWithAToneAndSayItInWords_WhenGiven(double delta, bool higherIsBetter,
        string direction, string tone, string shown, string spoken)
    {
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Hikers")
            .Add(statistic => statistic.Value, 12480).Add(statistic => statistic.Delta, delta)
            .Add(statistic => statistic.DeltaLabel, "from last month")
            .Add(statistic => statistic.HigherIsBetter, higherIsBetter));

        var change = cut.Find("dd[data-part=delta]");
        Assert.Equal((direction, $"tb-statistic__delta tb-statistic__delta--{tone}"),
            (change.GetAttribute("data-direction"), change.ClassName));
        Assert.Equal(direction == "none" ? 0 : 1, change.QuerySelectorAll(".tb-statistic__change svg").Length);
        Assert.Equal((shown, "from last month"), (cut.Find(".tb-statistic__change").TextContent.Trim(),
            cut.Find("[data-part=delta-label]").TextContent));
        // Screen readers hear the words alone, not the arrow and the text beside it.
        Assert.All(change.QuerySelectorAll(".tb-statistic__change, [data-part=delta-label]"),
            part => Assert.Equal("true", part.GetAttribute("aria-hidden")));
        Assert.Equal(spoken, cut.Tb().Statistic("Hikers").Delta);
    }

    [Fact]
    public void Delta_ShouldPointTheArrowTheWayItWent_WhenItRisesOrFalls()
    {
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Hikers")
            .Add(statistic => statistic.Delta, 0.1));
        var up = cut.Find(".tb-statistic__change svg path").GetAttribute("d")!;

        cut.Render(parameters => parameters.Add(statistic => statistic.Delta, -0.1));

        Assert.Contains(up, BuiltInIcons.ArrowUp.Svg);
        Assert.Contains(cut.Find(".tb-statistic__change svg path").GetAttribute("d")!, BuiltInIcons.ArrowDown.Svg);
    }

    [Fact]
    public void DeltaTone_ShouldReplaceTheToneFromTheDirection_WhenGiven()
    {
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Snow")
            .Add(statistic => statistic.Delta, -0.07).Add(statistic => statistic.DeltaTone, Tone.Neutral));

        Assert.Contains("tb-statistic__delta--neutral", cut.Find("[data-part=delta]").ClassList);
        Assert.Equal("down 7%", cut.Tb().Statistic("Snow").Delta);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(double.NaN)]
    [InlineData(double.NegativeInfinity)]
    public void Delta_ShouldBeLeftOut_WhenItIsMissingOrNotFinite(double? delta)
    {
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Hikers")
            .Add(statistic => statistic.Value, 1).Add(statistic => statistic.Delta, delta)
            .Add(statistic => statistic.DeltaLabel, "from last month"));

        Assert.Empty(cut.FindAll("[data-part=delta]"));
        Assert.Equal("", cut.Tb().Statistic("Hikers").Delta);
    }

    [Theory]
    [InlineData("+0.0;-0.0", -0.1, "0.1")]
    [InlineData("\\+0.0", 0.1, "0.1")]
    public void Delta_ShouldLeaveOutThePlusSign_WhenItsFormatWritesOne(string format, double delta, string shown) =>
        Assert.Equal(shown, ChangeText(format, delta));

    [Theory]
    [InlineData("'+'0.0", 0.1, "+0.1")]
    [InlineData("\"+\"0.0", 0.1, "+0.1")]
    [InlineData("\\#0.0", 0.1, "#0.1")]
    [InlineData("0.0E+0", -1200, "1.2E+3")]
    public void Delta_ShouldKeepTheFormatsText_WhenItIsQuotedEscapedOrAnExponentsSign(string format, double delta,
        string shown) => Assert.Equal(shown, ChangeText(format, delta));

    private string ChangeText(string format, double delta) => Render<TbStatistic>(parameters => parameters
            .Add(statistic => statistic.Label, "Average").Add(statistic => statistic.Culture, CultureInfo.InvariantCulture)
            .Add(statistic => statistic.Delta, delta).Add(statistic => statistic.DeltaFormat, format))
        .Find(".tb-statistic__change").TextContent.Trim();

    [Fact]
    public void Delta_ShouldShowNoChange_WhenItsFormatHasAZeroSectionAndWritesTheChangeAsZero()
    {
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Average")
            .Add(statistic => statistic.Culture, CultureInfo.InvariantCulture).Add(statistic => statistic.Delta, 0.01)
            .Add(statistic => statistic.DeltaFormat, "+0.0;-0.0;no change"));

        Assert.Equal("no change", cut.Tb().Statistic("Average").Delta);
    }

    [Fact]
    public void Delta_ShouldBeSaidAlone_WhenItHasNoDeltaLabel()
    {
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Hikers")
            .Add(statistic => statistic.Delta, 3).Add(statistic => statistic.DeltaFormat, "N0"));

        Assert.Empty(cut.FindAll("[data-part=delta-label]"));
        Assert.Equal("up 3", cut.Tb().Statistic("Hikers").Delta);
    }

    [Fact]
    public void Delta_ShouldPutItsLabelWhereTheWordsPlaceIt_WhenTheyPutItFirst()
    {
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Hikers")
            .Add(statistic => statistic.Delta, 0.12).Add(statistic => statistic.DeltaLabel, "on last month")
            .Add(statistic => statistic.Labels, new StatisticLabels { Up = "{1}: up {0}" }));

        Assert.Equal("on last month: up 12%", cut.Tb().Statistic("Hikers").Delta);
    }

    [Fact]
    public void Loading_ShouldShowSkeletonsUnderTheLabelAndMarkItselfBusy_WhenLoading()
    {
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Hikers")
            .Add(statistic => statistic.Value, 12480).Add(statistic => statistic.Delta, 0.12)
            .Add(statistic => statistic.Trend, "<svg class=\"trend\"></svg>")
            .Add(statistic => statistic.Loading, true));

        var hikers = cut.Tb().Statistic("Hikers");
        Assert.True(hikers.IsBusy);
        Assert.Equal("Hikers", cut.Find("[data-part=label]").TextContent);
        Assert.Equal("Loading…", cut.Find("[data-part=value] .tb-visually-hidden").TextContent);
        Assert.Equal(("", ""), (hikers.Value, hikers.Delta));
        Assert.Single(cut.FindAll("[data-part=value] > .tb-skeleton"));
        Assert.Single(cut.FindAll("[data-part=delta] > .tb-skeleton"));
        Assert.Empty(cut.FindAll("[data-direction]"));
        // The trend keeps its place, hidden and out of reach, under a skeleton of its size.
        var trend = cut.Find("[data-part=trend] > .tb-skeleton-region");
        Assert.Equal("true", trend.GetAttribute("aria-busy"));
        Assert.True(trend.QuerySelector("[data-part=content]")!.HasAttribute("inert"));
        Assert.NotNull(trend.QuerySelector("svg.trend"));
    }

    [Fact]
    public void Loading_ShouldKeepALineForTheChange_WhenOnlyItsLabelIsKnown()
    {
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Hikers")
            .Add(statistic => statistic.DeltaLabel, "from last month").Add(statistic => statistic.Loading, true));

        Assert.Single(cut.FindAll("[data-part=delta] > .tb-skeleton"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(double.NaN)]
    public void Loading_ShouldLeaveOutTheChangesLine_WhenItHasNoChange(double? delta)
    {
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Hikers")
            .Add(statistic => statistic.Delta, delta).Add(statistic => statistic.Loading, true));

        Assert.Empty(cut.FindAll("[data-part=delta], [data-part=trend]"));
    }

    [Fact]
    public void Trend_ShouldShowUnderTheChange_WhenGiven()
    {
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Hikers")
            .Add(statistic => statistic.Value, 12480).Add(statistic => statistic.Delta, 0.12)
            .Add(statistic => statistic.Trend, "<svg class=\"trend\"></svg>"));

        Assert.Equal(["label", "value", "delta", "trend"],
            cut.Find(".tb-statistic").Children.Select(part => part.GetAttribute("data-part")));
        var trend = cut.Find("[data-part=trend] > .tb-skeleton-region");
        Assert.Null(trend.GetAttribute("aria-busy"));
        Assert.False(trend.QuerySelector("[data-part=content]")!.HasAttribute("inert"));
        Assert.NotNull(trend.QuerySelector("svg.trend"));
    }

    [Fact]
    public void Labels_ShouldRewordWhatScreenReadersHear_WhenGiven()
    {
        var labels = new StatisticLabels
        {
            Up = "rose {0}", Down = "fell {0}", NoChange = "level", Loading = "Counting", NoValue = "No count yet",
        };
        var cut = Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Hikers")
            .Add(statistic => statistic.Labels, labels).Add(statistic => statistic.Delta, 0.1));
        var hikers = cut.Tb().Statistic("Hikers");
        var said = new List<string> { hikers.Delta, cut.Find("[data-part=value] .tb-visually-hidden").TextContent };

        cut.Render(parameters => parameters.Add(statistic => statistic.Delta, -0.1));
        said.Add(hikers.Delta);
        cut.Render(parameters => parameters.Add(statistic => statistic.Delta, 0d));
        said.Add(hikers.Delta);
        cut.Render(parameters => parameters.Add(statistic => statistic.Loading, true));
        said.Add(cut.Find("[data-part=value] .tb-visually-hidden").TextContent);

        Assert.Equal(["rose 10%", "No count yet", "fell 10%", "level", "Counting"], said);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void Render_ShouldThrow_WhenItHasNoLabel(string? label)
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => Render<TbStatistic>(parameters => parameters
            .Add(statistic => statistic.Label, label).Add(statistic => statistic.Value, 1)));

        Assert.Equal("TbStatistic needs a Label.", thrown.Message);
    }

    [Fact]
    public void Helper_ShouldFindTheStatisticByItsLabel_WhenThereAreSeveral()
    {
        var cut = Render<TbStack>(parameters => parameters.AddChildContent<TbStatistic>(statistic => statistic
                .Add(one => one.Label, "Hikers").Add(one => one.Value, 12480))
            .AddChildContent<TbStatistic>(statistic => statistic.Add(one => one.Label, "Rescue calls")
                .Add(one => one.Value, 23)));

        Assert.Equal("23", cut.Tb().Statistic("Rescue calls").Value);
        var missing = Assert.Throws<InvalidOperationException>(() => cut.Tb().Statistic("Rescues").Element);
        Assert.Equal("No statistic is named \"Rescues\".", missing.Message);
    }

    [Fact]
    public void Telemetry_ShouldCountAShow_WhenGivenATelemetryName()
    {
        using var shown = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.shown");

        Render<TbStatistic>(parameters => parameters.Add(statistic => statistic.Label, "Hikers")
            .Add(statistic => statistic.Value, 1).Add(statistic => statistic.TelemetryName, "monthly-hikers"));

        Assert.Single(shown.GetMeasurementSnapshot());
    }
}
