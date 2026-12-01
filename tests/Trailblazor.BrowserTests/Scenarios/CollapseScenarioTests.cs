using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class CollapseScenarioTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task AdvancedFilters_ShouldNarrowTheTrails_WhenOpenedAndADifficultyIsChosen(string browser)
    {
        var page = await OpenAsync(browser, "/examples/collapse/filter-panel");
        var filters = page.Tb().Button("Advanced filters");
        // A closed collapse hides its content, so a test can't reach it, as a user can't.
        await Expect(page.GetByRole(AriaRole.Combobox, new() { Name = "Difficulty" })).ToBeHiddenAsync();

        await filters.ClickAsync();
        await Expect(filters.Element).ToHaveAttributeAsync("aria-expanded", "true");
        await page.Tb().Select("Difficulty").ChooseAsync("Hard");
        await page.Tb().Button("Done").ClickAsync();

        await Expect(filters.Element).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(page.GetByText("2 of 5 trails match")).ToBeVisibleAsync();
    }
}
