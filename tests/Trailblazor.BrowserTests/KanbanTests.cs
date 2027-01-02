using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class KanbanTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    private static ILocator Column(IPage page, string title) =>
        page.GetByRole(AriaRole.List, new() { Name = title, Exact = true });

    private static ILocator Handle(IPage page, string card) =>
        page.GetByRole(AriaRole.Button, new() { Name = $"Move {card}", Exact = true });

    // Each column's list hears drags and keys once its script has attached.
    private async Task<IPage> OpenReadyAsync(string browser, BrowserNewContextOptions? options = null)
    {
        var page = await OpenAsync(browser, "/examples/kanban", options);
        await Expect(page.Locator(".tb-kanban .tb-sortable:not([data-ready])")).ToHaveCountAsync(0);
        return page;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Lanes_ShouldKeepACardInItsLane_WhenLeftOrRightIsPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/kanban/lanes");
        await Expect(page.Locator(".tb-kanban .tb-sortable:not([data-ready])")).ToHaveCountAsync(0);
        var board = page.Tb().Kanban("Crew board");

        await Handle(page, "Fix the footbridge").FocusAsync();
        await page.Keyboard.PressAsync("ArrowLeft");

        await Expect(page.GetByRole(AriaRole.List, new() { Name = "To do, North crew", Exact = true })
            .GetByText("Fix the footbridge")).ToBeVisibleAsync();
        Assert.Equal(["Mark the river ford", "Cut back the hedge"], await board.CardsAsync("To do", "South crew"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Lanes_ShouldLineUpALanesCellsAcrossTheColumns_WhenShown(string browser)
    {
        var page = await OpenAsync(browser, "/examples/kanban/lanes");
        var cells = page.Locator("[data-part=cell][data-lane=south]");

        var tops = await cells.EvaluateAllAsync<double[]>(
            "cells => cells.map(cell => cell.getBoundingClientRect().top)");
        var lane = await page.Locator("[data-part=lane][data-key=south]").BoundingBoxAsync();

        Assert.Equal(3, tops.Length);
        Assert.All(tops, top => Assert.Equal(tops[0], top, 0.5));
        Assert.Equal(tops[0], lane!.Y, 0.5);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Lanes_ShouldNarrowACollapsedColumnAndKeepTheRows_WhenOneCollapses(string browser)
    {
        var page = await OpenAsync(browser, "/examples/kanban/lanes");
        var board = page.Tb().Kanban("Crew board");
        var southTop = await page.Locator("[data-part=cell][data-lane=south]").First.BoundingBoxAsync();

        await board.CollapseAsync("Done");

        var done = await board.Element.Locator("[data-part=column][data-key=done]").BoundingBoxAsync();
        var lanes = await board.Element.Locator("[data-part=lanes]").BoundingBoxAsync();
        Assert.True(done!.Width < 100, $"The collapsed column is {done.Width}px wide.");
        Assert.True(lanes!.Width < 200, $"The lane titles take {lanes.Width}px.");
        Assert.Equal(southTop!.Y,
            (await page.Locator("[data-part=cell][data-lane=south]").First.BoundingBoxAsync())!.Y, 0.5);
        var button = await board.Element.Locator("[data-key=done] [data-part=collapse]").BoundingBoxAsync();
        Assert.True(button!.Y - done.Y < 40, $"The collapsed column's button is {button.Y - done.Y}px down it.");
        Assert.Equal(["Paint the signs"], await board.CardsAsync("Doing", "South crew"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => board.CardsAsync("Doing"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Lanes_ShouldKeepTheLaneTitlesInView_WhenTheBoardScrollsSideways(string browser)
    {
        var page = await OpenAsync(browser, "/examples/kanban/lanes");
        await page.SetViewportSizeAsync(390, 800);
        var board = page.Tb().Kanban("Crew board").Element;

        await board.EvaluateAsync("board => board.scrollLeft = 300");

        await Expect(board).ToHaveAttributeAsync("data-more-left", "");
        var lanes = await board.Locator("[data-part=lanes]").BoundingBoxAsync();
        var edge = await board.BoundingBoxAsync();
        Assert.Equal(edge!.X, lanes!.X, 1);
        // Only a side with more columns past it fades, and the lane titles' side doesn't.
        Assert.DoesNotContain("to right",
            await board.EvaluateAsync<string>("board => getComputedStyle(board).maskImage"));
    }

    // At the widths below, the handle could stop under the lane titles if the board kept no room for them.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Lanes_ShouldKeepTheFocusedHandleClearOfTheLaneTitles_WhenFocusGoesBackAColumn(string browser)
    {
        var page = await OpenAsync(browser, "/examples/kanban/lanes");
        await Expect(page.Locator(".tb-kanban .tb-sortable:not([data-ready])")).ToHaveCountAsync(0);
        var board = page.Tb().Kanban("Crew board").Element;
        var lanes = board.Locator("[data-part=lanes]");
        var handle = page.GetByRole(AriaRole.Button, new() { Name = "Paint the signs" });
        // A long title wraps rather than reaching over the handle.
        await lanes.Locator(".tb-kanban__lane").First.EvaluateAsync(
            "title => title.textContent = 'The crew that looks after the trails north of the river'");

        async Task AssertHandleShowsAsync(int width)
        {
            await Expect(handle).ToBeFocusedAsync();
            var (title, button) = ((await lanes.BoundingBoxAsync())!, (await handle.BoundingBoxAsync())!);
            Assert.True(button.X >= title.X + title.Width,
                $"At {width}px, the handle is at {button.X} and the lane titles end at {title.X + title.Width}.");
        }

        foreach (var width in new[] { 320, 600, 640, 680 })
        {
            await page.SetViewportSizeAsync(width, 800);
            await board.GetByRole(AriaRole.Button, new() { Name = "Done" }).FocusAsync();
            await page.Keyboard.PressAsync("Shift+Tab");
            await AssertHandleShowsAsync(width);

            await page.Keyboard.PressAsync("ArrowRight");
            await Expect(board.Locator("[data-key=done]", new() { Has = handle })).ToHaveCountAsync(1);
            await page.Keyboard.PressAsync("ArrowLeft");
            await Expect(board.Locator("[data-key=doing]", new() { Has = handle })).ToHaveCountAsync(1);
            await AssertHandleShowsAsync(width);
        }
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Lanes_ShouldMoveACardToAnotherLane_WhenMovedThroughItsMenu(string browser)
    {
        var page = await OpenAsync(browser, "/examples/kanban/lanes");
        await Expect(page.Locator(".tb-kanban .tb-sortable:not([data-ready])")).ToHaveCountAsync(0);
        var board = page.Tb().Kanban("Crew board");

        await board.MoveToColumnAsync("Fix the footbridge", "Doing", "South crew");

        Assert.Equal(["North crew", "South crew"], await board.LanesAsync());
        Assert.Equal(["Paint the signs", "Fix the footbridge"], await board.CardsAsync("Doing", "South crew"));
        Assert.Empty(await board.CardsAsync("Doing", "North crew"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Count_ShouldSitAtTheSamePlaceInEachColumn_WhenTheHeadersHoldDifferentParts(string browser)
    {
        var page = await OpenAsync(browser, "/kanban-headers");

        var ends = await page.Locator(".tb-kanban__column").EvaluateAllAsync<string[]>("""
            columns => columns.map(column => {
                const { right } = column.getBoundingClientRect();
                const middle = part => {
                    const { top, height } = column.querySelector(`[data-part=${part}]`).getBoundingClientRect();
                    return top + height / 2;
                };
                return `${Math.round(right - column.querySelector('[data-part=count]').getBoundingClientRect().right)} `
                    + `${['title', 'count'].every(part => Math.abs(middle(part) - middle('collapse')) < 1)}`;
            })
            """);

        Assert.Equal(3, ends.Length);
        Assert.Single(ends.Distinct());
        Assert.EndsWith("true", ends[0]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Select_ShouldLookLikeTheLibrarysCheckbox_WhenCardsCanBeSelected(string browser)
    {
        var page = await OpenAsync(browser, "/kanban-headers");

        var box = page.Locator("[data-part=select]").First;

        await Expect(box).ToHaveCSSAsync("appearance", "none");
        await Expect(box).ToHaveCSSAsync("width", "18px");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Collapse_ShouldKeepFocusOnTheButtonAndOpenAgain_WhenPressed(string browser)
    {
        var page = await OpenAsync(browser, "/examples/kanban/collapsing");
        var board = page.Tb().Kanban("Season plan");
        var collapse = page.GetByRole(AriaRole.Button, new() { Name = "Cards in Planned", Exact = true });
        await collapse.FocusAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(collapse).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(collapse).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(collapse).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(collapse).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(collapse).ToHaveAttributeAsync("aria-expanded", "false");
        var collapsed = await board.IsCollapsedAsync("Planned");
        var hidden = await board.CardsAsync("Planned");
        await board.ExpandAsync("Past");

        Assert.True(collapsed);
        Assert.Empty(hidden);
        Assert.Equal(["Winter lantern walk", "Autumn bird count"], await board.CardsAsync("Past"));
        await Expect(page.Locator("output")).ToHaveTextAsync("Collapsed: planned");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Kanban_ShouldFadeTheSideWithMoreColumns_WhenItScrollsWithNoScrollbarOfItsOwn(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.SetViewportSizeAsync(390, 800);
        var board = page.GetByRole(AriaRole.Region, new() { Name = "Trail work", Exact = true });
        // A scrollbar that takes room shows that the board scrolls, so the board is given none, as on a phone.
        // The test browsers hide theirs anyway, so this matters only where a test runs in a window.
        await board.EvaluateAsync("board => board.style.scrollbarWidth = 'none'");

        await Expect(board).ToHaveAttributeAsync("data-more-right", "");
        await Expect(board).Not.ToHaveAttributeAsync("data-more-left", "");
        Assert.StartsWith("linear-gradient(to left", await MaskAsync());

        await board.EvaluateAsync("board => board.scrollLeft = board.scrollWidth");
        await Expect(board).ToHaveAttributeAsync("data-more-left", "");
        await Expect(board).Not.ToHaveAttributeAsync("data-more-right", "");
        Assert.StartsWith("linear-gradient(to right", await MaskAsync());
        // A scroll that ends near a column's start comes to rest on that column.
        // Browsers leave "proximity", the default, out of the value they report.
        await Expect(board).ToHaveCSSAsync("scroll-snap-type", "inline");
        await Expect(board.Locator("[data-part=column]").First).ToHaveCSSAsync("scroll-snap-align", "start");

        // In right-to-left text the board starts at its right, so scrolled to its end it has more on the right, and
        // back at its start, on the left.
        await board.EvaluateAsync(
            "board => { board.style.direction = 'rtl'; board.scrollLeft = -board.scrollWidth; }");
        await Expect(board).ToHaveAttributeAsync("data-more-right", "");
        await Expect(board).Not.ToHaveAttributeAsync("data-more-left", "");
        await board.EvaluateAsync("board => board.scrollLeft = 0");
        await Expect(board).ToHaveAttributeAsync("data-more-left", "");
        await Expect(board).Not.ToHaveAttributeAsync("data-more-right", "");

        Task<string> MaskAsync() => board.EvaluateAsync<string>("board => getComputedStyle(board).maskImage");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Kanban_ShouldMoveACardAcrossColumns_WhenLeftAndRightArePressedOnItsHandle(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await Handle(page, "Repaint blazes").FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Column(page, "Doing").GetByText("Repaint blazes")).ToHaveCountAsync(1);
        await Expect(Handle(page, "Repaint blazes")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowLeft");

        await Expect(Column(page, "To do").GetByText("Repaint blazes")).ToHaveCountAsync(1);
        await Expect(Handle(page, "Repaint blazes")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Kanban_ShouldReadTheLimitStates_WhenACardMovesFromToDoIntoDoing(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var board = page.Tb().Kanban("Trail work");

        await board.MoveToColumnAsync("Repaint blazes", "Doing");

        Assert.True(await board.IsUnderMinimumAsync("To do"));
        Assert.True(await board.IsFullAsync("Doing"));
        Assert.False(await board.IsFullAsync("Done"));
        await Expect(board.Element.Locator("[data-part=column][data-key=todo] [data-part=under]"))
            .ToHaveTextAsync("Under the minimum of 3");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Kanban_ShouldMoveACardToAnotherColumn_WhenDraggedThere(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var board = page.Tb().Kanban("Trail work");

        await board.Column("To do").DragToListAsync("Clear fallen trees", "Done");

        Assert.Equal(["Trim the switchbacks", "Clear fallen trees"], await board.CardsAsync("Done"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Limits_ShouldRefuseADragAndAMenuMoveThatBreakALimit_WhenTheBoardRefusesThem(string browser)
    {
        var page = await OpenAsync(browser, "/examples/kanban/limits");
        await Expect(page.Locator(".tb-kanban .tb-sortable:not([data-ready])")).ToHaveCountAsync(0);
        var board = page.Tb().Kanban("Crew limits");
        await page.Tb().Switch("Refuse moves that break a limit").CheckAsync();

        // The urgent lane takes one card at a time in Doing, which already holds one.
        await board.Cell("To do", "Urgent").DragToListAsync("Clear a fallen tree", "Doing, Urgent");
        await page.Tb().Announcements.ExpectAnnouncedAsync("Doing, Urgent is full: its limit is 1.");
        await board.MoveToColumnAsync("Repaint the mile markers", "Done", "Routine");
        await page.Tb().Announcements.ExpectAnnouncedAsync("To do can't go under its minimum of 3.");

        Assert.Equal(["Clear a fallen tree"], await board.CardsAsync("To do", "Urgent"));
        Assert.Equal(["Repaint the mile markers", "Mow the meadow loop"], await board.CardsAsync("To do", "Routine"));
        Assert.True(await board.IsFullAsync("Doing", "Urgent"));
        Assert.False(await board.IsFullAsync("Doing"));
        await Expect(board.Element.Locator("[data-key=doing] [data-lane=urgent] [data-part=count]"))
            .ToHaveTextAsync("1 of 1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Cards_ShouldOpenOnAClickAndToggleOnACtrlOrCmdClick_WhenClicked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/kanban/cards");
        await Expect(page.Locator(".tb-kanban .tb-sortable:not([data-ready])")).ToHaveCountAsync(0);
        var board = page.Tb().Kanban("Trail tasks");
        var refill = Body(page, "Refill the map box");
        var refillBox = Checkbox(page, "Refill the map box");

        await Body(page, "Patch the boardwalk").ClickAsync();
        await Expect(page.Locator("output")).ToHaveTextAsync("Open: Patch the boardwalk, on River walk");
        await refill.ClickAsync(new() { Modifiers = [KeyboardModifier.ControlOrMeta] });
        await Expect(refillBox).ToBeCheckedAsync();
        await Checkbox(page, "Patch the boardwalk").ClickAsync();
        await board.SelectCardAsync("Mow the meadow");
        Assert.Equal(["Refill the map box", "Patch the boardwalk", "Mow the meadow"],
            await board.SelectedCardsAsync());
        await refill.ClickAsync(new() { Modifiers = [KeyboardModifier.ControlOrMeta] });
        await Expect(refillBox).Not.ToBeCheckedAsync();
        await board.DeselectCardAsync("Patch the boardwalk");
        await board.ActivateCardAsync("Count the trail users");

        await Expect(page.Locator("output")).ToHaveTextAsync("Open: Count the trail users, on Ridge loop");
        Assert.Equal(["Mow the meadow"], await board.SelectedCardsAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Cards_ShouldKeepTheBodysKeysApartFromTheHandles_WhenKeysArePressedOnEach(string browser)
    {
        var page = await OpenAsync(browser, "/examples/kanban/cards");
        await Expect(page.Locator(".tb-kanban .tb-sortable:not([data-ready])")).ToHaveCountAsync(0);
        var board = page.Tb().Kanban("Trail tasks");
        var body = Body(page, "Count the trail users");
        var box = Checkbox(page, "Count the trail users");
        // Space scrolls the page and Enter runs a hotkey unless the key's default is prevented.
        await page.EvaluateAsync("() => document.addEventListener('keydown', event => "
            + "document.body.dataset.pressed = `${event.code} ${event.defaultPrevented ? 'kept' : 'left'}`)");
        await Handle(page, "Count the trail users").FocusAsync();

        // The checkbox and then the body come after the handle in the tab order. Space on either selects the card or
        // deselects it, and Enter on the body opens it.
        await page.Keyboard.PressAsync("Tab");
        await Expect(box).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Space");
        await Expect(box).ToBeCheckedAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(body).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Space");
        await Expect(box).Not.ToBeCheckedAsync();
        await Expect(page.Locator("body")).ToHaveAttributeAsync("data-pressed", "Space kept");
        await page.Keyboard.PressAsync("Space");
        await Expect(box).ToBeCheckedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("output")).ToHaveTextAsync("Open: Count the trail users, on Ridge loop");
        await Expect(page.Locator("body")).ToHaveAttributeAsync("data-pressed", "Enter kept");
        Assert.Equal(["Count the trail users", "Refill the map box"], await board.CardsAsync("To do"));

        // The handle's keys still move the card and open its menu, and neither selects nor opens it.
        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(Handle(page, "Count the trail users")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Column(page, "To do").Locator("[data-part=item]").Last)
            .ToContainTextAsync("Count the trail users");
        await Expect(Handle(page, "Count the trail users")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Space");
        await Expect(page.GetByRole(AriaRole.Menu)).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");

        await Expect(box).ToBeCheckedAsync();
        Assert.Equal(["Count the trail users"], await board.SelectedCardsAsync());
    }

    private static ILocator Checkbox(IPage page, string card) =>
        page.GetByRole(AriaRole.Checkbox, new() { Name = $"Select {card}", Exact = true });

    private static ILocator Body(IPage page, string card) => page.Locator(".tb-kanban [data-part=item]")
        .Filter(new() { Has = Handle(page, card) }).Locator("[data-part=body]");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Kanban_ShouldKeepItsCardEdges_WhenColorsAreForced(string browser)
    {
        var page = await OpenReadyAsync(browser, new() { ForcedColors = ForcedColors.Active });

        var border = await page.Locator(".tb-kanban [data-part=item]").First
            .EvaluateAsync<string>("card => getComputedStyle(card).borderTopStyle");

        Assert.Equal("solid", border);
    }
}
