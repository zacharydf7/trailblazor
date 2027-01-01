using System.Diagnostics;
using Microsoft.Playwright;
using Trailblazor.PdfViewer.Testing.Playwright;
using Trailblazor.Testing.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Trailblazor.PdfViewer.BrowserTests;

/// <summary>
/// The test kit against the test host. The rotated fixtures carry their own page rotation, and the headless test host
/// page measures regions in display coordinates and catches the pointer only at their borders.
/// </summary>
[Collection(TestHostCollection.Name)]
public sealed class TbPdfViewerLocatorTests(TestHostFixture app) : IAsyncDisposable
{
    private readonly PolicyWatch _policy = new();
    private IBrowserContext? _context;
    private IPage _page = default!;
    private TbPdfViewerLocator _viewer = default!;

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

    public static TheoryData<string, string, bool> RotatedPagesInEitherCoordinates =>
        InEveryBrowser.With(("letter", false), ("rotate-90", false), ("rotate-180", false), ("rotate-270", false),
            ("letter", true), ("rotate-90", true), ("rotate-180", true), ("rotate-270", true));

    public static TheoryData<string, string> UnrotatedAndRotatedPages => InEveryBrowser.With("letter", "rotate-90");

    private async Task OpenAsync(string document, bool headless, string layout = "continuous")
    {
        await _page.GotoAsync($"/?doc=documents/{document}.pdf&headless={headless}&layout={layout}");
        await _viewer.WaitForReadyAsync();
    }

    [Theory, MemberData(nameof(RotatedPagesInEitherCoordinates))]
    public async Task DrawAsync_ShouldLandWithinOneUnit_WhenGivenRotatedPageInEitherCoordinates(
        string browser, string document, bool headless)
    {
        await StartAsync(browser);
        await OpenAsync(document, headless);
        await _page.GetByTestId("tool-draw").ClickAsync();
        await _viewer.WaitForToolAsync(PdfTool.DrawRectangle, "heading");
        var rect = new PageRect(100.5, 150.25, 120, 60);

        await _viewer.DrawAsync(rect);

        await Expect(_viewer.Regions("heading")).ToHaveCountAsync(1);
        var id = (await _viewer.Regions("heading").GetAttributeAsync("data-region-id"))!;
        RectAssert.Near(rect, await _viewer.PageRectAsync(id));
    }

