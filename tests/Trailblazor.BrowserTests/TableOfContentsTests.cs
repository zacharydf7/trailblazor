using System.Text.RegularExpressions;

namespace Trailblazor.BrowserTests;

public class TableOfContentsTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private async Task<IPage> OpenGuideAsync(string browser, BrowserNewContextOptions? options = null)
    {
        var page = await OpenAsync(browser, "/examples/table-of-contents", options);
        await Expect(Contents(page)).ToHaveAttributeAsync("data-ready", "");
        return page;
    }

    private static ILocator Contents(IPage page) => page.GetByRole(AriaRole.Navigation, new() { Name = "Trail guide" });

    private static ILocator Link(IPage page, string name) =>
        Contents(page).GetByRole(AriaRole.Link, new() { Name = name, Exact = true });

    private static ILocator Guide(IPage page) => page.GetByRole(AriaRole.Region, new() { Name = "Ridge loop guide" });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Links_ShouldTakeFocusInOrder_WhenTabbedThrough(string browser)
    {
        Assert.SkipWhen(browser == "webkit", "WebKit, as Safari does by default, leaves links out of Tab.");
        var page = await OpenGuideAsync(browser);
        await Link(page, "Getting there").FocusAsync();

        foreach (var name in new[] { "The route", "The climb", "Along the ridge", "Water", "Camping" })
        {
            await page.Keyboard.PressAsync("Tab");
            await Expect(Link(page, name)).ToBeFocusedAsync();
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Link_ShouldMoveFocusToItsSection_WhenEnterIsPressedOnIt(string browser)
    {
        var page = await OpenGuideAsync(browser);
        await Link(page, "The climb").FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(page.Locator("#guide-climb")).ToBeFocusedAsync();
        await Expect(Link(page, "The climb")).ToHaveAttributeAsync("aria-current", "location");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task CurrentLink_ShouldTakeTheHighlightBorder_WhenColorsAreForced(string browser)
    {
        var page = await OpenGuideAsync(browser, new() { ForcedColors = ForcedColors.Active });
        var current = Link(page, "Getting there");

        await Expect(current).ToHaveAttributeAsync("aria-current", "location");
        await Expect(current).ToHaveCSSAsync("border-left-color", await SystemColorAsync(page, "Highlight"));
        await Expect(Link(page, "The climb")).Not.ToHaveCSSAsync("border-left-color",
            await SystemColorAsync(page, "Highlight"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TableOfContents_ShouldMarkTheSectionInView_WhenThePanelScrolls(string browser)
    {
        var page = await OpenGuideAsync(browser);
        await Expect(Link(page, "Getting there")).ToHaveAttributeAsync("aria-current", "location");

        await page.Locator("#guide-climb").EvaluateAsync("section => section.scrollIntoView()");

        await Expect(Link(page, "The climb")).ToHaveAttributeAsync("aria-current", "location");
        await Expect(Link(page, "Getting there")).Not.ToHaveAttributeAsync("aria-current", "location");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Contents_ShouldKeepTheMarkedLinkInView_WhenTheyScrollByThemselves(string browser)
    {
        var page = await OpenGuideAsync(browser);
        await Contents(page).EvaluateAsync(
            "contents => { contents.style.blockSize = '5rem'; contents.style.overflowY = 'auto'; }");

        await Guide(page).EvaluateAsync("guide => guide.scrollTop = guide.scrollHeight");

        await Expect(Link(page, "Camping")).ToHaveAttributeAsync("aria-current", "location");
        await Expect(Link(page, "Camping")).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Contents_ShouldShowTheMarkedLink_WhenTheyOpenAfterTheSectionChanged(string browser)
    {
        var page = await OpenGuideAsync(browser);
        await Contents(page).EvaluateAsync("""
            contents => {
                const folded = document.createElement('details');
                folded.append(document.createElement('summary'));
                folded.firstChild.textContent = 'Fold';
                contents.before(folded);
                folded.append(contents);
                contents.style.blockSize = '5rem';
                contents.style.overflowY = 'auto';
            }
            """);
        var fold = page.GetByText("Fold", new() { Exact = true });

        // Opened twice, since contents that already had their size show again without a change to it.
        foreach (var (scroll, name) in new[] { ("guide.scrollHeight", "Camping"), ("0", "Getting there") })
        {
            await Guide(page).EvaluateAsync($"guide => guide.scrollTop = {scroll}");
            // A role finds nothing in a closed details element.
            await Expect(page.Locator("details > nav [aria-current]")).ToHaveTextAsync(name);
            await fold.ClickAsync();
            await Expect(Link(page, name)).ToBeInViewportAsync(new() { Ratio = 1 });
            await fold.ClickAsync();
            await Expect(Contents(page)).ToBeHiddenAsync();
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Contents_ShouldKeepTheLastMarkedLinkInView_WhenAnEarlierHandlerFinishesLater(string browser)
    {
        var page = await OpenAsync(browser, "/table-of-contents-slow");
        var contents = page.GetByRole(AriaRole.Navigation, new() { Name = "Slow guide" });
        var handled = page.GetByRole(AriaRole.Status, new() { Name = "Handled", Exact = true });
        await Expect(contents).ToHaveAttributeAsync("data-ready", "");
        await Expect(handled).ToHaveTextAsync("start");

        await page.Locator("#slow-middle").EvaluateAsync("section => section.scrollIntoView()");
        await Expect(contents.GetByRole(AriaRole.Link, new() { Name = "Middle" }))
            .ToHaveAttributeAsync("aria-current", "location");
        await page.Locator("#slow-end").EvaluateAsync("section => section.scrollIntoView()");

        await Expect(handled).ToHaveTextAsync("start end middle");
        await Expect(contents.GetByRole(AriaRole.Link, new() { Name = "End" })).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    // Moving the links under a mouse could swap the one its user is about to press.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Contents_ShouldHoldStill_WhenTheMouseIsOverThem(string browser)
    {
        var page = await OpenGuideAsync(browser);
        await Contents(page).EvaluateAsync(
            "contents => { contents.style.blockSize = '5rem'; contents.style.overflowY = 'auto'; }");
        await Contents(page).HoverAsync();

        await Guide(page).EvaluateAsync("guide => guide.scrollTop = guide.scrollHeight");

        await Expect(Link(page, "Camping")).ToHaveAttributeAsync("aria-current", "location");
        Assert.Equal(0, await SettledScrollAsync(Contents(page)));
    }

    // The focused link would go out of sight.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Contents_ShouldHoldStill_WhenFocusIsInThem(string browser)
    {
        var page = await OpenGuideAsync(browser);
        await Contents(page).EvaluateAsync(
            "contents => { contents.style.blockSize = '5rem'; contents.style.overflowY = 'auto'; }");
        await Link(page, "Getting there").FocusAsync();

        await Guide(page).EvaluateAsync("guide => guide.scrollTop = guide.scrollHeight");

        await Expect(Link(page, "Camping")).ToHaveAttributeAsync("aria-current", "location");
        Assert.Equal(0, await SettledScrollAsync(Contents(page)));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Contents_ShouldHoldStill_WhenTheyScrollBackIntoView(string browser)
    {
        var page = await OpenGuideAsync(browser);
        // A box that holds the contents under something taller than itself, as an app shell's aside can.
        await Contents(page).EvaluateAsync("""
            contents => {
                const box = document.createElement('div');
                box.dataset.testid = 'box';
                box.style = 'block-size: 6rem; overflow-y: auto; position: relative';
                const above = document.createElement('div');
                above.style.blockSize = '20rem';
                contents.before(box);
                box.append(above, contents);
            }
            """);
        var box = page.GetByTestId("box");
        await Guide(page).EvaluateAsync("guide => guide.scrollTop = guide.scrollHeight");
        await Expect(Link(page, "Camping")).ToHaveAttributeAsync("aria-current", "location");
        await Expect(Link(page, "Camping")).ToBeInViewportAsync(new() { Ratio = 1 });
        await box.EvaluateAsync("box => box.scrollTop = 0");
        await Expect(Contents(page)).Not.ToBeInViewportAsync();

        var top = await box.EvaluateAsync<int>(
            "box => box.scrollTop = box.lastElementChild.offsetTop - box.clientHeight + 20");

        await Expect(Contents(page)).ToBeInViewportAsync();
        Assert.Equal(top, await SettledScrollAsync(box), 1.0);
    }

    private static Task<double> SettledScrollAsync(ILocator element) => element.EvaluateAsync<double>("""
        element => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(
            () => requestAnimationFrame(() => resolve(element.scrollTop)))))
        """);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TableOfContents_ShouldReportTheSection_WhenAnotherComesIntoView(string browser)
    {
        var page = await OpenAsync(browser, "/examples/table-of-contents");
        var guide = page.GetByRole(AriaRole.Navigation, new() { Name = "Packing guide" });
        await Expect(guide).ToHaveAttributeAsync("data-ready", "");

        await page.GetByRole(AriaRole.Region, new() { Name = "Packing notes" })
            .EvaluateAsync("panel => panel.scrollTop = panel.scrollHeight");

        await Expect(page.GetByRole(AriaRole.Status, new() { Name = "Section in view", Exact = true }))
            .ToHaveTextAsync("Food");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TableOfContents_ShouldMarkTheLastSectionShowing_WhenThePanelIsScrolledToTheEnd(string browser)
    {
        var page = await OpenGuideAsync(browser);

        await Guide(page).EvaluateAsync("guide => guide.scrollTop = guide.scrollHeight");

        await Expect(Link(page, "Camping")).ToHaveAttributeAsync("aria-current", "location");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TableOfContents_ShouldKeepTheLastSection_WhenItIsTallerThanThePanelAndScrolledToTheEnd(
        string browser)
    {
        var page = await OpenGuideAsync(browser);
        await Guide(page).EvaluateAsync("guide => guide.append(Object.assign(document.createElement('div'), "
            + "{ style: 'block-size: 40rem' }))");

        await Guide(page).EvaluateAsync("guide => guide.scrollTop = guide.scrollHeight");

        await Expect(Link(page, "Camping")).ToHaveAttributeAsync("aria-current", "location");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TableOfContents_ShouldScrollToTheSectionAndFocusIt_WhenANestedLinkIsFollowed(string browser)
    {
        var page = await OpenGuideAsync(browser);

        await Link(page, "Along the ridge").ClickAsync();

        await Expect(page.Locator("#guide-ridge")).ToBeFocusedAsync();
        await Expect(Link(page, "Along the ridge")).ToHaveAttributeAsync("aria-current", "location");
        await Expect(page).ToHaveURLAsync(new Regex("#guide-ridge$"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TableOfContents_ShouldKeepTheFollowedLinkMarked_WhenALaterSectionWouldWinByPosition(
        string browser)
    {
        var page = await OpenGuideAsync(browser);

        // The panel is sized so that Water, near the end, can't scroll to the top whatever the font, and at the bottom
        // Camping would win by position.
        await Guide(page).EvaluateAsync("""
            guide => {
                const water = document.getElementById('guide-water');
                const below = guide.scrollHeight - (water.getBoundingClientRect().top - guide.getBoundingClientRect().top);
                guide.style.blockSize = `${below + 16}px`;
            }
            """);
        await Link(page, "Water").ClickAsync();
        await Expect(Link(page, "Water")).ToHaveAttributeAsync("aria-current", "location");
        await page.WaitForFunctionAsync("""
            guide => guide.scrollTop > 0 && guide.scrollTop + guide.clientHeight >= guide.scrollHeight - 2
            """, await Guide(page).ElementHandleAsync());
        await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
        await Expect(Link(page, "Water")).ToHaveAttributeAsync("aria-current", "location");

        // Once the scroll has settled (150 ms after its last scroll), a key or click that doesn't scroll keeps the mark,
        // and so does a scroll somewhere else.
        await page.WaitForTimeoutAsync(300);
        var guide = (await Guide(page).BoundingBoxAsync())!;
        await page.Mouse.ClickAsync(guide.X + guide.Width / 2, guide.Y + guide.Height / 2);
        await page.Keyboard.PressAsync("Shift+Tab");
        await page.GetByRole(AriaRole.Region, new() { Name = "Packing notes" })
            .EvaluateAsync("panel => panel.scrollTop = panel.scrollHeight");
        // Long enough for a moved mark to come back from the server and render.
        await page.WaitForTimeoutAsync(500);
        await Expect(Link(page, "Water")).ToHaveAttributeAsync("aria-current", "location");

        // The next scroll of the guide, from any source, moves the mark back to the section in view.
        await Guide(page).EvaluateAsync("guide => guide.scrollTop = 0");

        await Expect(Link(page, "Getting there")).ToHaveAttributeAsync("aria-current", "location");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TableOfContents_ShouldMarkTheSectionInView_WhenAScrollAwayStartsBeforeTheFollowedOneSettles(
        string browser)
    {
        var page = await OpenGuideAsync(browser, new() { ReducedMotion = ReducedMotion.Reduce });

        // The click and the scroll back run in one script, so the scroll back lands while the jump is still settling.
        await Guide(page).EvaluateAsync("""
            guide => {
                document.querySelector('a[data-target="guide-water"]').click();
                guide.scrollTop = 0;
            }
            """);

        // Getting there was marked before the click too, so this waits until the jump has settled and its mark rendered.
        await page.WaitForTimeoutAsync(500);
        await Expect(Link(page, "Getting there")).ToHaveAttributeAsync("aria-current", "location");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TableOfContents_ShouldJumpWithoutScrollingSmoothly_WhenReducedMotionIsPreferred(string browser)
    {
        var page = await OpenGuideAsync(browser, new() { ReducedMotion = ReducedMotion.Reduce });

        await Link(page, "Camping").ClickAsync();

        // Read at once: a smooth scroll would still be on its way.
        var gap = await Guide(page).EvaluateAsync<double>("guide => guide.scrollHeight - guide.clientHeight "
            + "- guide.scrollTop");
        Assert.True(gap < 1, $"The panel was {gap}px short of the end.");
    }
}
