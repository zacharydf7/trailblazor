using System.Text.RegularExpressions;
using Deque.AxeCore.Playwright;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

public class DateRangePickerTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private static ILocator Picker(IPage page, string label = "Trip dates") =>
        page.GetByRole(AriaRole.Group, new() { Name = label });

    private static ILocator Box(IPage page, string box, string label = "Trip dates") =>
        Picker(page, label).GetByRole(AriaRole.Textbox, new() { Name = $"{label} {box}" });

    private static ILocator Calendar(IPage page) => page.GetByRole(AriaRole.Dialog, new() { Name = "Choose dates" });

    private static ILocator Day(IPage page, string name) =>
        Calendar(page).GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Picker_ShouldShowBothWholeDates_WhenItsFieldIsCentered(string browser)
    {
        var page = await OpenAsync(browser, "/examples/date-range-picker");
        await CenterFieldAsync(Box(page, "start"));
        // Without its helper text, nothing but the boxes gives the field a width.
        await Box(page, "start").EvaluateAsync(
            "box => box.closest('.tb-field').querySelector('[data-part=helper]').style.display = 'none'");

        Assert.True(await ShowsWholeValueAsync(Box(page, "start")));
        Assert.True(await ShowsWholeValueAsync(Box(page, "end")));
    }

    private async Task<IPage> OpenWithCalendarAsync(string browser, string label = "Trip dates",
        BrowserNewContextOptions? options = null, string query = "", string? style = null)
    {
        var page = await OpenAsync(browser, "/date-range" + query, options);
        if (style is not null)
        {
            await page.AddStyleTagAsync(new() { Content = style });
        }

        var trigger = Picker(page, label).GetByRole(AriaRole.Button, new() { Name = "Choose dates" });
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        await trigger.ClickAsync();
        await Expect(Calendar(page).Locator("[data-part=day][tabindex='0']")).ToBeFocusedAsync();
        return page;
    }

    // Week numbers make a month wider, and a compact density or a box-sizing reset can make it narrower. A larger root
    // font gives fractional columns, and 200% text the most room two months can take up.
    private static readonly (int Width, string Query, string? Style, int Across)[] Layouts =
    [
        (390, "", null, 1), (590, "", null, 1), (606, "", null, 2), (606, "", "* { box-sizing: border-box; }", 2),
        (660, "?weeks=true", null, 1), (684, "?weeks=true", null, 2), (500, "", ":root { --tb-control-height: 2rem; }", 2),
        (669, "", ":root { font-size: 18px; }", 2), (1184, "", ":root { font-size: 32px; }", 2),
    ];

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldCenterItsMonthsBetweenTheirButtons_WhenOneOrTwoFitAcross(string browser)
    {
        foreach (var layout in Layouts)
        {
            var page = await OpenWithCalendarAsync(browser, "Next trip",
                new() { ViewportSize = new() { Width = layout.Width, Height = 844 } }, layout.Query, layout.Style);

            // How many months are in the first row, then how far the row is off center, and each button off its end.
            var places = await Calendar(page).EvaluateAsync<double[]>("""
                panel => {
                    const box = part => panel.querySelector(part).getBoundingClientRect();
                    const [whole, first, last, previous, next] = [panel.getBoundingClientRect(), box('[data-part=month]'),
                        box('[data-part=month]:last-child'), box('[data-part=previous-month]'), box('[data-part=next-month]')];
                    const across = first.top === last.top ? 2 : 1;
                    const right = across === 2 ? last.right : first.right;
                    return [across, first.left - whole.left - (whole.right - right), previous.left - first.left,
                        right - next.right];
                }
                """);

            Assert.True(places[0] == layout.Across && places[1..].All(off => Math.Abs(off) <= 1),
                $"{layout}: {string.Join(", ", places)}");
            await page.CloseAsync();
        }
    }

    public static TheoryData<string, bool> PickedBy => new(
        from browser in AllBrowsers.Names from keyboard in new[] { true, false } select (browser, keyboard));

    [Theory, MemberData(nameof(PickedBy))]
    public async Task Calendar_ShouldRingItsButtonOnlyForTheKeyboard_WhenARangeIsPicked(string browser, bool keyboard)
    {
        var page = await OpenAsync(browser, "/date-range");
        var trigger = Picker(page).GetByRole(AriaRole.Button, new() { Name = "Choose dates" });
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");

        if (keyboard)
        {
            await trigger.FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            await Expect(Day(page, "Wednesday, June 3, 2026, Start date")).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Enter");
            await page.Keyboard.PressAsync("ArrowRight");
            await page.Keyboard.PressAsync("Enter");
        }
        else
        {
            await trigger.ClickAsync();
            await Day(page, "Friday, June 12, 2026").ClickAsync();
            await Day(page, "Monday, June 15, 2026").ClickAsync();
        }

        await Expect(Calendar(page)).ToBeHiddenAsync();
        await Expect(trigger).ToBeFocusedAsync();
        Assert.Equal(keyboard, await trigger.EvaluateAsync<bool>("button => button.matches(':focus-visible')"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldLeaveTheKeysToTheBrowser_WhenAltCtrlOrCmdIsHeld(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        await Expect(Day(page, "Wednesday, June 3, 2026, Start date")).ToBeFocusedAsync();

        foreach (var key in new[] { "Alt+ArrowRight", "Control+ArrowRight", "Meta+ArrowRight", "Control+Home" })
        {
            await page.Keyboard.PressAsync(key);
            await Expect(Day(page, "Wednesday, June 3, 2026, Start date")).ToBeFocusedAsync();
        }

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Day(page, "Thursday, June 4, 2026, in range")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldSayTheEndComesNext_WhenTheStartIsPicked(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);

        await Day(page, "Friday, June 12, 2026").ClickAsync();

        await page.Tb().Announcements.ExpectAnnouncedAsync("Now choose the end date.");
        await Expect(page.Tb().Announcements.Polite).ToContainTextAsync(["Now choose the end date."]);
        await Expect(page.Tb().Announcements.Assertive).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldOpenOnTheStartAndCommitTheRange_WhenTwoDaysArePicked(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        await Expect(Day(page, "Wednesday, June 3, 2026, Start date")).ToBeFocusedAsync();
        await Expect(Calendar(page).GetByRole(AriaRole.Grid)).ToHaveCountAsync(2);

        await Day(page, "Friday, June 12, 2026").ClickAsync();
        await Day(page, "Monday, June 15, 2026").ClickAsync();

        await Expect(Calendar(page)).ToBeHiddenAsync();
        await Expect(page.GetByTestId("trip")).ToHaveTextAsync("2026-06-12 to 2026-06-15");
        await Expect(page.GetByTestId("changes")).ToHaveTextAsync("1");
        await Expect(Box(page, "Start date")).ToHaveValueAsync("6/12/2026");
        await Expect(Picker(page).GetByRole(AriaRole.Button, new() { Name = "Choose dates" })).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldMoveByDayWeekAndMonthAndShowNewMonths_WhenKeysArePressed(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);

        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Day(page, "Thursday, June 4, 2026, in range")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(Day(page, "Thursday, June 11, 2026")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Home");
        await Expect(Day(page, "Sunday, June 7, 2026, in range")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("End");
        await Expect(Day(page, "Saturday, June 13, 2026")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("PageDown");
        await Expect(Day(page, "Monday, July 13, 2026")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("PageDown");
        await Expect(Day(page, "Thursday, August 13, 2026")).ToBeFocusedAsync();
        await Expect(Calendar(page).GetByRole(AriaRole.Grid).First).ToHaveAccessibleNameAsync("July 2026");
        await page.Keyboard.PressAsync("Shift+PageUp");
        await Expect(Day(page, "Wednesday, August 13, 2025")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+PageDown");
        await Expect(Day(page, "Thursday, August 13, 2026")).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Space");

        await Expect(page.GetByTestId("trip")).ToHaveTextAsync("2026-08-13 to 2026-08-20");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldMoveToTheNextDayWithTheLeftArrow_WhenThePageIsRightToLeft(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        await page.EvaluateAsync("() => document.documentElement.dir = 'rtl'");

        await page.Keyboard.PressAsync("ArrowLeft");

        await Expect(Day(page, "Thursday, June 4, 2026, in range")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldCloseAndKeepTheRange_WhenEscapeIsPressed(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        await Day(page, "Friday, June 12, 2026").ClickAsync();

        await page.Keyboard.PressAsync("Escape");

        await Expect(Calendar(page)).ToBeHiddenAsync();
        await Expect(Picker(page).GetByRole(AriaRole.Button, new() { Name = "Choose dates" })).ToBeFocusedAsync();
        await Expect(page.GetByTestId("trip")).ToHaveTextAsync("2026-06-03 to 2026-06-10");
        await Expect(page.GetByTestId("changes")).ToHaveTextAsync("0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldMarkTheRangeAndLeaveClosedDaysUnpicked_WhenOpen(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        var selected = Calendar(page).Locator("td[aria-selected=true]");

        await Expect(selected).ToHaveCountAsync(8);
        await Expect(Day(page, "Thursday, June 25, 2026")).ToHaveAttributeAsync("aria-disabled", "true");
        await Day(page, "Monday, June 22, 2026").ClickAsync();
        await Day(page, "Thursday, June 25, 2026").ClickAsync(new() { Force = true });

        await Expect(Calendar(page)).ToBeVisibleAsync();
        await Expect(selected).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldOutlineTheEndsAndDashThePreview_WhenColorsAreForced(string browser)
    {
        var page = await OpenWithCalendarAsync(browser, options: new() { ForcedColors = ForcedColors.Active });
        await Day(page, "Monday, June 22, 2026").ClickAsync();
        var start = Day(page, "Monday, June 22, 2026, Start date");

        await Day(page, "Friday, June 26, 2026").HoverAsync();

        await Expect(start).ToHaveCSSAsync("outline-style", "solid");
        await Expect(Calendar(page).Locator("[data-preview]").Last).ToHaveCSSAsync("outline-style", "dashed");
        // A day the arrows move to keeps its focus ring inside the preview.
        await page.Keyboard.PressAsync("ArrowRight");
        var focused = Day(page, "Tuesday, June 23, 2026");
        await Expect(focused).ToBeFocusedAsync();
        await Expect(focused).ToHaveAttributeAsync("data-preview", "");
        await Expect(focused).ToHaveCSSAsync("outline-style", "solid");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldPreviewTheRange_WhenThePointerRestsOnALaterDay(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        await Day(page, "Monday, June 22, 2026").ClickAsync();

        await Day(page, "Friday, June 26, 2026").HoverAsync();

        await Expect(Calendar(page).Locator("[data-preview]")).ToHaveCountAsync(4);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldPreviewTheRange_WhenTheKeysMoveFocusToALaterDay(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        await Day(page, "Monday, June 22, 2026").ClickAsync();
        await Expect(Calendar(page)).ToHaveAttributeAsync("data-anchor", "2026-06-22");

        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(Calendar(page).Locator("[data-preview]")).ToHaveCountAsync(2);
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(Calendar(page).Locator("[data-preview]")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldDropThePreview_WhenAPressBecomesAScroll(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        await Day(page, "Monday, June 22, 2026").ClickAsync();
        await Day(page, "Friday, June 26, 2026").HoverAsync();
        await Expect(Calendar(page).Locator("[data-preview]")).Not.ToHaveCountAsync(0);

        await Day(page, "Friday, June 26, 2026").EvaluateAsync(
            "day => day.dispatchEvent(new PointerEvent('pointercancel', { bubbles: true }))");

        await Expect(Calendar(page).Locator("[data-preview]")).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldKeepItsKeys_WhenABlankPartIsPressed(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        var focused = Calendar(page).Locator("[data-part=day][tabindex='0']");
        var trigger = Picker(page).GetByRole(AriaRole.Button, new() { Name = "Choose dates" });

        await Calendar(page).ClickAsync(new() { Position = new() { X = 3, Y = 3 } });

        await Expect(focused).ToBeFocusedAsync();
        var from = await focused.GetAttributeAsync("data-date");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Calendar(page).Locator("[data-part=day]:focus")).Not.ToHaveAttributeAsync("data-date", from!);
        await page.Keyboard.PressAsync("Escape");
        await Expect(Calendar(page)).Not.ToBeVisibleAsync();
        await Expect(trigger).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldCloseAndKeepTheRange_WhenItsButtonIsClickedAgain(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        await Day(page, "Monday, June 22, 2026").ClickAsync();

        await Picker(page).GetByRole(AriaRole.Button, new() { Name = "Choose dates" }).ClickAsync();

        await Expect(Calendar(page)).Not.ToBeVisibleAsync();
        await Expect(Picker(page).GetByRole(AriaRole.Button, new() { Name = "Choose dates" }))
            .ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(page.GetByTestId("trip")).ToHaveTextAsync("2026-06-03 to 2026-06-10");
        await Expect(page.GetByTestId("changes")).ToHaveTextAsync("0");
    }

    [Fact]
    public async Task Calendar_ShouldCloseAndKeepTheRange_WhenItsButtonIsTappedAgain()
    {
        var page = await OpenWithCalendarAsync("chromium", options: new() { HasTouch = true });

        await Picker(page).GetByRole(AriaRole.Button, new() { Name = "Choose dates" }).TapAsync();

        await Expect(Calendar(page)).Not.ToBeVisibleAsync();
        await Expect(page.GetByTestId("trip")).ToHaveTextAsync("2026-06-03 to 2026-06-10");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldPreviewTheWholeRange_WhenPagingKeepsFocusOnTheSameButton(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        // Back to January, then forward into February as the second month shown, whose days line up with March's.
        var focused = Calendar(page).Locator("[data-part=day]:focus");
        foreach (var (key, month) in new[] { ("PageUp", "05"), ("PageUp", "04"), ("PageUp", "03"), ("PageUp", "02"),
            ("PageUp", "01"), ("PageDown", "02") })
        {
            await page.Keyboard.PressAsync(key);
            await Expect(focused).ToHaveAttributeAsync("data-date", new Regex($"^2026-{month}-"));
        }

        await Day(page, "Tuesday, February 3, 2026").ClickAsync();
        await Expect(Calendar(page)).ToHaveAttributeAsync("data-anchor", "2026-02-03");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(Calendar(page).Locator("[data-preview]")).ToHaveCountAsync(1);

        await page.Keyboard.PressAsync("PageDown");

        await Expect(focused).ToHaveAttributeAsync("data-date", new Regex("^2026-03-"));
        await Expect(Calendar(page).Locator("[data-preview]")).ToHaveCountAsync(29);
    }

    // The keys are pressed without waiting, so they can land before the server has answered the ones before them.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldLandOnTheDayTheKeysMovedTo_WhenTheyRunAheadOfTheServer(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);

        foreach (var key in new[] { "PageUp", "PageUp", "PageUp", "PageUp", "PageUp", "PageDown", "ArrowRight" })
        {
            await page.Keyboard.PressAsync(key);
        }

        await Expect(Day(page, "Wednesday, February 4, 2026")).ToBeFocusedAsync();
        await Expect(Calendar(page).GetByRole(AriaRole.Grid).First).ToHaveAccessibleNameAsync("January 2026");
    }

    public static TheoryData<string, string> BrowsersAndPickKeys => new(
        from browser in AllBrowsers.Names
        from key in new[] { "Enter", "Space" }
        select (browser, key));

    // The keys are pressed without waiting, so the pick can land on a button the server hasn't moved to April yet.
    [Theory, MemberData(nameof(BrowsersAndPickKeys))]
    public async Task Calendar_ShouldPickTheDayTheKeysMovedTo_WhenEnterOrSpaceRunsAheadOfTheServer(string browser,
        string key)
    {
        var page = await OpenWithCalendarAsync(browser);

        foreach (var press in new[] { "PageUp", "PageUp", key })
        {
            await page.Keyboard.PressAsync(press);
        }

        await Expect(Calendar(page)).ToHaveAttributeAsync("data-anchor", "2026-04-03");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldPickTheDayAndKeepMoving_WhenAnArrowFollowsAnEnterThatRanAheadOfTheServer(
        string browser)
    {
        var page = await OpenWithCalendarAsync(browser);

        foreach (var press in new[] { "PageUp", "PageUp", "Enter", "ArrowRight" })
        {
            await page.Keyboard.PressAsync(press);
        }

        await Expect(Calendar(page)).ToHaveAttributeAsync("data-anchor", "2026-04-03");
        await Expect(Day(page, "Saturday, April 4, 2026")).ToBeFocusedAsync();
        await Expect(Calendar(page).Locator("[data-preview]")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldPreviewTheRange_WhenAnArrowFollowsEnterBeforeTheServerAnswers(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);

        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(Calendar(page)).ToHaveAttributeAsync("data-anchor", "2026-06-03");
        await Expect(Calendar(page).Locator("[data-preview]")).ToHaveCountAsync(1);
    }

    // The click is sent without moving focus, as a script or an assistive tool may send it.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldMoveOnFromThePickedDay_WhenAClickLeavesFocusOnThePage(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        await page.EvaluateAsync("() => document.activeElement.blur()");

        await Day(page, "Monday, June 22, 2026").DispatchEventAsync("click");
        await Expect(Calendar(page)).ToHaveAttributeAsync("data-anchor", "2026-06-22");
        await Expect(Day(page, "Monday, June 22, 2026, Start date")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("ArrowRight");

        await Expect(Day(page, "Tuesday, June 23, 2026")).ToBeFocusedAsync();
    }

    // Only Firefox stops at the calendar itself, and only when it scrolls.
    [Fact]
    public async Task Calendar_ShouldStayOpen_WhenShiftTabFocusesTheCalendarItself()
    {
        var page = await OpenWithCalendarAsync("firefox",
            options: new() { ViewportSize = new() { Width = 500, Height = 400 } });
        await Calendar(page).GetByRole(AriaRole.Button).First.FocusAsync();

        await page.Keyboard.PressAsync("Shift+Tab");

        await Expect(Calendar(page)).ToBeFocusedAsync();
        Assert.True(await Calendar(page).EvaluateAsync<bool>("calendar => calendar.matches(':popover-open')"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldStayOpen_WhenAPressOnAMonthButtonFocusesAnElementAroundThePicker(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        await MakePressesFocusAroundButtonsAsync(page);

        await Calendar(page).GetByRole(AriaRole.Button, new() { Name = "Previous month" }).ClickAsync();
        await Expect(Calendar(page).GetByRole(AriaRole.Grid).First).ToHaveAccessibleNameAsync("May 2026");

        Assert.True(await Calendar(page).EvaluateAsync<bool>("calendar => calendar.matches(':popover-open')"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldKeepOneTabStop_WhenAMonthButtonClickLeavesFocusOnThePage(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        await page.EvaluateAsync("() => document.activeElement.blur()");
        var previous = Calendar(page).GetByRole(AriaRole.Button, new() { Name = "Previous month" });

        await previous.DispatchEventAsync("click");
        await Expect(Calendar(page).GetByRole(AriaRole.Grid).First).ToHaveAccessibleNameAsync("May 2026");
        await Expect(Calendar(page).Locator("[data-part=day]:focus")).ToHaveCountAsync(0);
        await previous.DispatchEventAsync("click");
        await Expect(Calendar(page).GetByRole(AriaRole.Grid).First).ToHaveAccessibleNameAsync("April 2026");

        await Expect(Calendar(page).Locator("[data-part=day][tabindex='0']")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldPlaceItselfAndTakeFocus_WhenOpenedBeforeItsScriptHasLoaded(string browser)
    {
        var (page, script) = await OpenWithAScriptHeldAsync(browser, "/date-range", "**/date-range-picker.*js");
        var trigger = Picker(page).GetByRole(AriaRole.Button, new() { Name = "Choose dates" });

        await trigger.ClickAsync();
        await Expect(Calendar(page)).ToBeVisibleAsync();
        await Expect(trigger).Not.ToHaveAttributeAsync("data-ready", "");
        script.SetResult();

        await Expect(Day(page, "Wednesday, June 3, 2026, Start date")).ToBeFocusedAsync();
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Calendar(page)).ToHaveAttributeAsync("style", new Regex("--_tb-anchored-offset"));
    }

    // A toggle still queued when the script replays the opening must not open the calendar a second time.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldLeaveFocusWhereItIs_WhenAnOpeningIsReportedTwice(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        var previous = Calendar(page).GetByRole(AriaRole.Button, new() { Name = "Previous month" });
        await previous.FocusAsync();

        await Calendar(page).EvaluateAsync(
            "panel => panel.dispatchEvent(Object.assign(new Event('toggle'), { newState: 'open' }))");

        await Expect(previous).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldLeaveFocusWhereItWent_WhenAnotherControlTakesItBeforeTheCalendarHearsItClosed(
        string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        var trigger = Picker(page).GetByRole(AriaRole.Button, new() { Name = "Choose dates" });
        await HoldBackTheClosedToggleAsync(page, "[data-part=panel]");

        await page.Keyboard.PressAsync("Escape");
        await Expect(Calendar(page)).ToBeHiddenAsync();
        var elsewhere = await FocusElsewhereBeforeTheCloseIsHeardAsync(page);

        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(elsewhere).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldTakeFocusAgain_WhenItClosesAndOpensBeforeTheBrowserReportsEither(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        var trigger = Picker(page).GetByRole(AriaRole.Button, new() { Name = "Choose dates" });

        // Both in one task, so the browser reports one toggle, from open to open.
        await Calendar(page).EvaluateAsync("panel => { panel.hidePopover(); panel.showPopover(); }");

        await Expect(Day(page, "Wednesday, June 3, 2026, Start date")).ToBeFocusedAsync();
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldClose_WhenShiftTabMovesFocusBackToItsButton(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        await Calendar(page).Locator("button").First.FocusAsync();

        await page.Keyboard.PressAsync("Shift+Tab");

        await Expect(Calendar(page)).Not.ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldClose_WhenTabLeavesItsLastControlAndNothingFollowsOnThePage(string browser)
    {
        Assert.SkipWhen(browser == "firefox", TabHasNowhereToGo);
        var page = await OpenWithCalendarAsync(browser);
        // Turns off everything after the calendar, so its last control is the page's.
        await Calendar(page).EvaluateAsync("""
            calendar => document.querySelectorAll('button, input').forEach(control => {
                control.disabled ||= !calendar.contains(control)
                    && Boolean(calendar.compareDocumentPosition(control) & Node.DOCUMENT_POSITION_FOLLOWING);
            })
            """);
        await Calendar(page).Locator("button:not([tabindex='-1']):not(:disabled)").Last.FocusAsync();

        await page.Keyboard.PressAsync("Tab");

        await Expect(Calendar(page)).Not.ToBeVisibleAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldCloseAndKeepTheRange_WhenClickedOutside(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        await Day(page, "Monday, June 22, 2026").ClickAsync();

        await page.Mouse.ClickAsync(page.ViewportSize!.Width - 4, page.ViewportSize.Height - 4);

        await Expect(Calendar(page)).Not.ToBeVisibleAsync();
        await Expect(page.GetByTestId("trip")).ToHaveTextAsync("2026-06-03 to 2026-06-10");
        await Expect(page.GetByTestId("changes")).ToHaveTextAsync("0");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldDropThePreview_WhenClosedAndOpenedAgain(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        var trigger = Picker(page).GetByRole(AriaRole.Button, new() { Name = "Choose dates" });
        await Day(page, "Monday, June 22, 2026").ClickAsync();
        await Day(page, "Friday, June 26, 2026").HoverAsync();
        await Expect(Calendar(page).Locator("[data-preview]")).Not.ToHaveCountAsync(0);

        await page.Keyboard.PressAsync("Escape");
        await trigger.ClickAsync();

        await Expect(Day(page, "Wednesday, June 3, 2026, Start date")).ToBeFocusedAsync();
        await Expect(Calendar(page).Locator("[data-preview]")).ToHaveCountAsync(0);
    }

    // Kiritimati and Pago Pago are 25 hours apart, so at least one of them is never on the server's date.
    [Theory]
    [InlineData("chromium", "Pacific/Kiritimati")]
    [InlineData("chromium", "Pacific/Pago_Pago")]
    [InlineData("firefox", "Pacific/Kiritimati")]
    [InlineData("firefox", "Pacific/Pago_Pago")]
    [InlineData("webkit", "Pacific/Kiritimati")]
    [InlineData("webkit", "Pacific/Pago_Pago")]
    public async Task Calendar_ShouldMarkTheBrowsersToday_WhenItsTimeZoneDiffersFromTheServers(string browser,
        string timeZone)
    {
        var page = await OpenWithCalendarAsync(browser, "Next trip", new() { TimezoneId = timeZone });

        var today = await page.EvaluateAsync<string>("() => new Date().toLocaleDateString('sv-SE')");

        await Expect(Calendar(page).Locator("[aria-current=date]")).ToHaveAttributeAsync("data-date", today);
        await Expect(Calendar(page).Locator("[aria-current=date]")).ToBeFocusedAsync();
    }

    // Trip dates holds June 3 to 10.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Range_ShouldTakeTheHighlight_WhenColorsAreForced(string browser)
    {
        var page = await OpenWithCalendarAsync(browser, options: new() { ForcedColors = ForcedColors.Active });
        var highlight = await SystemColorAsync(page, "Highlight");

        await Expect(Calendar(page).Locator("[data-date='2026-06-03']")).ToHaveCSSAsync("background-color", highlight);
        await Expect(Calendar(page).Locator("[data-date='2026-06-05']")).ToHaveCSSAsync("background-color", highlight);
        await Expect(Calendar(page).Locator("[data-date='2026-06-10']")).ToHaveCSSAsync("background-color", highlight);
        await Expect(Calendar(page).Locator("[data-date='2026-06-12']")).Not.ToHaveCSSAsync("background-color",
            highlight);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Today_ShouldBeUnderlined_WhenColorsAreForced(string browser)
    {
        var page = await OpenWithCalendarAsync(browser, "Next trip", new() { ForcedColors = ForcedColors.Active });

        await Expect(Calendar(page).Locator("[aria-current=date]")).ToHaveCSSAsync("text-decoration-line", "underline");
        await Expect(Calendar(page).Locator("[data-part=day]:not([aria-current])").First)
            .ToHaveCSSAsync("text-decoration-line", "none");
    }

    // Trip dates opens on June 2026 and closes every 25th; the picker reads the browser's today as its script loads.
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Today_ShouldBeUnderlinedAndStruckThrough_WhenItCantBeChosenAndColorsAreForced(string browser)
    {
        var page = await OpenAsync(browser, "/date-range", new() { ForcedColors = ForcedColors.Active });
        await page.Clock.SetFixedTimeAsync(new DateTime(2026, 6, 25, 12, 0, 0));
        await page.ReloadAsync();
        var trigger = Picker(page, "Trip dates").GetByRole(AriaRole.Button, new() { Name = "Choose dates" });
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        await trigger.ClickAsync();

        var today = Calendar(page).Locator("[aria-current=date]");
        await Expect(today).ToHaveAttributeAsync("data-date", "2026-06-25");
        await Expect(today).ToHaveCSSAsync("text-decoration-line", "underline line-through");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DayTemplate_ShouldShowItsContentUnderTheNumberInsideTheDay_WhenGiven(string browser)
    {
        var page = await OpenAsync(browser, "/examples/date-range-picker/day-content");
        var trigger = Picker(page, "Campsite stay").GetByRole(AriaRole.Button, new() { Name = "Choose dates" });
        await Expect(trigger).ToHaveAttributeAsync("data-ready", "");
        await trigger.ClickAsync();

        var content = Calendar(page).Locator("[data-part=day-content]:has(.tb-visually-hidden)").First;
        // The number is the day's own text, so a range measures it.
        var place = await content.EvaluateAsync<string>("""
            content => {
                const day = content.parentElement;
                const number = content.ownerDocument.createRange();
                number.selectNodeContents([...day.childNodes].find(node => node.nodeType === 3 && node.data.trim()));
                const [box, cell, digits] = [content, day, number].map(item => item.getBoundingClientRect());
                return box.top >= digits.bottom - 0.5 && box.bottom <= cell.bottom + 0.5
                    ? 'under' : `content ${box.top}-${box.bottom}, number to ${digits.bottom}, day to ${cell.bottom}`;
            }
            """);

        Assert.Equal("under", place);
        // A computed style can't show a decoration drawn by the day, which skips only inline blocks such as its content.
        var full = Calendar(page).Locator("[data-part=day][aria-disabled=true]:has([data-part=day-content] span)").First;
        await Expect(full).ToHaveCSSAsync("text-decoration-line", "line-through");
        await Expect(full.Locator("[data-part=day-content]")).ToHaveCSSAsync("display", "inline-flex");
        await Expect(full.Locator("[data-part=day-content]")).ToHaveCSSAsync("text-decoration-line", "none");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Title_ShouldReachAMonthTwoYearsBackInFourTaps_WhenTheScreenIsAPhone(string browser)
    {
        var page = await OpenWithCalendarAsync(browser, "Created",
            new() { HasTouch = true, ViewportSize = new() { Width = 390, Height = 844 } });
        ILocator Button(string name) => Calendar(page).GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

        await Button("March 2026, choose a month").TapAsync();
        await Button("2026, choose a year").TapAsync();
        await Button("2024").TapAsync();
        await Button("May 2024").TapAsync();

        await Expect(Button("May 2024, choose a month")).ToBeVisibleAsync();
        await Expect(Button("June 2024, choose a month")).ToBeAttachedAsync();
        await Expect(Day(page, "Wednesday, May 1, 2024")).ToBeFocusedAsync();
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Title_ShouldKeepFocusInTheCalendar_WhenTheKeysPickAMonthOrEscape(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        var july = Calendar(page).GetByRole(AriaRole.Button, new() { Name = "July 2026, choose a month" });
        var months = Calendar(page).Locator("[data-part=month]:focus");

        await july.PressAsync("Enter");
        await Expect(months).ToHaveAttributeAsync("data-date", "2026-07-01");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(months).ToHaveAttributeAsync("data-date", "2026-08-01");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Day(page, "Monday, August 3, 2026")).ToBeFocusedAsync();

        await july.PressAsync("Enter");
        await Expect(months).ToHaveAttributeAsync("data-date", "2026-07-01");
        await page.Keyboard.PressAsync("Escape");
        await Expect(Calendar(page)).ToBeHiddenAsync();
        await Expect(Picker(page).GetByRole(AriaRole.Button, new() { Name = "Choose dates" })).ToBeFocusedAsync();
        await Expect(page.GetByTestId("trip")).ToHaveTextAsync("2026-06-03 to 2026-06-10");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Title_ShouldChangeTheViewOnceAndPickNothing_WhenEnterIsHeld(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        await Calendar(page).GetByRole(AriaRole.Button, new() { Name = "July 2026, choose a month" }).FocusAsync();

        await HoldEnterAsync(page);
        await Expect(Calendar(page).Locator("[data-part=month]:focus")).ToHaveAttributeAsync("data-date", "2026-07-01");
        await HoldEnterAsync(page);

        await Expect(Calendar(page).Locator("[data-part=day]:focus")).ToBeVisibleAsync();
        await Expect(Calendar(page)).Not.ToHaveAttributeAsync("data-anchor", new Regex(".+"));
        await Expect(page.GetByTestId("trip")).ToHaveTextAsync("2026-06-03 to 2026-06-10");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldPickOnlyTheStart_WhenEnterIsHeldOnADay(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        await Day(page, "Monday, June 22, 2026").FocusAsync();

        await HoldEnterAsync(page);

        await Expect(Calendar(page)).ToHaveAttributeAsync("data-anchor", "2026-06-22");
        await Expect(page.GetByTestId("changes")).ToHaveTextAsync("0");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("Enter");
        await Expect(page.GetByTestId("trip")).ToHaveTextAsync("2026-06-22 to 2026-06-23");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Preset_ShouldCommitItsRangeAndClose_WhenChosen(string browser)
    {
        var page = await OpenAsync(browser, "/date-range");

        await page.Tb().DateRangePicker("Trip dates").ChoosePresetAsync("All of August");

        await Expect(Calendar(page)).ToBeHiddenAsync();
        await Expect(page.GetByTestId("trip")).ToHaveTextAsync("2026-08-01 to 2026-08-31");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldCommitBothDates_WhenTheyReadInOrder(string browser)
    {
        var page = await OpenAsync(browser, "/date-range");

        await Box(page, "Start date").FillAsync("6/20/2026");
        await Box(page, "End date").FillAsync("6/27/2026");
        await Box(page, "End date").PressAsync("Enter");

        await Expect(page.GetByTestId("trip")).ToHaveTextAsync("2026-06-20 to 2026-06-27");
        await Expect(page.GetByTestId("changes")).ToHaveTextAsync("1");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldStayAtTheLastDayADateCanHave_WhenAKeyMovesPastIt(string browser)
    {
        var page = await OpenAsync(browser, "/date-range");
        await Box(page, "start", "Next trip").FillAsync("12/31/9999");
        await Box(page, "end", "Next trip").FillAsync("12/31/9999");
        await Box(page, "end", "Next trip").PressAsync("Enter");
        await Picker(page, "Next trip").GetByRole(AriaRole.Button, new() { Name = "Choose dates" }).ClickAsync();
        var last = Calendar(page).Locator("[data-date='9999-12-31']");
        await Expect(last).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("PageDown");

        await Expect(last).ToBeFocusedAsync();
        // The next key still starts from the last day, and the day it moves to can be picked.
        await page.Keyboard.PressAsync("ArrowLeft");
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Box(page, "start", "Next trip")).ToHaveValueAsync("12/30/9999");
        await Expect(Box(page, "end", "Next trip")).ToHaveValueAsync("12/31/9999");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldExplainAndMarkTheBox_WhenADateIsWrong(string browser)
    {
        var page = await OpenAsync(browser, "/date-range");
        var start = Box(page, "Start date");
        var end = Box(page, "End date");

        await start.FillAsync("June");
        await start.PressAsync("Enter");
        await Expect(start).ToHaveAccessibleDescriptionAsync("Enter the start date as MM/DD/YYYY.");
        await Expect(start).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(end).Not.ToHaveAttributeAsync("aria-invalid", "true");
        await start.FillAsync("6/20/2026");
        await start.PressAsync("Enter");
        await Expect(end).ToHaveAccessibleDescriptionAsync("The end date is before the start date.");
        await Expect(end).ToHaveAttributeAsync("aria-invalid", "true");
        await end.FillAsync("6/25/2026");
        await end.PressAsync("Enter");
        await Expect(end).ToHaveAccessibleDescriptionAsync("6/25/2026 can't be chosen.");
        await end.FillAsync("6/26/2026");
        await end.PressAsync("Enter");

        await Expect(page.GetByTestId("trip")).ToHaveTextAsync("2026-06-20 to 2026-06-26");
        await Expect(start).Not.ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(end).Not.ToHaveAttributeAsync("aria-invalid", "true");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldGiveEachBoxItsOwnMessage_WhenNeitherDateCanBeRead(string browser)
    {
        var page = await OpenAsync(browser, "/date-range");
        var trip = page.Tb().DateRangePicker("Trip dates");

        await trip.EnterAsync("soon", "later");

        Assert.Equal(["Enter the start date as MM/DD/YYYY.", "Enter the end date as MM/DD/YYYY."],
            await trip.ErrorsAsync());
        await Expect(Box(page, "Start date")).ToHaveAccessibleDescriptionAsync("Enter the start date as MM/DD/YYYY.");
        await Expect(Box(page, "End date")).ToHaveAccessibleDescriptionAsync("Enter the end date as MM/DD/YYYY.");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Clear_ShouldEmptyBothDatesAndFocusTheStart_WhenClicked(string browser)
    {
        var page = await OpenAsync(browser, "/date-range");

        await Picker(page).GetByRole(AriaRole.Button, new() { Name = "Clear" }).ClickAsync();

        await Expect(page.GetByTestId("trip")).ToHaveTextAsync("none to none");
        await Expect(Box(page, "Start date")).ToBeFocusedAsync();
        await Expect(Box(page, "End date")).ToHaveValueAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Typing_ShouldKeepTheTimeOfTheDateLeftAlone_WhenTheOtherChanges(string browser)
    {
        var page = await OpenAsync(browser, "/date-range");
        var end = Box(page, "End date", "Created");

        await end.FillAsync("03/30/2026");
        await end.PressAsync("Enter");

        await Expect(page.GetByTestId("created"))
            .ToHaveTextAsync("2026-03-01T08:30:00.0000000 to 2026-03-30T00:00:00.0000000");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldTypeTheDatesInTheFieldsFormat_WhenChoosing(string browser)
    {
        var page = await OpenAsync(browser, "/date-range");

        await page.Tb().DateRangePicker("Trip dates").ChooseAsync(new DateOnly(2026, 7, 2), new DateOnly(2026, 7, 9));
        await page.Tb().DateRangePicker("Created").ChooseAsync(new DateOnly(2026, 4, 1), null);

        await Expect(page.GetByTestId("trip")).ToHaveTextAsync("2026-07-02 to 2026-07-09");
        await Expect(page.GetByTestId("created")).ToHaveTextAsync("2026-04-01T00:00:00.0000000 to ");
        Assert.Equal((new DateOnly(2026, 7, 2), new DateOnly(2026, 7, 9)),
            await page.Tb().DateRangePicker("Trip dates").RangeAsync());
        Assert.Equal((new DateOnly(2026, 4, 1), (DateOnly?)null),
            await page.Tb().DateRangePicker("Created").RangeAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helper_ShouldWaitForTheInteractiveField_WhenThePageIsStillPrerendered(string browser)
    {
        var page = await OpenStaticAsync(browser, "/date-range");

        await page.Tb().DateRangePicker("Trip dates").ChooseAsync(new DateOnly(2026, 7, 2), new DateOnly(2026, 7, 9));

        await Expect(page.GetByTestId("trip")).ToHaveTextAsync("2026-07-02 to 2026-07-09");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Picker_ShouldPostTheBrowsersDateBoxes_WhenUsedAsAStaticForm(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-date-range");

        await page.Tb().DateRangePicker("Trip dates").ChooseAsync(new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 4));
        Assert.Equal((new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 4)),
            await page.Tb().DateRangePicker("Trip dates").RangeAsync());
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("2026-08-01 to 2026-08-04");
        await Expect(Box(page, "End date")).ToHaveValueAsync("2026-08-04");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Post_ShouldBeRefusedWithAMessage_WhenAStaticFormPostsARangeThatIsTooLong(string browser)
    {
        var page = await OpenStaticAsync(browser, "/static-date-range");

        await page.Tb().DateRangePicker("Trip dates").ChooseAsync(new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 31));
        await page.GetByRole(AriaRole.Button, new() { Name = "Send" }).ClickAsync();

        await Expect(page.Locator("[data-part=error]")).ToHaveTextAsync("The range must be at most 14 days long.");
        await Expect(page.GetByTestId("posted")).ToHaveTextAsync("");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Calendar_ShouldHaveNoAccessibilityViolations_WhenOpen(string browser)
    {
        var page = await OpenWithCalendarAsync(browser);
        await Day(page, "Monday, June 15, 2026").HoverAsync();
        var hovered = await page.RunAxe(AxeTests.WcagAA);
        // Found by its date, since picking it adds "Start date" to its name.
        var day = Calendar(page).Locator("[data-date='2026-06-22']");
        await day.ClickAsync();
        // The click's round trip to the server adds the start class after ClickAsync returns.
        await Expect(day).ToHaveClassAsync(new Regex("tb-date-range__day--start"));

        var chosen = await page.RunAxe(AxeTests.WcagAA);

        Assert.Empty(hovered.Violations.Concat(chosen.Violations).Select(violation =>
            $"{violation.Id}: {string.Join(", ", violation.Nodes.Select(node => node.Target))}"));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Panel_ShouldPadLikeAPopover_WhenOpened(string browser)
    {
        var page = await OpenAsync(browser, "/examples/date-range-picker");

        await page.GetByRole(AriaRole.Button, new() { Name = "Choose dates", Exact = true }).First.ClickAsync();

        await Expect(page.Locator(".tb-date-range__panel:popover-open")).ToHaveCSSAsync("padding-top", "16px");
    }
}
