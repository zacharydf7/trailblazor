using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The example's walks start on Tuesday, June 16, 2026, the month's third Tuesday, every Tuesday and Thursday.
public class RecurrenceEditorTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    private const string Example = "/examples/recurrence-editor/basic";

    private static ILocator Editor(IPage page) => page.Locator("fieldset.tb-recurrence-editor[data-ready]");

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldBuildAMonthlyRuleWithAnEnd_WhenEachFieldIsUsedFromTheKeyboard(string browser)
    {
        var page = await OpenAsync(browser, Example);
        var editor = Editor(page);
        var frequency = editor.GetByRole(AriaRole.Combobox, new() { Name = "Repeats" });

        await frequency.FocusAsync();
        await frequency.PressAsync("ArrowDown");
        await Expect(frequency).ToHaveAttributeAsync("aria-expanded", "true");
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("ArrowUp");
        await page.Keyboard.PressAsync("Enter");
        await Expect(editor).ToHaveAttributeAsync("data-rule", "FREQ=MONTHLY;BYMONTHDAY=16");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.TypeAsync("2");
        await page.Keyboard.PressAsync("Tab");
        await Expect(editor).ToHaveAttributeAsync("data-rule", "FREQ=MONTHLY;INTERVAL=2;BYMONTHDAY=16");
        await FocusedAsync(editor.GetByRole(AriaRole.Radio, new() { Name = "A day of the month" }));
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(editor).ToHaveAttributeAsync("data-rule", "FREQ=MONTHLY;INTERVAL=2;BYDAY=3TU");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("Tab");
        await FocusedAsync(editor.GetByRole(AriaRole.Radio, new() { Name = "Never" }));
        await page.Keyboard.PressAsync("ArrowDown");
        await Expect(editor).ToHaveAttributeAsync("data-rule", "FREQ=MONTHLY;INTERVAL=2;COUNT=10;BYDAY=3TU");
        await page.Keyboard.PressAsync("Tab");
        var count = editor.GetByLabel("Number of times", new() { Exact = true });
        await FocusedAsync(count);
        await page.Keyboard.PressAsync("ControlOrMeta+a");
        await page.Keyboard.TypeAsync("5");
        await Expect(count).ToHaveValueAsync("5");
        await page.Keyboard.PressAsync("Enter");

        await Expect(editor).ToHaveAttributeAsync("data-rule", "FREQ=MONTHLY;INTERVAL=2;COUNT=5;BYDAY=3TU");
        await Expect(page.Locator("output").Last).ToHaveTextAsync("Next: Tue Jun 16, Tue Aug 18, Tue Oct 20");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Keys_ShouldPressAndReleaseWeekdays_WhenSpaceIsPressedOnThem(string browser)
    {
        var page = await OpenAsync(browser, Example);
        var editor = Editor(page);
        var tuesday = editor.GetByRole(AriaRole.Button, new() { Name = "Tuesday" });
        var wednesday = editor.GetByRole(AriaRole.Button, new() { Name = "Wednesday" });
        // The weekdays' arrow keys come from the toggle group's script.
        await Expect(editor.Locator(".tb-toggle-group[data-ready]")).ToHaveCountAsync(1);

        await tuesday.FocusAsync();
        await page.Keyboard.PressAsync("Space");
        await page.Keyboard.PressAsync("ArrowRight");
        await FocusedAsync(wednesday);
        await page.Keyboard.PressAsync("Space");

        await Expect(tuesday).ToHaveAttributeAsync("aria-pressed", "false");
        await Expect(wednesday).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(editor).ToHaveAttributeAsync("data-rule", "FREQ=WEEKLY;BYDAY=WE,TH");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldEndTheSeriesOnADate_WhenEndOnAsyncIsGivenOne(string browser)
    {
        var page = await OpenAsync(browser, Example);
        var editor = page.Tb().RecurrenceEditor("Walk schedule");

        await editor.SetFrequencyAsync(RecurrenceFrequency.Monthly);
        await editor.SetWeekdayOfMonthAsync(-1, DayOfWeek.Friday);
        await editor.EndOnAsync(new DateOnly(2026, 12, 31));

        // The end date is the last moment of December 31 in the park, in UTC.
        Assert.Equal("FREQ=MONTHLY;UNTIL=20270101T065959Z;BYDAY=-1FR", await editor.RuleAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task SetWeekdaysAsync_ShouldThrowWithTheWeekdaysStillFocusable_WhenTheEditorIsReadOnly(string browser)
    {
        var page = await OpenAsync(browser, "/examples/recurrence-editor/read-only-and-disabled");
        var editor = page.Tb().RecurrenceEditor("Staff meeting");
        var tuesday = editor.Element.Locator("[data-day=TU]");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            editor.SetWeekdaysAsync(DayOfWeek.Monday, DayOfWeek.Tuesday));

        Assert.Equal("This editor is read-only, so its choices can't be changed.", error.Message);
        await tuesday.FocusAsync();
        await FocusedAsync(tuesday);
        await Expect(tuesday).ToHaveAttributeAsync("aria-disabled", "true");
        Assert.Equal("FREQ=WEEKLY;BYDAY=MO", await editor.RuleAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Weekdays_ShouldShareOneRowUnlessTheirNamesAreTooLong_WhenTheWindowIsPhoneSized(string browser)
    {
        var page = await OpenAsync(browser, "/recurrence-weekdays",
            new() { ViewportSize = new() { Width = 320, Height = 800 } });

        // For each weekday group, how many rows it takes and how many day names run past their button's sides.
        var groups = page.Locator("[data-part=weekdays]");
        var layouts = await groups.EvaluateAllAsync<int[][]>(@"groups => groups.map(group => {
            const buttons = [...group.querySelectorAll('button')];
            const rows = new Set(buttons.map(button => Math.round(button.getBoundingClientRect().top))).size;
            const over = buttons.filter(button => {
                const box = button.getBoundingClientRect();
                const name = button.querySelector('[aria-hidden]').getBoundingClientRect();
                return name.left < box.left + 1 || name.right > box.right - 1;
            }).length;
            return [buttons.length, rows, over];
        })");
        var sizes = await groups.First.Locator("button").EvaluateAllAsync<double[]>("""
            buttons => buttons.flatMap(button => [button.offsetWidth, button.offsetHeight])
            """);

        // Each is large enough to tap (WCAG 2.5.8).
        Assert.All(sizes, size => Assert.True(size >= 24, $"{size}px"));
        Assert.Equal([7, 1, 0], layouts[0]);
        Assert.Equal(7, layouts[1][0]);
        Assert.InRange(layouts[1][1], 2, 3);
        Assert.Equal(0, layouts[1][2]);
        Assert.Equal(7, layouts[2][0]);
        Assert.InRange(layouts[2][1], 2, 7);
        Assert.Equal(0, layouts[2][2]);
    }
}
