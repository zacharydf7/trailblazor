using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The example's Youth team meets on Tuesdays and Thursdays at 4:00 PM, slot 32, from June 2.
[Collection(nameof(PointerDrags))]
public class SchedulerRecurrenceTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Example = "/examples/scheduler/recurring";
    private const string Walls = "/scheduler-recurring-timeline";

    protected override bool HoldsTheMouse => true;

    private static ILocator Youth(IPage page) => page.Locator("[data-part=event][data-text='Youth team']");

    private static ILocator Question(IPage page) => page.Locator("dialog[open]:has([data-part=scope])");

    private static ILocator Cell(IPage page, string date, int slot) =>
        page.Locator($"[role=gridcell][data-date='{date}'][data-slot='{slot}']");

    private static async Task<IPage> ReadyAsync(IPage page)
    {
        await Expect(page.Locator("[role=grid][data-ready]")).ToHaveCountAsync(1);
        return page;
    }

    // Scrolls the grid so the element sits under the sticky day headers, and waits for WebKit's late scroll event.
    private static Task ScrollNearTopAsync(ILocator element) => element.EvaluateAsync("element => { "
        + "const scroller = element.closest('[data-part=scroll]'); const before = scroller.scrollTop; "
        + "scroller.scrollTop += element.getBoundingClientRect().top - scroller.getBoundingClientRect().top - 150; "
        + "return scroller.scrollTop === before ? null "
        + ": new Promise(resolve => scroller.addEventListener('scroll', resolve, { once: true })); }");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveAsync_ShouldAnswerTheQuestionAndMoveEverySession_WhenGivenAllEvents(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));

        await page.Tb().Scheduler("Climbing wall classes").MoveAsync("Youth team", new DateTime(2026, 6, 16, 17, 0, 0),
            RecurrenceScope.AllEvents);

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved every Youth team to Tue Jun 16, 5:00 PM");
        await Expect(Cell(page, "2026-06-18", 34).Locator("[data-text='Youth team']")).ToHaveCountAsync(1);
        await Expect(Question(page)).ToHaveCountAsync(0);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task DragAsync_ShouldAnswerTheQuestionAndSplitTheSeries_WhenGivenThisAndFollowing(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        await ScrollNearTopAsync(Youth(page).First);

        await page.Tb().Scheduler("Climbing wall classes").DragAsync("Youth team", new DateTime(2026, 6, 16, 18, 0, 0),
            RecurrenceScope.ThisAndFollowing);

        await Expect(page.Locator("output")).ToHaveTextAsync(
            "Moved this and following Youth team to Tue Jun 16, 6:00 PM");
        await Expect(Cell(page, "2026-06-18", 36).Locator("[data-text='Youth team']")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task MoveAsync_ShouldMoveTheSessionOnTheDate_WhenTheMatchNamesADate(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        var scheduler = page.Tb().Scheduler("Climbing wall classes");

        await scheduler.MoveAsync(SchedulerEventMatch.On("Youth team", new(2026, 6, 18)),
            new DateTime(2026, 6, 18, 17, 0, 0), RecurrenceScope.ThisAndFollowing);

        await Expect(page.Locator("output")).ToHaveTextAsync(
            "Moved this and following Youth team to Thu Jun 18, 5:00 PM");
        Assert.Equal([new(2026, 6, 16, 16, 0, 0), new(2026, 6, 18, 17, 0, 0)],
            (await scheduler.EventDetailsAsync()).Where(item => item.Text == "Youth team").Select(item => item.Start));
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task OpenEventAsync_ShouldSayWhenTheSessionsStart_WhenNoneStartsOnTheDate(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => page.Tb()
            .Scheduler("Climbing wall classes")
            .OpenEventAsync(SchedulerEventMatch.On("Youth team", new(2026, 6, 17))));

        Assert.Equal("No event shown reads \"Youth team\" and starts on 2026-06-17. Events with that text start "
            + "2026-06-16 16:00, 2026-06-18 16:00.", error.Message);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldAskWithFocusOnThisEventAndMoveThoseChosen_WhenARepeatingEventIsDropped(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        await Youth(page).First.FocusAsync();

        await page.Keyboard.PressAsync(" ");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        var question = page.GetByRole(AriaRole.Dialog, new() { Name = "Change Youth team" });
        await FocusedAsync(question.GetByRole(AriaRole.Radio, new() { Name = "This event" }));
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(question.GetByRole(AriaRole.Radio, new() { Name = "This and following events" }))
            .ToBeCheckedAsync();
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.Locator("output")).ToHaveTextAsync(
            "Moved this and following Youth team to Tue Jun 16, 4:30 PM");
        await Expect(Cell(page, "2026-06-18", 33).Locator("[data-text='Youth team']")).ToHaveCountAsync(1);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Escape_ShouldPutTheEventBackAndFocusIt_WhenTheQuestionIsCanceled(string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Example));
        var tuesday = Cell(page, "2026-06-16", 32).Locator("[data-text='Youth team']");
        await tuesday.FocusAsync();

        await page.Keyboard.PressAsync(" ");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Question(page)).ToHaveCountAsync(1);
        await page.Keyboard.PressAsync("Escape");

        await Expect(Question(page)).ToHaveCountAsync(0);
        await Expect(page.Locator("[data-moving], [data-picked], [data-drop-time]")).ToHaveCountAsync(0);
        await Expect(tuesday).ToHaveCountAsync(1);
        await Expect(page.Locator("output")).ToHaveTextAsync("");
        await Expect(page.Locator("[data-part=polite]")).ToContainTextAsync("Youth team put back.");
        await FocusedAsync(tuesday);
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldFocusTheEventAgain_WhenTheQuestionOfAMoveToAnotherResourceIsCanceledOrAnswered(
        string browser)
    {
        var page = await ReadyAsync(await OpenAsync(browser, Walls));
        ILocator Lesson(int wall) => page.Locator($"[role=row][data-resource='{wall}'] [data-text='Lesson']");
        await Lesson(0).FocusAsync();

        await page.Keyboard.PressAsync(" ");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        await Expect(Question(page)).ToHaveCountAsync(1);
        await page.Keyboard.PressAsync("Escape");

        await Expect(page.Locator("[data-part=polite]", new() { HasText = "Lesson put back." })).ToHaveCountAsync(1);
        await Expect(page.Locator("[data-moving], [data-picked]")).ToHaveCountAsync(0);
        await FocusedAsync(Lesson(0));

        await page.Keyboard.PressAsync(" ");
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        var question = page.GetByRole(AriaRole.Dialog, new() { Name = "Change Lesson" });
        await FocusedAsync(question.GetByRole(AriaRole.Radio, new() { Name = "This event" }));
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(question.GetByRole(AriaRole.Radio, new() { Name = "All events" })).ToBeCheckedAsync();
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Enter");

        await Expect(page.Locator("output")).ToHaveTextAsync("Moved AllEvents to B");
        await Expect(page.Locator("[data-moving], [data-picked]")).ToHaveCountAsync(0);
        await FocusedAsync(Lesson(1));
    }
}
