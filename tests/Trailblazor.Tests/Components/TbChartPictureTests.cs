using System.Globalization;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Trailblazor.Tests.Primitives;

namespace Trailblazor.Tests.Components;

public class TbChartPictureTests : BunitContext
{
    private const string Script = "./_content/Trailblazor/chart-picture.js";

    private static readonly Month[] Months = [new("May", 2, 5), new("Jun", 5, 3), new("Jul", 9, 4)];

    // What the browser resolves the theme's colors to in each theme, here in a few of them.
    private static readonly Dictionary<string, Dictionary<string, string>> Themes = new()
    {
        ["light"] = Theme("#ffffff", "#1f2937", "#2563eb", "#d97706"),
        ["dark"] = Theme("#111827", "#f9fafb", "#3b82f6", "#f59e0b"),
        ["seeded palette"] = Theme("#fbfaf7", "#2b2118", "#8a3ffc", "#007d79"),
    };

    private readonly BunitJSModuleInterop _module;

    public TbChartPictureTests()
    {
        this.AddTrailblazor();
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        _module = JSInterop.SetupModule(Script);
        _module.Setup<string>("fontFamily", _ => true).SetResult("\"Inter\", sans-serif");
        _module.Setup<string>("direction", _ => true).SetResult("ltr");
        Resolve([]);
    }

    private sealed record Month(string Name, int Rescues, int Searches);

    private static Dictionary<string, string> Theme(string surface, string text, string first, string second) => new()
    {
        ["var(--tb-color-surface)"] = surface,
        ["var(--tb-color-text)"] = text,
        ["var(--tb-color-text-muted)"] = "#6b7280",
        ["var(--tb-border-subtle)"] = "#e5e7eb",
        ["var(--tb-border-strong)"] = "#9ca3af",
        ["var(--tb-chart-series-1)"] = first,
        ["var(--tb-chart-series-2)"] = second,
        ["var(--tb-color-danger-text)"] = "#b91c1c",
    };

    [Theory]
    [InlineData("light")]
    [InlineData("dark")]
    [InlineData("seeded palette")]
    public async Task ToSvgAsync_ShouldDrawInTheColorsThePageShows_WhenGivenATheme(string theme)
    {
        var colors = Themes[theme];
        Resolve(colors);
        var cut = RenderChart();

        var svg = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(600, 300));