    [Theory, MemberData(nameof(RotatedPagesInEitherCoordinates))]
    public async Task DragRegionByAsync_ShouldMoveRegionByPageUnits_WhenGivenRotatedPageInEitherCoordinates(
        string browser, string document, bool headless)
    {
        await StartAsync(browser);
        await OpenAsync(document, headless);
        await _page.GetByTestId("add-region").ClickAsync();
        await Expect(_viewer.Region("code-1")).ToBeVisibleAsync();

        await _viewer.DragRegionByAsync("code-1", 30, 20);

        RectAssert.Near(new PageRect(80, 70, 150, 80), await _viewer.PageRectAsync("code-1"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragRegionByAsync_ShouldMoveRegionOnItsOwnPage_WhenThatPageIsMountedButNotCurrent(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false);
        await _page.GetByRole(AriaRole.Button, new() { Name = "Next page" }).ClickAsync();
        await _viewer.WaitForReadyAsync(2);
        await _page.GetByTestId("add-region").ClickAsync();
        await Expect(_viewer.Page(2).Locator("[data-region-id='code-1']")).ToHaveCountAsync(1);
        await _page.GetByRole(AriaRole.Button, new() { Name = "Previous page" }).ClickAsync();
        await Expect(_viewer.Host).ToHaveAttributeAsync("data-current-page", "1");

        await _viewer.DragRegionByAsync("code-1", 30, 20);

        RectAssert.Near(new PageRect(80, 70, 150, 80), await _viewer.PageRectAsync("code-1"));
        await Expect(_page.GetByTestId("last-change")).ToHaveTextAsync("Updated User code-1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragRegionByAsync_ShouldThrowAtOnce_WhenRegionsPageIsNotMounted(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false, layout: "single-page");
        await _page.GetByTestId("add-region").ClickAsync();
        await Expect(_viewer.Page(1).Locator("[data-region-id='code-1']")).ToHaveCountAsync(1);
        await _page.GetByRole(AriaRole.Button, new() { Name = "Next page" }).ClickAsync();
        await _viewer.WaitForReadyAsync(2);
        var clock = Stopwatch.StartNew();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _viewer.DragRegionByAsync("code-1", 30, 20));

        Assert.Contains("is on page 1, but page 2 is displayed", error.Message);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"It took {clock.Elapsed} to fail.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ClickRegionAsync_ShouldReachTheRegion_WhenCalledAsItsPageStartsMounting(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false, layout: "single-page");
        await _viewer.Host.EvaluateAsync(
            "host => host.addRegion({ id: 'far', page: 3, rect: { x: 50, y: 50, width: 150, height: 80 } })");
        await _viewer.Host.EvaluateAsync("host => { void host.goToPage(3); }");

        await _viewer.ClickRegionAsync("far");

        await Expect(_viewer.Region("far")).ToHaveAttributeAsync("aria-selected", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ClickRegionAsync_ShouldThrowAtOnce_WhenRegionsPageIsNotMounted(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false, layout: "single-page");
        await _page.GetByTestId("add-region").ClickAsync();
        await Expect(_viewer.Page(1).Locator("[data-region-id='code-1']")).ToHaveCountAsync(1);
        await _page.GetByRole(AriaRole.Button, new() { Name = "Next page" }).ClickAsync();
        await _viewer.WaitForReadyAsync(2);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _viewer.ClickRegionAsync("code-1"));

        Assert.Contains("is on page 1, but page 2 is displayed", error.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DrawAsync_ShouldThrowNamingRegion_WhenDrawStartsOnRegion(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: true);
        await _page.GetByTestId("add-region").ClickAsync();
        await _page.GetByTestId("tool-draw").ClickAsync();
        await _viewer.WaitForToolAsync(PdfTool.DrawRectangle, "heading");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _viewer.DrawAsync(new PageRect(51, 70, 100, 60)));

        Assert.Contains("code-1", exception.Message);
        await Expect(_viewer.Regions()).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ClickRegionAsync_ShouldSelectRegionAndKeepIt_WhenRegionsCatchPointerOnlyAtBorder(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: true);
        await Expect(_viewer.Host).ToHaveAttributeAsync("data-region-hit-area", "border");
        await _page.GetByTestId("add-region").ClickAsync();

        await _viewer.ClickRegionAsync("code-1");
        await Expect(_viewer.Selected).ToHaveAttributeAsync("data-region-id", "code-1");
        await _viewer.ClickRegionAsync("code-1");

        await Expect(_viewer.Selected).ToHaveAttributeAsync("data-region-id", "code-1");
        Assert.Equal(new PageRect(50, 50, 150, 80), await _viewer.PageRectAsync("code-1"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragRegionByAsync_ShouldMoveSelectedRegion_WhenDrawToolIsChosenWithBorderHitArea(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: true);
        await _page.GetByTestId("add-region").ClickAsync();
        await _page.GetByTestId("tool-draw").ClickAsync();
        await _viewer.WaitForToolAsync(PdfTool.DrawRectangle, "heading");

        await _viewer.ClickRegionAsync("code-1");
        await Expect(_viewer.Selected).ToHaveAttributeAsync("data-region-id", "code-1");
        await _viewer.DragRegionByAsync("code-1", 30, 20);

        RectAssert.Near(new PageRect(80, 70, 150, 80), await _viewer.PageRectAsync("code-1"));
        await Expect(_viewer.Regions()).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ClickRegionAsync_ShouldSelectRegion_WhenTooltipCoversPageUntilMouseLeavesButton(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: true);
        var addButton = _page.GetByTestId("add-region");
        await addButton.ClickAsync();
        await Expect(_viewer.Region("code-1")).ToBeVisibleAsync();
        // Like a hover tooltip, it covers the page, but not its button, until just after the mouse leaves the button.
        await addButton.EvaluateAsync(
            """
            button => {
              const { left, top, width, height } = document.querySelector(".tb-pdf-page").getBoundingClientRect();
              const tooltip = document.body.appendChild(document.createElement("div"));
              Object.assign(tooltip.style, { position: "fixed", left: `${left}px`, top: `${top}px`, width: `${width}px`,
                height: `${height}px`, zIndex: "1000" });
              button.addEventListener("mouseleave", () => setTimeout(() => tooltip.remove(), 200), { once: true });
            }
            """);

        await _viewer.ClickRegionAsync("code-1");

        await Expect(_viewer.Selected).ToHaveAttributeAsync("data-region-id", "code-1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ClickRegionAsync_ShouldThrowNamingRegion_WhenRegionCannotCatchPointer(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false);
        await _page.GetByTestId("add-region").ClickAsync();
        await _page.GetByTestId("toggle-read-only").ClickAsync();
        await Expect(_viewer.Host).ToHaveAttributeAsync("data-readonly", "true");
        _page.SetDefaultTimeout(1000);

        var exception = await Assert.ThrowsAsync<TimeoutException>(() => _viewer.ClickRegionAsync("code-1"));

        Assert.Contains("code-1", exception.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task WaitForPointerTargetAsync_ShouldLetTestDragResizeHandle_WhenHandleIsShown(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false);
        await _page.GetByTestId("add-region").ClickAsync();
        await _viewer.ClickRegionAsync("code-1");
        var handle = _page.Locator("[data-handle=\"se\"][data-handle-for=\"code-1\"]");
        var box = (await handle.BoundingBoxAsync())!;
        var (x, y) = (box.X + box.Width / 2, box.Y + box.Height / 2);

        await _viewer.WaitForPointerTargetAsync(handle, x, y);
        await _page.Mouse.MoveAsync(x, y);
        await _page.Mouse.DownAsync();
        await _page.Mouse.MoveAsync(x + 30, y + 20, new() { Steps = 5 });
        await _page.Mouse.UpAsync();

        var rect = await _viewer.PageRectAsync("code-1");
        Assert.Equal((50, 50), (rect.X, rect.Y));
        Assert.True(rect.Width > 150 && rect.Height > 80, $"Expected the region to grow, but it is {rect}.");
    }

    [Theory, MemberData(nameof(RotatedPagesInEitherCoordinates))]
    public async Task ResizeRegionAsync_ShouldGiveRegionTheRect_WhenGivenRotatedPageInEitherCoordinates(
        string browser, string document, bool headless)
    {
        await StartAsync(browser);
        await OpenAsync(document, headless);
        await _page.GetByTestId("add-region").ClickAsync();
        await _viewer.ClickRegionAsync("code-1");

        await _viewer.ResizeRegionAsync("code-1", new PageRect(40, 45, 200, 120));

        RectAssert.Near(new PageRect(40, 45, 200, 120), await _viewer.PageRectAsync("code-1"));
        await Expect(_page.GetByTestId("last-change")).ToHaveTextAsync("Updated User code-1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ResizeRegionAsync_ShouldGiveRegionTheRect_WhenTheNewRectIsPastTheOldCorner(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false);
        await _page.GetByTestId("add-region").ClickAsync();
        await _viewer.ClickRegionAsync("code-1");

        await _viewer.ResizeRegionAsync("code-1", new PageRect(250, 200, 60, 40));

        RectAssert.Near(new PageRect(250, 200, 60, 40), await _viewer.PageRectAsync("code-1"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ResizeRegionAsync_ShouldGiveRegionTheRect_WhenTheRegionIsSmallerThanItsHandles(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false);
        await _page.GetByTestId("add-region").ClickAsync();
        await _viewer.ClickRegionAsync("code-1");
        await _viewer.ResizeRegionAsync("code-1", new PageRect(100, 100, 12, 30));

        await _viewer.ResizeRegionAsync("code-1", new PageRect(90, 95, 20, 16));

        RectAssert.Near(new PageRect(90, 95, 20, 16), await _viewer.PageRectAsync("code-1"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ResizeRegionAsync_ShouldThrowAtOnce_WhenRegionIsNotSelected(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false);
        await _page.GetByTestId("add-region").ClickAsync();
        await Expect(_viewer.Region("code-1")).ToHaveCountAsync(1);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _viewer.ResizeRegionAsync("code-1", new PageRect(40, 45, 200, 120)));

        Assert.Contains("has no resize handles", error.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PressDeleteKeyAsync_ShouldRemoveRegion_WhenItIsNotLocked(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false);
        await _page.GetByTestId("add-region").ClickAsync();
        await Expect(_viewer.Region("code-1")).ToHaveCountAsync(1);

        await _viewer.PressDeleteKeyAsync("code-1");

        await Expect(_viewer.Region("code-1")).ToHaveCountAsync(0);
        await Expect(_page.GetByTestId("last-change")).ToHaveTextAsync("Removed User code-1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollToPageAsync_ShouldMakeThePageCurrent_WhenLayoutIsContinuous(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false);

        await _viewer.ScrollToPageAsync(3);

        await Expect(_viewer.Host).ToHaveAttributeAsync("data-current-page", "3");
        await Expect(_viewer.Page(3)).ToHaveAttributeAsync("data-mounted", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollToPageAsync_ShouldStopAtThePagesPair_WhenTheUserChoseTwoPages(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("thousand-pages", headless: false);
        await _page.Tb().Menu("Page view").ChooseAsync("Two pages");
        await Expect(_viewer.Host).ToHaveAttributeAsync("data-spread", "pairs");

        await _viewer.ScrollToPageAsync(6);
        await Expect(_viewer.Host).ToHaveAttributeAsync("data-current-page", "5");
        await _page.Tb().Button("Next page").ClickAsync();

        await Expect(_viewer.Host).ToHaveAttributeAsync("data-current-page", "7");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ScrollToPageAsync_ShouldThrowAtOnce_WhenLayoutIsSinglePage(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false, layout: "single-page");

        await Assert.ThrowsAsync<InvalidOperationException>(() => _viewer.ScrollToPageAsync(2));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RunAndWaitForChangeAsync_ShouldReturnNewSequence_WhenChangeArrivesOverCircuit(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false);
        var before = int.Parse((await _viewer.Host.GetAttributeAsync("data-last-change"))!);

        // The test host adds the region in .NET, so the click returns before the viewer has it.
        var sequence = await _viewer.RunAndWaitForChangeAsync(() => _page.GetByTestId("add-region").ClickAsync());

        Assert.True(sequence > before, $"Expected a sequence after {before}, but got {sequence}.");
        Assert.Equal(sequence.ToString(), await _viewer.Host.GetAttributeAsync("data-last-change"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DrawAsync_ShouldScrollStartIntoView_WhenItIsBelowVisiblePartOfPage(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false);
        await _page.GetByTestId("tool-draw").ClickAsync();
        await _viewer.WaitForToolAsync(PdfTool.DrawRectangle, "heading");
        var rect = new PageRect(300, 700, 100, 60);

        await _viewer.DrawAsync(rect);

        await Expect(_viewer.Regions("heading")).ToHaveCountAsync(1);
        RectAssert.Near(rect, await _viewer.PageRectAsync(
            (await _viewer.Regions("heading").GetAttributeAsync("data-region-id"))!));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DrawAsync_ShouldDraw_WhenTooltipCoversPageUntilMouseLeavesToolButton(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false);
        var toolButton = _page.GetByTestId("tool-draw");
        await toolButton.ClickAsync();
        // Like a hover tooltip, it covers the page, but not its button, until the mouse leaves the button.
        await toolButton.EvaluateAsync(
            """
            button => {
              const { left, top, width, height } = document.querySelector(".tb-pdf-page").getBoundingClientRect();
              const tooltip = document.body.appendChild(document.createElement("div"));
              Object.assign(tooltip.style, { position: "fixed", left: `${left}px`, top: `${top}px`, width: `${width}px`,
                height: `${height}px`, zIndex: "1000" });
              button.addEventListener("mouseleave", () => tooltip.remove(), { once: true });
            }
            """);
        await _viewer.WaitForToolAsync(PdfTool.DrawRectangle, "heading");

        await _viewer.DrawAsync(new PageRect(100, 100, 100, 60));

        await Expect(_viewer.Regions("heading")).ToHaveCountAsync(1);
    }

    // The fixture's sample text starts at the ink's left edge, x 100, with its baseline 40 units below the ink, at y
    // 290.
    [Theory, MemberData(nameof(UnrotatedAndRotatedPages))]
    public async Task TextRectAsync_ShouldCoverTextInPageUnits_WhenGivenPageAtAnyRotation(
        string browser, string document)
    {
        await StartAsync(browser);
        await OpenAsync(document, headless: false);

        var rect = await _viewer.TextRectAsync("Page 1 sample text");

        Assert.InRange(rect.X, 98, 102);
        Assert.InRange(290, rect.Y, rect.Y + rect.Height);
        Assert.InRange(rect.Height, 12, 30);
        Assert.InRange(rect.Width, 100, 200);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TextRectAsync_ShouldThrow_WhenTextIsNotOnPage(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _viewer.TextRectAsync("not in this document"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RunAndWaitForSearchAsync_ShouldReturnResultAndMatchesShouldFindHighlights_WhenSearchFinishes(
        string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false);

        var result = await _viewer.RunAndWaitForSearchAsync(() => _page.GetByTestId("search-sample").ClickAsync());

        Assert.Equal(new PdfSearchResult("sample", 1, 3, 1), result);
        Assert.Equal(result, await _viewer.SearchResultAsync());
        await Expect(_viewer.CurrentMatch).ToHaveTextAsync("sample");
        await Expect(_viewer.Page(1).Locator("[data-match-index][data-current]")).ToHaveCountAsync(1);
        await Expect(_viewer.Matches.First).ToHaveTextAsync("sample");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RunAndWaitForSearchAsync_ShouldReturnNextResult_WhenActionMovesToNextMatch(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false);
        await _viewer.RunAndWaitForSearchAsync(() => _page.GetByTestId("search-sample").ClickAsync());

        var result = await _viewer.RunAndWaitForSearchAsync(() => _page.GetByTestId("next-match").ClickAsync());

        Assert.NotNull(result);
        Assert.Equal((2, 3), (result.Index, result.Total));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SearchResultAsync_ShouldReturnNull_WhenSearchIsCleared(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false);
        await _page.GetByTestId("search-sample").ClickAsync();
        await Expect(_page.GetByTestId("search-result")).ToHaveTextAsync("1 of 3 on page 1");

        await _page.GetByTestId("clear-search").ClickAsync();
        await Expect(_page.GetByTestId("search-result")).ToHaveTextAsync("none");

        Assert.Null(await _viewer.SearchResultAsync());
        await Expect(_viewer.Matches).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task OutsideViewers_ShouldLeaveOutDocumentText_WhenTextIsInTextLayer(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("letter", headless: false, layout: "single-page");
        await Expect(_page.GetByText("sample text")).ToHaveCountAsync(1);

        await Expect(_page.GetByText("sample text").OutsideViewers()).ToHaveCountAsync(0);
        await Expect(_page.GetByText("Last change").OutsideViewers()).ToHaveCountAsync(1);
    }
}
