using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class CalendarTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Calendar(IPage page, string label = "Hike date") =>
        page.GetByRole(AriaRole.Group, new() { Name = label, Exact = true });

    private static ILocator Grid(IPage page, string label = "Hike date") => Calendar(page, label).GetByRole(AriaRole.Grid);

    private static ILocator Cell(IPage page, string name, string label = "Hike date") =>
        Grid(page, label).GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private static ILocator Title(IPage page) => Calendar(page).Locator("[data-part=title]");

    private async Task<IPage> OpenOnTheValueAsync(string browser, string label = "Hike date")
    {
        var page = await OpenAsync(browser, "/calendar");
        await Expect(Grid(page, label)).ToHaveAttributeAsync("data-ready", "");
        await Grid(page, label).Locator("[tabindex='0']").FocusAsync();
        return page;
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldMoveByDayWeekAndMonth_WhenTheArrowAndPageKeysArePressed(string browser)
    {
        var page = await OpenOnTheValueAsync(browser);

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Cell(page, "Thursday, June 4, 2026")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Cell(page, "Thursday, June 11, 2026")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("End");
        await Expect(Cell(page, "Saturday, June 13, 2026")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("PageDown");
        await Expect(Cell(page, "Monday, July 13, 2026")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+PageUp");

        await Expect(Cell(page, "Sunday, July 13, 2025")).ToBeFocusedAsync();
        await Expect(Title(page)).ToHaveTextAsync("July 2025");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldChooseTheDayTheKeysMovedTo_WhenEnterFollowsKeysThatRanAheadOfTheServer(
        string browser)
    {
        var page = await OpenOnTheValueAsync(browser);

        foreach (var key in new[] { "PageDown", "PageDown", "PageDown", "ArrowRight", "Enter" })
        {
            await page.Keyboard.PressAsync(key);
        }

        await Expect(page.GetByTestId("hike")).ToHaveTextAsync("2026-09-04");
        await Expect(Cell(page, "Friday, September 4, 2026, selected")).ToBeFocusedAsync();
        await Expect(page.GetByTestId("changes")).ToHaveTextAsync("1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldReachADayThroughTheYearsAndMonths_WhenOnlyTheKeyboardIsUsed(string browser)
    {
        var page = await OpenOnTheValueAsync(browser);
        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(Title(page)).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Enter");
        await Expect(Title(page)).ToHaveAttributeAsync("aria-label", "2026, choose a year");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Title(page)).ToHaveTextAsync("2020–2029");
        await Expect(Title(page)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Tab");
        await Expect(Cell(page, "2026, selected")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Cell(page, "2031")).ToBeFocusedAsync();
        await Expect(Title(page)).ToHaveTextAsync("2030–2039");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Cell(page, "June 2031")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.PressAsync("Enter");

        await Expect(Cell(page, "Monday, February 3, 2031")).ToBeFocusedAsync();
        await Expect(page.GetByTestId("hike")).ToHaveTextAsync("2026-06-03");
        await page.Keyboard.PressAsync("Space");
        await Expect(page.GetByTestId("hike")).ToHaveTextAsync("2031-02-03");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldFocusTheSameDayOfThePickedMonth_WhenTheTitleThenAMonthAreClicked(string browser)
    {
        var page = await OpenOnTheValueAsync(browser);

        await Title(page).ClickAsync();

        await Expect(Grid(page)).ToHaveAttributeAsync("data-view", "months");
        await Cell(page, "September 2026").ClickAsync();
        await Expect(Cell(page, "Thursday, September 3, 2026")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldOpenOneViewForEachPress_WhenEnterIsHeldOnAYearAndAMonth(string browser)
    {
        var page = await OpenOnTheValueAsync(browser);
        await Title(page).ClickAsync();
        await Title(page).ClickAsync();
        await Expect(Grid(page)).ToHaveAttributeAsync("data-view", "years");
        await Cell(page, "2027").FocusAsync();

        await HoldEnterAsync(page);
        await Expect(Cell(page, "June 2027")).ToBeFocusedAsync();
        await Expect(Grid(page)).ToHaveAttributeAsync("data-view", "months");
        await HoldEnterAsync(page);

        await Expect(Cell(page, "Thursday, June 3, 2027")).ToBeFocusedAsync();
        await Expect(page.GetByTestId("hike")).ToHaveTextAsync("2026-06-03");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldMoveAlongRowsAndPages_WhenKeysArePressedAmongTheMonthsAndYears(string browser)
    {
        var page = await OpenOnTheValueAsync(browser);
        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Grid(page)).ToHaveAttributeAsync("data-view", "months");
        await Grid(page).Locator("[tabindex='0']").FocusAsync();

        await page.Keyboard.PressAsync("End");
        await Expect(Cell(page, "August 2026")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Home");
        await Expect(Cell(page, "May 2026")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("PageDown");
        await Expect(Cell(page, "May 2027")).ToBeFocusedAsync();
        await Title(page).ClickAsync();
        await Expect(Grid(page)).ToHaveAttributeAsync("data-view", "years");
        await Grid(page).Locator("[tabindex='0']").FocusAsync();
        await Expect(Cell(page, "2027")).ToBeFocusedAsync();
        // The decade's last row holds only 2028 and 2029, so End stops at 2029.
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("End");
        await Expect(Cell(page, "2029")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("PageUp");

        await Expect(Cell(page, "2019")).ToBeFocusedAsync();
        await Expect(Title(page)).ToHaveTextAsync("2010–2019");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldStayWithinTheYears1To9999_WhenKeysMoveNearEitherEnd(string browser)
    {
        var page = await OpenOnTheValueAsync(browser, "Last year");
        await page.Keyboard.PressAsync("PageDown");
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Grid(page, "Last year").Locator("[data-date='9999-12-19']")).ToBeFocusedAsync();

        await Grid(page, "First years").Locator("[tabindex='0']").FocusAsync();
        var title = Calendar(page, "First years").Locator("[data-part=title]");
        await title.ClickAsync();
        await title.ClickAsync();
        await Expect(Grid(page, "First years")).ToHaveAttributeAsync("data-view", "years");
        await Grid(page, "First years").Locator("[tabindex='0']").FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(Grid(page, "First years").Locator("[data-date='0006-01-01']")).ToBeFocusedAsync();
        await Expect(title).ToHaveTextAsync("0–9");
        await page.Keyboard.PressAsync("PageUp");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Grid(page, "First years").Locator("[data-date='0007-01-01']")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldLeaveTheDateAlone_WhenAClosedDayIsPicked(string browser)
    {
        var page = await OpenOnTheValueAsync(browser);

        foreach (var key in new[] { "ArrowDown", "ArrowDown", "ArrowDown", "ArrowRight" })
        {
            await page.Keyboard.PressAsync(key);
        }

        await Expect(Cell(page, "Thursday, June 25, 2026")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(Cell(page, "Thursday, June 25, 2026")).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(page.GetByTestId("hike")).ToHaveTextAsync("2026-06-03");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldMoveToTheNextDayWithTheLeftArrow_WhenThePageIsRightToLeft(string browser)
    {
        var page = await OpenOnTheValueAsync(browser, "Right to left");

        await page.Keyboard.PressAsync("ArrowLeft");

        await Expect(Cell(page, "Thursday, June 4, 2026", "Right to left")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldDrawTheChosenDayInTheSystemHighlight_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/calendar", new() { ForcedColors = ForcedColors.Active });

        var colors = await Grid(page).EvaluateAsync<string[]>("grid => ['2026-06-03', '2026-06-04'].map(date => "
            + "getComputedStyle(grid.querySelector(`[data-date='${date}']`)).backgroundColor)");

        Assert.Equal(await SystemColorAsync(page, "Highlight"), colors[0]);
        Assert.NotEqual(colors[0], colors[1]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Today_ShouldBeUnderlined_WhenColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/examples/calendar", new() { ForcedColors = ForcedColors.Active });

        var lines = await page.EvaluateAsync<string[]>("""
            () => {
                const days = [...document.querySelectorAll('main .tb-calendar__cell[data-part=day]')]
                    .filter(day => !day.matches('.tb-calendar__cell--selected'));
                const today = days.find(day => day.matches('.tb-calendar__cell--today'));
                const other = days.find(day => !day.matches('.tb-calendar__cell--today'));
                return [getComputedStyle(today).textDecorationLine, getComputedStyle(other).textDecorationLine];
            }
            """);

        Assert.Equal(["underline", "none"], lines);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldStopAtTheMonth_WhenTheCalendarPicksMonths(string browser)
    {
        var page = await OpenAsync(browser, "/calendar");

        await page.Tb().Calendar("Report month").ChooseAsync(new DateOnly(2031, 3, 15));

        await Expect(page.GetByTestId("report")).ToHaveTextAsync("2031-03-01");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldPickADateInAnotherDecade_WhenUsedFromTheTestingHelpers(string browser)
    {
        var page = await OpenAsync(browser, "/calendar");

        await page.Tb().Calendar("Hike date").ChooseAsync(new DateOnly(2041, 3, 9));

        await Expect(page.GetByTestId("hike")).ToHaveTextAsync("2041-03-09");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldRefuse_WhenTheCalendarIsReadOnlyOrTheDayCantBeChosen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/calendar");
        var today = DateOnly.FromDateTime(DateTime.Today);
        var saturday = today.AddDays(((int)DayOfWeek.Saturday - (int)today.DayOfWeek + 7) % 7);

        var readOnly = await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Calendar("Season opens").ChooseAsync(new DateOnly(2026, 5, 1)));
        var disabled = await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Calendar("Last season opened").ChooseAsync(new DateOnly(2025, 5, 1)));
        // The guided walks run on weekdays in the next two months.
        var weekend = await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Calendar("Guided walk").ChooseAsync(saturday));
        var later = await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Calendar("Guided walk").ChooseAsync(today.AddMonths(4)));

        Assert.All([readOnly, disabled], refused => Assert.Contains("read-only or disabled", refused.Message));
        Assert.All([weekend, later], refused => Assert.Contains("doesn't let", refused.Message));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldKeepItsDaysUnderTheirWeekdaysAndARangeInOneBand_WhenItIsStretched(string browser)
    {
        var page = await OpenAsync(browser, "/calendar-width");
        await page.Tb().InteractiveAsync();

        var calendars = await page.GetByRole(AriaRole.Grid).EvaluateAllAsync<double[][]>("""
            grids => grids.map(grid => {
                const center = element => {
                    const box = element.getBoundingClientRect();
                    return box.left + box.width / 2;
                };
                const heads = [...grid.tHead.rows[0].cells];
                const off = [...grid.querySelectorAll('[data-part=day]')].map(day =>
                    Math.abs(center(day) - center(heads[day.closest('td').cellIndex])));
                const days = ['2027-06-08', '2027-06-09', '2027-06-10'].map(date =>
                    grid.querySelector(`[data-date='${date}']`).getBoundingClientRect());
                const [own, all] = [grid, grid.closest('.tb-calendar')].map(part => part.getBoundingClientRect().width);
                return [Math.max(...off), days[1].left - days[0].right, days[2].left - days[1].right, all, own];
            })
            """);

        Assert.All(calendars, calendar => Assert.InRange(calendar[0], 0, 0.5));
        // The days of a range touch, but for a table cell's own rounding.
        Assert.All(calendars, calendar => Assert.All(calendar[1..3], gap => Assert.InRange(gap, -1, 1)));
        // Each is as wide as its days, and only the one given a width is wider than its days need.
        Assert.All(calendars, calendar => Assert.Equal(calendar[4], calendar[3], 1d));
        Assert.InRange(calendars[0][3], 250, 256);
        Assert.InRange(calendars[1][3], 270, 276);
        Assert.Equal(600, calendars[2][3], 1d);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldPostTheDate_WhenTheCalendarIsStatic(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-calendar");

        await page.Tb().Calendar("Hike date").ChooseAsync(new DateOnly(2026, 9, 14));
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted"))
            .ToHaveTextAsync("2026-09-14 2026-06-03/2026-06-05 2026-06-03,2026-06-10");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Post_ShouldBeRefusedWithAMessage_WhenAStaticFormPostsADateThatCantBeChosen(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-calendar");

        await page.Tb().Calendar("Hike date").ChooseAsync(new DateOnly(2026, 9, 12));
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.Locator("[data-part=error]")).ToHaveTextAsync("9/12/2026 can't be chosen.");
        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldThrowRatherThanWait_WhenAStaticCalendarIsGivenTheWrongNumberOfDates(
        string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-calendar");

        var oneDate = await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Calendar("Stay").ChooseAsync(new DateOnly(2026, 9, 14)));
        var twoDates = await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Calendar("Hike date").ChooseAsync(new DateOnly(2026, 9, 14), new DateOnly(2026, 9, 18)));

        var staticDates = await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Calendar("Volunteer days").UnchooseAsync(new DateOnly(2026, 6, 3)));
        var notMultiple = await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Calendar("Hike date").UnchooseAsync(new DateOnly(2026, 6, 3)));

        Assert.StartsWith("This calendar chooses a range", oneDate.Message);
        Assert.StartsWith("This calendar doesn't choose a range", twoDates.Message);
        Assert.StartsWith("This multiple calendar is static", staticDates.Message);
        Assert.Equal("Only a multiple calendar can take a date out.", notMultiple.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldThrowRatherThanWait_WhenMinDaysRulesOutAOneDayRange(string browser)
    {
        var page = await OpenAsync(browser, "/calendar");

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.Tb().Calendar("Stay").ChooseAsync(new DateOnly(2026, 6, 8), new DateOnly(2026, 6, 8)));

        Assert.Equal("The calendar can't choose 2026-06-08.", thrown.Message);
        await Expect(Grid(page, "Stay")).ToHaveAttributeAsync("data-min-days", "2");
        await Expect(page.GetByTestId("stay")).ToHaveTextAsync("2026-06-03/2026-06-05");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldPostTheRangeAndKeepTheDates_WhenTheRangeAndMultipleCalendarsAreStatic(
        string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-calendar");

        await page.Tb().Calendar("Stay").ChooseAsync(new DateOnly(2026, 9, 14), new DateOnly(2026, 9, 18));
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted"))
            .ToHaveTextAsync("2026-06-03 2026-09-14/2026-09-18 2026-06-03,2026-06-10");
        await Expect(Calendar(page, "Volunteer days").GetByRole(AriaRole.Textbox))
            .ToHaveValueAsync("6/3/2026, 6/10/2026");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeCalendar_ShouldPreviewAndThenPickTheRange_WhenEnterIsPressedOnTheStartAndTheEnd(
        string browser)
    {
        var page = await OpenOnTheValueAsync(browser, "Stay");
        await Expect(Cell(page, "Wednesday, June 3, 2026, Start date", "Stay")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Grid(page, "Stay")).ToHaveAttributeAsync("data-anchor", "2026-06-10");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Grid(page, "Stay").Locator("[data-preview]")).ToHaveCountAsync(2);
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByTestId("stay")).ToHaveTextAsync("2026-06-10/2026-06-12");
        await Expect(Cell(page, "Friday, June 12, 2026, End date", "Stay")).ToBeFocusedAsync();
        await Expect(Cell(page, "Thursday, June 11, 2026, in range", "Stay")).ToBeVisibleAsync();
        await Expect(Grid(page, "Stay").Locator("[data-preview]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldPickADayOnce_WhenEnterIsHeldOnItInARangeOrMultipleCalendar(string browser)
    {
        // This range has no least number of days, so its start could be picked as its end too.
        const string range = "Right to left stay";
        var page = await OpenOnTheValueAsync(browser, range);

        await HoldEnterAsync(page);

        await Expect(Grid(page, range)).ToHaveAttributeAsync("data-anchor", "2026-06-03");
        await Expect(page.GetByTestId("right-to-left-stay")).ToHaveTextAsync("2026-06-03/2026-06-04");
        // The key goes down an even number of times, which would add the day and take it out again.
        await Grid(page, "Volunteer days").Locator("[tabindex='0']").FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await HoldEnterAsync(page);
        await Expect(page.GetByTestId("days")).ToHaveTextAsync("2026-06-03,2026-06-04");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeCalendar_ShouldPreviewUnderThePointerAndRefuseAnEndPastMaxDays_WhenDaysAreClicked(
        string browser)
    {
        var page = await OpenAsync(browser, "/calendar");
        await Expect(Grid(page, "Stay")).ToHaveAttributeAsync("data-ready", "");

        await Cell(page, "Monday, June 8, 2026", "Stay").ClickAsync();
        await Expect(Grid(page, "Stay")).ToHaveAttributeAsync("data-anchor", "2026-06-08");
        await Cell(page, "Thursday, June 11, 2026", "Stay").HoverAsync();
        await Expect(Grid(page, "Stay").Locator("[data-preview]")).ToHaveCountAsync(3);
        // An end past MaxDays is aria-disabled, which Playwright otherwise waits on.
        await Cell(page, "Thursday, June 18, 2026", "Stay").ClickAsync(new() { Force = true });
        await Expect(Grid(page, "Stay")).ToHaveAttributeAsync("data-anchor", "2026-06-08");
        await Cell(page, "Thursday, June 11, 2026", "Stay").ClickAsync();

        await Expect(page.GetByTestId("stay")).ToHaveTextAsync("2026-06-08/2026-06-11");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeCalendar_ShouldDropTheStartAndKeepEscapeFromThePage_WhenEscapeIsPressedBeforeTheEnd(
        string browser)
    {
        var page = await OpenOnTheValueAsync(browser, "Stay");
        await page.EvaluateAsync("""
            () => {
                window.escapes = 0;
                document.addEventListener('keydown', event => window.escapes += event.key === 'Escape' ? 1 : 0);
            }
            """);

        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Grid(page, "Stay")).ToHaveAttributeAsync("data-anchor", "2026-06-10");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Grid(page, "Stay").Locator("[data-preview]")).ToHaveCountAsync(1);
        await page.Keyboard.PressAsync("Escape");

        // The range from before is marked again once the start is dropped.
        await Expect(Cell(page, "Wednesday, June 3, 2026, Start date", "Stay")).ToBeVisibleAsync();
        await Expect(Grid(page, "Stay").Locator("[data-preview]")).ToHaveCountAsync(0);
        await Expect(Cell(page, "Thursday, June 11, 2026", "Stay")).ToBeFocusedAsync();
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.escapes"));
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.escapes"));
        await Expect(page.GetByTestId("stay")).ToHaveTextAsync("2026-06-03/2026-06-05");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeCalendar_ShouldPreviewAndPickTowardTheLeft_WhenThePageIsRightToLeft(string browser)
    {
        var page = await OpenOnTheValueAsync(browser, "Right to left stay");
        var grid = Grid(page, "Right to left stay");

        await page.Keyboard.PressAsync("Enter");
        await Expect(grid).ToHaveAttributeAsync("data-anchor", "2026-06-03");
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(grid.Locator("[data-preview]")).ToHaveCountAsync(2);
        var start = await grid.Locator("[data-date='2026-06-03']").BoundingBoxAsync();
        var end = await grid.Locator("[data-date='2026-06-05']").BoundingBoxAsync();
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.GetByTestId("right-to-left-stay")).ToHaveTextAsync("2026-06-03/2026-06-05");
        Assert.True(end!.X < start!.X, $"June 5 is at {end.X}, not left of June 3 at {start.X}.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MultiCalendar_ShouldAddAndTakeOutDays_WhenPickedWithTheKeysAndThePointer(string browser)
    {
        var page = await OpenOnTheValueAsync(browser, "Volunteer days");

        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync(" ");
        await Expect(page.GetByTestId("days")).ToHaveTextAsync("2026-06-03,2026-06-04");
        await Expect(Cell(page, "Thursday, June 4, 2026, selected", "Volunteer days")).ToBeFocusedAsync();
        await Cell(page, "Wednesday, June 3, 2026, selected", "Volunteer days").ClickAsync();

        await Expect(page.GetByTestId("days")).ToHaveTextAsync("2026-06-04");
        await Expect(Grid(page, "Volunteer days").Locator("td[aria-selected=true]")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task RangeCalendar_ShouldDrawTheBandInTheSystemHighlightAndOutlineTheEnds_WhenColorsAreForced(
        string browser)
    {
        var page = await OpenAsync(browser, "/calendar", new() { ForcedColors = ForcedColors.Active });

        var styles = await Grid(page, "Stay").EvaluateAsync<string[]>("""
            grid => ['2026-06-04', '2026-06-05', '2026-06-06'].flatMap(date => {
                const day = getComputedStyle(grid.querySelector(`[data-date='${date}']`));
                return [day.backgroundColor, day.outlineStyle];
            })
            """);

        var highlight = await SystemColorAsync(page, "Highlight");
        Assert.Equal([highlight, "none", highlight, "solid"], styles[..4]);
        Assert.NotEqual(highlight, styles[4]);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task ChooseAsync_ShouldPickARangeAndUnchooseADay_WhenUsedFromTheTestingHelpers(string browser)
    {
        var page = await OpenAsync(browser, "/calendar");

        await page.Tb().Calendar("Stay").ChooseAsync(new DateOnly(2027, 12, 30), new DateOnly(2028, 1, 2));
        await page.Tb().Calendar("Volunteer days").ChooseAsync(new DateOnly(2026, 9, 1));
        await page.Tb().Calendar("Volunteer days").UnchooseAsync(new DateOnly(2026, 6, 3));

        await Expect(page.GetByTestId("stay")).ToHaveTextAsync("2027-12-30/2028-01-02");
        await Expect(page.GetByTestId("days")).ToHaveTextAsync("2026-09-01");
    }
}
