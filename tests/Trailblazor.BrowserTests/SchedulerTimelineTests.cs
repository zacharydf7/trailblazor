using System.Globalization;
using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

[Collection(nameof(PointerDrags))]
public class SchedulerTimelineTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Example = "/examples/scheduler/timeline";
    private const string Columns = "/examples/scheduler/resource-columns";
    private const string Fleet = "/scheduler-timeline";
    private const string ProvidedFleet = "/scheduler-timeline?provider=true";

    protected override bool HoldsTheMouse => true;

    private static ILocator Row(IPage page, int resource) => page.Locator($"[role=row][data-resource='{resource}']");

    private static async Task<IPage> ReadyAsync(IPage page)
    {
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        return page;
    }

    // Scrolls the timeline so this row and slot sit at the top and start of the view, under the sticky headers.
    private static Task ScrollToAsync(IPage page, int row, int slot) => page.Locator("[data-part=scroll]")
        .EvaluateAsync("""
            (scroller, [row, slot]) => {
                const grid = scroller.querySelector('[role=grid]');
                const rowSize = grid.querySelector('[role=row][data-resource]').getBoundingClientRect().height;
                const slotSize = grid.querySelector('[data-slot-head]').getBoundingClientRect().width;
                scroller.scrollTop = row * rowSize;
                scroller.scrollLeft = (getComputedStyle(grid).direction === 'rtl' ? -1 : 1) * slot * slotSize;
            }
            """, new[] { row, slot });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Scroll_ShouldDrawTheRowsAndSlotsInView_WhenTheTimelineScrolls(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        var names = page.Locator("[role=rowheader][data-part=resource]");
        await Expect(page.Locator("[role=grid]")).ToHaveAttributeAsync("aria-rowcount", "1002");
        await Expect(names.First).ToHaveTextAsync("Vehicle 0");

        await ScrollToAsync(page, 600, 480);

        await Expect(names.GetByText("Vehicle 600", new() { Exact = true })).ToBeInViewportAsync();
        await Expect(names.GetByText("Vehicle 0", new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(page.Locator("[data-slot-head='480']")).ToBeInViewportAsync();
        await Expect(Row(page, 600)).ToHaveAttributeAsync("aria-rowindex", "603");
        await Expect(Row(page, 600).Locator("[data-part=event][data-text='Trip 600-14']")).ToHaveCountAsync(1);
        Assert.InRange(await names.CountAsync(), 10, 60);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveFocusToRowsAndSlotsNotYetDrawn_WhenTheArrowsArePressed(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        await page.Locator("[role=gridcell][data-home]").FocusAsync();

        for (var step = 1; step <= 25; step++)
        {
            await page.Keyboard.PressAsync("ArrowDown");
            await Expect(page.Locator($"[role=gridcell][data-resource='{step}']:focus")).ToHaveCountAsync(1);
        }

        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("ArrowRight");

        var focused = page.Locator("[role=gridcell]:focus");
        await Expect(focused).ToHaveAttributeAsync("data-date", "2026-07-02");
        await Expect(focused).ToHaveAttributeAsync("data-slot", "0");
        await Expect(focused).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveToTheDaysEdgesAndPageToTheSameResourceAndTime_WhenHomeEndAndPageKeysArePressed(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        var focused = page.Locator("[role=gridcell]:focus");
        await page.Locator("[role=gridcell][data-home]").FocusAsync();

        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(focused).ToHaveAttributeAsync("data-date", "2026-06-16");
        await page.Keyboard.PressAsync("Control+End");
        await Expect(focused).ToHaveAttributeAsync("data-slot", "16");
        await page.Keyboard.PressAsync("Control+Home");
        await Expect(focused).ToHaveAttributeAsync("data-slot", "8");
        await page.Keyboard.PressAsync("Home");
        await Expect(focused).ToHaveAttributeAsync("data-slot", "0");
        await page.Keyboard.PressAsync("PageDown");

        await Expect(page.Locator("[role=grid]")).ToHaveAttributeAsync("data-first-date", "2026-06-18");
        await Expect(focused).ToHaveAttributeAsync("data-date", "2026-06-19");
        await Expect(focused).ToHaveAttributeAsync("data-resource", "1");
        await Expect(focused).ToHaveAttributeAsync("data-slot", "0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldGoToTheFirstOrLastResourceOfTheNextOrPreviousDay_WhenLeftOrRightPassesTheColumns(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Columns));
        var focused = page.Locator("[role=gridcell]:focus");
        await page.Locator("[role=gridcell][data-date='2026-06-20'][data-slot='9'][data-resource='2']").FocusAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(focused).ToHaveAttributeAsync("data-date", "2026-06-21");
        await Expect(focused).ToHaveAttributeAsync("data-resource", "0");
        await page.Keyboard.PressAsync("ArrowLeft");

        await Expect(focused).ToHaveAttributeAsync("data-date", "2026-06-20");
        await Expect(focused).ToHaveAttributeAsync("data-resource", "2");
        await Expect(focused).ToHaveAttributeAsync("data-slot", "9");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldSwapLeftAndRight_WhenTheTimelineIsRightToLeft(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        await page.Locator(".tb-scheduler").EvaluateAsync("scheduler => scheduler.dir = 'rtl'");
        var focused = page.Locator("[role=gridcell]:focus");
        await page.Locator("[role=gridcell][data-home]").FocusAsync();

        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(focused).ToHaveAttributeAsync("data-slot", "9");
        await page.Locator("[data-part=event][data-text='Trail crew']").FocusAsync();
        await page.Keyboard.PressAsync(" ");
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Trail crew to Truck 1, Mon 8:00 AM");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldMoveOnlyTheEnd_WhenATimelineEventsEndEdgeIsDragged(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        var bar = page.Locator("[data-part=event][data-text='Trail crew']");
        var strip = (await bar.Locator("[data-part=resize]").BoundingBoxAsync())!;
        var slot = (await page.Locator("[data-slot-head]").First.BoundingBoxAsync())!.Width;
        var (x, y) = (strip.X + strip.Width / 2, strip.Y + strip.Height / 2);

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x + 4, y, new() { Steps = 2 });
        await page.Mouse.MoveAsync(x + 2 * slot, y, new() { Steps = 10 });
        await page.Mouse.UpAsync();

        await Expect(bar).ToHaveAttributeAsync("data-end-slot", "18");
        await Expect(bar).ToHaveAttributeAsync("data-start-slot", "7");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ShowViewAsync_ShouldOpenTheTimelineAtTheFirstResource_WhenSwitchedBackFromAScrolledWeek(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        var scheduler = page.Tb().Scheduler("Park vehicle bookings");
        var scroller = page.Locator("[data-part=scroll]");
        await scheduler.ShowViewAsync(SchedulerView.Week);
        await scroller.EvaluateAsync("scroller => scroller.scrollTop = 300");

        await scheduler.ShowViewAsync(SchedulerView.Timeline);

        await Expect(scroller).ToHaveJSPropertyAsync("scrollTop", 0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PickUp_ShouldKeepTheEventFocused_WhenItsKeysMoveItFarFromWhereItWasDrawn(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        await page.Locator("[data-part=event][data-text='Trip 3-0']").FocusAsync();

        await page.Keyboard.PressAsync(" ");
        for (var step = 0; step < 25; step++)
        {
            await page.Keyboard.PressAsync("ArrowDown");
        }

        for (var step = 0; step < 35; step++)
        {
            await page.Keyboard.PressAsync("ArrowRight");
        }

        await Expect(page.Locator("[role=row][data-resource='0']")).ToHaveCountAsync(0);
        await Expect(page.Locator("[data-text='Trip 3-0'][data-picked]")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Trip 3-0 to Vehicle 28, Jul 2 14:00");
        await FocusedAsync(page.Locator("[role=row][data-resource='28'] [data-text='Trip 3-0']"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drop_ShouldScrollBackToTheEventAndKeepItFocused_WhenCanMoveRefusesAPlaceFarFromIt(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        var trip = Row(page, 3).Locator("[data-part=event][data-text='Trip 3-0']");
        await trip.FocusAsync();

        await page.Keyboard.PressAsync(" ");
        for (var step = 0; step < 40; step++)
        {
            await page.Keyboard.PressAsync("ArrowDown");
        }

        await Expect(Row(page, 0)).ToHaveCountAsync(0);
        await page.Keyboard.PressAsync("Enter");

        // The event is drawn where it would go until the refusal is answered.
        await Expect(page.Locator("[data-part=event][data-moving]")).ToHaveCountAsync(0);
        await Expect(Row(page, 0)).ToHaveCountAsync(1);
        await Expect(trip).ToBeInViewportAsync();
        await FocusedAsync(trip);
        await Expect(page.Locator("output")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldScrollBackToTheEventAndKeepItFocused_WhenItWasMovedFarFromWhereItWas(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        var trip = Row(page, 3).Locator("[data-part=event][data-text='Trip 3-0']");
        await trip.FocusAsync();

        await page.Keyboard.PressAsync(" ");
        for (var step = 0; step < 25; step++)
        {
            await page.Keyboard.PressAsync("ArrowDown");
        }

        await Expect(Row(page, 0)).ToHaveCountAsync(0);
        await page.Keyboard.PressAsync("Escape");

        await Expect(Row(page, 0)).ToHaveCountAsync(1);
        await Expect(trip).ToBeInViewportAsync();
        await FocusedAsync(trip);
    }

    [Theory]
    [MemberData(nameof(LetGoKeys))]
    public async Task LetGo_ShouldKeepALongEventFocused_WhenItIsDrawnInAnotherCellOnceLetGo(string browser, string key,
        int down)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        var haul = Row(page, 6).Locator("[data-part=event][data-text='Long haul']");
        await haul.FocusAsync();

        await page.Keyboard.PressAsync(" ");
        for (var step = 0; step < down; step++)
        {
            await page.Keyboard.PressAsync("ArrowDown");
        }

        for (var step = 0; step < 35; step++)
        {
            await page.Keyboard.PressAsync("ArrowRight");
        }

        // The columns drawn have moved past the cell the bar is held in.
        await Expect(page.Locator("[role=grid]"))
            .ToHaveAttributeAsync("data-column-window", new Regex(@"^(\d\d|[3-9])"));
        await page.Keyboard.PressAsync(key);

        await Expect(page.Locator("[data-held]")).ToHaveCountAsync(0);
        // The bar starts before the columns drawn around the view it scrolls back to, so it's drawn in their first.
        var cell = Row(page, 6).Locator("[role=gridcell]:has(> [data-text='Long haul'])");
        await Expect(cell).ToHaveAttributeAsync("data-slot", "0");
        await FocusedAsync(haul);
        await Expect(page.Locator("output")).ToHaveTextAsync("");
    }

    // Escape puts the event back, and Enter drops it on vehicle 42, which CanMove refuses.
    public static TheoryData<string, string, int> LetGoKeys() => new(AllBrowsers.Names.SelectMany(browser =>
        new[] { (browser, "Escape", 25), (browser, "Enter", 36) }));

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Enter_ShouldMoveToPlusNMore_WhenATimelineSlotHasHiddenEventsButNoBarStartsInIt(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        var cell = page.Locator("[role=gridcell][data-resource='1'][data-date='2026-06-15'][data-slot='10']");
        await cell.FocusAsync();

        await page.Keyboard.PressAsync("Enter");

        await Expect(cell.Locator("[data-part=more]")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Event_ShouldKeepTheStartOfItsTitleInView_WhenItStartedBeforeTheHoursScrolledTo(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        var bar = page.Locator("[data-part=event][data-text='Trail crew']");

        // The event's start edge, its title's start edge and the end edge of the resource names over the scrolled hours.
        var edges = await bar.EvaluateAsync<double[]>("""
            bar => {
                const names = bar.closest('[role=row]').querySelector('[role=rowheader]').getBoundingClientRect();
                const title = bar.querySelector('.tb-scheduler__event-text').getBoundingClientRect();
                return [bar.getBoundingClientRect().left, title.left, names.right];
            }
            """);

        Assert.True(edges[0] < edges[2], "The event starts in view.");
        Assert.InRange(edges[1], edges[2], edges[2] + 8);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task EventTooltip_ShouldShowItsNewEnd_WhenTheKeysMoveOnlyItsEnd(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        var haul = Row(page, 6).Locator("[data-part=event][data-text='Long haul']");
        await haul.Locator("> .tb-scheduler__event-text").EvaluateAsync("text => text.style.maxWidth = '2rem'");
        await haul.FocusAsync();
        var tooltip = haul.Locator("[data-part=tooltip]:popover-open");
        var name = await haul.GetAttributeAsync("aria-label") ?? "";
        await Expect(tooltip).ToHaveTextAsync(name);

        await page.Keyboard.PressAsync(" ");
        await page.Keyboard.PressAsync("Shift+ArrowRight");
        await page.Keyboard.PressAsync("Enter");

        await Expect(haul).Not.ToHaveAttributeAsync("aria-label", name);
        await Expect(haul).ToBeFocusedAsync();
        await Expect(tooltip).ToHaveTextAsync(await haul.GetAttributeAsync("aria-label") ?? "");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task PlusNMore_ShouldKeepToOneLineInsideItsSlot_WhenTheSlotIsNarrow(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        var more = page.Locator("[data-part=more]");
        var wide = await MeasureAsync(more);
        // A slot too narrow even for "+1" cuts it rather than spill out, as it does a longer translation.
        await page.Locator(".tb-scheduler").EvaluateAsync(
            "scheduler => scheduler.style.setProperty('--tb-scheduler-slot-width', '1rem')");
        var narrow = await MeasureAsync(more);

        Assert.NotEmpty(wide);
        Assert.All(wide.Concat(narrow), button =>
        {
            Assert.True(button[0] < 2 * button[1], $"{button[0]}px tall for a {button[1]}px line");
            Assert.True(button[2..].All(gap => gap > -1), string.Join(", ", button));
        });
    }

    // Each button's height and line height, then its gaps to its slot's sides and its row's bottom; rounding can push
    // a gap up to half a pixel below zero.
    private static Task<double[][]> MeasureAsync(ILocator more) => more.EvaluateAllAsync<double[][]>("""
            buttons => buttons.map(button => {
                const box = button.getBoundingClientRect();
                const slot = button.closest('[role=gridcell]').getBoundingClientRect();
                const row = button.closest('[role=row]').getBoundingClientRect();
                return [box.height, parseFloat(getComputedStyle(button).lineHeight), box.left - slot.left,
                    slot.right - box.right, row.bottom - box.bottom];
            })
            """);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Drag_ShouldKeepTheEventAndDropItOnARowScrolledIntoView_WhenTheViewScrollsDuringTheDrag(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        var bar = page.Locator("[data-part=event][data-text='Trip 3-0']");
        await ScrollToAsync(page, 0, 0);
        await Expect(bar).ToBeInViewportAsync();
        var box = (await bar.BoundingBoxAsync())!;
        var (x, y) = (box.X + 6, box.Y + box.Height / 2);
        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, y + 8, new() { Steps = 2 });

        await page.Locator("[data-part=scroll]").EvaluateAsync("scroller => scroller.scrollTop = 30 * scroller"
            + ".querySelector('[role=row][data-resource]').getBoundingClientRect().height");
        await Expect(Row(page, 33)).ToBeInViewportAsync();
        await Expect(Row(page, 0)).ToHaveCountAsync(0);
        await Expect(bar).ToHaveCountAsync(1);
        var target = (await Row(page, 33).Locator("[role=rowheader]").BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(x, target.Y + target.Height / 2, new() { Steps = 10 });
        await page.Mouse.UpAsync();

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Trip 3-0 to Vehicle 33, Jul 1 03:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SelectAsync_ShouldScrollToASlotNotYetDrawnAndSelectItInTheResourcesRow_WhenInTheTimeline(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));

        await page.Tb().Scheduler("Fleet bookings").SelectAsync(new DateTime(2026, 7, 3, 14, 0, 0),
            new DateTime(2026, 7, 3, 16, 0, 0), "Vehicle 2");

        await Expect(page.Locator("output")).ToHaveTextAsync("Selected Vehicle 2, Jul 3 14:00 to 16:00");
    }

    // Vehicle 2's booking from 02:00 to 06:00 on July 16, far past the columns drawn when the timeline opens.
    private static async Task<ILocator> FarTripAsync(IPage page)
    {
        var trip = page.Locator("[data-part=event][data-text='Trip 2-10']");
        await Expect(trip).ToHaveCountAsync(0);
        return trip;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task OpenEventAsync_ShouldScrollToAnEventNotYetDrawnAndClickIt_WhenInTheTimeline(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        var trip = await FarTripAsync(page);

        await page.Tb().Scheduler("Fleet bookings").OpenEventAsync("Trip 2-10");

        await Expect(page.Locator("output")).ToHaveTextAsync("Opened Trip 2-10");
        // It's brought clear of the resources' names, with room to drag it earlier.
        var box = (await trip.BoundingBoxAsync())!;
        var names = (await Row(page, 2).Locator("[role=rowheader]").BoundingBoxAsync())!;
        var slot = (await page.Locator("[data-slot-head]").First.BoundingBoxAsync())!.Width;
        Assert.True(box.X >= names.X + names.Width + 3 * slot, $"{box.X} is too near the names");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveAsync_ShouldScrollToAnEventNotYetDrawnAndMoveIt_WhenInTheTimeline(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        await FarTripAsync(page);

        await page.Tb().Scheduler("Fleet bookings").MoveAsync("Trip 2-10", new DateTime(2026, 7, 16, 5, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Trip 2-10 to Vehicle 2, Jul 16 05:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragAsync_ShouldScrollToAnEventNotYetDrawnAndDragIt_WhenInTheTimeline(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        await FarTripAsync(page);

        await page.Tb().Scheduler("Fleet bookings").DragAsync("Trip 2-10", new DateTime(2026, 7, 16, 4, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Trip 2-10 to Vehicle 2, Jul 16 04:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragAsync_ShouldLeaveRoomBeforeTheEvent_WhenItDragsAnEventNotYetDrawnToAnEarlierTime(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        await FarTripAsync(page);

        await page.Tb().Scheduler("Fleet bookings").DragAsync("Trip 2-10", new DateTime(2026, 7, 15, 20, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Trip 2-10 to Vehicle 2, Jul 15 20:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragAsync_ShouldLeaveRoomBeforeTheEvent_WhenTheEventStartsAtTheStartOfTheView(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        // Where a search along the days can leave it: shown, but against the resources' names.
        await ScrollToAsync(page, 0, 15 * 24 + 2);
        await Expect(page.Locator("[data-part=event][data-text='Trip 2-10']")).ToBeInViewportAsync();

        await page.Tb().Scheduler("Fleet bookings").DragAsync("Trip 2-10", new DateTime(2026, 7, 15, 20, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Trip 2-10 to Vehicle 2, Jul 15 20:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveAsync_ShouldScrollToTheEventOnTheDate_WhenARowAboveHasTheTextOnAnotherDay(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));

        await page.Tb().Scheduler("Fleet bookings").MoveAsync(SchedulerEventMatch.On("Inspection", new(2026, 7, 20)),
            new DateTime(2026, 7, 20, 10, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Inspection to Vehicle 600, Jul 20 10:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragAsync_ShouldLoadRowsUntilTheEventAtTheTime_WhenARowAboveHasTheTextOnAnotherDay(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, ProvidedFleet));

        await page.Tb().Scheduler("Fleet bookings").DragAsync(
            SchedulerEventMatch.At("Inspection", new(2026, 7, 20, 8, 0, 0)), new DateTime(2026, 7, 20, 10, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Inspection to Vehicle 600, Jul 20 10:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task OpenEventAsync_ShouldSayWhenTheEventsWithTheTextStart_WhenNoneInTheTimelineStartsOnTheDate(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        var provided = await ReadyAsync(await OpenAsync(browser, ProvidedFleet));
        var match = SchedulerEventMatch.On("Inspection", new(2026, 7, 6));
        const string Starts = "Events with that text start 2026-07-05 08:00, 2026-07-20 08:00.";

        var held = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            page.Tb().Scheduler("Fleet bookings").OpenEventAsync(match));
        var loaded = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            provided.Tb().Scheduler("Fleet bookings").OpenEventAsync(match));

        Assert.Equal($"No event shown reads \"Inspection\" and starts on 2026-07-06. {Starts}", held.Message);
        Assert.Equal("No event reads \"Inspection\" and starts on 2026-07-06 in any of the timeline's 1000 rows, with "
            + $"each row's events loaded from its DataProvider. {Starts}", loaded.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task OpenEventAsync_ShouldThrow_WhenNoEventInTheTimelineHasTheText(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            page.Tb().Scheduler("Fleet bookings").OpenEventAsync("Trip 1000-0"));

        Assert.StartsWith("No event shown reads \"Trip 1000-0\".", error.Message);
    }

    // Vehicle 600's booking from 00:00 to 02:00 on July 16, far below the rows and past the columns first drawn.
    private static async Task<ILocator> FarRowTripAsync(IPage page)
    {
        var trip = page.Locator("[data-part=event][data-text='Trip 600-10']");
        await Expect(Row(page, 600)).ToHaveCountAsync(0);
        return trip;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task OpenEventAsync_ShouldScrollToAnEventOnARowNotDrawnAndClickIt_WhenInTheTimeline(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        var trip = await FarRowTripAsync(page);

        await page.Tb().Scheduler("Fleet bookings").OpenEventAsync("Trip 600-10");

        await Expect(page.Locator("output")).ToHaveTextAsync("Opened Trip 600-10");
        await Expect(trip).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveAsync_ShouldScrollToAnEventOnARowNotDrawnAndMoveIt_WhenInTheTimeline(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        await FarRowTripAsync(page);

        await page.Tb().Scheduler("Fleet bookings").MoveAsync("Trip 600-10", new DateTime(2026, 7, 16, 5, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Trip 600-10 to Vehicle 600, Jul 16 05:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragAsync_ShouldScrollToAnEventOnARowNotDrawnAndDragIt_WhenInTheTimeline(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        await FarRowTripAsync(page);

        await page.Tb().Scheduler("Fleet bookings").DragAsync("Trip 600-10", new DateTime(2026, 7, 16, 3, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Trip 600-10 to Vehicle 600, Jul 16 03:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ResizeAsync_ShouldScrollToAnEventOnARowNotDrawnAndMoveItsEnd_WhenInTheTimeline(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        var trip = await FarRowTripAsync(page);

        await page.Tb().Scheduler("Fleet bookings").ResizeAsync("Trip 600-10", new DateTime(2026, 7, 16, 4, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Trip 600-10 to Vehicle 600, Jul 16 00:00");
        await Expect(trip).ToHaveAttributeAsync("data-end-slot", "4");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task OpenEventAsync_ShouldLoadTheRowsFromTheTopAndClickTheEvent_WhenADataProviderHasNotLoadedItsRow(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, ProvidedFleet));
        var trip = await FarRowTripAsync(page);

        await page.Tb().Scheduler("Fleet bookings").OpenEventAsync("Trip 600-10");

        await Expect(page.Locator("output")).ToHaveTextAsync("Opened Trip 600-10");
        await Expect(trip).ToBeInViewportAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveAsync_ShouldLoadTheRowsFromTheTopAndMoveTheEvent_WhenADataProviderHasNotLoadedItsRow(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, ProvidedFleet));
        await FarRowTripAsync(page);

        await page.Tb().Scheduler("Fleet bookings").MoveAsync("Trip 600-10", new DateTime(2026, 7, 16, 5, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Trip 600-10 to Vehicle 600, Jul 16 05:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragAsync_ShouldLoadTheRowsFromTheTopAndDragTheEvent_WhenADataProviderHasNotLoadedItsRow(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, ProvidedFleet));
        await FarRowTripAsync(page);

        await page.Tb().Scheduler("Fleet bookings").DragAsync("Trip 600-10", new DateTime(2026, 7, 16, 3, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Trip 600-10 to Vehicle 600, Jul 16 03:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ResizeAsync_ShouldLoadTheRowsFromTheTopAndMoveTheEnd_WhenADataProviderHasNotLoadedItsRow(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, ProvidedFleet));
        var trip = await FarRowTripAsync(page);

        await page.Tb().Scheduler("Fleet bookings").ResizeAsync("Trip 600-10", new DateTime(2026, 7, 16, 4, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Trip 600-10 to Vehicle 600, Jul 16 00:00");
        await Expect(trip).ToHaveAttributeAsync("data-end-slot", "4");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task OpenEventAsync_ShouldNameTheRowsSearched_WhenNoRowADataProviderLoadsHasTheText(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, ProvidedFleet));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            page.Tb().Scheduler("Fleet bookings").OpenEventAsync("Trip 1000-0"));

        Assert.Equal("No event reads \"Trip 1000-0\" in any of the timeline's 1000 rows, with each row's events loaded "
            + "from its DataProvider.", error.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task OpenEventAsync_ShouldWaitForTheNewRowsEvents_WhenItScrollsUpToADrawnEventWithADataProvider(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, ProvidedFleet));
        var grid = page.Locator("[role=grid]");
        await ScrollToAsync(page, 500, 0);
        await Expect(Row(page, 500)).ToBeInViewportAsync();
        await Expect(grid).Not.ToHaveAttributeAsync("aria-busy", "true");
        // The first row drawn is above the view; its second booking starts 36 + (vehicle % 24) hours into the month.
        var window = (await grid.GetAttributeAsync("data-row-window"))!;
        var vehicle = int.Parse(window[..window.IndexOf(',')], CultureInfo.InvariantCulture);
        await ScrollToAsync(page, 500, 36 + vehicle % 24 - 2);
        var text = $"Trip {vehicle}-1";
        await Expect(Row(page, vehicle).Locator($"[data-part=event][data-text='{text}']")).ToHaveCountAsync(1);
        await Expect(Row(page, vehicle)).Not.ToBeInViewportAsync();

        await page.Tb().Scheduler("Fleet bookings").OpenEventAsync(text);

        // Scrolling up draws rows whose events load later and then come first among the events drawn, shifting the
        // event's index.
        await Expect(page.Locator("output")).ToHaveTextAsync($"Opened {text}");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task OpenEventAsync_ShouldClickTheEvent_WhenItScrollsADrawnRowIntoViewAndTheEventIsCenteredAlready(
        string browser)
    {
        var page = await OpenAsync(browser, Fleet);
        // Over a slow link the rows the scroll brings into view are drawn well after it.
        await page.UseSlowLinkAsync(TimeSpan.FromMilliseconds(400));
        await page.ReloadAsync();
        await ReadyAsync(page);
        await ScrollToAsync(page, 20, 0);
        await Expect(Row(page, 20)).ToBeInViewportAsync();
        // The last row drawn is below the view; its second booking starts 36 hours after its number's hour.
        var window = (await page.Locator("[role=grid]").GetAttributeAsync("data-row-window"))!;
        var vehicle = int.Parse(window[(window.IndexOf(',') + 1)..], CultureInfo.InvariantCulture);
        var column = 36 + vehicle % 24;
        await page.Locator("[data-part=scroll]").EvaluateAsync("""
            (scroller, column) => {
                const grid = scroller.querySelector('[role=grid]');
                const slot = grid.querySelector('[data-slot-head]').getBoundingClientRect().width;
                const names = grid.querySelector('[role=row][aria-rowindex="2"] [role=columnheader]').offsetWidth;
                scroller.scrollLeft = (getComputedStyle(grid).direction === 'rtl' ? -1 : 1)
                    * (column * slot - (scroller.clientWidth - names - slot) / 2);
            }
            """, column);
        var text = $"Trip {vehicle}-1";
        await Expect(Row(page, vehicle).Locator($"[data-part=event][data-text='{text}']")).ToHaveCountAsync(1);
        await Expect(Row(page, vehicle)).Not.ToBeInViewportAsync();
        await page.Locator("[role=grid]").EvaluateAsync("""
            grid => {
                window.tbOrder = [];
                new MutationObserver(() => window.tbOrder.push('drawn'))
                    .observe(grid, { attributes: true, attributeFilter: ['data-row-window'] });
                grid.addEventListener('click', () => window.tbOrder.push('click'), true);
            }
            """);

        await page.Tb().Scheduler("Fleet bookings").OpenEventAsync(text);

        await Expect(page.Locator("output")).ToHaveTextAsync($"Opened {text}");
        // The click waits for the rows the scroll brought into view.
        Assert.Equal("drawn", (await page.EvaluateAsync<string[]>("() => window.tbOrder"))[0]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragAsync_ShouldScrollADrawnEventIntoViewAndDragIt_WhenItsRowIsBelowTheView(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        await ScrollToAsync(page, 20, 8);
        await Expect(Row(page, 20)).ToBeInViewportAsync();
        // The last row drawn is one of those drawn beyond the view; its first booking starts at its number's hour.
        var window = (await page.Locator("[role=grid]").GetAttributeAsync("data-row-window"))!;
        var vehicle = int.Parse(window[(window.IndexOf(',') + 1)..], CultureInfo.InvariantCulture);
        await Expect(Row(page, vehicle).Locator($"[data-part=event][data-text='Trip {vehicle}-0']")).ToHaveCountAsync(1);
        await Expect(Row(page, vehicle)).Not.ToBeInViewportAsync();
        var hour = vehicle % 24 + 1;

        await page.Tb().Scheduler("Fleet bookings").DragAsync($"Trip {vehicle}-0", new DateTime(2026, 7, 1, hour, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync(string.Create(CultureInfo.InvariantCulture,
            $"Moved Trip {vehicle}-0 to Vehicle {vehicle}, Jul 1 {hour:00}:00"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragAsync_ShouldScrollADrawnEventIntoViewAndDragIt_WhenItIsDrawnOutOfView(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        // The timeline opens at 08:00, so the booking from 03:00 to 08:00 is drawn behind the resources' names.
        var trip = (await Row(page, 3).Locator("[data-part=event][data-text='Trip 3-0']").BoundingBoxAsync())!;
        var names = (await Row(page, 3).Locator("[role=rowheader]").BoundingBoxAsync())!;
        Assert.True(trip.X + trip.Width <= names.X + names.Width + 1);

        await page.Tb().Scheduler("Fleet bookings").DragAsync("Trip 3-0", new DateTime(2026, 7, 1, 4, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Trip 3-0 to Vehicle 3, Jul 1 04:00");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ResizeAsync_ShouldScrollToAnEventNotYetDrawnAndMoveItsEnd_WhenInTheTimeline(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Fleet));
        var trip = await FarTripAsync(page);

        await page.Tb().Scheduler("Fleet bookings").ResizeAsync("Trip 2-10", new DateTime(2026, 7, 16, 8, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Trip 2-10 to Vehicle 2, Jul 16 02:00");
        await Expect(trip).ToHaveAttributeAsync("data-end-slot", "8");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ResizeAsync_ShouldMoveTheEndAlongTheRowWithShiftAndTheArrows_WhenInTheTimeline(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));

        await page.Tb().Scheduler("Park vehicle bookings").ResizeAsync("Trail crew",
            new DateTime(2026, 6, 15, 17, 0, 0));

        await Expect(page.Locator("[data-part=event][data-text='Trail crew']")).ToHaveAttributeAsync("data-end-slot",
            "17");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveAsync_ShouldMoveTheEventToTheDayInItsOwnResourcesColumn_WhenTheWeekHasResourceColumns(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Columns));
        var scheduler = page.Tb().Scheduler("Picnic shelter bookings");
        await scheduler.ShowViewAsync(SchedulerView.Week);

        await scheduler.MoveAsync("Scout troop", new DateOnly(2026, 6, 18));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Scout troop to Pines, 9:00 AM");
        await Expect(page.Locator("[role=gridcell][data-date='2026-06-18'][data-resource='2'] "
            + "[data-text='Scout troop']")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SelectAsync_ShouldSelectInTheNamedResourcesColumn_WhenResourceColumnsAreOn(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Columns));
        var scheduler = page.Tb().Scheduler("Picnic shelter bookings");

        await scheduler.SelectAsync(new DateTime(2026, 6, 20, 9, 0, 0), new DateTime(2026, 6, 20, 10, 0, 0), "Meadow");
        await Expect(page.Locator("output")).ToHaveTextAsync("Selected Meadow, 9:00 AM to 10:00 AM");
        await scheduler.ShowViewAsync(SchedulerView.Week);
        await scheduler.SelectAllDayAsync(new DateOnly(2026, 6, 19), "Pines");

        await Expect(page.Locator("output")).ToHaveTextAsync("Selected Pines, all day");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveToResourceAsync_ShouldMoveTheEventToAnotherRowWithTheKeys_WhenPickedUpAndDropped(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));

        await page.Tb().Scheduler("Park vehicle bookings").MoveToResourceAsync("Trail crew", "Truck 3");

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Trail crew to Truck 3, Mon 7:00 AM");
        await Expect(Row(page, 2).Locator("[data-part=event][data-text='Trail crew']")).ToHaveCountAsync(1);
        await FocusedAsync(page.Locator("[data-part=event][data-text='Trail crew']"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveAsync_ShouldMoveTheEventAlongItsRowWithTheKeys_WhenPickedUpAndDropped(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));

        await page.Tb().Scheduler("Park vehicle bookings").MoveAsync("Lake survey", new DateTime(2026, 6, 17, 9, 0, 0));

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Lake survey to Patrol boat, Wed 9:00 AM");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragToResourceAsync_ShouldMoveTheEventToTheRowItIsDroppedOn_WhenDragged(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));

        await page.Tb().Scheduler("Park vehicle bookings").DragToResourceAsync("Fence repair", "Van");

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Fence repair to Van, Mon 9:00 AM");
        await Expect(Row(page, 3).Locator("[data-part=event][data-text='Fence repair']")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragToResourceAsync_ShouldMoveTheEventToAnotherResourcesColumn_WhenResourceColumnsAreOn(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Columns));
        var scheduler = page.Tb().Scheduler("Picnic shelter bookings");

        await scheduler.DragToResourceAsync("Scout troop", "Lakeside");
        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Scout troop to Lakeside, 9:00 AM");
        await scheduler.MoveToResourceAsync("Birding club", "Pines");

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved Birding club to Pines, 8:00 AM");
        await Expect(page.Locator("[role=gridcell][data-resource='2'] [data-text='Birding club']")).ToHaveCountAsync(1);
    }
}
