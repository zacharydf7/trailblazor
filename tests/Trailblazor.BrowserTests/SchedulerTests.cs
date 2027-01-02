using System.Globalization;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The basic example shows the week of Sunday, June 14, 2026, in half-hour slots: slot 16 is 8:00, the working day's
// first, and slot 33 is 16:30, its last.
public class SchedulerTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Cell(IPage page, string date, int slot) =>
        page.Locator($"[role=gridcell][data-date='{date}'][data-slot='{slot}']");

    private async Task<IPage> OpenReadyAsync(string browser, string section = "basic")
    {
        var page = await OpenAsync(browser, $"/examples/scheduler/{section}");
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        return page;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldMoveBetweenSlotsDaysAndTheAllDayRow_WhenArrowsHomeAndEndArePressed(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.Locator("[role=gridcell][tabindex='0']").FocusAsync();
        await Expect(Cell(page, "2026-06-15", 16)).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Cell(page, "2026-06-15", 17)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Cell(page, "2026-06-16", 17)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Control+End");
        await Expect(Cell(page, "2026-06-16", 33)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("End");
        await Expect(Cell(page, "2026-06-16", 47)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Control+Home");
        await Expect(Cell(page, "2026-06-16", 16)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Home");
        await Expect(Cell(page, "2026-06-16", 0)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Cell(page, "2026-06-16", -1)).ToBeFocusedAsync();
        await Expect(page.Locator("[role=gridcell][tabindex='0']")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldKeepTheFocusedSlotClearOfTheDaysAndTimes_WhenTheyGoBackThroughAScrolledWeek(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.SetViewportSizeAsync(500, 800);
        // The script measures the headings a frame after it starts.
        await Expect(page.Locator("[data-part=scroll]")).Not.ToHaveCSSAsync("scroll-padding-top", "auto");
        await Cell(page, "2026-06-20", 40).FocusAsync();

        foreach (var key in Enumerable.Repeat("ArrowUp", 20).Concat(Enumerable.Repeat("ArrowLeft", 5)))
        {
            await page.Keyboard.PressAsync(key);
            var covered = await page.EvaluateAsync<double>("""
                () => {
                    const slot = document.activeElement.getBoundingClientRect();
                    const corner = document.querySelector('[data-part=zone]').getBoundingClientRect();
                    return Math.max(corner.bottom - slot.top, corner.right - slot.left);
                }
                """);
            // Browsers scroll by whole pixels, so a slot can start a pixel or two under the edge.
            Assert.InRange(covered, double.NegativeInfinity, 3);
        }

        await Expect(Cell(page, "2026-06-15", 20)).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldShowTheNextPeriodAndKeepFocusOnTheSlot_WhenTheyMovePastTheDaysShown(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var scheduler = page.Tb().Scheduler("Ranger station bookings");
        await Cell(page, "2026-06-20", 20).FocusAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Cell(page, "2026-06-21", 20)).ToBeFocusedAsync();
        Assert.Equal(new DateOnly(2026, 6, 21), (await scheduler.DaysAsync())[0]);

        await page.Keyboard.PressAsync("PageUp");
        await Expect(Cell(page, "2026-06-14", 20)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("PageDown");
        await Expect(Cell(page, "2026-06-21", 20)).ToBeFocusedAsync();
        await Expect(page.Locator("[role=gridcell][tabindex='0']")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldSelectTheSlotsShiftChoseAndClearThem_WhenSpaceThenEscapeArePressed(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await Cell(page, "2026-06-16", 18).FocusAsync();

        await page.Keyboard.PressAsync("Shift+ArrowDown");
        await page.Keyboard.PressAsync(" ");

        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Tue Jun 16, 9:00 AM to 10:00 AM");
        await Expect(page.Locator("[role=gridcell][aria-selected=true]")).ToHaveCountAsync(2);
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.Locator("[role=gridcell][aria-selected=true]")).ToHaveCountAsync(0);

        // Enter on a slot with no events selects it, as Space does.
        await Cell(page, "2026-06-18", 18).FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Thu Jun 18, 9:00 AM to 9:30 AM");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldOutlineTheSelectionInTheHighlightColor_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/scheduler/basic", new() { ForcedColors = ForcedColors.Active });
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        await Cell(page, "2026-06-18", 20).FocusAsync();
        // Focus moves on to the next slot, so the first one's outline is the selection's, not the focus ring.
        await page.Keyboard.PressAsync("Shift+ArrowDown");
        await page.Keyboard.PressAsync(" ");
        await Expect(Cell(page, "2026-06-18", 20)).ToHaveAttributeAsync("aria-selected", "true");

        var outline = await Cell(page, "2026-06-18", 20).EvaluateAsync<string[]>("""
            cell => {
                const probe = document.body.appendChild(document.createElement('span'));
                probe.style.color = 'Highlight';
                const highlight = getComputedStyle(probe).color;
                probe.remove();
                return [getComputedStyle(cell).outlineStyle, getComputedStyle(cell).outlineColor === highlight ? 'Highlight' : ''];
            }
            """);

        Assert.Equal(["solid", "Highlight"], outline);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldDashTheHourTheClocksSkip_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/scheduler/time-zones",
            new() { ForcedColors = ForcedColors.Active });
        await page.GetByRole(AriaRole.Radio, new() { Name = "March 8" }).ClickAsync();
        var skipped = page.Locator(".tb-scheduler__slot--skipped").First;
        await Expect(skipped).ToBeAttachedAsync();

        Assert.Equal("dashed", await skipped.EvaluateAsync<string>("slot => getComputedStyle(slot).outlineStyle"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Driver_ShouldSelectEachTimeAsked_WhenTimesAreSelectedOneAfterAnotherOnADay(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var bookings = page.Tb().Scheduler("Ranger station bookings");

        await bookings.SelectAsync(new DateTime(2026, 6, 16, 9, 0, 0), new DateTime(2026, 6, 16, 10, 0, 0));
        await bookings.SelectAsync(new DateTime(2026, 6, 16, 15, 0, 0), new DateTime(2026, 6, 16, 15, 30, 0));
        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Tue Jun 16, 3:00 PM to 3:30 PM");
        await bookings.SelectAsync(new DateTime(2026, 6, 16, 13, 0, 0), new DateTime(2026, 6, 16, 14, 0, 0));
        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Tue Jun 16, 1:00 PM to 2:00 PM");
        await bookings.SelectAsync(new DateTime(2026, 6, 16, 13, 30, 0), new DateTime(2026, 6, 16, 14, 30, 0));
        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Tue Jun 16, 1:30 PM to 2:30 PM");

        await bookings.SelectAllDayAsync(new DateOnly(2026, 6, 16));

        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Tue Jun 16, all day");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldReachOpenMoveBetweenAndLeaveEvents_WhenEnterArrowsAndEscapeArePressed(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var walk = page.GetByRole(AriaRole.Button, new() { Name = "School group: river walk", Exact = false });
        await Cell(page, "2026-06-16", 19).FocusAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(walk).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("output")).ToHaveTextAsync("Open: School group: river walk");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync(" ");
        await Expect(page.Locator("output")).ToHaveTextAsync("Open: Ranger meet-and-greet");
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(walk).ToBeFocusedAsync();

        // The first Escape only hides the event's tooltip where its text is cut off; on the slot it does nothing.
        await page.Keyboard.PressAsync("Escape");
        await page.Keyboard.PressAsync("Escape");
        await Expect(Cell(page, "2026-06-16", 19)).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldSwapLeftAndRight_WhenTheTextRunsRightToLeft(string browser)
    {
        var page = await OpenReadyAsync(browser);
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");
        await Cell(page, "2026-06-16", 20).FocusAsync();

        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Cell(page, "2026-06-17", 20)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Cell(page, "2026-06-16", 20)).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Tap_ShouldSelectASlotAndOpenAnEvent_WhenTapped(string browser)
    {
        var page = await OpenAsync(browser, "/examples/scheduler/basic", new() { HasTouch = true });
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);

        await Cell(page, "2026-06-18", 20).TapAsync();
        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Thu Jun 18, 10:00 AM to 10:30 AM");
        await page.GetByRole(AriaRole.Button, new() { Name = "Bridge inspection", Exact = false }).TapAsync();
        await Expect(page.Locator("output")).ToHaveTextAsync("Open: Bridge inspection");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Grid_ShouldOpenScrolledToTheWorkingDaysFirstHourInFullUnderTheDayHeaders_WhenShown(string browser)
    {
        var page = await OpenReadyAsync(browser);

        // How far below the day headers the 8:00 label's top and the 8:00 line sit.
        var gaps = await page.Locator("[data-part=scroll]").EvaluateAsync<double[]>("""
            scroll => {
                const head = scroll.querySelector('[role=columnheader]').getBoundingClientRect().bottom;
                const slot = scroll.querySelector('[data-slot="16"]');
                const label = slot.closest('[role=row]').querySelector('[role=rowheader]');
                return [label.getBoundingClientRect().top - head, slot.getBoundingClientRect().top - head];
            }
            """);

        Assert.InRange(gaps[0], -1, 1);
        Assert.InRange(gaps[1], 4, 20);
    }

    // The month example shows June 2026, from Sunday, May 31, to Saturday, July 4.
    private static ILocator Day(IPage page, string date) => page.Locator($"[data-part=day][data-date='{date}']");

    // The month as the scheduler names it in the host's culture, which on CI is the invariant culture.
    private static string Month(int year, int month) => new DateOnly(year, month, 1)
        .ToString(CultureInfo.CurrentCulture.DateTimeFormat.YearMonthPattern, CultureInfo.CurrentCulture);

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MonthKeys_ShouldMoveByDayWeekAndMonth_WhenArrowsHomeEndAndPageKeysArePressed(string browser)
    {
        var page = await OpenReadyAsync(browser, "month");
        var grid = page.Locator("[role=grid]");
        await page.Locator("[role=gridcell][tabindex='0']").FocusAsync();
        await Expect(Day(page, "2026-06-15")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Day(page, "2026-06-16")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Day(page, "2026-06-23")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Home");
        await Expect(Day(page, "2026-06-21")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("End");
        await Expect(Day(page, "2026-06-27")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await Expect(Day(page, "2026-06-20")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("PageDown");
        await Expect(grid).ToHaveAttributeAsync("aria-label", Month(2026, 7));
        await Expect(Day(page, "2026-07-20")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+PageUp");
        await Expect(grid).ToHaveAttributeAsync("aria-label", Month(2025, 7));
        await Expect(Day(page, "2025-07-20")).ToBeFocusedAsync();
        // July 2 already shows in June's last week, and Page Down still shows July.
        await page.Keyboard.PressAsync("Shift+PageDown");
        await Expect(grid).ToHaveAttributeAsync("aria-label", Month(2026, 7));
        await page.Keyboard.PressAsync("PageUp");
        await Expect(grid).ToHaveAttributeAsync("aria-label", Month(2026, 6));
        await Day(page, "2026-06-02").FocusAsync();
        await page.Keyboard.PressAsync("PageDown");
        await Expect(grid).ToHaveAttributeAsync("aria-label", Month(2026, 7));
        await Expect(Day(page, "2026-07-02")).ToBeFocusedAsync();
        await Expect(page.Locator("[role=gridcell][tabindex='0']")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MonthKeys_ShouldSelectADayAndClearIt_WhenSpaceEnterAndEscapeArePressed(string browser)
    {
        var page = await OpenReadyAsync(browser, "month");
        await Day(page, "2026-06-25").FocusAsync();

        await page.Keyboard.PressAsync(" ");
        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Thu Jun 25, all day");
        await Expect(Day(page, "2026-06-25")).ToHaveAttributeAsync("aria-selected", "true");
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.Locator("[role=gridcell][aria-selected]")).ToHaveCountAsync(0);

        // Enter on a day with no events selects it, as Space does.
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Fri Jun 26, all day");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MonthKeys_ShouldReachEveryEventOfADay_WhenEnterOpensItsPlusNMoreList(string browser)
    {
        var page = await OpenReadyAsync(browser, "month");
        var more = Day(page, "2026-06-16").Locator("[data-part=more]");
        var panel = Day(page, "2026-06-16").Locator("[data-part=panel]");
        await Day(page, "2026-06-16").FocusAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Ranger training, all day" })).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(more).ToBeFocusedAsync();
        await Expect(more).ToHaveTextAsync("+3 more");

        await page.Keyboard.PressAsync("Enter");
        await Expect(panel).ToBeVisibleAsync();
        await Expect(panel.Locator("[data-part=event]").First).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(panel.Locator("[data-text='Volunteer orientation']")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("output")).ToHaveTextAsync("Open: Volunteer orientation");
        await Expect(panel).ToBeHiddenAsync();

        await more.FocusAsync();
        await page.Keyboard.PressAsync(" ");
        await Expect(panel).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(panel).ToBeHiddenAsync();
        await Expect(more).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Expect(Day(page, "2026-06-16")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MonthClick_ShouldSelectTheDayOrOpenTheEvent_WhenADayOrAnEventIsClicked(string browser)
    {
        var page = await OpenReadyAsync(browser, "month");
        var events = page.Tb().Scheduler("Park events");

        await Day(page, "2026-06-25").ClickAsync();
        await Expect(page.Locator("output")).ToHaveTextAsync("Selected: Thu Jun 25, all day");
        await Expect(Day(page, "2026-06-25")).ToHaveAttributeAsync("aria-selected", "true");
        await page.GetByRole(AriaRole.Button, new() { Name = "Bridge inspection", Exact = false }).ClickAsync();
        await Expect(page.Locator("output")).ToHaveTextAsync("Open: Bridge inspection");
        await events.OpenEventAsync("Night sky talk");
        await Expect(page.Locator("output")).ToHaveTextAsync("Open: Night sky talk");

        Assert.Equal(12, (await events.EventsAsync()).Count);
        Assert.Equal(SchedulerView.Month, await events.ViewAsync());
        // Trail crew week lies across Monday to Friday.
        var bar = await page.GetByRole(AriaRole.Button, new() { Name = "Trail crew week, all day" }).BoundingBoxAsync();
        var day = await Day(page, "2026-06-08").BoundingBoxAsync();
        Assert.InRange(bar!.Width, 5 * day!.Width - 12, 5 * day.Width);
    }

    // The agenda example lists the seven days from Monday, June 15, 2026; June 17 has no events.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Agenda_ShouldListTheWeekByDayAndOpenAnEvent_WhenTabbedThroughAndClicked(string browser)
    {
        var page = await OpenAsync(browser, "/examples/scheduler/agenda");
        await Expect(page.Locator("[data-part=grid][data-ready]")).ToHaveCountAsync(1);
        var errors = new List<string>();
        page.PageError += (_, error) => errors.Add(error);

        var headings = page.GetByRole(AriaRole.Heading, new() { Level = 4 });
        await Expect(headings).ToHaveCountAsync(6);
        Assert.Equal(["2026-06-15", "2026-06-16", "2026-06-18", "2026-06-19", "2026-06-20", "2026-06-21"],
            await headings.EvaluateAllAsync<string[]>("headings => headings.map(heading => heading.dataset.date)"));
        await page.Locator("[data-part=event][data-text='Wildflower festival']").FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.Locator("[data-part=event][data-text='School group: river walk']")).ToBeFocusedAsync();
        // The agenda's events keep the browser's keys; the grid's arrows and Escape do nothing to them.
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Escape");
        await Expect(page.Locator("[data-part=event][data-text='School group: river walk']")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.Locator("output")).ToHaveTextAsync("Open: School group: river walk");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync(" ");
        await Expect(page.Locator("output")).ToHaveTextAsync("Open: Ranger meet-and-greet");

        await page.Tb().Scheduler("Park events").OpenEventAsync("Bridge inspection");

        await Expect(page.Locator("output")).ToHaveTextAsync("Open: Bridge inspection");
        Assert.Empty(errors);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Narrow_ShouldOfferTheAgendaAndMoveFocusIntoIt_WhenAViewIsTooNarrowForItsDays(string browser)
    {
        var page = await OpenReadyAsync(browser);
        var scheduler = page.Locator(".tb-scheduler");
        var offer = page.Locator("[data-part=show-agenda]");
        await Expect(offer).ToBeHiddenAsync();

        // 40rem fits five days of 6rem and a month's seven of 5rem beside the times, but not a week's seven.
        await scheduler.EvaluateAsync("scheduler => scheduler.parentElement.style.inlineSize = '40rem'");
        await Expect(offer).ToBeVisibleAsync();
        await page.Locator("[data-part=views] [data-view=work-week]").ClickAsync();
        await Expect(offer).ToBeHiddenAsync();
        await page.Locator("[data-part=views] [data-view=month]").ClickAsync();
        await Expect(offer).ToBeHiddenAsync();

        await page.SetViewportSizeAsync(320, 800);
        await scheduler.EvaluateAsync("scheduler => scheduler.parentElement.style.inlineSize = ''");
        await Expect(offer).ToBeVisibleAsync();
        await offer.FocusAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(scheduler).ToHaveAttributeAsync("data-view", "agenda");
        await Expect(page.Locator("[data-part=agenda]")).ToBeFocusedAsync();
    }

    // The basic example's Night sky talk runs from 20:00 to 21:30, slots 40 to 42, past the working day.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Print_ShouldDropTheScrollAndButtonsAndKeepTheWorkingDay_WhenPrinted(string browser)
    {
        var page = await OpenReadyAsync(browser);

        await page.EmulateMediaAsync(new() { Media = Media.Print });

        await Expect(page.Locator("[data-part=today]")).ToBeHiddenAsync();
        await Expect(page.Locator("[data-part=views]")).ToBeHiddenAsync();
        await Expect(page.Locator("[data-part=title]")).ToBeVisibleAsync();
        Assert.Equal(["visible", "none"], await page.Locator("[data-part=scroll]").EvaluateAsync<string[]>(
            "scroll => [getComputedStyle(scroll).overflowY, getComputedStyle(scroll).maxBlockSize]"));
        await Expect(Cell(page, "2026-06-16", 15)).ToBeHiddenAsync();
        await Expect(Cell(page, "2026-06-16", 16)).ToBeVisibleAsync();
        await Expect(Cell(page, "2026-06-16", 42)).ToBeVisibleAsync();
        await Expect(Cell(page, "2026-06-16", 43)).ToBeHiddenAsync();
        await Expect(page.Locator("[data-part=event][data-text='Night sky talk']")).ToBeVisibleAsync();
    }
}