        // The picture fills with the surface, writes in the text's color, and draws each series in its own color.
        Assert.Contains($"<rect width=\"600\" height=\"300\" fill=\"{colors["var(--tb-color-surface)"]}\"/>", svg);
        Assert.Contains($"font-weight=\"600\" fill=\"{colors["var(--tb-color-text)"]}\">Rescues by month</text>", svg);
        Assert.Equal(4, Count(svg, $"fill=\"{colors["var(--tb-chart-series-1)"]}\""));
        Assert.Equal(4, Count(svg, $"fill=\"{colors["var(--tb-chart-series-2)"]}\""));
        Assert.DoesNotContain("var(", svg);
        Assert.StartsWith("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"600\" height=\"300\" "
            + "viewBox=\"0 0 600 300\" font-family=\"&quot;Inter&quot;, sans-serif\">", svg);
    }

    [Fact]
    public async Task ToSvgAsync_ShouldWriteTheTitleSummaryLegendAndAxisLabels_WhenCalled()
    {
        Resolve(Themes["light"]);
        var cut = RenderChart(axes: true);

        var svg = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(600, 300));

        Assert.Contains("<title>Rescues by month</title><desc>Bar chart: Rescues, Searches</desc>", svg);
        Assert.Contains(">Rescues</text>", svg);
        Assert.Contains(">Searches</text>", svg);
        Assert.All(["May", "Jun", "Jul", "0", "2", "4", "6", "8", "10", "Month", "Calls"],
            label => Assert.Contains($">{label}</text>", svg));
        // The legend's keys are drawn as the series' marks are: a block for bars.
        Assert.Contains("<rect x=\"17\" y=\"49.8\" width=\"10\" height=\"10\" fill=\"#2563eb\"/>", svg);
    }

    [Fact]
    public async Task ToSvgAsync_ShouldLeaveOutANameWiderThanTheRoomBesideItsMark_WhenThePictureIsNarrow()
    {
        Resolve(Themes["light"]);
        var cut = RenderChart(items: [new("Eagle Ridge to Pine Hollow", 7, 1), new("Fox Creek", 2, 3),
            new("Bear Pass", 4, 2)]);

        var narrow = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(240, 200));
        var wide = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(1200, 400));

        Assert.DoesNotContain(">Eagle Ridge to Pine Hollow</text>", narrow);
        Assert.Contains(">Eagle Ridge to Pine Hollow</text>", wide);
    }

    [Fact]
    public async Task ToSvgAsync_ShouldLeaveOutHiddenSeries_WhenASeriesIsHidden()
    {
        Resolve(Themes["light"]);
        var cut = RenderChart(searchesHidden: true);

        var svg = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(600, 300));

        Assert.Contains("<desc>Bar chart: Rescues</desc>", svg);
        Assert.Contains(">Rescues</text>", svg);
        Assert.DoesNotContain(">Searches</text>", svg);
        Assert.DoesNotContain("#d97706", svg);
        Assert.Equal(4, Count(svg, "fill=\"#2563eb\""));
    }

    [Fact]
    public async Task ToSvgAsync_ShouldDrawLinesInPixelsWithMarkers_WhenTheSeriesIsALine()
    {
        Resolve(Themes["light"]);
        var cut = Render<TbChart<Month>>(parameters => parameters.Add(chart => chart.Items, Months)
            .Add(chart => chart.X, month => month.Name).Add(chart => chart.AriaLabel, "Rescues")
            .Add(chart => chart.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbLineSeries<Month>>(0);
                builder.AddComponentParameter(1, nameof(TbLineSeries<>.Name), "Rescues");
                builder.AddComponentParameter(2, nameof(TbLineSeries<>.Value),
                    (Func<Month, object?>)(month => month.Rescues));
                builder.CloseComponent();
            })));

        var svg = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(400, 200));

        // Drawn on the picture's own pixels, so the stroke is 2 pixels wide in any program that opens it.
        Assert.Matches("<path d=\"M[0-9.]+ [0-9.]+l[-0-9. ]+l[-0-9. ]+\" fill=\"none\" stroke=\"#2563eb\" "
            + "stroke-width=\"2\"", svg);
        Assert.Equal(3, Count(svg, "<circle"));
        Assert.Contains("<title>Rescues</title><desc>Line chart: Rescues</desc>", svg);
        // A chart of one series has no legend.
        Assert.DoesNotContain(">Rescues</text>", svg);
    }

    [Fact]
    public async Task ToSvgAsync_ShouldWriteValuesOnMarksAndReferences_WhenAHorizontalChartHasThem()
    {
        Resolve(Themes["light"]);
        var cut = RenderHorizontal();

        var svg = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(600, 300));

        // The names run down the side, ending before the plot, and each value is written past its bar's end.
        Assert.All(["May", "Jun", "Jul"], name => Assert.Matches($"text-anchor=\"end\" fill=\"#6b7280\">{name}<", svg));
        Assert.All(["2", "5", "9"], value => Assert.Contains($"font-size=\"12\" fill=\"#1f2937\">{value}</text>", svg));
        Assert.Contains("stroke=\"#b91c1c\" stroke-width=\"1.5\" stroke-dasharray=\"5 3\"/>", svg);
        Assert.Contains(">Goal: 4</text>", svg);
    }

    [Fact]
    public async Task ToSvgAsync_ShouldDrawThePlotToTheEdge_WhenTheOppositeAxisHasNoValuesToLabel()
    {
        Resolve(Themes["light"]);
        // Between 0.2 and 0.8 there is no multiple of 1 to label.
        var cut = Render<TbChart<Month>>(parameters => parameters.Add(chart => chart.Items, Months)
            .Add(chart => chart.X, month => month.Name).Add(chart => chart.AriaLabel, "Rescues")
            .Add(chart => chart.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbYAxis>(0);
                builder.AddComponentParameter(1, nameof(TbYAxis.Title), "Calls");
                builder.CloseComponent();
                builder.OpenComponent<TbYAxis>(2);
                builder.AddComponentParameter(3, nameof(TbYAxis.Title), "Share");
                builder.AddComponentParameter(4, nameof(TbYAxis.Opposite), true);
                builder.AddComponentParameter(5, nameof(TbYAxis.Min), 0.2);
                builder.AddComponentParameter(6, nameof(TbYAxis.Max), 0.8);
                builder.AddComponentParameter(7, nameof(TbYAxis.Step), 1d);
                builder.CloseComponent();
                builder.OpenComponent<TbBarSeries<Month>>(8);
                builder.AddComponentParameter(9, nameof(TbBarSeries<>.Name), "Rescues");
                builder.AddComponentParameter(10, nameof(TbBarSeries<>.Value),
                    (Func<Month, object?>)(month => month.Rescues));
                builder.CloseComponent();
            })));

        var svg = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(600, 300));

        Assert.Contains(">Share</text>", svg);
        // The grid runs to the picture's margin, with no room kept for labels the axis doesn't have.
        Assert.Contains("x2=\"584\"", svg);
    }

    [Fact]
    public async Task ToSvgAsync_ShouldAskTheBrowserForTheThemesAndTheSeriesOwnColors_WhenCalled()
    {
        var cut = RenderChart(searchesColor: "var(--brand)");

        await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(600, 300));

        var asked = (string[])_module.VerifyInvoke("resolveColors").Arguments[1]!;
        Assert.Contains("var(--tb-chart-series-1)", asked);
        Assert.Contains("var(--tb-chart-series-8)", asked);
        Assert.Contains("color-mix(in srgb, var(--tb-chart-series-1) 30%, var(--tb-color-surface))", asked);
        Assert.Contains("var(--tb-color-danger-text)", asked);
        Assert.Contains("var(--brand)", asked);
        Assert.Equal(asked.Length, asked.Distinct().Count());
    }

    [Theory]
    [InlineData(0, 300)]
    [InlineData(600, 0)]
    [InlineData(4097, 300)]
    [InlineData(600, 4097)]
    public async Task ToSvgAsync_ShouldThrow_WhenGivenASizeOutsideOneTo4096(int width, int height)
    {
        var chart = RenderChart();
        var pie = RenderPie();
        var sparkline = RenderSparkline();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => chart.Instance.ToSvgAsync(width, height));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => pie.Instance.ToPngAsync(width, height));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => sparkline.Instance.ToSvgAsync(width, height));
    }

    [Fact]
    public async Task ToPngAsync_ShouldHaveTheBrowserDrawTheSvgAtTheAskedSize_WhenCalled()
    {
        Resolve(Themes["light"]);
        _module.Setup<IJSStreamReference>("toPng", _ => true).SetResult(new BlobReference([0x89, 0x50]));
        var cut = RenderChart();

        var png = await cut.InvokeAsync(() => cut.Instance.ToPngAsync(640, 360));

        Assert.Equal([0x89, 0x50], png);
        var arguments = _module.VerifyInvoke("toPng").Arguments;
        Assert.StartsWith("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"640\" height=\"360\"",
            (string)arguments[0]!);
        Assert.Equal([640, 360], arguments.Skip(1));
    }

    [Fact]
    public async Task ToPngAsync_ShouldThrow_WhenThePngIsLargerThanTheChartReads()
    {
        _module.Setup<IJSStreamReference>("toPng", _ => true).SetResult(new BlobReference(new byte[20_000_001]));
        var cut = RenderSparkline();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.InvokeAsync(() => cut.Instance.ToPngAsync(100, 30)));

        Assert.IsType<ArgumentOutOfRangeException>(exception.InnerException);
    }

    [Fact]
    public async Task ToSvgAsync_ShouldWriteThePiesTitleSummarySlicesAndLegend_WhenCalled()
    {
        Resolve(Themes["dark"]);
        var cut = RenderPie();

        var svg = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(400, 200));

        Assert.Contains("<title>Rescues by month</title><desc>Pie chart: May, Jun, Jul</desc>", svg);
        Assert.Contains("<rect width=\"400\" height=\"200\" fill=\"#111827\"/>", svg);
        // Each slice in its color, outlined in the surface's 2 pixels wide, and the legend's label and share.
        Assert.Contains("fill=\"#3b82f6\" stroke=\"#111827\" stroke-width=\"", svg);
        Assert.Contains("fill=\"#f59e0b\" stroke=\"#111827\"", svg);
        Assert.Contains("fill=\"#b91c1c\" stroke=\"#111827\"", svg);
        Assert.All(["May", "12%", "Jun", "31%", "Jul", "56%"], text => Assert.Contains($">{text}</text>", svg));
    }

    [Fact]
    public async Task ToSvgAsync_ShouldDrawTheSparklineToFillThePictureInItsTone_WhenCalled()
    {
        Resolve(Themes["light"]);
        var cut = RenderSparkline();

        var svg = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(102, 32));

        // From the bottom left to the top right, 1 pixel in from the edges, in the danger tone's color.
        Assert.Equal("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"102\" height=\"32\" viewBox=\"0 0 102 32\" "
            + "font-family=\"&quot;Inter&quot;, sans-serif\"><title>Rescues a month, rising</title>"
            + "<rect width=\"102\" height=\"32\" fill=\"#ffffff\"/><path d=\"M1 31l100 -30\" fill=\"none\" "
            + "stroke=\"#b91c1c\" stroke-width=\"1.5\" stroke-linejoin=\"round\" stroke-linecap=\"round\"/></svg>",
            svg);
        Assert.Equal(["var(--tb-color-surface)", "var(--tb-color-danger-text)"],
            (string[])_module.VerifyInvoke("resolveColors").Arguments[1]!);
    }

    [Fact]
    public async Task ToSvgAsync_ShouldMirrorTheChartWithUprightText_WhenThePageRunsRightToLeft()
    {
        Resolve(Themes["light"]);
        var cut = RenderChart(axes: true);
        var leftToRight = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(600, 300));

        RightToLeft();
        var svg = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(600, 300));

        Assert.StartsWith("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"600\" height=\"300\" "
            + "viewBox=\"0 0 600 300\" font-family=\"&quot;Inter&quot;, sans-serif\" direction=\"rtl\">", svg);
        // Each text is where its mirror image would be, with the same anchor, which right to left is the other side.
        Assert.All(["Rescues by month", "Rescues", "Searches", "Calls", "Month", "May", "Jul", "0", "10"], text =>
        {
            Assert.Equal(600 - TextAt(leftToRight, text).X, TextAt(svg, text).X, 0.011);
            Assert.Equal(TextAt(leftToRight, text).Anchor, TextAt(svg, text).Anchor);
        });
        // The title starts at the right, the value axis's labels end against the plot at its right, the first place
        // is at the right, and the legend starts at the right.
        Assert.Equal((584, "start"), TextAt(svg, "Rescues by month"));
        Assert.Equal((569.6, "end"), TextAt(svg, "10"));
        Assert.True(TextAt(svg, "May").X > TextAt(svg, "Jul").X);
        Assert.True(TextAt(svg, "Rescues").X > TextAt(svg, "Searches").X);
        // The shapes are in groups flipped side to side, and no text is inside one, so none is drawn backward.
        Assert.Equal(Count(leftToRight, "<path d=\"M"), Count(svg, "<path d=\"M"));
        Assert.Contains("<g transform=\"matrix(-1 0 0 1 600 0)\"><rect width=\"600\" height=\"300\"", svg);
        Assert.DoesNotMatch("<g transform=\"matrix\\(-1[^\"]*\">(?:(?!</g>).)*<text", svg);
        Assert.Equal(Count(svg, "<g "), Count(svg, "</g>"));
    }

    [Fact]
    public async Task ToSvgAsync_ShouldMirrorAHorizontalChartsNamesAndValues_WhenThePageRunsRightToLeft()
    {
        Resolve(Themes["light"]);
        RightToLeft();
        var cut = RenderHorizontal();

        var svg = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(600, 300));

        // The names end against the plot at the right, the bars run left, and each value is past its bar's end. The
        // value 2 is also along the base, so the values checked are 5 and 9.
        Assert.All(["May", "Jun", "Jul"], name => Assert.Equal((562.4, "end"), TextAt(svg, name)));
        Assert.All(["5", "9"], value => Assert.Equal("start", TextAt(svg, value).Anchor));
        Assert.True(TextAt(svg, "9").X < TextAt(svg, "5").X);
        Assert.True(TextAt(svg, "5").X < 562.4);
    }

    [Fact]
    public async Task ToSvgAsync_ShouldMirrorThePieAndItsLegend_WhenThePageRunsRightToLeft()
    {
        Resolve(Themes["dark"]);
        RightToLeft();
        var cut = RenderPie();

        var svg = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(400, 200));

        // The slices are flipped, so they run counterclockwise from the top, with the legend at the pie's left.
        Assert.Contains("<g transform=\"matrix(-1 0 0 1 400 0)\"><g transform=\"translate(84 46.4) scale(1.376)\">",
            svg);
        Assert.All(["May", "Jun", "Jul"], label => Assert.Equal((134.4, "start"), TextAt(svg, label)));
        // A share comes after its label, to its left.
        Assert.True(TextAt(svg, "12%").X < TextAt(svg, "May").X);
        Assert.True(TextAt(svg, "May").X < 400 - 84 - 137.6);
    }

    [Theory]
    [InlineData("ltr", 152.8)]
    [InlineData("rtl", 247.2)]
    public async Task ToSvgAsync_ShouldWriteTheDonutsCenterTextInItsMiddle_WhenGivenCenterText(string direction,
        double middle)
    {
        Resolve(Themes["dark"]);
        _module.Setup<string>("direction", _ => true).SetResult(direction);
        var cut = RenderPie(parameters => parameters.Add(chart => chart.Donut, true)
            .Add(chart => chart.CenterText, "16\r\nRescues").AddChildContent("<b>16</b> rescues"));

        var svg = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(400, 200));

        // Centered on the pie, the first line larger and in bold over the second, and the markup left out.
        var at = middle.ToString(CultureInfo.InvariantCulture);
        Assert.Contains($"<text x=\"{at}\" y=\"106.8\" dy=\"0.35em\" font-size=\"16\" font-weight=\"600\" "
            + "text-anchor=\"middle\" fill=\"#f9fafb\">16</text>", svg);
        Assert.Contains($"<text x=\"{at}\" y=\"126.4\" dy=\"0.35em\" font-size=\"12\" text-anchor=\"middle\" "
            + "fill=\"#f9fafb\">Rescues</text>", svg);
        Assert.DoesNotContain("rescues", svg);
    }

    [Fact]
    public async Task ToSvgAsync_ShouldLeaveTheMiddleEmpty_WhenTheDonutHasOnlyChildContent()
    {
        Resolve(Themes["dark"]);
        var cut = RenderPie(parameters => parameters.Add(chart => chart.Donut, true).AddChildContent("16 rescues"));

        var svg = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(400, 200));

        Assert.DoesNotContain("text-anchor=\"middle\"", svg);
    }

    [Fact]
    public async Task ToSvgAsync_ShouldRunTheSparklineFromTheRight_WhenThePageRunsRightToLeft()
    {
        Resolve(Themes["light"]);
        RightToLeft();
        var cut = RenderSparkline();

        var svg = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(102, 32));

        Assert.Equal("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"102\" height=\"32\" viewBox=\"0 0 102 32\" "
            + "font-family=\"&quot;Inter&quot;, sans-serif\" direction=\"rtl\"><title>Rescues a month, rising</title>"
            + "<g transform=\"matrix(-1 0 0 1 102 0)\"><rect width=\"102\" height=\"32\" fill=\"#ffffff\"/>"
            + "<path d=\"M1 31l100 -30\" fill=\"none\" stroke=\"#b91c1c\" stroke-width=\"1.5\" "
            + "stroke-linejoin=\"round\" stroke-linecap=\"round\"/></g></svg>", svg);
    }

    [Fact]
    public async Task ToSvgAsync_ShouldWriteTheColorsAsCss_WhenATestSetsUpNoScript()
    {
        await using var context = new BunitContext();
        context.AddTrailblazor();
        var cut = context.Render<TbSparkline<int>>(parameters => parameters.Add(sparkline => sparkline.Values, [1, 4]));

        var svg = await cut.InvokeAsync(() => cut.Instance.ToSvgAsync(100, 30));
        var png = await cut.InvokeAsync(() => cut.Instance.ToPngAsync(100, 30));

        Assert.Contains("font-family=\"sans-serif\"", svg);
        Assert.Contains("stroke=\"var(--tb-chart-series-1)\"", svg);
        Assert.Empty(png);
    }

    [Fact]
    public void ScalePath_ShouldMoveOnlyThePlacesAndScaleEveryStep_WhenGivenAGridPath()
    {
        var path = ChartSvg.ScalePath("M0 10000l5000 -5000h2500v-5000c100 200 300 400 500 600zM10000 0h0", 10, 20,
            100, 50);

        Assert.Equal("M10 70l50 -25h25v-25c1 1 3 2 5 3zM110 20h0", path);
    }

    private void Resolve(Dictionary<string, string> colors) =>
        _module.Setup<Dictionary<string, string>>("resolveColors", _ => true).SetResult(colors);

    private void RightToLeft() => _module.Setup<string>("direction", _ => true).SetResult("rtl");

    private static int Count(string text, string part) => text.Split(part).Length - 1;

    // Where the one text that says this starts across the picture, and how it is anchored there.
    private static (double X, string Anchor) TextAt(string svg, string text)
    {
        var attributes = Assert.Single(Regex.Matches(svg, $"<text ([^>]*)>{Regex.Escape(text)}</text>")).Groups[1]
            .Value;
        var x = Regex.Match(attributes, "x=\"([-0-9.]+)\"").Groups[1].Value;
        var anchor = Regex.Match(attributes, "text-anchor=\"([a-z]+)\"");
        return (double.Parse(x, CultureInfo.InvariantCulture), anchor.Success ? anchor.Groups[1].Value : "start");
    }

    private IRenderedComponent<TbChart<Month>> RenderChart(bool axes = false, bool searchesHidden = false,
        string? searchesColor = null, Month[]? items = null) => Render<TbChart<Month>>(parameters => parameters
        .Add(chart => chart.Items, items ?? Months).Add(chart => chart.X, month => month.Name)
        .Add(chart => chart.Title, "Rescues by month").Add(chart => chart.ChildContent, (RenderFragment)(builder =>
        {
            if (axes)
            {
                builder.OpenComponent<TbXAxis>(0);
                builder.AddComponentParameter(1, nameof(TbXAxis.Title), "Month");
                builder.CloseComponent();
                builder.OpenComponent<TbYAxis>(2);
                builder.AddComponentParameter(3, nameof(TbYAxis.Title), "Calls");
                builder.CloseComponent();
            }

            builder.OpenComponent<TbBarSeries<Month>>(4);
            builder.AddComponentParameter(5, nameof(TbBarSeries<>.Name), "Rescues");
            builder.AddComponentParameter(6, nameof(TbBarSeries<>.Value),
                (Func<Month, object?>)(month => month.Rescues));
            builder.CloseComponent();
            builder.OpenComponent<TbBarSeries<Month>>(7);
            builder.AddComponentParameter(8, nameof(TbBarSeries<>.Name), "Searches");
            builder.AddComponentParameter(9, nameof(TbBarSeries<>.Value),
                (Func<Month, object?>)(month => month.Searches));
            builder.AddComponentParameter(10, nameof(TbBarSeries<>.Hidden), searchesHidden);
            builder.AddComponentParameter(11, nameof(TbBarSeries<>.Color), searchesColor);
            builder.CloseComponent();
        })));

    private IRenderedComponent<TbPieChart<Month>> RenderPie(
        Action<ComponentParameterCollectionBuilder<TbPieChart<Month>>>? more = null) =>
        Render<TbPieChart<Month>>(parameters =>
        {
            parameters.Add(chart => chart.Items, Months).Add(chart => chart.Label, month => month.Name)
                .Add(chart => chart.Value, month => month.Rescues).Add(chart => chart.Title, "Rescues by month")
                .Add(chart => chart.ItemTone, month => month.Name == "Jul" ? Tone.Danger : null);
            more?.Invoke(parameters);
        });

    // Bars across, with their values written on them and a reference line.
    private IRenderedComponent<TbChart<Month>> RenderHorizontal() => Render<TbChart<Month>>(parameters => parameters
        .Add(chart => chart.Items, Months).Add(chart => chart.X, month => month.Name)
        .Add(chart => chart.Title, "Rescues").Add(chart => chart.Horizontal, true)
        .Add(chart => chart.ChildContent, (RenderFragment)(builder =>
        {
            builder.OpenComponent<TbBarSeries<Month>>(0);
            builder.AddComponentParameter(1, nameof(TbBarSeries<>.Name), "Rescues");
            builder.AddComponentParameter(2, nameof(TbBarSeries<>.Value),
                (Func<Month, object?>)(month => month.Rescues));
            builder.AddComponentParameter(3, nameof(TbBarSeries<>.ShowValues), true);
            builder.CloseComponent();
            builder.OpenComponent<TbReferenceLine>(4);
            builder.AddComponentParameter(5, nameof(TbReferenceLine.Value), 4d);
            builder.AddComponentParameter(6, nameof(TbReferenceLine.Name), "Goal");
            builder.AddComponentParameter(7, nameof(TbReferenceLine.Tone), Tone.Danger);
            builder.CloseComponent();
        })));

    private IRenderedComponent<TbSparkline<int>> RenderSparkline() => Render<TbSparkline<int>>(parameters => parameters
        .Add(sparkline => sparkline.Values, [1, 4]).Add(sparkline => sparkline.Tone, Tone.Danger)
        .Add(sparkline => sparkline.AriaLabel, "Rescues a month, rising"));
}
