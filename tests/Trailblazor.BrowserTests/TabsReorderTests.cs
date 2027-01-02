using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class TabsReorderTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    protected override bool HoldsTheMouse => true;

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldMarkWhereTheTabLandsAndRaiseOnReorder_WhenDroppedOnAnotherTabsLastHalf(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var lookout = (await Tab(page, "Day plan", "Lookout").BoundingBoxAsync())!;

        await DragAsync(page, Tab(page, "Day plan", "Trailhead"), lookout.X + lookout.Width * 0.75f,
            lookout.Y + lookout.Height / 2, async () =>
            {
                await Expect(Tab(page, "Day plan", "Lookout")).ToHaveAttributeAsync("data-drop", "after");
                await Expect(Tab(page, "Day plan", "Trailhead")).ToHaveAttributeAsync("data-dragging", "");
                Assert.Equal("2px down the right", await LineAsync(Tab(page, "Day plan", "Lookout")));
            });

        await Expect(page.GetByTestId("stops")).ToHaveTextAsync("Falls, Lookout, Trailhead, Lake");
        await Expect(Tabs(page, "Day plan")).ToHaveTextAsync(["Falls", "Lookout", "Trailhead", "Lake"]);
        await Expect(Announced(page)).ToHaveTextAsync("Trailhead moved to position 3 of 4.");
        // Falls stays selected in its new place, and moving a tab asks CanChange nothing.
        await Expect(Tab(page, "Day plan", "Falls")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(page.GetByTestId("selected")).ToHaveTextAsync("0");
        await Expect(page.GetByTestId("asked")).ToHaveTextAsync("0");
        await Expect(page.Locator("[data-drop], [data-dragging]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldLandAfterTheTabsLeftHalf_WhenTheRowIsRightToLeft(string browser)
    {
        var page = await OpenReadyAsync(browser, rightToLeft: true);
        var lookout = (await Tab(page, "Day plan", "Lookout").BoundingBoxAsync())!;

        await DragAsync(page, Tab(page, "Day plan", "Trailhead"), lookout.X + lookout.Width * 0.25f,
            lookout.Y + lookout.Height / 2, async () =>
            {
                await Expect(Tab(page, "Day plan", "Lookout")).ToHaveAttributeAsync("data-drop", "after");
                Assert.Equal("2px down the left", await LineAsync(Tab(page, "Day plan", "Lookout")));
            });

        await Expect(page.GetByTestId("stops")).ToHaveTextAsync("Falls, Lookout, Trailhead, Lake");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldMarkTheTabsTopOrBottomEdge_WhenTheTabsStandInAColumn(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var shelter = (await Tab(page, "Packing", "Shelter").BoundingBoxAsync())!;
        var food = (await Tab(page, "Packing", "Food").BoundingBoxAsync())!;

        await DragAsync(page, Tab(page, "Packing", "Food"), shelter.X + shelter.Width / 2,
            shelter.Y + shelter.Height * 0.75f, async () =>
            {
                await Expect(Tab(page, "Packing", "Shelter")).ToHaveAttributeAsync("data-drop", "after");
                Assert.Equal("2px across the bottom", await LineAsync(Tab(page, "Packing", "Shelter")));
            });
        await Expect(page.GetByTestId("packs")).ToHaveTextAsync("Water, Shelter, Food");
        await Expect(Tabs(page, "Packing")).ToHaveTextAsync(["Water", "Shelter", "Food"]);
        // Water is now where Food was, and a drop on its top half puts Food back before it.
        await DragAsync(page, Tab(page, "Packing", "Food"), food.X + food.Width / 2, food.Y + food.Height * 0.25f,
            async () => Assert.Equal("2px across the top", await LineAsync(Tab(page, "Packing", "Water"))));

        await Expect(page.GetByTestId("packs")).ToHaveTextAsync("Food, Water, Shelter");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldLeaveThePageWhereItIs_WhenATabInARowIsDraggedNearTheTopOfTheWindow(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await List(page, "Day plan").EvaluateAsync("list => scrollBy(0, list.getBoundingClientRect().top - 4)");
        var scrolled = await page.EvaluateAsync<double>("() => scrollY");
        Assert.True(scrolled > 0, "The page didn't scroll the row to the window's top.");
        var lookout = (await Tab(page, "Day plan", "Lookout").BoundingBoxAsync())!;

        await DragAsync(page, Tab(page, "Day plan", "Trailhead"), lookout.X + lookout.Width * 0.75f,
            lookout.Y + lookout.Height / 2, async () =>
            {
                await Expect(Tab(page, "Day plan", "Lookout")).ToHaveAttributeAsync("data-drop", "after");
                // Some frames, in which a drag near the window's top would scroll a page up.
                await page.EvaluateAsync("""
                    () => new Promise(done => {
                        let frames = 20;
                        const next = () => --frames ? requestAnimationFrame(next) : done();
                        next();
                    })
                    """);
                Assert.Equal(scrolled, await page.EvaluateAsync<double>("() => scrollY"));
            });

        await Expect(page.GetByTestId("stops")).ToHaveTextAsync("Falls, Lookout, Trailhead, Lake");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldNeitherMoveNorSelectTheTab_WhenLetGoWhereItStartedOrStartedOnItsCloseMark(
        string browser)
    {
        var page = await OpenReadyAsync(browser);
        var lake = Tab(page, "Day plan", "Lake");
        var box = (await lake.BoundingBoxAsync())!;

        // Dragged a little within itself, the tab is let go where it was, and the click that follows is the drag's.
        await DragAsync(page, lake, box.X + box.Width * 0.6f, box.Y + box.Height / 2, async () =>
        {
            await Expect(lake).ToHaveAttributeAsync("data-dragging", "");
            await Expect(page.Locator("[data-drop]")).ToHaveCountAsync(0);
        });
        // A press on the close mark doesn't start a drag.
        var close = (await lake.Locator("[data-part=close]").BoundingBoxAsync())!;
        var falls = (await Tab(page, "Day plan", "Falls").BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(close.X + close.Width / 2, close.Y + close.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(falls.X + falls.Width / 4, falls.Y + falls.Height / 2, new() { Steps = 10 });
        await Expect(page.Locator("[data-dragging], [data-drop]")).ToHaveCountAsync(0);
        await page.Mouse.UpAsync();

        await Expect(page.GetByTestId("stops")).ToHaveTextAsync("Trailhead, Falls, Lookout, Lake");
        await Expect(lake).ToHaveAttributeAsync("aria-selected", "false");
        await Expect(page.GetByTestId("asked")).ToHaveTextAsync("0");
        // A click on the close mark of a tab that moves still closes it.
        await page.Tb().Tabs("Day plan").CloseAsync("Lake");
        await Expect(page.GetByTestId("stops")).ToHaveTextAsync("Trailhead, Falls, Lookout");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldScrollTheRowAndLeaveItThere_WhenATabIsDroppedPastTheEndOfARowThatOverflows(
        string browser)
    {
        var page = await OpenReadyAsync(browser);
        var list = List(page, "Long trip");
        await Expect(list.Locator("xpath=..").Locator("[data-part=scroll-end]")).ToBeVisibleAsync();
        var row = (await list.BoundingBoxAsync())!;
        var first = (await Tab(page, "Long trip", "Leg 1").BoundingBoxAsync())!;

        await page.Mouse.MoveAsync(first.X + first.Width / 2, first.Y + first.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(first.X + first.Width / 2 + 8, first.Y + first.Height / 2, new() { Steps = 2 });
        await page.Mouse.MoveAsync(row.X + row.Width - 4, first.Y + first.Height / 2, new() { Steps = 10 });
        await ScrolledToTheEndAsync(list, sideways: true);
        // The scroll moves the tabs under a pointer that holds still, so the line follows to the last tab.
        await Expect(Tab(page, "Long trip", "Leg 12")).ToHaveAttributeAsync("data-drop", "after");
        await page.Mouse.UpAsync();

        await Expect(page.GetByTestId("legs")).ToHaveTextAsync(string.Join(", ",
            Enumerable.Range(2, 11).Select(leg => $"Leg {leg}").Append("Leg 1")));
        // Leg 1 passed the selected Leg 2, whose place changed, but the row stays on the tab just dropped.
        await Expect(Tabs(page, "Long trip").Last).ToHaveTextAsync("Leg 1");
        await Expect(Tab(page, "Long trip", "Leg 2")).ToHaveAttributeAsync("aria-selected", "true");
        Assert.True(await list.EvaluateAsync<bool>(
            "list => list.scrollLeft >= list.scrollWidth - list.clientWidth - 1"), "The row scrolled away from the drop.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldScrollTheColumnAndDropPastItsLastTab_WhenHeldNearTheBottomOfAColumnThatOverflows(
        string browser)
    {
        var page = await OpenReadyAsync(browser);
        var list = List(page, "Long column");
        await list.ScrollIntoViewIfNeededAsync();
        var column = (await list.BoundingBoxAsync())!;
        var first = (await Tab(page, "Long column", "Camp 1").BoundingBoxAsync())!;

        await page.Mouse.MoveAsync(first.X + first.Width / 2, first.Y + first.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(first.X + first.Width / 2, first.Y + first.Height / 2 + 8, new() { Steps = 2 });
        await page.Mouse.MoveAsync(first.X + first.Width / 2, column.Y + column.Height - 4, new() { Steps = 10 });
        await ScrolledToTheEndAsync(list, sideways: false);
        await Expect(Tab(page, "Long column", "Camp 12")).ToHaveAttributeAsync("data-drop", "after");
        await page.Mouse.UpAsync();

        await Expect(page.GetByTestId("camps")).ToHaveTextAsync(string.Join(", ",
            Enumerable.Range(2, 11).Select(camp => $"Camp {camp}").Append("Camp 1")));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldPutTheTabBackAndMoveNothing_WhenEscapeIsPressedDuringTheDrag(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var lookout = (await Tab(page, "Day plan", "Lookout").BoundingBoxAsync())!;

        await DragAsync(page, Tab(page, "Day plan", "Trailhead"), lookout.X + lookout.Width * 0.75f,
            lookout.Y + lookout.Height / 2, async () =>
            {
                await Expect(Tab(page, "Day plan", "Lookout")).ToHaveAttributeAsync("data-drop", "after");
                await page.Keyboard.PressAsync("Escape");
                await Expect(page.Locator("[data-dragging], [data-drop]")).ToHaveCountAsync(0);
            });
        // The server answers in order, so a drop sent on release would land before this move.
        await page.Tb().Tabs("Day plan").MoveAsync("Lake", 2);

        await Expect(page.GetByTestId("stops")).ToHaveTextAsync("Trailhead, Falls, Lake, Lookout");
        await Expect(page.Locator("[data-part=announcer]")).Not.ToContainTextAsync("Trailhead moved");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldIgnoreAMoveKey_WhenTheAppIsStillMakingTheLastMove(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var list = List(page, "Slow plan");
        await Tab(page, "Slow plan", "North").FocusAsync();

        await page.Keyboard.PressAsync("Alt+Shift+ArrowRight");
        await page.Keyboard.PressAsync("Alt+Shift+ArrowRight");
        await Expect(Tabs(page, "Slow plan")).ToHaveTextAsync(["East", "North", "South"]);
        // The server answers in order, so a second move sent with the first would be answered before this one.
        await page.Tb().Tabs("Slow plan").MoveAsync("South", 0);

        await Expect(page.GetByTestId("ridges")).ToHaveTextAsync("South, East, North");
        await Expect(list).ToHaveAttributeAsync("data-commits", "2");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveTheFocusedTabAndKeepItFocused_WhenAltShiftWithAnArrowHomeOrEndIsPressed(
        string browser)
    {
        var page = await OpenReadyAsync(browser);
        var falls = Tab(page, "Day plan", "Falls");
        await falls.FocusAsync();

        await page.Keyboard.PressAsync("Alt+Shift+ArrowRight");
        await Expect(Tabs(page, "Day plan")).ToHaveTextAsync(["Trailhead", "Lookout", "Falls", "Lake"]);
        await Expect(falls).ToBeFocusedAsync();
        await Expect(Announced(page)).ToHaveTextAsync("Falls moved to position 3 of 4.");
        await Expect(List(page, "Day plan")).Not.ToHaveAttributeAsync("data-moving", "");
        await page.Keyboard.PressAsync("Alt+Shift+Home");
        await Expect(Tabs(page, "Day plan")).ToHaveTextAsync(["Falls", "Trailhead", "Lookout", "Lake"]);
        await Expect(falls).ToBeFocusedAsync();
        await Expect(List(page, "Day plan")).Not.ToHaveAttributeAsync("data-moving", "");
        await page.Keyboard.PressAsync("Alt+Shift+End");
        await Expect(Tabs(page, "Day plan")).ToHaveTextAsync(["Trailhead", "Lookout", "Lake", "Falls"]);
        await Expect(falls).ToBeFocusedAsync();
        await Expect(List(page, "Day plan")).Not.ToHaveAttributeAsync("data-moving", "");
        await page.Keyboard.PressAsync("Alt+Shift+ArrowLeft");
        // Keys across the row move nothing.
        await Expect(Tabs(page, "Day plan")).ToHaveTextAsync(["Trailhead", "Lookout", "Falls", "Lake"]);
        await page.Keyboard.PressAsync("Alt+Shift+ArrowDown");

        await Expect(page.GetByTestId("stops")).ToHaveTextAsync("Trailhead, Lookout, Falls, Lake");
        await Expect(falls).ToBeFocusedAsync();
        await Expect(falls).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(page.GetByTestId("selected")).ToHaveTextAsync("2");
        await Expect(page.GetByTestId("asked")).ToHaveTextAsync("0");
    }

    // Reduced motion, so the line is read where it lands.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldTakeTheSelectedTabsLineAlong_WhenTheSelectedTabIsMoved(string browser)
    {
        var page = await OpenAsync(browser, "/tabs-reorder", new() { ReducedMotion = ReducedMotion.Reduce });
        await Expect(page.Locator("[role=tablist]:not([data-ready])")).ToHaveCountAsync(0);
        var falls = Tab(page, "Day plan", "Falls");
        await falls.FocusAsync();

        await page.Keyboard.PressAsync("Alt+Shift+ArrowRight");

        await Expect(Tabs(page, "Day plan")).ToHaveTextAsync(["Trailhead", "Lookout", "Falls", "Lake"]);
        var lefts = await falls.EvaluateAsync<double[]>("""
            tab => {
                const list = tab.parentElement;
                return [parseFloat(getComputedStyle(list, '::after').left),
                    tab.getBoundingClientRect().left - list.getBoundingClientRect().left - list.clientLeft];
            }
            """);
        Assert.Equal(lefts[1], lefts[0], tolerance: 0.5);
    }

    // The row is made a list of pills from the page, which Blazor leaves alone while the class it renders is unchanged.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldTakeTheSelectedPillsFillAlong_WhenTheSelectedTabIsMoved(string browser)
    {
        var page = await OpenAsync(browser, "/tabs-reorder", new() { ReducedMotion = ReducedMotion.Reduce });
        await Expect(page.Locator("[role=tablist]:not([data-ready])")).ToHaveCountAsync(0);
        var falls = Tab(page, "Day plan", "Falls");
        await falls.EvaluateAsync("tab => tab.closest('.tb-tabs').classList.replace('tb-tabs--text', 'tb-tabs--soft')");
        await falls.FocusAsync();

        await page.Keyboard.PressAsync("Alt+Shift+ArrowRight");

        await Expect(Tabs(page, "Day plan")).ToHaveTextAsync(["Trailhead", "Lookout", "Falls", "Lake"]);
        var lefts = await falls.EvaluateAsync<double[]>("""
            tab => {
                const list = tab.parentElement;
                return [parseFloat(getComputedStyle(list, '::after').left),
                    tab.getBoundingClientRect().left - list.getBoundingClientRect().left - list.clientLeft];
            }
            """);
        // The copy sits 1px inside the tab.
        Assert.Equal(lefts[1] + 1, lefts[0], tolerance: 0.5);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldFollowTheListsAxisAndDirection_WhenAColumnOrARightToLeftRowMovesATab(string browser)
    {
        var page = await OpenReadyAsync(browser, rightToLeft: true);
        await Tab(page, "Day plan", "Falls").FocusAsync();

        await page.Keyboard.PressAsync("Alt+Shift+ArrowLeft");
        await Expect(page.GetByTestId("stops")).ToHaveTextAsync("Trailhead, Lookout, Falls, Lake");
        await Expect(Tab(page, "Day plan", "Falls")).ToBeFocusedAsync();
        await Tab(page, "Packing", "Water").FocusAsync();
        await page.Keyboard.PressAsync("Alt+Shift+ArrowDown");
        await Expect(page.GetByTestId("packs")).ToHaveTextAsync("Food, Shelter, Water");
        await Expect(Tab(page, "Packing", "Water")).ToBeFocusedAsync();
        await Expect(List(page, "Packing")).Not.ToHaveAttributeAsync("data-moving", "");
        await page.Keyboard.PressAsync("Alt+Shift+ArrowLeft");
        await page.Keyboard.PressAsync("Alt+Shift+ArrowUp");

        await Expect(page.GetByTestId("packs")).ToHaveTextAsync("Food, Water, Shelter");
        await Expect(Tab(page, "Packing", "Water")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldBringTheMovedTabIntoView_WhenItMovesPastTheEndOfARowThatOverflows(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var leg = Tab(page, "Long trip", "Leg 3");
        await leg.FocusAsync();

        await page.Keyboard.PressAsync("Alt+Shift+End");

        await Expect(Tabs(page, "Long trip").Last).ToHaveTextAsync("Leg 3");
        await Expect(leg).ToBeFocusedAsync();
        // Firefox leaves a fraction of a pixel under the row's edge.
        await Expect(leg).ToBeInViewportAsync(new() { Ratio = 0.99f });
        var (row, moved) = ((await List(page, "Long trip").BoundingBoxAsync())!, (await leg.BoundingBoxAsync())!);
        Assert.True(moved.X + moved.Width <= row.X + row.Width + 1, "The moved tab is past the row's end.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldReturnOnceTheDialogOpens_WhenOnReorderAsksWithADialog(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await page.Tb().Tabs("Asked plan").MoveAsync("Breakfast", 1);

        await Expect(page.GetByTestId("meals")).ToHaveTextAsync("Breakfast, Lunch, Dinner");
        await page.Tb().Dialog("Move this meal?").ChooseAsync("Move");
        await Expect(page.GetByTestId("meals")).ToHaveTextAsync("Lunch, Breakfast, Dinner");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldMoveATabAPlaceAtATime_WhenTheTabsRunInARowAColumnOrRightToLeft(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await page.Tb().Tabs("Day plan").MoveAsync("Trailhead", 2);
        Assert.Equal(["Falls", "Lookout", "Trailhead", "Lake"], await page.Tb().Tabs("Day plan").TabsAsync());
        await page.Tb().Tabs("Packing").MoveAsync("Shelter", 0);
        Assert.Equal(["Shelter", "Food", "Water"], await page.Tb().Tabs("Packing").TabsAsync());
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");
        await page.Tb().Tabs("Day plan").MoveAsync("Lake", 1);

        Assert.Equal(["Falls", "Lake", "Lookout", "Trailhead"], await page.Tb().Tabs("Day plan").TabsAsync());
        await Expect(page.GetByTestId("stops")).ToHaveTextAsync("Falls, Lake, Lookout, Trailhead");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TabMenu_ShouldMoveItsTabAndGiveItFocusBack_WhenAnItemIsChosenWithTheKeys(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var falls = Tab(page, "Day plan", "Falls");
        await MenuIsReadyAsync(page, "Day plan");
        await falls.FocusAsync();

        await page.Keyboard.PressAsync("Shift+F10");
        await Expect(Item(page, "Move tab back")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");

        await Expect(Tabs(page, "Day plan")).ToHaveTextAsync(["Trailhead", "Lookout", "Falls", "Lake"]);
        await Expect(falls).ToBeFocusedAsync();
        await Expect(Announced(page)).ToHaveTextAsync("Falls moved to position 3 of 4.");
        await Expect(falls).ToHaveAttributeAsync("aria-selected", "true");
        // The moved tab's menu offers the moves it can make from its new place.
        await Expect(List(page, "Day plan")).Not.ToHaveAttributeAsync("data-moving", "");
        await page.Keyboard.PressAsync("Shift+F10");
        await Item(page, "Move to the end").ClickAsync();
        await Expect(page.GetByTestId("stops")).ToHaveTextAsync("Trailhead, Lookout, Lake, Falls");
        await Expect(List(page, "Day plan")).Not.ToHaveAttributeAsync("data-moving", "");
        await page.Keyboard.PressAsync("Shift+F10");
        await Expect(Item(page, "Move to the end")).ToBeDisabledAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TabMenu_ShouldBringTheMovedTabIntoView_WhenAClickMovesItPastTheEndOfARowThatOverflows(
        string browser)
    {
        var page = await OpenReadyAsync(browser);
        var leg = Tab(page, "Long trip", "Leg 3");
        // Safari on a Mac doesn't focus a tab that's pressed, so nothing brings the moved tab along.
        await page.EvaluateAsync("() => addEventListener('mousedown', event => event.preventDefault(), true)");

        await page.Tb().Tabs("Long trip").ChooseFromTabMenuAsync("Leg 3", "Move to the end");

        await Expect(Tabs(page, "Long trip").Last).ToHaveTextAsync("Leg 3");
        await Expect(leg).ToBeInViewportAsync(new() { Ratio = 0.99f });
        var (row, moved) = ((await List(page, "Long trip").BoundingBoxAsync())!, (await leg.BoundingBoxAsync())!);
        Assert.True(moved.X + moved.Width <= row.X + row.Width + 1, "The moved tab is past the row's end.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TabMenu_ShouldLeaveThePanelsToTheAppsContextMenu_WhenTheTabsAreInOne(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await page.Tb().ContextMenu("Shelters").On(page.GetByText("Beds in Hut")).ChooseAsync("Book Hut");
        Assert.Equal(["Move tab back", "Move tab forward", "Move to the start", "Move to the end"],
            await page.Tb().ContextMenu().On(Tab(page, "Shelter plan", "Barn")).ItemsAsync());
        await Tab(page, "Shelter plan", "Barn").ClickAsync(new() { Button = MouseButton.Right });
        await Expect(Item(page, "Move tab back")).ToBeVisibleAsync();
        // A right-click on the tab's menu opens neither the app's menu nor the browser's.
        await page.EvaluateAsync("""
            () => {
                addEventListener('contextmenu', event => window.kept = event.defaultPrevented);
                addEventListener('tb-context-menu-open', () => window.asked = true);
            }
            """);
        await Item(page, "Move tab back").ClickAsync(new() { Button = MouseButton.Right });
        Assert.True(await page.EvaluateAsync<bool>("() => window.kept && !window.asked"));
        await Item(page, "Move tab back").ClickAsync();

        await Expect(page.GetByTestId("shelters")).ToHaveTextAsync("Barn, Hut, Cave");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MenuHelper_ShouldReturnOnceTheDialogOpens_WhenOnReorderAsksWithADialog(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await page.Tb().Tabs("Asked plan").ChooseFromTabMenuAsync("Breakfast", "Move tab forward");

        await Expect(page.GetByTestId("meals")).ToHaveTextAsync("Breakfast, Lunch, Dinner");
        await page.Tb().Dialog("Move this meal?").ChooseAsync("Move");
        await Expect(page.GetByTestId("meals")).ToHaveTextAsync("Lunch, Breakfast, Dinner");
    }

    // Only Chromium can drive touch from Playwright.
    [Fact]
    public async Task LongPress_ShouldOpenTheTabsMenuAndMoveNothing_WhenTheFingerRestsThenSlidesAndLifts()
    {
        var page = await OpenAsync("chromium", "/tabs-reorder", new() { HasTouch = true });
        await MenuIsReadyAsync(page, "Day plan");
        var lake = (await Tab(page, "Day plan", "Lake").BoundingBoxAsync())!;
        var first = (await Tab(page, "Day plan", "Trailhead").BoundingBoxAsync())!;
        var touch = await page.Context.NewCDPSessionAsync(page);
        await HoldTimersAsync(page);

        await DialogMoveAndResizeTests.TouchAsync(touch, "touchStart", lake.X + 20, lake.Y + lake.Height / 2);
        await page.Clock.RunForAsync(2000);
        await Expect(Item(page, "Move tab back")).ToBeVisibleAsync();
        await Expect(page.Locator("[data-dragging]")).ToHaveCountAsync(0);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchMove", first.X + 4, first.Y + first.Height / 2);
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchEnd", null, null);
        await page.Clock.RunForAsync(500);

        await Expect(Item(page, "Move tab back")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("stops")).ToHaveTextAsync("Trailhead, Falls, Lookout, Lake");
        await Expect(Tab(page, "Day plan", "Lake")).ToHaveAttributeAsync("aria-selected", "false");
    }

    // Only Chromium can drive touch from Playwright.
    [Fact]
    public async Task LongPress_ShouldOpenTheTabsMenuWithoutScrollingTheRow_WhenTheTabIsAtItsScrollingEnd()
    {
        var page = await OpenAsync("chromium", "/tabs-reorder", new() { HasTouch = true });
        await MenuIsReadyAsync(page, "Long trip");
        var row = (await List(page, "Long trip").BoundingBoxAsync())!;
        var touch = await page.Context.NewCDPSessionAsync(page);
        await HoldTimersAsync(page);

        await DialogMoveAndResizeTests.TouchAsync(touch, "touchStart", row.X + row.Width - 10, row.Y + row.Height / 2);
        await page.Clock.RunForAsync(2000);
        await Expect(Item(page, "Move tab back")).ToBeVisibleAsync();
        await DialogMoveAndResizeTests.TouchAsync(touch, "touchEnd", null, null);
        await page.Clock.RunForAsync(500);

        await Expect(Item(page, "Move tab back")).ToBeVisibleAsync();
        Assert.Equal(0, await List(page, "Long trip").EvaluateAsync<int>("row => row.scrollLeft"));
        await Expect(page.GetByTestId("legs"))
            .ToHaveTextAsync(string.Join(", ", Enumerable.Range(1, 12).Select(leg => $"Leg {leg}")));
    }

    private static Task MenuIsReadyAsync(IPage page, string list) => Expect(List(page, list)
        .Locator("xpath=../*[@role='menu']")).ToHaveAttributeAsync("data-ready", "");

    private static ILocator Item(IPage page, string name) =>
        page.GetByRole(AriaRole.Menuitem, new() { Name = name, Exact = true });

    // Presses the tab, moves to the point, checks what shows, and lets go.
    private static async Task DragAsync(IPage page, ILocator tab, double x, double y, Func<Task> whileOver)
    {
        var from = (await tab.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(from.X + from.Width / 2, from.Y + from.Height / 2 + 8, new() { Steps = 2 });
        await page.Mouse.MoveAsync((float)x, (float)y, new() { Steps = 10 });
        await whileOver();
        await page.Mouse.UpAsync();
    }

    // The drop line drawn on the tab: how thick it is, and the edge it lies along.
    private static Task<string> LineAsync(ILocator tab) => tab.EvaluateAsync<string>("""
        tab => {
            const [line, box] = [getComputedStyle(tab, '::before'), tab.getBoundingClientRect()];
            const [width, height] = [parseFloat(line.width), parseFloat(line.height)];
            const near = (value, to) => Math.abs(parseFloat(value) - to) < 0.5;
            return width === 2 ? `2px down the ${near(line.left, 0) ? 'left' : near(line.left, box.width - 2) ? 'right'
                    : 'middle'}`
                : height === 2 ? `2px across the ${near(line.top, 0) ? 'top' : near(line.top, box.height - 2) ? 'bottom'
                    : 'middle'}`
                : 'no line';
        }
        """);

    // Waits until what the drag scrolls has reached its end, and fails once a few seconds have passed.
    private static Task ScrolledToTheEndAsync(ILocator scroller, bool sideways) => scroller.EvaluateAsync("""
        (scroller, sideways) => new Promise((done, fail) => {
            const late = setTimeout(() => fail(new Error('The drag never scrolled to the end.')), 5000);
            const check = () => (sideways
                ? scroller.scrollLeft >= scroller.scrollWidth - scroller.clientWidth - 1
                : scroller.scrollTop >= scroller.scrollHeight - scroller.clientHeight - 1)
                ? (clearTimeout(late), done()) : requestAnimationFrame(check);
            check();
        })
        """, sideways);

    private async Task<IPage> OpenReadyAsync(string browser, bool rightToLeft = false)
    {
        var page = await OpenAsync(browser, "/tabs-reorder");
        await Expect(page.Locator("[role=tablist]:not([data-ready])")).ToHaveCountAsync(0);
        if (rightToLeft)
        {
            await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");
        }

        return page;
    }

    private static ILocator List(IPage page, string name) =>
        page.GetByRole(AriaRole.Tablist, new() { Name = name, Exact = true });

    private static ILocator Tabs(IPage page, string list) => List(page, list).GetByRole(AriaRole.Tab);

    private static ILocator Tab(IPage page, string list, string name) =>
        List(page, list).GetByRole(AriaRole.Tab, new() { Name = name, Exact = true });

    private static ILocator Announced(IPage page) => page.Locator("[data-part=announcer] [role=status] p").Last;
}
