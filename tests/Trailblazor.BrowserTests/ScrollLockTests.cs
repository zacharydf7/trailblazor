namespace Trailblazor.BrowserTests;

// Runs in a browser that draws its scrollbars, since a test browser hides them by default and nothing could shift.
public class ScrollLockTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Button(IPage page, string name) =>
        page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private Task<IPage> OpenPageAsync() => OpenAsync(BrowserFixture.ChromiumWithScrollbars, "/scroll-lock");

    private static Task<double> BodyWidthAsync(IPage page) =>
        page.EvaluateAsync<double>("() => document.body.getBoundingClientRect().width");

    private static Task<double[]> BodySidesAsync(IPage page) => page.EvaluateAsync<double[]>("""
        () => {
            const box = document.body.getBoundingClientRect();
            return [box.left, box.right];
        }
        """);

    private static Task WaitForNoScrollbarAsync(IPage page) =>
        page.WaitForFunctionAsync("() => innerWidth === document.documentElement.clientWidth");

    private static Task<double> RootPaddingAsync(IPage page) =>
        page.EvaluateAsync<double>("() => parseFloat(getComputedStyle(document.documentElement).paddingRight)");

    private static Task WaitForScrollbarAsync(IPage page, bool shown) => page.WaitForFunctionAsync("""
        shown => (innerWidth > document.documentElement.clientWidth) === shown
            && (parseFloat(document.documentElement.style.getPropertyValue('--_tb-page-scrollbar-right')) > 0) === shown
        """, shown);

    // Only Firefox with classic scrollbars draws the scrollbar on the left, and these tests run in Chromium, so they
    // set the room it takes there by hand.
    private static Task MarkLeftScrollbarAsync(IPage page, double width) => page.EvaluateAsync("""
        width => {
            const { style } = document.documentElement;
            style.setProperty('--_tb-page-scrollbar-left', `${width}px`);
            style.setProperty('--_tb-page-scrollbar-right', '0px');
        }
        """, width);

    private static Task WaitForNoLeftScrollbarAsync(IPage page) => page.WaitForFunctionAsync(
        "() => document.documentElement.style.getPropertyValue('--_tb-page-scrollbar-left') === '0px'");

    private static async Task<IPage> GrowAsync(IPage page)
    {
        await Button(page, "Grow").ClickAsync();
        await WaitForScrollbarAsync(page, true);
        return page;
    }

    private static async Task OpenModalAsync(IPage page)
    {
        await Button(page, "Open modal").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Modal_ShouldHoldThePageStillAndCoverTheWindow_WhenItTakesAwayAScrollbar()
    {
        var page = await GrowAsync(await OpenPageAsync());
        var width = await BodyWidthAsync(page);

        await OpenModalAsync(page);
        await WaitForNoScrollbarAsync(page);

        Assert.Equal(width, await BodyWidthAsync(page));
        Assert.Equal("dialog", await page.EvaluateAsync<string?>(
            "() => document.elementFromPoint(innerWidth - 3, innerHeight / 2)?.localName"));

        await page.Keyboard.PressAsync("Escape");
        await WaitForScrollbarAsync(page, true);
        Assert.Equal(width, await BodyWidthAsync(page));
        Assert.Equal(0, await RootPaddingAsync(page));
    }

    public static MatrixTheoryData<string, string> StyledPages => new(["Open modal", "Open overlay"],
    [
        "html { padding-inline: 40px 20px; }", "html { scrollbar-gutter: stable both-edges; }",
        "body { overflow-x: hidden; }", "html, body { block-size: 100%; margin: 0; } body { overflow: auto; }",
    ]);

    [Theory, MemberData(nameof(StyledPages))]
    public async Task Lock_ShouldHoldThePageAndAStickyButtonStill_WhenTheAppStylesItsRootOrBody(string opens,
        string css)
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenPageAsync();
        await page.AddStyleTagAsync(new() { Content = $"{css} main button {{ position: sticky; top: 0; }}" });
        await Button(page, "Grow").ClickAsync();
        await page.WaitForFunctionAsync("() => document.documentElement.scrollHeight > innerHeight * 2");
        await page.EvaluateAsync("() => scrollTo(0, 200)");
        var places = await PlacesAsync(page);
        var shown = opens == "Open modal" ? page.GetByRole(AriaRole.Dialog) : page.Locator(".tb-overlay");

        await Button(page, opens).ClickAsync();
        await Expect(shown).ToBeVisibleAsync();

        Assert.Equal(places, await PlacesAsync(page));
        await Button(page, opens == "Open modal" ? "Close" : "Close the overlay").ClickAsync();
        await Expect(shown).ToBeHiddenAsync();
        Assert.Equal(places, await PlacesAsync(page));
    }

    // A page can open with a loading overlay on it, before the script has measured anything.
    [Fact]
    public async Task Lock_ShouldLeaveTheRootsPaddingAlone_WhenThePageOpensLocked()
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenPageAsync();
        await page.AddStyleTagAsync(new() { Content = "html { padding-inline: 40px 20px; }" });

        var padding = await page.EvaluateAsync<string>("""
            () => {
                const root = document.documentElement;
                root.removeAttribute('data-tb-page-scrolls');
                root.removeAttribute('style');
                root.setAttribute('data-tb-scroll-lock', '');
                return getComputedStyle(root).paddingInline;
            }
            """);

        Assert.Equal("40px 20px", padding);
    }

    // Where the first button and an element as wide as the page's content sit, once the layout has settled.
    private static Task<double[]> PlacesAsync(IPage page) => page.EvaluateAsync<double[]>("""
        async () => {
            await new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)));
            const button = document.querySelector('main button').getBoundingClientRect();
            const main = document.querySelector('main').getBoundingClientRect();
            return [button.left, button.top, main.left, main.right, main.top];
        }
        """);

    [Fact]
    public async Task Overlay_ShouldHoldThePageStillAndCoverTheWindow_WhenItTakesAwayAScrollbar()
    {
        var page = await GrowAsync(await OpenPageAsync());
        var width = await BodyWidthAsync(page);

        await Button(page, "Open overlay").ClickAsync();
        await WaitForNoScrollbarAsync(page);

        Assert.Equal(width, await BodyWidthAsync(page));
        Assert.True(await page.Locator(".tb-overlay").EvaluateAsync<bool>(
            "overlay => overlay.getBoundingClientRect().right === innerWidth"), "The overlay should reach the edge.");
    }

    [Fact]
    public async Task Modal_ShouldKeepMakingUpForTheScrollbar_WhenTheWindowResizesWhileItsOpen()
    {
        var page = await GrowAsync(await OpenPageAsync());
        await OpenModalAsync(page);
        await WaitForNoScrollbarAsync(page);
        var padding = await RootPaddingAsync(page);
        Assert.True(padding > 0);

        await page.SetViewportSizeAsync(page.ViewportSize!.Width - 100, page.ViewportSize.Height);
        await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");

        Assert.Equal(padding, await RootPaddingAsync(page));
    }

    [Fact]
    public async Task Modal_ShouldHoldThePageInPlace_WhenThePageRunsRightToLeft()
    {
        var page = await OpenPageAsync();
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");
        await GrowAsync(page);
        var sides = await BodySidesAsync(page);

        await OpenModalAsync(page);
        await WaitForNoScrollbarAsync(page);

        Assert.Equal(sides, await BodySidesAsync(page));
    }

    [Fact]
    public async Task Page_ShouldNotMarkALeftScrollbar_WhenARightToLeftPagesScrollbarIsOnTheRight()
    {
        var page = await OpenPageAsync();
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");
        await GrowAsync(page);

        await WaitForNoLeftScrollbarAsync(page);
    }

    [Fact]
    public async Task Page_ShouldMeasureItsScrollbarAgain_WhenItsDirectionChanges()
    {
        var page = await GrowAsync(await OpenPageAsync());
        await MarkLeftScrollbarAsync(page, 15);

        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");

        await WaitForNoLeftScrollbarAsync(page);
    }

    [Fact]
    public async Task Page_ShouldMeasureItsScrollbarAgain_WhenItsDirectionChangedWhileAModalWasOpen()
    {
        var page = await GrowAsync(await OpenPageAsync());
        await OpenModalAsync(page);
        await WaitForNoScrollbarAsync(page);
        // A locked page has no scrollbar to measure, so the stale width and the new direction wait for the lock to end.
        await MarkLeftScrollbarAsync(page, 15);
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");

        await page.Keyboard.PressAsync("Escape");
        await WaitForScrollbarAsync(page, true);

        await WaitForNoLeftScrollbarAsync(page);
    }

    [Fact]
    public async Task Modal_ShouldAddNoRoom_WhenThePageShrankWhileAModalWasOpen()
    {
        var page = await GrowAsync(await OpenPageAsync());
        await OpenModalAsync(page);
        await WaitForNoScrollbarAsync(page);
        // The page behind the modal is inert, so the test can't click Shrink and sets the height itself.
        await page.EvaluateAsync("() => document.querySelector('[style*=\"block-size\"]').style.blockSize = '1px'");

        await page.Keyboard.PressAsync("Escape");
        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeHiddenAsync();
        await WaitForScrollbarAsync(page, false);
        await OpenModalAsync(page);

        Assert.Equal(0, await RootPaddingAsync(page));
    }

    [Theory]
    [InlineData("bottomend")]
    [InlineData("bottomcenter")]
    public async Task Modal_ShouldPadTheLeftEdgeAndMoveToastersThere_WhenTheScrollbarWasOnTheLeft(string position)
    {
        var page = await GrowAsync(await OpenPageAsync());
        var width = await page.EvaluateAsync<double>("() => innerWidth - document.documentElement.clientWidth");
        await page.EvaluateAsync("""
            position => {
                document.documentElement.dir = 'rtl';
                const toaster = document.body.appendChild(document.createElement('section'));
                toaster.className = 'tb-toaster';
                toaster.dataset.testid = 'stand-in';
                toaster.innerHTML = `<ol class="tb-toaster__list tb-toaster__list--${position}"
                    data-testid="stand-in-list"><li>Stand-in</li></ol>`;
            }
            """, position);
        // Set after the direction change, since the page measures its scrollbar again then.
        await MarkLeftScrollbarAsync(page, width);

        await OpenModalAsync(page);
        await WaitForNoScrollbarAsync(page);

        var padding = await page.EvaluateAsync<double[]>("""
            () => {
                const style = getComputedStyle(document.documentElement);
                return [parseFloat(style.paddingLeft), parseFloat(style.paddingRight)];
            }
            """);
        Assert.Equal([width, 0], padding);
        Assert.Equal($"{width}px", await page.GetByTestId("stand-in").EvaluateAsync<string>(
            "toaster => getComputedStyle(toaster).left"));
    }

    [Fact]
    public async Task Modal_ShouldHoldThePageStill_WhenThePageAlreadyKeepsAGutter()
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenPageAsync();
        await page.AddStyleTagAsync(new() { Content = "html { scrollbar-gutter: stable; }" });
        await GrowAsync(page);
        var width = await BodyWidthAsync(page);

        await OpenModalAsync(page);
        await WaitForNoScrollbarAsync(page);

        Assert.Equal(width, await BodyWidthAsync(page));
    }

    [Fact]
    public async Task FixedElement_ShouldHoldStill_WhenItAddsTheLockOffset()
    {
        var page = await GrowAsync(await OpenPageAsync());
        var pinned = page.GetByTestId("pinned");
        var before = (await pinned.BoundingBoxAsync())!;

        await OpenModalAsync(page);
        await WaitForNoScrollbarAsync(page);

        Assert.Equal(before.X, (await pinned.BoundingBoxAsync())!.X);
    }

    [Fact]
    public async Task Toast_ShouldHoldStill_WhenAModalTakesAwayTheScrollbar()
    {
        var page = await GrowAsync(await OpenPageAsync());
        await Button(page, "Toast").ClickAsync();
        var toaster = page.Locator(".tb-toaster__list", new() { Has = page.GetByText("Draft saved") });
        await Expect(toaster).ToBeVisibleAsync();
        var before = (await toaster.BoundingBoxAsync())!;

        await OpenModalAsync(page);
        await WaitForNoScrollbarAsync(page);

        // The toast moves into the modal's own toaster, which has to land where the page's was.
        var moved = page.GetByRole(AriaRole.Dialog).Locator(".tb-toaster__list");
        await Expect(moved).ToContainTextAsync("Draft saved");
        await Expect(moved).ToBeVisibleAsync();
        Assert.Equal(before.X, (await moved.BoundingBoxAsync())!.X);
    }

    // The host app shows its toasts at one position, so a list with a position's classes stands in for the others.
    [Theory]
    [InlineData("bottomend", "ltr")]
    [InlineData("bottomcenter", "ltr")]
    [InlineData("bottomstart", "rtl")]
    public async Task Toaster_ShouldHoldStill_WhenAModalTakesAwayTheScrollbarAtAnyPosition(string position,
        string direction)
    {
        var page = await GrowAsync(await OpenPageAsync());
        await page.EvaluateAsync("""
            ([position, direction]) => {
                document.documentElement.dir = direction;
                const toaster = document.body.appendChild(document.createElement('section'));
                toaster.className = 'tb-toaster';
                toaster.dataset.testid = 'stand-in';
                toaster.innerHTML = `<ol class="tb-toaster__list tb-toaster__list--${position}"
                    data-testid="stand-in-list"><li>Stand-in</li></ol>`;
            }
            """, new[] { position, direction });
        var toaster = page.GetByTestId("stand-in-list");
        var before = (await toaster.BoundingBoxAsync())!;

        await OpenModalAsync(page);
        await WaitForNoScrollbarAsync(page);

        Assert.Equal(before.X, (await toaster.BoundingBoxAsync())!.X);
    }

    [Fact]
    public async Task Modal_ShouldAddNoRoom_WhenThePageClipsItselfAfterHavingAScrollbar()
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await GrowAsync(await OpenPageAsync());
        await page.AddStyleTagAsync(new() { Content = "html { overflow: hidden; }" });
        await WaitForScrollbarAsync(page, false);

        await OpenModalAsync(page);

        Assert.Equal(0, await RootPaddingAsync(page));
    }

    [Fact]
    public async Task Modal_ShouldAddNoRoom_WhenAWidePageOnAPhoneReportsAWiderWindow()
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenAsync("chromium", "/scroll-lock",
            new() { IsMobile = true, HasTouch = true, ViewportSize = new() { Width = 400, Height = 700 } });
        await page.AddStyleTagAsync(new() { Content = "body { min-inline-size: 900px; }" });
        await page.WaitForFunctionAsync("() => innerWidth > document.documentElement.clientWidth");
        await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");

        await Button(page, "Open modal").EvaluateAsync("button => button.click()");
        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();

        Assert.Equal(0, await RootPaddingAsync(page));
    }

    [Fact]
    public async Task Page_ShouldStillKnowItsScrollbar_WhenAnEnhancedNavigationReplacesThePage()
    {
        var page = await OpenStaticAsync(BrowserFixture.ChromiumWithScrollbars, "/static-theme",
            new() { ViewportSize = new() { Width = 800, Height = 20 } });
        await WaitForScrollbarAsync(page, true);
        // A root of pinned height doesn't resize as the page changes, and an adopted sheet outlives the navigation.
        await page.EvaluateAsync("""
            () => {
                const sheet = new CSSStyleSheet();
                sheet.replaceSync('html { block-size: 100vh; }');
                document.adoptedStyleSheets = [sheet];
            }
            """);
        // A full page load would forget this, so its surviving shows the navigation was enhanced.
        await page.EvaluateAsync("() => window.stayedOnThePage = true");

        await page.GetByRole(AriaRole.Link, new() { Name = "Read-only fields" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "Agree" })).ToBeAttachedAsync();

        Assert.True(await page.EvaluateAsync<bool>("() => window.stayedOnThePage === true"));
        await WaitForScrollbarAsync(page, true);
    }

    [Fact]
    public async Task ModelessDialog_ShouldLeaveTheScrollbarAlone_WhenThePageScrolls()
    {
        var page = await GrowAsync(await OpenPageAsync());

        await Button(page, "Open modeless").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();

        await WaitForScrollbarAsync(page, true);
        Assert.Equal(0, await RootPaddingAsync(page));
    }

    [Fact]
    public async Task Modal_ShouldAddNoRoom_WhenThePageHasNoScrollbar()
    {
        var page = await OpenPageAsync();
        var width = await BodyWidthAsync(page);

        await OpenModalAsync(page);

        Assert.Equal(width, await BodyWidthAsync(page));
        Assert.Equal(0, await RootPaddingAsync(page));
    }

    [Fact]
    public async Task Modal_ShouldHoldThePageStill_WhenAShortPageForcesItsScrollbar()
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenPageAsync();
        await page.AddStyleTagAsync(new() { Content = "html { overflow-y: scroll; }" });
        await WaitForScrollbarAsync(page, true);
        var width = await BodyWidthAsync(page);

        await OpenModalAsync(page);
        await WaitForNoScrollbarAsync(page);

        Assert.Equal(width, await BodyWidthAsync(page));
    }

    [Fact]
    public async Task Modal_ShouldHoldThePageStill_WhenAResetSetsTheRootsPaddingAndSizing()
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenPageAsync();
        await page.AddStyleTagAsync(new() { Content = "html { padding: 0; box-sizing: content-box; inline-size: 100%; }" });
        await GrowAsync(page);
        var width = await BodyWidthAsync(page);

        await OpenModalAsync(page);
        await WaitForNoScrollbarAsync(page);

        Assert.Equal(width, await BodyWidthAsync(page));
    }

    [Fact]
    public async Task Modal_ShouldAddNoRoom_WhenThePageClipsItsOwnOverflow()
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenPageAsync();
        await page.AddStyleTagAsync(new() { Content = "html { overflow: hidden; }" });
        await Button(page, "Grow").ClickAsync();
        var width = await BodyWidthAsync(page);

        await OpenModalAsync(page);

        Assert.Equal(width, await BodyWidthAsync(page));
        Assert.Equal(0, await RootPaddingAsync(page));
    }

    [Fact]
    public async Task Modal_ShouldHoldThePageStill_WhenContentOverflowsABodySizedToTheWindow()
    {
        Assert.SkipWhen(StrictPolicy, UsesInlineContent);
        var page = await OpenPageAsync();
        await page.AddStyleTagAsync(new() { Content = "html, body { block-size: 100%; }" });
        await GrowAsync(page);
        var width = await BodyWidthAsync(page);

        await OpenModalAsync(page);

        Assert.Equal(width, await BodyWidthAsync(page));
    }

    [Fact]
    public async Task Modal_ShouldAddNoRoom_WhenThePageHasShrunkSinceItHadAScrollbar()
    {
        var page = await GrowAsync(await OpenPageAsync());
        await Button(page, "Shrink").ClickAsync();
        await WaitForScrollbarAsync(page, false);

        await OpenModalAsync(page);

        Assert.Equal(0, await RootPaddingAsync(page));
    }

    [Fact]
    public async Task Modal_ShouldHoldThePageStill_WhenTheWindowShrinkingGaveThePageAScrollbar()
    {
        var page = await OpenPageAsync();
        await page.SetViewportSizeAsync(page.ViewportSize!.Width, 40);
        await WaitForScrollbarAsync(page, true);
        var width = await BodyWidthAsync(page);

        await Button(page, "Open modal").EvaluateAsync("button => button.click()");
        await Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();

        Assert.Equal(width, await BodyWidthAsync(page));
    }
}
