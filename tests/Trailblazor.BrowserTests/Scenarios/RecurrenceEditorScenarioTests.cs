using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class RecurrenceEditorScenarioTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Basic_ShouldWriteTheRuleAndShowTheNextWalks_WhenTheWeekdaysAndEndChange(string browser)
    {
        var page = await OpenAsync(browser, "/examples/recurrence-editor/basic");
        var editor = page.Tb().RecurrenceEditor("Walk schedule");

        // The helpers find the editor's fields by their place, so the test reads the same in any language.
        await editor.SetWeekdaysAsync(DayOfWeek.Monday, DayOfWeek.Friday);
        await editor.EndAfterAsync(10);

        Assert.Equal("FREQ=WEEKLY;COUNT=10;BYDAY=MO,FR", await editor.RuleAsync());
        await Expect(page.Locator("output").Last).ToHaveTextAsync("Next: Fri Jun 19, Mon Jun 22, Fri Jun 26");
    }
}
