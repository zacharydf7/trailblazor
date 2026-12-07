using Microsoft.Playwright;
using Trailblazor.PdfViewer.Testing.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Trailblazor.PdfViewer.BrowserTests;

/// <summary>The viewer's height in a box with no height of its own, and in one too small for it.</summary>
[Collection(TestHostCollection.Name)]
public sealed class TbPdfViewerLayoutTests(TestHostFixture app) : IAsyncDisposable
{
    private readonly PolicyWatch _policy = new();
    private IBrowserContext? _context;
    private IPage _page = default!;

    private async Task OpenAsync(string browser, string query, int width = 1280)
    {
        var engine = await app.BrowserAsync(browser);
        _context = await engine.NewContextAsync(new()
        {
            BaseURL = app.BaseUrl, ViewportSize = new() { Width = width, Height = 900 },
        });
        _policy.Watch(_context, browser);
        _page = await _context.NewPageAsync();
        await _page.GotoAsync($"/layout?{query}");
        await new TbPdfViewerLocator(_page).WaitForReadyAsync(1);
    }

    public async ValueTask DisposeAsync()
    {
        if (_context is not null)
        {
            await _context.DisposeAsync();
        }
        await _policy.AssertNoneAsync();
    }

    private async Task<LayoutBox> BoxAsync(string selector)
    {
        var edges = await _page.Locator(selector).EvaluateAsync<double[]>(
            "element => { const box = element.getBoundingClientRect(); return [box.top, box.bottom]; }");
        return new(edges[0], edges[1]);
    }

    private sealed record LayoutBox(double Top, double Bottom)
    {
        public double Height => Bottom - Top;
    }

    public static TheoryData<string, int> MinimumHeights => InEveryBrowser.With(300, 480);

    [Theory, MemberData(nameof(MinimumHeights))]
    public async Task Viewer_ShouldShowItsPagesAtTheMinimumHeight_WhenItsBoxHasNoHeight(string browser, int minimum)
    {
        await OpenAsync(browser, minimum == 300 ? "" : $"viewer=--tb-pdf-viewer-min-height:{minimum}px");

        var body = await BoxAsync(".tb-pdf-body");
        var viewer = await BoxAsync(".tb-pdf-viewer");

        Assert.Equal(minimum, body.Height, 1);
        Assert.Equal(minimum, viewer.Height, 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SidePanel_ShouldScrollWithinTheMinimumHeight_WhenTheViewersBoxHasNoHeight(string browser)
    {
        await OpenAsync(browser, "panel=true");
        var thumbnails = _page.Locator(".tb-pdf-thumbnail");
        await Expect(thumbnails).ToHaveCountAsync(3);

        var body = await BoxAsync(".tb-pdf-body");
        var viewer = await BoxAsync(".tb-pdf-viewer");

        Assert.Equal(300, body.Height, 1);
        Assert.Equal(300, viewer.Height, 1);
        Assert.True((await BoxAsync(".tb-pdf-thumbnail >> nth=2")).Bottom > body.Bottom,
            "Three thumbnails should be taller than the pages, so the panel scrolls.");
    }

    // 320 pixels is the narrowest common phone, where the toolbar wraps onto more rows.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Viewer_ShouldKeepItsPagesInsideItsHeight_WhenTheHeightIsTooSmallForTheToolbarAndTheMinimum(
        string browser)
    {
        await OpenAsync(browser, "box=height:320px", width: 320);

        var root = await BoxAsync(".tb-pdf-root");
        var body = await BoxAsync(".tb-pdf-body");
        var viewer = await BoxAsync(".tb-pdf-viewer");

        Assert.Equal(320, root.Height, 1);
        Assert.True(body.Bottom <= root.Bottom + 0.5, $"The pages end at {body.Bottom}, past the viewer's {root.Bottom}.");
        Assert.Equal(body.Height, viewer.Height, 1);
        Assert.True(viewer.Height < 300, "The toolbar should leave the pages less than the minimum height.");
    }
}
