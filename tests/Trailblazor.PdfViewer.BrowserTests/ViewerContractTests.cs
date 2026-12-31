using Microsoft.Playwright;
using Trailblazor.PdfViewer.Contract;
using Trailblazor.PdfViewer.Testing.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Trailblazor.PdfViewer.BrowserTests;

/// <summary>
/// Runs the test host's contract scenarios in a browser. Trailblazor.PdfViewer.Tests runs the same scenarios with the
/// fake viewer.
/// </summary>
[Collection(TestHostCollection.Name)]
public sealed class ViewerContractTests(TestHostFixture app) : IAsyncDisposable, IViewerDriver
{
    private readonly PolicyWatch _policy = new();
    private IBrowserContext? _context;
    private IPage _page = default!;
    private TbPdfViewerLocator _viewer = default!;
    private PdfLayout _layout;

    private async Task StartAsync(string browser)
    {
        var viewport = new ViewportSize { Width = 1280, Height = 900 };
        var engine = await app.BrowserAsync(browser);
        _context = await engine.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = viewport });
        _policy.Watch(_context, browser);
        _page = await _context.NewPageAsync();
        _viewer = new TbPdfViewerLocator(_page);
    }

    public async ValueTask DisposeAsync()
    {
        if (_context is not null)
        {
            await _context.DisposeAsync();
        }
        await _policy.AssertNoneAsync();
    }

    public static TheoryData<string, string, PdfLayout> Scenarios =>
        InEveryBrowser.With([.. ViewerContract.Cases.Select(row => row.Data)]);

    [Theory, MemberData(nameof(Scenarios))]
    public async Task Scenario_ShouldPlayOutAsWithFakeViewer_WhenRunInBrowser(string browser, string scenario,
        PdfLayout layout)
    {
        _layout = layout;
        await StartAsync(browser);
        await ViewerContract.RunAsync(scenario, this);
    }

    async Task IViewerDriver.OpenAsync(string options)
    {
        await _page.GotoAsync($"/?doc=documents/letter.pdf&{ViewerContract.LayoutOption(_layout)}&{options}");
        await _viewer.WaitForReadyAsync(1);
        await Expect(_viewer.Host).ToHaveAttributeAsync("data-layout",
            _layout == PdfLayout.SinglePage ? "single-page" : "continuous");
    }

    Task IViewerDriver.ClickAsync(string testId) => _page.GetByTestId(testId).ClickAsync();

    Task IViewerDriver.WaitForToolAsync(PdfTool tool, string? kind) => _viewer.WaitForToolAsync(tool, kind);

    async Task<string> IViewerDriver.DrawAsync(PageRect rect)
    {
        var made = _viewer.Host.Locator("[data-region-id], [data-draft-id]");
        var before = await IdsAsync(made);
        await _viewer.DrawAsync(rect);
        await Expect(made).ToHaveCountAsync(before.Count + 1);
        return (await IdsAsync(made)).Except(before).Single();
    }

    Task IViewerDriver.DragRegionByAsync(string id, double deltaX, double deltaY) =>
        _viewer.DragRegionByAsync(id, deltaX, deltaY);

    Task IViewerDriver.ClickRegionAsync(string id) => _viewer.ClickRegionAsync(id);

    /// <summary>The page's top-right corner is empty and on screen in the test host's fit-width layout.</summary>
    async Task IViewerDriver.ClickEmptyPageAsync()
    {
        var box = (await _viewer.Page(1).BoundingBoxAsync())!;
        await _page.Mouse.ClickAsync(box.X + box.Width - 20, box.Y + 20);
    }

    Task IViewerDriver.PressDeleteAsync(string id) => _viewer.PressDeleteKeyAsync(id);

    Task IViewerDriver.PressSelectAsync(string id) => _viewer.PressSelectKeyAsync(id);

    Task IViewerDriver.ExpectTextAsync(string testId, string text) =>
        Expect(_page.GetByTestId(testId)).ToHaveTextAsync(text);

    async Task IViewerDriver.ExpectCountsAsync(int regions, int drafts)
    {
        await Expect(_viewer.Regions()).ToHaveCountAsync(regions);
        await Expect(_viewer.Drafts).ToHaveCountAsync(drafts);
    }

    private static async Task<IReadOnlyList<string>> IdsAsync(ILocator elements) =>
        await elements.EvaluateAllAsync<string[]>(
            "elements => elements.map(element => element.dataset.regionId ?? element.dataset.draftId)");
}
