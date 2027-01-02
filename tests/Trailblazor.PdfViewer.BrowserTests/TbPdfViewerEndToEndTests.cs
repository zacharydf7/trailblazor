using System.Globalization;
using System.Text.RegularExpressions;
using System.Text;
using Microsoft.Playwright;
using Trailblazor.PdfViewer.Testing.Playwright;
using Trailblazor.Testing.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Trailblazor.PdfViewer.BrowserTests;

[Collection(TestHostCollection.Name)]
public sealed class TbPdfViewerEndToEndTests(TestHostFixture app) : IAsyncDisposable
{
    private static readonly string DocumentsDirectory = Path.Combine(AppContext.BaseDirectory, "documents");
    /// <summary>A rectangle inside the page of every fixture these tests open.</summary>
    private static readonly PageRect Drawn = new(120, 160, 180, 160);
    private readonly List<string> _consoleProblems = [];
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
        var page = await _context.NewPageAsync();
        page.Console += (_, message) =>
        {
            // Under the strict policy, Firefox reports an inline style that Blazor's own script adds.
            if (message.Text.Contains("Content-Security-Policy", StringComparison.Ordinal)
                && message.Text.Contains("/_framework/blazor.web.js", StringComparison.Ordinal))
            {
                return;
            }
            if (message.Type == "error" || message.Text.Contains("fake worker", StringComparison.Ordinal))
            {
                _consoleProblems.Add(message.Text);
            }
        };
        page.PageError += (_, error) => _consoleProblems.Add(error);
        _page = page;
        _viewer = new TbPdfViewerLocator(page);
    }

    public async ValueTask DisposeAsync()
    {
        if (_context is not null)
        {
            await _context.DisposeAsync();
        }
        await _policy.AssertNoneAsync();
    }

    private async Task OpenAsync(string document = "documents/letter.pdf", int page = 1)
    {
        await _page.GotoAsync($"/?doc={document}&page={page}");
        await _viewer.WaitForReadyAsync(page);
    }

    private ILocator TestId(string id) => _page.GetByTestId(id);

    /// <summary>
    /// Checks the toolbar's page field and its "of 3", which aren't a live region: the viewer announces pages itself.
    /// </summary>
    private async Task ExpectToolbarPageAsync(int page, int pageCount)
    {
        await Expect(_page.GetByRole(AriaRole.Spinbutton, new() { Name = "Page", Exact = true }))
            .ToHaveValueAsync(page.ToString(CultureInfo.InvariantCulture));
        await Expect(_page.Locator(".tb-pdf-page-status")).ToHaveTextAsync($"of {pageCount}");
    }

    /// <summary>
    /// The click reaches the viewer through .NET, so wait for its contract to confirm the switch before dragging.
    /// </summary>
    private async Task ActivateDrawToolAsync()
    {
        await TestId("tool-draw").ClickAsync();
        await _viewer.WaitForToolAsync(PdfTool.DrawRectangle, "heading");
    }

    private async Task ActivateSelectToolAsync()
    {
        await TestId("tool-select").ClickAsync();
        await _viewer.WaitForToolAsync(PdfTool.Select);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TestHost_ShouldRunThePageInTheChosenRenderMode_WhenStarted(string browser)
    {
        await StartAsync(browser);

        await OpenAsync();

        // Auto picks the server while the WebAssembly files aren't cached, as in each test's new browser context.
        var expected = Environment.GetEnvironmentVariable("TRAILBLAZOR_RENDER_MODE") switch
        {
            "webassembly" => "WebAssembly",
            "auto" => "Server|WebAssembly",
            _ => "Server",
        };
        await Expect(_page.Locator(".sample")).ToHaveAttributeAsync("data-renderer", new Regex($"^({expected})$"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TbPdfViewer_ShouldRenderDocumentWithoutErrors_WhenGivenUrlSource(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();

        await Expect(_viewer.Page(1).Locator("canvas")).ToBeVisibleAsync();
        await Expect(_viewer.Page(1).Locator(".textLayer")).ToContainTextAsync("Page 1 sample text");
        await ExpectToolbarPageAsync(1, 3);
        Assert.Empty(_consoleProblems);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TbPdfViewer_ShouldShowInitialPage_WhenGivenInQueryString(string browser)
    {
        await StartAsync(browser);
        await OpenAsync(page: 2);

        await Expect(_viewer.Page(2).Locator(".textLayer")).ToContainTextAsync("Page 2 sample text");
        await ExpectToolbarPageAsync(2, 3);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scrolling_ShouldChangePageInToolbarAndAnnounceIt_WhenNextPageTakesUpMostOfView(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();

        await _page.Locator(".tb-pdf-viewport").EvaluateAsync(
            "viewport => viewport.scrollTop = viewport.querySelector('[data-page-number=\"2\"]').offsetTop - 100");

        await ExpectToolbarPageAsync(2, 3);
        await Expect(_page.Locator(".tb-pdf-announcer")).ToHaveTextAsync("Page 2 of 3");
        await Expect(_page.GetByRole(AriaRole.Group, new() { Name = "Page 2 of 3", Exact = true }))
            .ToHaveAttributeAsync("data-mounted", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToolbarNextButton_ShouldChangePageAndStatus_WhenClicked(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();

        await _page.GetByRole(AriaRole.Button, new() { Name = "Next page" }).ClickAsync();

        await _viewer.WaitForReadyAsync(2);
        await ExpectToolbarPageAsync(2, 3);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToolbarArrows_ShouldTurnAround_WhenThePageIsRightToLeft(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();

        await _page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");

        await Expect(_page.Locator(".tb-pdf-toolbar__arrow svg").First)
            .ToHaveCSSAsync("transform", "matrix(-1, 0, 0, 1, 0, 0)");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Toolbar_ShouldWrap_WhenTheViewersScriptHasNotLoaded(string browser)
    {
        await StartAsync(browser);
        var script = new TaskCompletionSource();
        await _page.RouteAsync("**/tb-pdf-viewer*.js", async route =>
        {
            await script.Task;
            await route.ContinueAsync();
        });

        try
        {
            await _page.GotoAsync("/?doc=documents/letter.pdf");

            await Expect(_page.GetByRole(AriaRole.Toolbar)).ToHaveCSSAsync("flex-wrap", "wrap");
        }
        finally
        {
            script.SetResult();
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToolbarDownload_ShouldSaveTheDocument_WhenClicked(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();

        var download = await _page.RunAndWaitForDownloadAsync(() =>
            _page.GetByRole(AriaRole.Button, new() { Name = "Download" }).ClickAsync());

        var cancel = TestContext.Current.CancellationToken;
        Assert.Equal("letter.pdf", download.SuggestedFilename);
        Assert.Equal(await File.ReadAllBytesAsync(Path.Combine(DocumentsDirectory, "letter.pdf"), cancel),
            await File.ReadAllBytesAsync(await download.PathAsync(), cancel));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DownloadShortcut_ShouldSaveTheDocument_WhenPressed(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();
        await _page.Locator(".tb-pdf-viewport").FocusAsync();

        var download = await _page.RunAndWaitForDownloadAsync(() => _page.Keyboard.PressAsync("ControlOrMeta+s"));

        Assert.Equal("letter.pdf", download.SuggestedFilename);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Viewer_ShouldTurnFitAndPrintInADockPanelsWindow_WhenThePanelIsPoppedOut(string browser)
    {
        await StartAsync(browser);
        await _page.GotoAsync("/popped?doc=documents/letter.pdf&page=1");
        await _viewer.WaitForReadyAsync(1);

        var window = (await _page.Tb().Dock("Popped host").PopOutAsync("Viewer")).Page;
        var viewer = new TbPdfViewerLocator(window);
        await viewer.WaitForReadyAsync(1);
        await window.SetViewportSizeAsync(600, 800);
        await window.Locator(".tb-pdf-viewport").FocusAsync();
        await window.Keyboard.PressAsync("n");
        await viewer.WaitForReadyAsync(2);
        var width = (await viewer.Page(2).BoundingBoxAsync())!.Width;
        await window.SetViewportSizeAsync(1000, 800);

        // The page fits the window's new width, which only a size watcher in that window hears of.
        var wider = (width + 200).ToString(CultureInfo.InvariantCulture);
        await window.WaitForFunctionAsync(
            $"() => document.querySelectorAll('.tb-pdf-page')[1].getBoundingClientRect().width > {wider}");

        // The print dialog can't be driven, so a stand-in in each window records the pages print would show.
        foreach (var target in new[] { _page, window })
        {
            await target.EvaluateAsync("""
                () => window.print = () => window.printedPages =
                    [...document.querySelectorAll('.tb-pdf-print__page img')].filter(image => image.naturalWidth > 0)
                        .length
                """);
        }
        await window.Keyboard.PressAsync("ControlOrMeta+p");
        await window.WaitForFunctionAsync("() => window.printedPages !== undefined");
        Assert.Equal(3, await window.EvaluateAsync<int>("() => window.printedPages"));
        Assert.False(await _page.EvaluateAsync<bool>("() => window.printedPages !== undefined"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Pages_ShouldTakeTheThemesColors_WhenItChangedWhileTheirDockPanelWasHidden(string browser)
    {
        await StartAsync(browser);
        await _page.GotoAsync("/popped?doc=documents/letter.pdf&page=1&themed=true");
        await _viewer.WaitForReadyAsync(1);
        // The paper near the page's corner.
        const string dark = """
            () => {
                const canvas = document.querySelector('.tb-pdf-page .tb-pdf-canvas');
                return canvas.getContext('2d').getImageData(10, 10, 1, 1).data[0] < 128;
            }
            """;
        Assert.False(await _page.EvaluateAsync<bool>(dark));

        await _page.GetByRole(AriaRole.Tab, new() { Name = "Notes" }).ClickAsync();
        await Expect(_page.Locator(".tb-pdf-viewport")).ToBeHiddenAsync();
        await _page.EvaluateAsync("() => { document.documentElement.style.colorScheme = 'dark'; }");
        await _page.GetByRole(AriaRole.Tab, new() { Name = "Viewer" }).ClickAsync();

        await _page.WaitForFunctionAsync(dark);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageShortcut_ShouldTurnThePage_WhenPressedInTheViewer(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();
        await _page.Locator(".tb-pdf-viewport").FocusAsync();

        await _page.Keyboard.PressAsync("n");

        await _viewer.WaitForReadyAsync(2);
        await ExpectToolbarPageAsync(2, 3);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FindBar_ShouldShowTextOnAPageNotDrawnYet_WhenItsShortcutIsPressedAndEnterFollowsTheText(
        string browser)
    {
        await StartAsync(browser);
        await OpenAsync("documents/tagged-pages.pdf");
        await Expect(_viewer.Page(9).Locator("canvas")).ToHaveCountAsync(0);
        var pages = _page.Locator(".tb-pdf-viewport");
        await pages.FocusAsync();

        await _page.Keyboard.PressAsync("ControlOrMeta+f");
        await Expect(_page.GetByRole(AriaRole.Searchbox, new() { Name = "Find in document" })).ToBeFocusedAsync();
        await _page.Keyboard.TypeAsync("section 9");
        await _page.Keyboard.PressAsync("Enter");

        var count = _page.Locator("[data-part=search-count]");
        await Expect(count).ToHaveTextAsync("1 of 1");
        await _viewer.WaitForReadyAsync(9);
        await Expect(_viewer.CurrentMatch).ToBeInViewportAsync();

        await _page.Keyboard.PressAsync("Escape");
        await Expect(count).ToHaveCountAsync(0);
        await Expect(_viewer.Matches).ToHaveCountAsync(0);
        await Expect(pages).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FindBar_ShouldGoThroughTheMatches_WhenEnterAndShiftEnterArePressed(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("documents/tagged-pages.pdf");
        var count = _page.Locator("[data-part=search-count]");

        await _page.GetByRole(AriaRole.Button, new() { Name = "Find in document" }).ClickAsync();
        await _page.GetByRole(AriaRole.Searchbox, new() { Name = "Find in document" }).PressSequentiallyAsync("guide");
        await Expect(count).ToHaveTextAsync("1 of 12");
        await _page.Keyboard.PressAsync("Enter");
        await Expect(count).ToHaveTextAsync("2 of 12");
        await _page.Keyboard.PressAsync("Shift+Enter");
        await Expect(count).ToHaveTextAsync("1 of 12");
        await _page.Keyboard.PressAsync("Shift+Enter");

        await Expect(count).ToHaveTextAsync("12 of 12");
        await _viewer.WaitForReadyAsync(12);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToolbarPageField_ShouldGoToThePage_WhenANumberIsTyped(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();

        await _page.GetByRole(AriaRole.Spinbutton, new() { Name = "Page", Exact = true }).FillAsync("3");
        await _page.Keyboard.PressAsync("Enter");

        await _viewer.WaitForReadyAsync(3);
        await ExpectToolbarPageAsync(3, 3);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToolbarZoomMenu_ShouldShowTheViewersZoom_WhenItChanges(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();
        var zoom = _page.GetByRole(AriaRole.Combobox, new() { Name = "Zoom", Exact = true });
        await Expect(zoom).ToHaveTextAsync("Fit width");

        // The host's culture decides whether a space comes before a percent sign.
        await zoom.ClickAsync();
        await _page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex(@"^150\s?%$") }).ClickAsync();
        await Expect(_page.Locator("tb-pdf-viewer")).ToHaveAttributeAsync("data-zoom", "1.5");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Zoom in" }).ClickAsync();

        await Expect(zoom).ToHaveTextAsync(new Regex(@"^188\s?%$"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToolbarPrint_ShouldPrintEveryPageOfARangeLoadedFile_WhenClicked(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("documents/range-large.pdf");
        // The print dialog can't be driven, so a stand-in records what print would show.
        await _page.EvaluateAsync("""
            () => window.print = () => window.printedPages = [...document.querySelectorAll('.tb-pdf-print__page img')]
                .filter(image => image.naturalWidth > 0).length
            """);

        await _page.GetByRole(AriaRole.Button, new() { Name = "Print" }).ClickAsync();

        await _page.WaitForFunctionAsync("() => window.printedPages !== undefined");
        Assert.Equal(40, await _page.EvaluateAsync<int>("() => window.printedPages"));
        await Expect(_page.Locator(".tb-pdf-print")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SidePanel_ShouldDrawThumbnailsOfALongFile_WhenOpened(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("documents/range-large.pdf");

        await _page.GetByRole(AriaRole.Button, new() { Name = "Pages and outline" }).ClickAsync();

        var first = _page.GetByRole(AriaRole.Button, new() { Name = "Page 1 of 40", Exact = true });
        await Expect(first).ToHaveAttributeAsync("aria-current", "page");
        await Expect(first.Locator("img")).ToHaveJSPropertyAsync("complete", true);
        Assert.True(await first.Locator("img").EvaluateAsync<int>("image => image.naturalWidth") > 0);
        await _page.GetByRole(AriaRole.Button, new() { Name = "Page 3 of 40", Exact = true }).ClickAsync();
        await _viewer.WaitForReadyAsync(3);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SidePanel_ShouldShowTheCurrentPagesThumbnail_WhenItOpensAndUntilTheUserIsOnTheList(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("documents/range-large.pdf");
        await GoToAsync(20);

        await _page.GetByRole(AriaRole.Button, new() { Name = "Pages and outline" }).ClickAsync();
        await Expect(Thumbnail(20)).ToBeInViewportAsync(new() { Ratio = 1 });
        foreach (var page in new[] { 30, 10 })
        {
            await GoToAsync(page);
            await Expect(Thumbnail(page)).ToBeInViewportAsync(new() { Ratio = 1 });
        }

        await Thumbnail(10).HoverAsync();
        await GoToAsync(40);
        await ExpectToolbarPageAsync(40, 40);
        await Expect(Thumbnail(10)).ToBeInViewportAsync();

        // Choosing a thumbnail can leave the focus on it, which mustn't hold the list once the pointer has gone.
        await Thumbnail(10).ClickAsync();
        await _viewer.WaitForReadyAsync(10);
        await _page.Mouse.MoveAsync(0, 0);
        await _viewer.ScrollToPageAsync(30);
        await Expect(Thumbnail(30)).ToBeInViewportAsync(new() { Ratio = 1 });

        ILocator Thumbnail(int page) =>
            _page.GetByRole(AriaRole.Button, new() { Name = $"Page {page} of 40", Exact = true });

        // With the keyboard, so the pointer stays where it is.
        async Task GoToAsync(int page)
        {
            await _page.GetByRole(AriaRole.Spinbutton, new() { Name = "Page", Exact = true }).FillAsync($"{page}");
            await _page.Keyboard.PressAsync("Enter");
            await _viewer.WaitForReadyAsync(page);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SidePanel_ShouldDrawTheThumbnailsThatFailed_WhenTheConnectionIsBack(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("documents/range-large.pdf");
        await _page.RouteAsync("**/documents/range-large.pdf", route => route.AbortAsync("internetdisconnected"));
        await _page.GetByRole(AriaRole.Button, new() { Name = "Pages and outline" }).ClickAsync();

        await _page.Locator(".tb-pdf-side").EvaluateAsync("""
            panel => {
                const list = [...panel.querySelectorAll('*')].find(part => part.scrollHeight > part.clientHeight + 1000);
                list.scrollTop = list.scrollHeight / 2;
            }
            """);
        var twentieth = _page.GetByRole(AriaRole.Button, new() { Name = "Page 20 of 40", Exact = true });
        await twentieth.ClickAsync();
        // The page is asked for after the thumbnail, so the thumbnail has failed by the time the page does.
        await Expect(_page.Locator(".tb-pdf-page[data-page-number='20']"))
            .ToHaveAttributeAsync("data-page-state", "error", new() { Timeout = 15_000 });
        await Expect(twentieth.Locator("img")).ToHaveCountAsync(0);
        await _page.UnrouteAsync("**/documents/range-large.pdf");
        await _page.EvaluateAsync("() => window.dispatchEvent(new Event('online'))");

        await Expect(twentieth.Locator("img")).ToHaveJSPropertyAsync("complete", true);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SidePanelOutline_ShouldGoToAnEntrysPage_WhenItIsChosen(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("documents/outline.pdf");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Pages and outline" }).ClickAsync();

        await _page.GetByRole(AriaRole.Tab, new() { Name = "Outline" }).ClickAsync();
        await _page.GetByRole(AriaRole.Treeitem, new() { Name = "Chapter 2" }).ClickAsync();

        await _viewer.WaitForReadyAsync(3);
        await ExpectToolbarPageAsync(3, 3);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SidePanelResults_ShouldListTheMatchesAndFollowTheCurrentOne_WhenASearchFindsMany(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("documents/tagged-pages.pdf");
        await _page.Tb().Button("Find in document").ClickAsync();
        await _page.GetByRole(AriaRole.Searchbox, new() { Name = "Find in document" }).FillAsync("guide");
        await Expect(_page.Locator("[data-part=search-count]")).ToHaveTextAsync("1 of 12");

        await _page.Tb().Button("Results").ClickAsync();

        var current = _page.Locator("[data-part=search-match][aria-current=true]");
        await Expect(current).ToHaveTextAsync("Page 1 of 12 Section 1 Page 1 of the guide.");
        await Expect(current.Locator("mark")).ToHaveTextAsync("guide");

        // Stepping back from the first match goes to the last, and the list follows.
        await _page.Tb().Button("Previous match").ClickAsync();
        await Expect(current).ToContainTextAsync("Page 12 of the guide.");
        await Expect(current).ToBeInViewportAsync();

        // A match chosen in the list shows on its page.
        var other = _page.Locator("[data-part=search-match]").Filter(new() { HasText = "Page 10 of the guide." });
        await other.ClickAsync();
        await Expect(_page.Locator("[data-part=search-count]")).ToHaveTextAsync("10 of 12");
        await Expect(other).ToHaveAttributeAsync("aria-current", "true");
        await Expect(_viewer.Page(10).Locator("[data-match-index]")).ToBeInViewportAsync();
    }

    /// <summary>The outline takes more than a Blazor Server hub's message size limit, which closes the circuit.
    /// </summary>
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SidePanelOutline_ShouldShowEveryEntry_WhenThereAreHundreds(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("documents/long-outline.pdf");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Pages and outline" }).ClickAsync();

        await _page.GetByRole(AriaRole.Tab, new() { Name = "Outline" }).ClickAsync();

        await Expect(_page.GetByRole(AriaRole.Treeitem)).ToHaveCountAsync(900);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToolbarFullScreen_ShouldFillTheScreenWithAViewerThatStillWorks_WhenPressed(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();
        var fullScreen = _page.GetByRole(AriaRole.Button, new() { Name = "Full screen" });

        await fullScreen.ClickAsync();

        await Expect(_viewer.Host).ToHaveAttributeAsync("data-full-screen", "true");
        await Expect(fullScreen).ToHaveAttributeAsync("aria-pressed", "true");
        var screen = await _page.EvaluateAsync<int[]>("() => [innerWidth, innerHeight]");
        var viewer = (await _page.Locator(".tb-pdf-root").BoundingBoxAsync())!;
        Assert.Equal((0, 0, screen[0], screen[1]), (viewer.X, viewer.Y, viewer.Width, viewer.Height));
        // The menu's list has to open above what fills the screen for a click to reach it.
        await _page.Tb().Select("Zoom").ChooseAsync(2.ToString("P0", CultureInfo.CurrentCulture));
        await Expect(_viewer.Host).ToHaveAttributeAsync("data-zoom", "2");

        await fullScreen.ClickAsync();

        await Expect(_viewer.Host).ToHaveAttributeAsync("data-full-screen", "false");
        await Expect(fullScreen).ToHaveAttributeAsync("aria-pressed", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldOnlyLeaveFullScreen_WhenTheFindBarOrADialogIsOpenToo(string browser)
    {
        Assert.SkipWhen(browser == "chromium", "Headless Chromium doesn't leave full screen on Escape.");
        await StartAsync(browser);
        await OpenAsync();
        var fullScreen = _page.GetByRole(AriaRole.Button, new() { Name = "Full screen" });
        await fullScreen.ClickAsync();
        await Expect(fullScreen).ToHaveAttributeAsync("aria-pressed", "true");
        await _page.Tb().Button("Find in document").ClickAsync();
        await Expect(_page.GetByRole(AriaRole.Searchbox, new() { Name = "Find in document" })).ToBeFocusedAsync();

        await _page.Keyboard.PressAsync("Escape");

        await Expect(fullScreen).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(_page.Locator("[data-part=search]")).ToBeVisibleAsync();

        await fullScreen.ClickAsync();
        await Expect(fullScreen).ToHaveAttributeAsync("aria-pressed", "true");
        await _page.Tb().Button("Document properties").ClickAsync();
        var properties = _page.GetByRole(AriaRole.Dialog, new() { Name = "Document properties" });
        await Expect(properties).ToBeVisibleAsync();

        await _page.Keyboard.PressAsync("Escape");

        await Expect(_viewer.Host).ToHaveAttributeAsync("data-full-screen", "false");
        await Expect(properties).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToolbarProperties_ShouldShowWhatTheDocumentSays_WhenPressed(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("documents/details.pdf");

        await _page.Tb().Button("Document properties").ClickAsync();

        var dialog = _page.GetByRole(AriaRole.Dialog, new() { Name = "Document properties" });
        await Expect(dialog.Locator("dt")).ToHaveTextAsync(["Title", "Author", "Subject", "Keywords", "Created",
            "Modified", "Application", "PDF producer", "PDF version", "Number of pages", "File size"]);
        await Expect(dialog.Locator("dd").First).ToHaveTextAsync("Trail guide");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SidePanelAttachments_ShouldDownloadTheFileUnderItsName_WhenItsButtonIsPressed(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("documents/details.pdf");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Pages and outline" }).ClickAsync();
        await _page.GetByRole(AriaRole.Tab, new() { Name = "Attachments" }).ClickAsync();
        await Expect(_page.Locator("[data-part=attachment-name]")).ToHaveTextAsync(["señales.txt", "ridge.xml"]);

        var download = await _page.RunAndWaitForDownloadAsync(() =>
            _page.Tb().Button("Download señales.txt").ClickAsync());

        Assert.Equal("señales.txt", download.SuggestedFilename);
        Assert.Equal("Bring water.",
            await File.ReadAllTextAsync(await download.PathAsync(), TestContext.Current.CancellationToken));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SidePanelLayers_ShouldHideWhatALayerDrawsAndBringItBack_WhenItsBoxAndResetArePressed(
        string browser)
    {
        await StartAsync(browser);
        await OpenAsync("documents/layers.pdf");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Pages and outline" }).ClickAsync();
        await _page.GetByRole(AriaRole.Tab, new() { Name = "Layers" }).ClickAsync();
        var ink = _page.GetByRole(AriaRole.Treeitem, new() { Name = "Ink" });
        await Expect(ink).ToHaveAttributeAsync("aria-checked", "true");
        await ExpectInkAsync("255 0 0");

        await _page.Tb().Tree("Layers").UncheckAsync("Ink");
        await Expect(ink).ToHaveAttributeAsync("aria-checked", "false");
        await ExpectInkAsync("255 255 255");
        await _page.Tb().Button("Reset layers").ClickAsync();

        await ExpectInkAsync("255 0 0");
        await Expect(ink).ToHaveAttributeAsync("aria-checked", "true");
        await Expect(_page.Locator(".tb-pdf-announcer")).ToHaveTextAsync("Layers reset");

        // The middle of the first page's block in the Ink layer, on a page 612 units wide.
        Task ExpectInkAsync(string color) => _page.WaitForFunctionAsync("""
            color => {
                const canvas = document.querySelector('.tb-pdf-page .tb-pdf-canvas');
                const scale = canvas.width / 612;
                const pixel = canvas.getContext('2d').getImageData(200 * scale, 200 * scale, 1, 1).data;
                return [...pixel].slice(0, 3).join(' ') === color;
            }
            """, color);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SidePanelLayers_ShouldHideThemAllAndShowTheFirst_WhenAHeadingsLayersExcludeEachOther(
        string browser)
    {
        await StartAsync(browser);
        await OpenAsync("documents/layers.pdf");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Pages and outline" }).ClickAsync();
        await _page.GetByRole(AriaRole.Tab, new() { Name = "Layers" }).ClickAsync();
        var layers = _page.Tb().Tree("Layers");
        await layers.CheckAsync("Names", "Spanish");
        await ExpectNamesAsync(heading: true, english: false, spanish: true);

        await layers.UncheckAsync("Names");
        await ExpectNamesAsync(heading: false, english: false, spanish: false);
        await layers.CheckAsync("Names");

        await ExpectNamesAsync(heading: true, english: true, spanish: false);

        async Task ExpectNamesAsync(bool heading, bool english, bool spanish)
        {
            foreach (var (name, shown) in new[] { ("Names", heading), ("English", english), ("Spanish", spanish) })
            {
                await Expect(await layers.RowAsync(name))
                    .ToHaveAttributeAsync("aria-checked", shown ? "true" : "false");
            }
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PageLink_ShouldGoToItsPage_WhenClicked(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("documents/links.pdf");

        await _page.GetByRole(AriaRole.Link, new() { Name = "Go to page 2" }).First.ClickAsync();

        await _viewer.WaitForReadyAsync(2);
        await ExpectToolbarPageAsync(2, 2);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task WebLink_ShouldOpenInANewTab_WhenClicked(string browser)
    {
        await StartAsync(browser);
        await OpenAsync("documents/links.pdf");
        await _page.Context.RouteAsync("https://example.com/**", route => route.FulfillAsync(new() { Body = "Trails" }));

        var popup = await _page.RunAndWaitForPopupAsync(() =>
            _page.GetByRole(AriaRole.Link, new() { Name = "Link to https://example.com/trails" }).ClickAsync());

        Assert.Equal("https://example.com/trails", popup.Url);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Retry_ShouldOpenTheDocument_WhenTheServerAnswersAgain(string browser)
    {
        await StartAsync(browser);
        await _page.RouteAsync("**/documents/letter.pdf", route => route.FulfillAsync(new() { Status = 503 }));
        await _page.GotoAsync("/?doc=documents/letter.pdf");
        var retry = _page.GetByRole(AriaRole.Button, new() { Name = "Retry" });
        await Expect(retry).ToBeVisibleAsync();
        await _page.UnrouteAsync("**/documents/letter.pdf");

        await retry.PressAsync("Enter");

        await _viewer.WaitForReadyAsync();
        await Expect(retry).ToHaveCountAsync(0);
        await Expect(_page.Locator(".tb-pdf-viewport")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Viewer_ShouldShowProgressOverThePages_WhenADocumentIsSlowToOpen(string browser)
    {
        await StartAsync(browser);
        var document = new TaskCompletionSource();
        await _page.RouteAsync("**/documents/letter.pdf", async route =>
        {
            await document.Task;
            await route.ContinueAsync();
        });
        var progress = _page.GetByRole(AriaRole.Progressbar, new() { Name = "Loading…" });

        try
        {
            await _page.GotoAsync("/?doc=documents/letter.pdf");

            await Expect(progress).ToBeVisibleAsync();
            await Expect(_page.Locator(".tb-pdf-page-status")).ToHaveTextAsync("Loading…");
            // Centered over the pages, whose area is the viewer without its toolbar.
            Assert.True(await progress.EvaluateAsync<bool>("""
                loading => {
                    const [ring, pages] = [loading.querySelector('[data-part=ring]'), loading.parentElement]
                        .map(element => element.getBoundingClientRect());
                    return Math.abs(ring.x + ring.width / 2 - pages.x - pages.width / 2) < 1
                        && Math.abs(ring.y + ring.height / 2 - pages.y - pages.height / 2) < 1;
                }
                """));
        }
        finally
        {
            document.SetResult();
        }

        await _viewer.WaitForReadyAsync(1);
        await Expect(progress).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ProtectedDocument_ShouldOpen_WhenItsPasswordIsTypedAndEnterPressed(string browser)
    {
        await StartAsync(browser);
        await _page.GotoAsync("/?doc=documents/encrypted-user.pdf");

        var password = _page.GetByRole(AriaRole.Dialog, new() { Name = "Password needed" }).GetByLabel("Password");
        await Expect(password).ToBeFocusedAsync();
        await password.FillAsync("user");
        await password.PressAsync("Enter");

        await _viewer.WaitForReadyAsync(1);
        await Expect(_page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ProtectedDocument_ShouldSayThePasswordIsWrong_WhenAWrongOneIsTried(string browser)
    {
        await StartAsync(browser);
        await _page.GotoAsync("/?doc=documents/encrypted-user.pdf");
        var dialog = _page.GetByRole(AriaRole.Dialog, new() { Name = "Password needed" });

        await dialog.GetByLabel("Password").FillAsync("wrong");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Open" }).ClickAsync();

        // In the form, since the announcer also says it, for a moment, in a hidden paragraph.
        await Expect(dialog.Locator("form").GetByText("That password isn't right.")).ToBeVisibleAsync();
        await dialog.GetByLabel("Password").FillAsync("user");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Open" }).ClickAsync();
        await _viewer.WaitForReadyAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ToolbarOpen_ShouldShowTheChosenFile_WhenOneIsPicked(string browser)
    {
        await StartAsync(browser);
        await _page.GotoAsync("/?doc=documents/letter.pdf&open=true");
        await _viewer.WaitForReadyAsync(1);

        var chooser = await _page.RunAndWaitForFileChooserAsync(() =>
            _page.GetByRole(AriaRole.Button, new() { Name = "Open a PDF" }).ClickAsync());
        await chooser.SetFilesAsync(Path.Combine(DocumentsDirectory, "a4.pdf"));

        await ExpectToolbarPageAsync(1, 1);
        Assert.Empty(_consoleProblems);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DrawTool_ShouldCreateDomRegionAndNotifyDotNet_WhenDraggedWithRealMouse(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();
        await ActivateDrawToolAsync();

        await _viewer.DrawAsync(Drawn);

        await Expect(_viewer.Regions()).ToHaveCountAsync(1);
        var id = (await _viewer.Regions().GetAttributeAsync("data-region-id"))!;
        await Expect(TestId("last-change")).ToHaveTextAsync($"Added User {id}");
        await Expect(_page.Locator($"[data-listed-region=\"{id}\"]")).ToBeVisibleAsync();

        RectAssert.Near(Drawn, await _viewer.PageRectAsync(id));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DrawShortcut_ShouldDrawARegion_WhenTheRectangleIsMovedAndKeptWithEnter(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();
        await ActivateDrawToolAsync();
        await _page.Locator(".tb-pdf-viewport").FocusAsync();

        await _page.Keyboard.PressAsync("d");
        var placed = (await _page.Locator("[data-draft]").BoundingBoxAsync())!;
        await _page.Keyboard.PressAsync("Control+ArrowRight");
        await _page.Keyboard.PressAsync("Enter");

        await Expect(_viewer.Regions()).ToHaveCountAsync(1);
        var id = (await _viewer.Regions().GetAttributeAsync("data-region-id"))!;
        await Expect(TestId("last-change")).ToHaveTextAsync($"Added User {id}");
        // A quarter of letter.pdf's width and an eighth of its height, moved ten page units right.
        var rect = await _viewer.PageRectAsync(id);
        Assert.Equal((153, 99), (Math.Round(rect.Width), Math.Round(rect.Height)));
        var kept = (await _viewer.Region(id).BoundingBoxAsync())!;
        Assert.Equal(10, (kept.X - placed.X) * rect.Width / kept.Width, tolerance: 0.05);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Region_ShouldReportUserOriginToDotNet_WhenDragged(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();
        await TestId("add-region").ClickAsync();
        await Expect(TestId("last-change")).ToHaveTextAsync("Added Api code-1");

        await _viewer.DragRegionByAsync("code-1", 40, 20);

        await Expect(TestId("last-change")).ToHaveTextAsync("Updated User code-1");
        RectAssert.Near(new PageRect(90, 70, 150, 80), await _viewer.PageRectAsync("code-1"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Regions_ShouldLeaveOutDecorativeRegions_WhenTheAppAddsOne(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();

        await TestId("add-region").ClickAsync();
        await TestId("add-decorative-region").ClickAsync();

        await Expect(_viewer.DecorativeRegions).ToHaveCountAsync(1);
        await Expect(_viewer.Region("code-2")).ToHaveAttributeAsync("aria-hidden", "true");
        await Expect(_viewer.Regions()).ToHaveCountAsync(1);
        await Expect(_viewer.Regions()).ToHaveAttributeAsync("data-region-id", "code-1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Region_ShouldMoveWhereClicked_WhenClickedAgainOnceSelectedAndThenThePageIsClicked(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();
        await TestId("add-region").ClickAsync();
        await Expect(TestId("last-change")).ToHaveTextAsync("Added Api code-1");
        var before = await _viewer.PageRectAsync("code-1");
        var box = (await _viewer.Region("code-1").BoundingBoxAsync())!;
        var (x, y) = (box.X + box.Width / 2, box.Y + box.Height / 2);

        // A click selects it, a second picks it up, and a click on the page puts it down 100 pixels to the right.
        await _page.Mouse.ClickAsync(x, y);
        await _page.Mouse.ClickAsync(x, y);
        await _page.Mouse.ClickAsync(x + 100, y);

        await Expect(TestId("last-change")).ToHaveTextAsync("Updated User code-1");
        var after = await _viewer.PageRectAsync("code-1");
        Assert.Equal(before.X + 100 * before.Width / box.Width, after.X, tolerance: 0.05);
        Assert.Equal(before.Y, after.Y, tolerance: 0.05);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task OnSelectionChanged_ShouldReportSelectionAndDeselection_WhenUserClicks(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();
        await TestId("add-region").ClickAsync();
        await Expect(TestId("last-change")).ToHaveTextAsync("Added Api code-1");

        await _viewer.ClickRegionAsync("code-1");
        await Expect(TestId("selected-region")).ToHaveTextAsync("code-1");
        await Expect(TestId("selected-ids")).ToHaveTextAsync("code-1");

        // The page's top-right corner is empty and on screen. In this fit-width layout, the bottom of the page isn't.
        var box = (await _viewer.Page(1).BoundingBoxAsync())!;
        await _page.Mouse.ClickAsync(box.X + box.Width - 20, box.Y + 20);
        await Expect(TestId("selected-region")).ToHaveTextAsync("none");
        await Expect(TestId("selected-ids")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SelectedRegionId_ShouldSelectRegion_WhenSetInRenderThatAddsIt(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();

        await TestId("add-selected-region").ClickAsync();

        await Expect(_viewer.Region("code-1")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(TestId("selected-ids")).ToHaveTextAsync("code-1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Region_ShouldHaveAccessibleRoleAndName_WhenAddedFromDotNet(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();

        await TestId("add-region").ClickAsync();

        await Expect(_page.GetByRole(AriaRole.Option, new() { Name = "Region code-1" })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Circuit_ShouldCarryNoPdfBytes_WhenOpeningLocalFile(string browser)
    {
        Assert.SkipUnless(TestHostFixture.OnServer, "It checks the Blazor Server circuit.");
        await StartAsync(browser);
        var path = Path.Combine(DocumentsDirectory, "range-large.pdf");
        var circuitBytes = 0L;
        var sawPdfHeader = false;
        _page.WebSocket += (_, socket) =>
        {
            void Inspect(IWebSocketFrame frame)
            {
                var text = frame.Text ?? Encoding.Latin1.GetString(frame.Binary ?? []);
                Interlocked.Add(ref circuitBytes, text.Length);
                sawPdfHeader |= text.Contains("%PDF", StringComparison.Ordinal);
            }
            socket.FrameSent += (_, frame) => Inspect(frame);
            socket.FrameReceived += (_, frame) => Inspect(frame);
        };

        await _page.GotoAsync("/");
        await TestId("file-input").SetInputFilesAsync(path);

        await Expect(_viewer.Host).ToHaveAttributeAsync("data-page-count", "40");
        await _viewer.WaitForReadyAsync();
        Assert.False(sawPdfHeader);
        var limit = new FileInfo(path).Length / 4;
        Assert.True(Interlocked.Read(ref circuitBytes) < limit, $"Circuit carried {circuitBytes} bytes.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task BrowserFile_ShouldOpenAnyFileAnUploadLists_WhenItWasChosenWithoutUploading(string browser)
    {
        await StartAsync(browser);
        await _page.GotoAsync("/upload");
        var upload = _page.Tb().FileUpload("Documents");
        await upload.ChooseAsync(Path.Combine(DocumentsDirectory, "letter.pdf"));
        await upload.ChooseAsync(Path.Combine(DocumentsDirectory, "range-large.pdf"));

        await _page.GetByRole(AriaRole.Button, new() { Name = "Open letter.pdf" }).ClickAsync();
        await Expect(_viewer.Host).ToHaveAttributeAsync("data-page-count", "3");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Open range-large.pdf" }).ClickAsync();

        await Expect(_viewer.Host).ToHaveAttributeAsync("data-page-count", "40");
        Assert.Equal(["letter.pdf", "range-large.pdf"], await upload.FilesAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task UrlSource_ShouldUsePartialResponses_WhenServedByAspNetCore(string browser)
    {
        await StartAsync(browser);
        var statuses = new List<int>();
        var transferred = 0L;
        _page.Response += (_, response) =>
        {
            if (response.Url.EndsWith("range-large.pdf", StringComparison.Ordinal))
            {
                statuses.Add(response.Status);
                if (response.Headers.TryGetValue("content-length", out var length) && response.Status == 206)
                {
                    Interlocked.Add(ref transferred, long.Parse(length));
                }
            }
        };

        await OpenAsync("documents/range-large.pdf");

        Assert.Contains(206, statuses);
        var fileSize = new FileInfo(Path.Combine(DocumentsDirectory, "range-large.pdf")).Length;
        var fetched = Interlocked.Read(ref transferred);
        Assert.True(fetched < fileSize, $"Fetched {fetched} of {fileSize} bytes for one page.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task StreamSource_ShouldLoadInRangesWithNoPdfBytesOnTheCircuit_WhenServedByTheEndpoint(string browser)
    {
        Assert.SkipUnless(TestHostFixture.OnServer, "It checks the Blazor Server circuit.");
        await StartAsync(browser);
        var statuses = new List<int>();
        var transferred = 0L;
        _page.Response += (_, response) =>
        {
            if (response.Url.Contains("/_trailblazor/pdf-viewer/streams/", StringComparison.Ordinal))
            {
                statuses.Add(response.Status);
                if (response.Headers.TryGetValue("content-length", out var length) && response.Status == 206)
                {
                    Interlocked.Add(ref transferred, long.Parse(length));
                }
            }
        };
        var circuitBytes = 0L;
        var sawPdfHeader = false;
        _page.WebSocket += (_, socket) =>
        {
            void Inspect(IWebSocketFrame frame)
            {
                var text = frame.Text ?? Encoding.Latin1.GetString(frame.Binary ?? []);
                Interlocked.Add(ref circuitBytes, text.Length);
                sawPdfHeader |= text.Contains("%PDF", StringComparison.Ordinal);
            }
            socket.FrameSent += (_, frame) => Inspect(frame);
            socket.FrameReceived += (_, frame) => Inspect(frame);
        };

        await _page.GotoAsync("/?stream=range-large.pdf");
        await _viewer.WaitForReadyAsync();

        await Expect(_viewer.Host).ToHaveAttributeAsync("data-page-count", "40");
        var fileSize = new FileInfo(Path.Combine(DocumentsDirectory, "range-large.pdf")).Length;
        Assert.Contains(206, statuses);
        var fetched = Interlocked.Read(ref transferred);
        Assert.True(fetched < fileSize, $"Fetched {fetched} of {fileSize} bytes for one page.");
        Assert.False(sawPdfHeader);
        var carried = Interlocked.Read(ref circuitBytes);
        Assert.True(carried < fileSize / 4, $"Circuit carried {carried} bytes.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SecureDocument_ShouldReportNetworkError_WhenUserIsNotSignedIn(string browser)
    {
        await StartAsync(browser);
        await _page.GotoAsync("/?doc=secure-documents/letter.pdf");

        await Expect(_viewer.Host).ToHaveAttributeAsync("data-document-state", "error");
        await Expect(_viewer.Host).ToHaveAttributeAsync("data-error-code", "network");
        await Expect(TestId("last-error")).ToHaveTextAsync("Network");
        await Expect(_page.Locator(".tb-pdf-announcer")).ToHaveTextAsync("Couldn't open the document");
        // The message is in the middle of where the pages would be.
        var (pages, message) = (await _viewer.Host.BoundingBoxAsync(),
            await _page.Locator("[data-part=open-failed]").BoundingBoxAsync());
        Assert.Equal(pages!.X + pages.Width / 2, message!.X + message.Width / 2, 1.0);
        Assert.Equal(pages.Y + pages.Height / 2, message.Y + message.Height / 2, 1.0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SecureDocument_ShouldOpen_WhenUserHasAuthenticationCookie(string browser)
    {
        await StartAsync(browser);
        await _page.GotoAsync("/demo-sign-in");

        await OpenAsync("secure-documents/letter.pdf");

        await Expect(_viewer.Host).ToHaveAttributeAsync("data-page-count", "3");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Viewer_ShouldKeepWorking_WhenCircuitIsLost(string browser)
    {
        Assert.SkipUnless(TestHostFixture.OnServer, "It checks the Blazor Server circuit.");
        await StartAsync(browser);
        await OpenAsync();
        await TestId("add-region").ClickAsync();
        await Expect(TestId("last-change")).ToHaveTextAsync("Added Api code-1");

        await _page.EvaluateAsync("() => Blazor.disconnect()");

        await _viewer.DragRegionByAsync("code-1", 30, 0);
        var rect = await _viewer.PageRectAsync("code-1");
        Assert.True(rect.X > 50, $"Expected the region to move from x 50, but it is at {rect.X}.");

        // .NET never heard about the drag, which shows the circuit really was gone while the viewer kept working.
        await TestId("add-region").ClickAsync();
        await Expect(TestId("last-change")).ToHaveTextAsync("Added Api code-1");
        await Expect(_viewer.Regions()).ToHaveCountAsync(1);
    }

    /// <summary>
    /// Draws on a test host page whose drawn-region handler waits on a dialog, and returns the ID of the draft it
    /// leaves.
    /// </summary>
    private async Task<string> DrawWithConfirmDialogAsync()
    {
        await _page.GotoAsync("/?doc=documents/letter.pdf&confirmDraw=true");
        await _viewer.WaitForReadyAsync();
        await ActivateDrawToolAsync();
        await _viewer.DrawAsync(Drawn);
        await Expect(TestId("confirm-dialog")).ToBeVisibleAsync();
        return (await _viewer.Drafts.GetAttributeAsync("data-draft-id"))!;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DrawDialog_ShouldShowDraftThatIsNotAnRegion_WhenDrawnHandlerIsWaiting(string browser)
    {
        await StartAsync(browser);
        await DrawWithConfirmDialogAsync();

        await Expect(_viewer.Drafts).ToBeVisibleAsync();
        await Expect(_viewer.Regions()).ToHaveCountAsync(0);
        await Expect(_viewer.Host).ToHaveAttributeAsync("data-selected-region", "");
        await Expect(TestId("region-list").Locator("li")).ToHaveCountAsync(0);
        await Expect(TestId("last-change")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DrawDialog_ShouldLeaveViewerInteractive_WhenDrawnHandlerIsWaiting(string browser)
    {
        await StartAsync(browser);
        await DrawWithConfirmDialogAsync();

        // The handler is still waiting on the dialog, but commands and rendering must keep working.
        await TestId("add-region").ClickAsync();
        await Expect(TestId("last-change")).ToHaveTextAsync("Added Api code-1");
        await ActivateSelectToolAsync();
        await _viewer.DragRegionByAsync("code-1", 40, 20);
        await Expect(TestId("last-change")).ToHaveTextAsync("Updated User code-1");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Next page" }).ClickAsync();
        await _viewer.WaitForReadyAsync(2);
        await Expect(TestId("confirm-dialog")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DrawDialog_ShouldLeaveNoRegionBehind_WhenCanceled(string browser)
    {
        await StartAsync(browser);
        await DrawWithConfirmDialogAsync();

        await TestId("dialog-cancel").ClickAsync();

        await Expect(TestId("confirm-dialog")).ToBeHiddenAsync();
        await Expect(_viewer.Drafts).ToHaveCountAsync(0);
        await Expect(_viewer.Regions()).ToHaveCountAsync(0);
        await Expect(TestId("region-list").Locator("li")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DrawDialog_ShouldCommitOneRegionWithDrawnId_WhenSaved(string browser)
    {
        await StartAsync(browser);
        var id = await DrawWithConfirmDialogAsync();

        await TestId("dialog-save").ClickAsync();

        await Expect(TestId("confirm-dialog")).ToBeHiddenAsync();
        await Expect(_viewer.Region(id)).ToBeVisibleAsync();
        await Expect(_viewer.Regions()).ToHaveCountAsync(1);
        await Expect(_viewer.Drafts).ToHaveCountAsync(0);
        await Expect(TestId("region-list").Locator("li")).ToHaveCountAsync(1);
        await Expect(_page.Locator($"[data-listed-region=\"{id}\"]")).ToBeVisibleAsync();
        await Expect(TestId("last-kind")).ToHaveTextAsync("heading");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DrawDialog_ShouldDiscardSecondDraftAndKeepFirst_WhenUserDrawsAgainWhileDialogIsOpen(
        string browser)
    {
        await StartAsync(browser);
        var first = await DrawWithConfirmDialogAsync();

        await _viewer.DrawAsync(new PageRect(370, 400, 120, 150));

        // The test host's handler returns at once for the second drawing, so only that draft is discarded.
        await Expect(_viewer.Drafts).ToHaveCountAsync(1);
        await Expect(_viewer.Drafts).ToHaveAttributeAsync("data-draft-id", first);
        await Expect(TestId("confirm-dialog")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DrawDialog_ShouldCloseAndAddNothingToNewDocument_WhenAnotherFileOpensWhileItWaits(string browser)
    {
        await StartAsync(browser);
        await DrawWithConfirmDialogAsync();

        await TestId("file-input").SetInputFilesAsync(Path.Combine(DocumentsDirectory, "a4.pdf"));

        await Expect(_viewer.Host).ToHaveAttributeAsync("data-page-count", "1");
        await _viewer.WaitForReadyAsync();
        await Expect(TestId("confirm-dialog")).ToBeHiddenAsync();
        await Expect(_viewer.Drafts).ToHaveCountAsync(0);
        await Expect(_viewer.Regions()).ToHaveCountAsync(0);
        await Expect(TestId("region-list").Locator("li")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DrawTool_ShouldDiscardDrawnRegion_WhenCircuitIsLostAndHandlerCannotBeAsked(string browser)
    {
        Assert.SkipUnless(TestHostFixture.OnServer, "It checks the Blazor Server circuit.");
        await StartAsync(browser);
        await _page.GotoAsync("/?doc=documents/letter.pdf&confirmDraw=true");
        await _viewer.WaitForReadyAsync();
        await ActivateDrawToolAsync();
        await _page.EvaluateAsync("() => Blazor.disconnect()");

        await _viewer.DrawAsync(Drawn);

        await Expect(_viewer.Drafts).ToHaveCountAsync(0);
        await Expect(_viewer.Regions()).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ReadOnly_ShouldSuspendEditingAndResumeIt_WhenToggledFromDotNet(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();
        await TestId("add-region").ClickAsync();
        await Expect(_viewer.Region("code-1")).ToBeVisibleAsync();

        await TestId("toggle-read-only").ClickAsync();
        await Expect(_viewer.Host).ToHaveAttributeAsync("data-readonly", "true");
        // The kit's drag waits until the region catches the pointer, which it doesn't while read-only, so this drags
        // the mouse across it directly.
        var box = (await _viewer.Region("code-1").BoundingBoxAsync())!;
        await _page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        await _page.Mouse.DownAsync();
        await _page.Mouse.MoveAsync(box.X + box.Width / 2 + 40, box.Y + box.Height / 2 + 20, new() { Steps = 5 });
        await _page.Mouse.UpAsync();
        var whileReadOnly = await _viewer.PageRectAsync("code-1");
        await TestId("toggle-read-only").ClickAsync();
        await Expect(_viewer.Host).ToHaveAttributeAsync("data-readonly", "false");
        await _viewer.DragRegionByAsync("code-1", 40, 20);

        Assert.Equal(new PageRect(50, 50, 150, 80), whileReadOnly);
        await Expect(TestId("last-change")).ToHaveTextAsync("Updated User code-1");
        RectAssert.Near(new PageRect(90, 70, 150, 80), await _viewer.PageRectAsync("code-1"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DeleteKey_ShouldRemoveRegionOnlyOnceApplicationRemovesIt_WhenDeleteRequestsAreHandled(
        string browser)
    {
        await StartAsync(browser);
        await _page.GotoAsync("/?doc=documents/letter.pdf&confirmDelete=true");
        await _viewer.WaitForReadyAsync();
        await TestId("add-region").ClickAsync();
        await _viewer.Region("code-1").ClickAsync();

        await _page.Keyboard.PressAsync("Delete");
        await Expect(TestId("confirm-delete")).ToHaveTextAsync("Delete code-1");
        var afterKey = await _viewer.Regions().CountAsync();
        await TestId("confirm-delete").ClickAsync();

        Assert.Equal(1, afterKey);
        await Expect(_viewer.Regions()).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveRegionByAsync_ShouldNudgeRegionAndReportItAsUserChange_WhenCalledFromDotNet(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();
        await TestId("add-region").ClickAsync();
        await _viewer.Region("code-1").ClickAsync();
        await Expect(TestId("selected-region")).ToHaveTextAsync("code-1");

        await TestId("nudge-right").ClickAsync();

        await Expect(_viewer.Region("code-1")).ToHaveAttributeAsync("data-page-rect", "60,50,150,80");
        await Expect(TestId("last-change")).ToHaveTextAsync("Updated User code-1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AnnounceAsync_ShouldPutMessageInLiveRegion_WhenCalledFromDotNet(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();

        await TestId("announce").ClickAsync();

        await Expect(_page.Locator(".tb-pdf-announcer")).ToHaveTextAsync("Sample announcement");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task KeyboardScope_ShouldMoveSelectedRegion_WhenAltArrowIsPressedInApplicationPanel(string browser)
    {
        await StartAsync(browser);
        await _page.GotoAsync("/?doc=documents/letter.pdf&keyboardScope=true");
        await _viewer.WaitForReadyAsync(1);
        await TestId("add-region").ClickAsync();
        await _viewer.ClickRegionAsync("code-1");
        await Expect(TestId("selected-region")).ToHaveTextAsync("code-1");

        await TestId("tool-select").FocusAsync();
        await _page.Keyboard.PressAsync("Alt+ArrowRight");

        await Expect(_viewer.Region("code-1")).ToHaveAttributeAsync("data-page-rect", "51,50,150,80");
        await Expect(TestId("last-change")).ToHaveTextAsync("Updated User code-1");
        await Expect(TestId("tool-select")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DrawTool_ShouldReturnKindToDotNet_WhenToolHasKind(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();
        await ActivateDrawToolAsync();

        await _viewer.DrawAsync(Drawn);

        await Expect(TestId("last-kind")).ToHaveTextAsync("heading");
        await Expect(_page.Locator("[data-region-kind=\"heading\"]")).ToHaveCountAsync(1);
        await Expect(_page.GetByRole(AriaRole.Option, new() { Name = "Heading region" })).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task HeadlessOptions_ShouldApply_WhenSetOnComponent(string browser)
    {
        await StartAsync(browser);
        await _page.GotoAsync("/?doc=documents/letter.pdf&headless=true");
        await _viewer.WaitForReadyAsync();

        await Expect(_page.GetByRole(AriaRole.Toolbar)).ToHaveCountAsync(0);
        var host = (await _viewer.Host.BoundingBoxAsync())!;
        var page = (await _viewer.Page(1).BoundingBoxAsync())!;
        Assert.True(page.Height <= host.Height, "Expected the whole page to fit.");

        await ActivateDrawToolAsync();
        await _viewer.DrawAsync(new PageRect(128.3, 182.7, 159.4, 142.6));
        await Expect(_viewer.Regions()).ToHaveCountAsync(1);
        var id = (await _viewer.Regions().GetAttributeAsync("data-region-id"))!;
        var rect = await _viewer.PageRectAsync(id);
        Assert.All([rect.X, rect.Y, rect.Width, rect.Height], value => Assert.Equal(Math.Round(value), value));
        await Expect(_viewer.Host).ToHaveAttributeAsync("data-region-hit-area", "border");

        await ActivateSelectToolAsync();
        await _viewer.Region(id).FocusAsync();
        await _page.Keyboard.PressAsync("Delete");
        await Expect(_viewer.Regions()).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task HeadlessOptions_ShouldMeasureAsDisplayed_WhenPageHasItsOwnRotation(string browser)
    {
        await StartAsync(browser);
        await _page.GotoAsync("/?doc=documents/rotate-90.pdf&headless=true");
        await _viewer.WaitForReadyAsync();

        await Expect(_viewer.Page(1)).ToHaveAttributeAsync("data-page-width", "792");
        await Expect(_viewer.Page(1)).ToHaveAttributeAsync("data-page-height", "612");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SetPageRotation_ShouldRotateDisplayedPage_WhenCalledFromDotNet(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();

        await TestId("rotate-page").ClickAsync();

        await Expect(_viewer.Page(1)).ToHaveAttributeAsync("data-rotation", "180");
        await _viewer.WaitForReadyAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CopyDocumentTo_ShouldDeliverAllBytes_WhenDocumentExceedsHubMessageLimit(string browser)
    {
        await StartAsync(browser);
        var path = Path.Combine(DocumentsDirectory, "range-large.pdf");
        await _page.GotoAsync("/");
        await TestId("file-input").SetInputFilesAsync(path);
        await _viewer.WaitForReadyAsync();

        await TestId("read-bytes").ClickAsync();

        await Expect(TestId("document-bytes")).ToHaveTextAsync(new FileInfo(path).Length.ToString());
        Assert.Empty(_consoleProblems);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FileInput_ShouldReopenDocument_WhenSameFileIsChosenAgain(string browser)
    {
        await StartAsync(browser);
        var path = Path.Combine(DocumentsDirectory, "letter.pdf");
        await _page.GotoAsync("/");
        await TestId("file-input").SetInputFilesAsync(path);
        await Expect(TestId("load-count")).ToHaveTextAsync("1");

        await TestId("file-input").SetInputFilesAsync(path);

        await Expect(TestId("load-count")).ToHaveTextAsync("2");
        await _viewer.WaitForReadyAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FileInput_ShouldShowFirstPage_WhenShorterFileReplacesDocumentOnHighPage(string browser)
    {
        await StartAsync(browser);
        await _page.GotoAsync("/");
        await TestId("file-input").SetInputFilesAsync(Path.Combine(DocumentsDirectory, "letter.pdf"));
        await _viewer.WaitForReadyAsync();
        await _page.GetByRole(AriaRole.Button, new() { Name = "Next page" }).ClickAsync();
        await _page.GetByRole(AriaRole.Button, new() { Name = "Next page" }).ClickAsync();
        await _viewer.WaitForReadyAsync(3);

        await TestId("file-input").SetInputFilesAsync(Path.Combine(DocumentsDirectory, "a4.pdf"));

        // Until the new file starts loading, the old document still counts as ready on page 3, so name page 1.
        await _viewer.WaitForReadyAsync(1);
        await ExpectToolbarPageAsync(1, 1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task FileInput_ShouldReportInvalidPdf_WhenFileIsCorrupt(string browser)
    {
        await StartAsync(browser);
        await _page.GotoAsync("/");

        await TestId("file-input").SetInputFilesAsync(new FilePayload
        {
            Name = "corrupt.pdf",
            MimeType = "application/pdf",
            Buffer = Encoding.UTF8.GetBytes("this is not a pdf"),
        });

        await Expect(_viewer.Host).ToHaveAttributeAsync("data-document-state", "error");
        await Expect(TestId("last-error")).ToHaveTextAsync("InvalidPdf");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task GoToPageAsync_ShouldCompleteAfterPageHasRendered_WhenAwaited(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();

        await TestId("go-to-page-3").ClickAsync();
        await Expect(TestId("shown-page")).ToHaveTextAsync("3");

        // Read once, without retrying: the test host shows the page only after the await, so it has rendered by then.
        Assert.Equal("rendered", await _viewer.Page(3).GetAttributeAsync("data-page-state"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Controller_ShouldRunCommandsOnOpeningDocument_WhenIssuedBeforeViewerAttached(string browser)
    {
        await StartAsync(browser);
        await _page.GotoAsync("/?doc=documents/letter.pdf&earlyCommands=true");

        await _viewer.WaitForToolAsync(PdfTool.DrawRectangle, "heading");
        await _viewer.WaitForReadyAsync(3);
        await ExpectToolbarPageAsync(3, 3);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Options_ShouldTakeEffect_WhenChangedAfterViewerAttached(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();
        await Expect(_viewer.Host).ToHaveAttributeAsync("data-region-hit-area", "fill");

        await TestId("border-hit-area").ClickAsync();

        await Expect(_viewer.Host).ToHaveAttributeAsync("data-region-hit-area", "border");
        await Expect(_viewer.Page(1)).ToHaveAttributeAsync("data-page-state", "rendered");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Viewer_ShouldWorkAgainWithoutErrors_WhenPageIsReloaded(string browser)
    {
        await StartAsync(browser);
        await OpenAsync();

        await _page.ReloadAsync();

        await _viewer.WaitForReadyAsync();
        Assert.Empty(_consoleProblems);
    }
}
