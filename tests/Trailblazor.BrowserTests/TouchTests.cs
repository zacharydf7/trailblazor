using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// What a finger does across the components, on an emulated touch screen. A phone's own gestures, toolbars and on-screen
// keyboard still need a real one.
public class TouchTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static BrowserNewContextOptions Touch => new() { HasTouch = true };

    // Only Chromium emulates a phone, whose finger can't hover.
    private static BrowserNewContextOptions Phone =>
        new() { HasTouch = true, IsMobile = true, ViewportSize = new() { Width = 390, Height = 844 } };

    private static async Task<(float X, float Y)> MiddleAsync(ILocator target)
    {
        await target.ScrollIntoViewIfNeededAsync();
        var box = (await target.BoundingBoxAsync())!;
        return (box.X + box.Width / 2, box.Y + box.Height / 2);
    }

    private static async Task SwipeUpAsync(IPage page, ILocator target)
    {
        var (x, y) = await MiddleAsync(target);
        await DialogMoveAndResizeTests.SwipeAsync(page, (x, y), (x, y - 300));
    }

    private static async Task DoubleTapAsync(IPage page, ILocator target)
    {
        var (x, y) = await MiddleAsync(target);
        await page.Touchscreen.TapAsync(x, y);
        await page.Touchscreen.TapAsync(x, y);
    }

    [Theory]
    [InlineData("button", "Filled Primary")]
    [InlineData("button", "Text Primary")]
    [InlineData("icon-button", "Search")]
    [InlineData("icon-button/toggle", "Notifications")]
    [InlineData("toggle-group/clearable", "Miles")]
    public async Task Button_ShouldLookAsBefore_WhenTappedOnAPhone(string example, string name)
    {
        var page = await OpenAsync("chromium", $"/examples/{example}", Phone);
        var button = page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });
        var before = await button.EvaluateAsync<string>("button => getComputedStyle(button).backgroundColor");

        // Twice, so a toggle ends as it began.
        await button.TapAsync();
        await button.TapAsync();

        // The browser shows the press itself for a moment after the finger lifts.
        await Expect(button).ToHaveCSSAsync("background-color", before);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldTurnItsMonthAndChooseADay_WhenTapped(string browser)
    {
        var page = await OpenAsync(browser, "/examples/calendar/value", Touch);
        var title = page.Locator("[data-part=title]");
        var month = await title.TextContentAsync();

        await page.Locator("[data-part=next]").TapAsync();
        await Expect(title).Not.ToHaveTextAsync(month!);
        await page.Locator("[data-part=day]").GetByText("15", new() { Exact = true }).TapAsync();
        await Expect(page.Locator("output")).ToContainTextAsync(new Regex(@"\b15\b"));

        // The title opens the months, where a tap chooses one.
        await title.TapAsync();
        await page.Locator("[data-part=month]").First.TapAsync();
        await Expect(title).ToContainTextAsync("January");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DatePicker_ShouldTakeTheDay_WhenItsButtonAndADayAreTapped(string browser)
    {
        var page = await OpenAsync(browser, "/examples/date-picker/value", Touch);

        await page.GetByRole(AriaRole.Button, new() { Name = "Choose a date" }).TapAsync();
        await page.Locator("[data-part=day]").GetByText("15", new() { Exact = true }).TapAsync();

        await Expect(page.Locator("output")).ToContainTextAsync(new Regex(@"\b15\b"));
        await Expect(page.Locator("[data-part=day]").First).ToBeHiddenAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Carousel_ShouldTurn_WhenItsButtonsAreTapped(string browser)
    {
        var page = await OpenAsync(browser, "/examples/carousel/basic", Touch);

        await page.Locator("[data-part=next]").TapAsync();
        await Expect(page.GetByText("Showing Cedar Flats.")).ToBeVisibleAsync();
        await page.Locator("[data-part=pick]").Last.TapAsync();
        await Expect(page.GetByText("Showing Eagle Ridge traverse.")).ToBeVisibleAsync();
        await page.Locator("[data-part=previous]").TapAsync();

        await Expect(page.GetByText("Showing Cedar Flats.")).ToBeVisibleAsync();
    }

    // A command cancels its pointerdown to keep focus in the search box. Safari still sends the click after that, but
    // Playwright's WebKit doesn't.
    [Theory]
    [InlineData("chromium")]
    [InlineData("firefox")]
    public async Task CommandPalette_ShouldRunACommand_WhenItIsTapped(string browser)
    {
        var page = await OpenAsync(browser, "/examples/command-palette/commands", Touch);

        await page.GetByRole(AriaRole.Button, new() { Name = "Search commands" }).TapAsync();
        await page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("^Find a trail") }).TapAsync();

        await Expect(page.GetByText("Last command: Find a trail")).ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Chat_ShouldSendTheMessage_WhenItsBoxAndSendButtonAreTapped(string browser)
    {
        var page = await OpenAsync(browser, "/examples/chat/basic", Touch);
        var box = page.GetByPlaceholder("Write to Robin");

        await box.TapAsync();
        await Expect(box).ToBeFocusedAsync();
        await page.Keyboard.TypeAsync("Bring the stove");
        await page.Locator("[data-part=send]").TapAsync();

        await Expect(page.Locator("[data-part=message]").Filter(new() { HasText = "Bring the stove" }))
            .ToBeVisibleAsync();
        await Expect(box).ToHaveValueAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TagInput_ShouldRemoveATag_WhenItsRemoveButtonIsTapped(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tag-input/basic", Touch);

        await page.Locator("[data-part=remove]").First.TapAsync();

        await Expect(page.GetByText("Features: Water", new() { Exact = true })).ToBeVisibleAsync();
    }

    public static MatrixTheoryData<string, ReducedMotion, string> Moves =>
        new(AllBrowsers.Names, [ReducedMotion.NoPreference, ReducedMotion.Reduce], ["auto", "none"]);

    // Safari anchors the scroll position only from version 27, which "none" stands in for.
    [Theory, MemberData(nameof(Moves))]
    public async Task Accordion_ShouldKeepTheTappedHeaderWhereItWas_WhenATallerItemAboveItCloses(string browser,
        ReducedMotion motion, string anchoring)
    {
        var page = await OpenAsync(browser, "/examples/accordion/items",
            new() { HasTouch = true, ReducedMotion = motion, ViewportSize = new() { Width = 390, Height = 844 } });
        await page.EvaluateAsync("value => { document.documentElement.style.overflowAnchor = value; }", anchoring);
        await GrowAsync(page.GetByText("Orders ship within two business days."), 2500);
        var header = page.GetByRole(AriaRole.Button, new() { Name = "Sizing" });

        await AssertStaysAsync(header, page.GetByRole(AriaRole.Button, new() { Name = "Shipping" }));

        Assert.Equal(anchoring,
            await page.EvaluateAsync<string>("() => document.documentElement.style.overflowAnchor"));
    }

    // The browser would hold on to the first item, which is in view above the one that closes.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Accordion_ShouldKeepTheTappedHeaderWhereItWas_WhenAnItemAboveTheOpenOneIsInView(string browser)
    {
        var page = await OpenAsync(browser, "/accordion", new() { HasTouch = true });
        var open = page.GetByRole(AriaRole.Button, new() { Name = "Return policy" });
        var header = page.GetByRole(AriaRole.Button, new() { Name = "Care", Exact = true });
        await open.TapAsync();
        await Expect(Item(open)).ToHaveAttributeAsync("data-state", "open");
        await Expect(Item(header)).ToHaveAttributeAsync("data-state", "closed");
        await GrowAsync(page.GetByText("Returns content"), 200);

        await AssertStaysAsync(header, open);
    }

    public static MatrixTheoryData<string, ReducedMotion, string> Ends => new(AllBrowsers.Names,
        [ReducedMotion.NoPreference, ReducedMotion.Reduce], ["", "max-block-size: 120px; overflow: auto"]);

    // The browser scrolls back by itself as the content gets too short for its place. The accordion's box is low enough
    // that it still scrolls once the tall item has closed.
    [Theory, MemberData(nameof(Ends))]
    public async Task Accordion_ShouldKeepTheTappedHeaderWhereItWas_WhenThePageOrTheAccordionIsScrolledToItsEnd(
        string browser, ReducedMotion motion, string css)
    {
        var page = await OpenAsync(browser, "/examples/accordion/items",
            new() { HasTouch = true, ReducedMotion = motion });
        await page.Locator(".tb-accordion")
            .EvaluateAsync("(accordion, css) => { accordion.style.cssText = css; }", css);
        await GrowAsync(page.GetByText("Orders ship within two business days."), 2500);

        await AssertStaysAsync(page.GetByRole(AriaRole.Button, new() { Name = "Sizing" }),
            page.GetByRole(AriaRole.Button, new() { Name = "Shipping" }), "start", "0");
    }

    public static MatrixTheoryData<string, ReducedMotion> Motions =>
        new(AllBrowsers.Names, [ReducedMotion.NoPreference, ReducedMotion.Reduce]);

    // An emulated phone has no address bar, so the page reports the height it would have beside one.
    [Theory, MemberData(nameof(Motions))]
    public async Task Accordion_ShouldKeepTheTappedHeaderWhereItWas_WhenThePageEndsUnderAHiddenAddressBar(
        string browser, ReducedMotion motion)
    {
        var page = await OpenAsync(browser, "/examples/accordion/items",
            new() { HasTouch = true, ReducedMotion = motion });
        await page.EvaluateAsync("""
            () => Object.defineProperty(document.documentElement, 'clientHeight', { get: () => innerHeight - 56 })
            """);
        await GrowAsync(page.GetByText("Orders ship within two business days."), 800);

        await AssertStaysAsync(page.GetByRole(AriaRole.Button, new() { Name = "Sizing" }),
            page.GetByRole(AriaRole.Button, new() { Name = "Shipping" }), "start", "0");
    }

    [Theory, MemberData(nameof(Motions))]
    public async Task Accordion_ShouldLeaveThePageWhereItIs_WhenItSitsInASidebarThatStaysPut(string browser,
        ReducedMotion motion)
    {
        var page = await OpenAsync(browser, "/examples/accordion/items",
            new() { HasTouch = true, ReducedMotion = motion });
        await GrowAsync(page.GetByText("Orders ship within two business days."), 200);
        await page.Locator(".tb-accordion").EvaluateAsync("""
            accordion => {
                accordion.style.cssText = 'position: fixed; inset-block-start: 0';
                document.body.style.paddingBlock = '3000px';
                scrollTo(0, 1000);
                window.places = new Set([scrollY]);
                const look = () => requestAnimationFrame(() => { window.places.add(scrollY); look(); });
                look();
            }
            """);

        await page.GetByRole(AriaRole.Button, new() { Name = "Sizing" }).TapAsync();
        await Expect(Item(page.GetByRole(AriaRole.Button, new() { Name = "Shipping" })))
            .ToHaveAttributeAsync("data-state", "closed");

        Assert.Equal("1000", await page.EvaluateAsync<string>("() => [...window.places].join()"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AccordionItem_ShouldKeepItsHeaderWhereItWas_WhenItsHeaderIsTappedToCloseIt(string browser)
    {
        var page = await OpenAsync(browser, "/examples/accordion/items", new() { HasTouch = true });
        await GrowAsync(page.GetByText("Orders ship within two business days."), 300);
        var header = page.GetByRole(AriaRole.Button, new() { Name = "Shipping" });

        await AssertStaysAsync(header, header, "start");
    }

    private static ILocator Item(ILocator header) => header.Locator("xpath=ancestor::*[@data-part='item'][1]");

    private static Task GrowAsync(ILocator text, int height) => text.EvaluateAsync(
        "(text, height) => { text.style.display = 'block'; text.style.blockSize = `${height}px`; }", height);

    // Taps the header with room to scroll up, and down unless told otherwise, and checks that it's in the same place in
    // every frame until the item with the other header has closed.
    private static async Task AssertStaysAsync(ILocator header, ILocator closing, string block = "center",
        string below = "3000px")
    {
        await header.EvaluateAsync("""
            (header, [block, below]) => {
                document.body.style.paddingBlock = `3000px ${below}`;
                header.scrollIntoView({ block });
                const top = () => header.getBoundingClientRect().top;
                const before = top();
                window.moved = 0;
                // The timer runs once the frame has been drawn.
                const look = () => requestAnimationFrame(() => setTimeout(() => {
                    window.moved = Math.max(window.moved, Math.abs(top() - before));
                    look();
                }));
                look();
            }
            """, new[] { block, below });

        await header.TapAsync();
        await Expect(Item(closing)).ToHaveAttributeAsync("data-state", "closed");
        await header.Page.EvaluateAsync(
            "() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");

        Assert.InRange(await header.Page.EvaluateAsync<double>("() => window.moved"), 0, 1.5);
    }

    [Fact]
    public async Task Tree_ShouldActivateATrail_WhenItsRowIsDoubleTapped()
    {
        var page = await OpenAsync("chromium", "/examples/tree-view/filter-and-select", Phone);

        await DoubleTapAsync(page, page.GetByRole(AriaRole.Treeitem, new() { Name = "Eagle Ridge traverse" }));

        await Expect(page.GetByText("Opened Eagle Ridge traverse.")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Tree_ShouldOpenAndCloseARowWithChildren_WhenItsDoubleTappedInATreeWithNoOnActivate()
    {
        var page = await OpenAsync("chromium", "/tree-view", Phone);
        var tree = page.GetByRole(AriaRole.Tree, new() { Name = "Outline" });
        await Expect(tree).ToHaveAttributeAsync("data-ready", "");
        var north = tree.GetByRole(AriaRole.Treeitem, new() { Name = "North" });

        await DoubleTapAsync(page, north);
        await Expect(north).ToHaveAttributeAsync("aria-expanded", "true");
        // Long enough for the browser to count these taps from one again.
        await page.WaitForTimeoutAsync(1000);
        await DoubleTapAsync(page, north);

        await Expect(north).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Fact]
    public async Task Grid_ShouldOpenACellsEdit_WhenItIsDoubleTapped()
    {
        var page = await OpenAsync("chromium", "/examples/data-grid/edit-cells", Phone);
        await Expect(page.Locator(".tb-data-grid")).ToHaveAttributeAsync("data-ready", "");

        await DoubleTapAsync(page, page.GetByRole(AriaRole.Gridcell, new() { Name = "Cedar Flats", Exact = true }));

        await Expect(page.Locator("[data-part=editor] input")).ToHaveValueAsync("Cedar Flats");
    }

    [Fact]
    public async Task VirtualList_ShouldDrawTheItemsComingIntoView_WhenAFingerSwipesIt()
    {
        var page = await OpenAsync("chromium", "/examples/virtual-list/items", Phone);
        var list = page.Locator(".tb-virtual-list");
        await Expect(list.GetByText("Report 1:", new() { Exact = false }).First).ToBeVisibleAsync();

        for (var swipe = 0; swipe < 8; swipe++)
        {
            await SwipeUpAsync(page, list);
        }

        await Expect(list.GetByText(new Regex("^Report 1:"))).ToHaveCountAsync(0);
        await page.WaitForFunctionAsync("""
            () => {
                const box = document.querySelector('.tb-virtual-list').getBoundingClientRect();
                return document.elementFromPoint(box.left + 40, box.top + box.height / 2)?.closest('[data-part=item]');
            }
            """);
    }

    [Theory]
    [InlineData("Open modal")]
    [InlineData("Open overlay")]
    public async Task Page_ShouldHoldStill_WhenAFingerSwipesOnWhatLocksIt(string opens)
    {
        var page = await OpenAsync("chromium", "/scroll-lock", Phone);
        await page.GetByRole(AriaRole.Button, new() { Name = "Grow" }).TapAsync();
        await page.WaitForFunctionAsync("() => document.documentElement.scrollHeight > innerHeight * 2");
        // The same swipe scrolls the page while nothing locks it.
        Assert.Equal(0, await page.EvaluateAsync<double>("() => scrollY"));
        await DialogMoveAndResizeTests.SwipeAsync(page, (195, 600), (195, 300));
        await page.WaitForFunctionAsync("() => scrollY > 100");
        await page.EvaluateAsync("() => scrollTo(0, 0)");
        await page.GetByRole(AriaRole.Button, new() { Name = opens }).TapAsync();
        var shown = opens == "Open modal" ? page.GetByRole(AriaRole.Dialog) : page.Locator(".tb-overlay");
        await Expect(shown).ToBeVisibleAsync();

        await SwipeUpAsync(page, shown);
        await page.WaitForTimeoutAsync(300);

        Assert.Equal(0, await page.EvaluateAsync<double>("() => scrollY"));
    }

    [Theory]
    [InlineData("/examples/popover/hover", "Keyboard shortcuts", "data-ready")]
    [InlineData("/popover-on-use", "Details", "data-attach-on-use")]
    public async Task Popover_ShouldOpenToStayOnceTheFingerLifts_WhenItsHoverTriggerIsPressed(string path, string name,
        string mark)
    {
        var page = await OpenAsync("chromium", path, Phone);
        var trigger = page.GetByRole(AriaRole.Button, new() { Name = name });
        await Expect(trigger).ToHaveAttributeAsync(mark, "");
        // A real phone may count the finger as a hover, which an emulated one doesn't.
        await trigger.EvaluateAsync("""
            trigger => {
                trigger.matches = selector => selector === ':hover' || Element.prototype.matches.call(trigger, selector);
            }
            """);
        var (x, y) = await MiddleAsync(trigger);
        var touch = await page.Context.NewCDPSessionAsync(page);

        // Held for longer than a mouse has to rest there.
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchStart", x, y);
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        await page.WaitForTimeoutAsync(600);
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchEnd", null, null);

        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
        await page.WaitForTimeoutAsync(600);
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
    }
}
