using System.Diagnostics.Metrics;
using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbRatingDisplayTests : BunitContext
{
    public TbRatingDisplayTests()
    {
        this.AddTrailblazor();
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
    }

    private IRenderedComponent<TbRatingDisplay> RenderDisplay(double value,
        Action<ComponentParameterCollectionBuilder<TbRatingDisplay>>? configure = null) => Render<TbRatingDisplay>(
        parameters =>
        {
            parameters.Add(display => display.Value, value);
            configure?.Invoke(parameters);
        });

    private static string NameOf(IRenderedComponent<TbRatingDisplay> cut) =>
        cut.Find("[role=img]").GetAttribute("aria-label")!;

    // How full each star is: 1 for a whole star, the fraction its style gives for a part-filled one, 0 for an outline.
    private static double[] Fills(IRenderedComponent<TbRatingDisplay> cut) => [.. cut.FindAll("[data-part=star]")
        .Select(star => star.ClassList.Contains("tb-rating-display__star--full") ? 1
            : star.QuerySelector("[data-part=fill]") is null ? 0
            : double.Parse(star.GetAttribute("style")!.Split(':')[1], CultureInfo.InvariantCulture))];

    [Fact]
    public void Render_ShouldBeOneImageNamedForItsRating_WhenCalled()
    {
        var cut = RenderDisplay(4.3);

        var image = cut.Find("[data-part=stars]");
        Assert.Equal(("img", "Rated 4.3 out of 5"), (image.GetAttribute("role"), NameOf(cut)));
        Assert.Equal(5, image.QuerySelectorAll("[data-part=star]").Length);
        Assert.Empty(cut.FindAll("input, button, a, [tabindex]"));
    }

    [Fact]
    public void Render_ShouldFillWholeStarsAndPartOfTheNext_WhenGivenAFraction()
    {
        var cut = RenderDisplay(2.3);

        Assert.Equal([1, 1, 0.3, 0, 0], Fills(cut));
        // A part-filled star draws its outline under its filled part, so the rest of it still shows.
        Assert.Equal(["svg", "fill"], cut.FindAll("[data-part=star]")[2].Children
            .Select(part => part.GetAttribute("data-part") ?? part.LocalName));
    }

    [Theory]
    [InlineData(4.26, 4.3, new[] { 1, 1, 1, 1, 0.3 })]
    [InlineData(4.24, 4.2, new[] { 1, 1, 1, 1, 0.2 })]
    [InlineData(4.25, 4.3, new[] { 1, 1, 1, 1, 0.3 })]
    [InlineData(4.96, 5, new[] { 1d, 1, 1, 1, 1 })]
    [InlineData(0.04, 0, new[] { 0d, 0, 0, 0, 0 })]
    public void Render_ShouldRoundToTheNearestTenth_WhenGivenMoreDecimals(double value, double shown, double[] fills)
    {
        var cut = RenderDisplay(value, parameters => parameters.Add(display => display.ShowValue, true));

        var display = cut.Tb().RatingDisplay();
        Assert.Equal(shown, display.Value);
        Assert.Equal($"Rated {shown.ToString(CultureInfo.CurrentCulture)} out of 5", NameOf(cut));
        Assert.Equal(shown.ToString("0.0", CultureInfo.CurrentCulture), display.Text);
        Assert.Equal(fills, Fills(cut));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(7, 5)]
    [InlineData(double.NaN, 0)]
    [InlineData(double.PositiveInfinity, 5)]
    [InlineData(double.NegativeInfinity, 0)]
    public void Render_ShouldClampTheValue_WhenItIsOutOfRangeOrNotFinite(double value, double shown)
    {
        var cut = RenderDisplay(value);

        Assert.Equal(shown, cut.Tb().RatingDisplay().Value);
        Assert.Equal($"Rated {shown} out of 5", NameOf(cut));
        Assert.Equal(shown, Fills(cut).Sum());
    }

    [Fact]
    public void Render_ShouldWriteTheValueAsTheCurrentCultureDoes_WhenCalled()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

        var cut = RenderDisplay(4.3, parameters => parameters.Add(display => display.ShowValue, true));

        Assert.Equal("Rated 4,3 out of 5", NameOf(cut));
        Assert.Equal("4,3", cut.Tb().RatingDisplay().Text);
        // The value an app's tests read, and the fill the styles read, keep a dot in every culture.
        Assert.Equal("4.3", cut.Find(".tb-rating-display").GetAttribute("data-value"));
        Assert.Equal([1, 1, 1, 1, 0.3], Fills(cut));
    }

    [Fact]
    public void Max_ShouldSetHowManyStarsThereAre_WhenGiven()
    {
        var cut = RenderDisplay(7.5, parameters => parameters.Add(display => display.Max, 10));

        Assert.Equal(10, cut.Tb().RatingDisplay().Max);
        Assert.Equal("Rated 7.5 out of 10", NameOf(cut));
        Assert.Equal([1, 1, 1, 1, 1, 1, 1, 0.5, 0, 0], Fills(cut));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Max_ShouldThrow_WhenBelowOne(int max)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RenderDisplay(0, parameters => parameters.Add(display => display.Max, max)));
    }

    [Fact]
    public void Icon_ShouldDrawEachStar_WhenGivenAnSvgIcon()
    {
        var trail = new Icon("<path d=\"M12 3 4 21h3l5-11 5 11h3z\" />");

        var cut = RenderDisplay(1.5, parameters => parameters.Add(display => display.Max, 2)
            .Add(display => display.Icon, trail));

        // Two stars, the second drawn twice: its outline and its filled half.
        Assert.Equal(3, cut.FindAll("svg").Count);
        Assert.All(cut.FindAll("svg path"), path => Assert.Equal("M12 3 4 21h3l5-11 5 11h3z", path.GetAttribute("d")));
    }

    [Fact]
    public void Icon_ShouldThrow_WhenGivenAClassIcon()
    {
        var thrown = Assert.Throws<ArgumentException>(() => RenderDisplay(3,
            parameters => parameters.Add(display => display.Icon, Icon.FromClass("fa-solid fa-star"))));

        Assert.Equal("Icon", thrown.ParamName);
    }

    [Fact]
    public void Render_ShouldTakeTheRatingsToneAndSize_WhenGivenThem()
    {
        var plain = RenderDisplay(3).Find(".tb-rating-display").ClassList;
        var given = RenderDisplay(3, parameters => parameters.Add(display => display.Tone, Tone.Danger)
            .Add(display => display.Size, Size.Large)).Find(".tb-rating-display").ClassList;

        Assert.Equal(["tb-rating-display--warning", "tb-rating-display--medium"],
            plain.Where(name => name.Contains("--")));
        Assert.Equal(["tb-rating-display--danger", "tb-rating-display--large"],
            given.Where(name => name.Contains("--")));
    }

    [Fact]
    public void ShowValue_ShouldShowTheValueWithOneDecimal_WhenSet()
    {
        var hidden = RenderDisplay(4);
        var shown = RenderDisplay(4, parameters => parameters.Add(display => display.ShowValue, true));

        Assert.Empty(hidden.FindAll("[data-part=value]"));
        var value = shown.Find("[data-part=value]");
        Assert.Equal(("4.0", "true"), (value.TextContent.Trim(), value.GetAttribute("aria-hidden")));
        Assert.Equal("Rated 4 out of 5", NameOf(shown));
    }

    [Fact]
    public void End_ShouldShowAfterTheStarsOutsideTheImage_WhenGiven()
    {
        var cut = RenderDisplay(4.3, parameters => parameters.Add(display => display.ShowValue, true)
            .Add(display => display.End, "(128 reviews)"));

        Assert.Equal(["stars", "value", "end"],
            cut.Find(".tb-rating-display").Children.Select(part => part.GetAttribute("data-part")));
        Assert.Null(cut.Find("[data-part=end]").GetAttribute("aria-hidden"));
        Assert.Equal("4.3 (128 reviews)", cut.Tb().RatingDisplay().Text);
    }

    [Fact]
    public void ImageLabel_ShouldNameTheStarsWithTheRoundedValue_WhenGiven()
    {
        var cut = RenderDisplay(2.64, parameters => parameters.Add(display => display.Max, 4)
            .Add(display => display.ImageLabel, value => $"Difficulty {value} out of 4"));

        Assert.Equal("Difficulty 2.6 out of 4", NameOf(cut));
    }

    [Fact]
    public void Helper_ShouldReadNothingAfterTheStars_WhenThereIsNoValueOrEnd()
    {
        var cut = RenderDisplay(3.5);

        var display = cut.Tb().RatingDisplay();
        Assert.Equal((3.5, 5, ""), (display.Value, display.Max, display.Text));
    }

    [Fact]
    public void Helper_ShouldThrow_WhenTheScopeHoldsSeveral()
    {
        var cut = Render<TbStack>(parameters => parameters
            .AddChildContent<TbRatingDisplay>(display => display.Add(one => one.Value, 4.3))
            .AddChildContent<TbRatingDisplay>(display => display.Add(one => one.Value, 3.1)));

        var thrown = Assert.Throws<InvalidOperationException>(() => cut.Tb().RatingDisplay().Value);
        Assert.Equal("Expected one rating display, found 2; scope it with Within to pick one.", thrown.Message);
    }

    [Fact]
    public void Telemetry_ShouldCountAShow_WhenGivenATelemetryName()
    {
        using var shown = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.shown");

        RenderDisplay(4.3, parameters => parameters.Add(display => display.TelemetryName, "trail-rating"));

        Assert.Single(shown.GetMeasurementSnapshot());
    }
}
