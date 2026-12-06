using System.Globalization;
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
        var cut = Render<TbChart<Month>>(parameters => parameters.Add(chart => chart.Items, Months)
            .Add(chart => chart.X, month => month.Name).Add(chart => chart.Title, "Rescues")
            .Add(chart => chart.Horizontal, true).Add(chart => chart.ChildContent, (RenderFragment)(builder =>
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

    private static int Count(string text, string part) => text.Split(part).Length - 1;

    private IRenderedComponent<TbChart<Month>> RenderChart(bool axes = false, bool searchesHidden = false,
        string? searchesColor = null) => Render<TbChart<Month>>(parameters => parameters
        .Add(chart => chart.Items, Months).Add(chart => chart.X, month => month.Name)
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

    private IRenderedComponent<TbPieChart<Month>> RenderPie() => Render<TbPieChart<Month>>(parameters => parameters
        .Add(chart => chart.Items, Months).Add(chart => chart.Label, month => month.Name)
        .Add(chart => chart.Value, month => month.Rescues).Add(chart => chart.Title, "Rescues by month")
        .Add(chart => chart.ItemTone, month => month.Name == "Jul" ? Tone.Danger : null));

    private IRenderedComponent<TbSparkline<int>> RenderSparkline() => Render<TbSparkline<int>>(parameters => parameters
        .Add(sparkline => sparkline.Values, [1, 4]).Add(sparkline => sparkline.Tone, Tone.Danger)
        .Add(sparkline => sparkline.AriaLabel, "Rescues a month, rising"));
}
