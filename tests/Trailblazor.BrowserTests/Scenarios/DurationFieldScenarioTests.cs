using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class DurationFieldScenarioTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Timesheet_ShouldAddUpTheWeekAndSubmitIt_WhenADayIsTypedAndAnotherStepped(string browser)
    {
        var page = await OpenAsync(browser, "/examples/duration-field/timesheet");
        var total = page.Locator("output").First;

        // Each day is found by its label. "8:00" would read as eight hours in any language too.
        await page.Tb().DurationField("Thursday").EnterAsync("8 h");
        Assert.Equal("8 h", await page.Tb().DurationField("Thursday").TextAsync());

        // StepAsync presses Up, here four quarters of an hour.
        await page.Tb().DurationField("Friday").StepAsync(4);
        Assert.Equal(TimeSpan.FromHours(1), await page.Tb().DurationField("Friday").ValueAsync());
        await Expect(total).ToHaveTextAsync("Week total: 32 h 45 min");

        await page.Tb().Button("Submit timesheet").ClickAsync();
        await Expect(page.Locator("output").Last).ToHaveTextAsync("Submitted 32 h 45 min.");
    }
}
