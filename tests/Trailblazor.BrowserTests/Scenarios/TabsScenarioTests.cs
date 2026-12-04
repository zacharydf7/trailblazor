using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class TabsScenarioTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TripPlan_ShouldMarkTheTabsThatNeedAttentionAndSave_WhenEachPanelIsFilledIn(string browser)
    {
        var page = await OpenAsync(browser, "/examples/tabs/forms");
        var plan = page.Tb().Tabs("Trip plan");
        var save = page.Tb().Button("Save trip");

        // Saving an empty form marks each tab whose panel holds a problem, without renaming it.
        await save.ClickAsync();
        Assert.Equal("Has errors", await plan.ErrorOfAsync("Leader"));
        Assert.Equal("Add a trail", await plan.ErrorOfAsync("Itinerary"));

        // A tab loses its mark once its panel's field is filled in.
        await page.Tb().TextField("Leader's name").EnterAsync("Ada");
        Assert.Null(await plan.ErrorOfAsync("Leader"));

        await plan.SelectAsync("Itinerary");
        await page.Tb().TextField("Trail").EnterAsync("Eagle Ridge");
        await save.ClickAsync();

        Assert.Null(await plan.ErrorOfAsync("Itinerary"));
        Assert.Equal("Itinerary", await plan.SelectedAsync());
        await Expect(page.GetByText("Saved Ada's trip on Eagle Ridge.")).ToBeVisibleAsync();
    }
}
