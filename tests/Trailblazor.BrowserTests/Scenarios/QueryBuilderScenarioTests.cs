using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class QueryBuilderScenarioTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task TrailSearch_ShouldFilterTheGrid_WhenConditionsAreAddedJoinedAndRemoved(string browser)
    {
        var page = await OpenAsync(browser, "/examples/query-builder/conditions");
        var search = page.Tb().QueryBuilder("Trail search");
        var names = page.Tb().Grid("Matching trails").Element.Locator("tbody tr td:first-child");

        // Each part of a condition is a field of its own, found by its label.
        await search.AddConditionAsync();
        await search.Condition(1).Select("Field").ChooseAsync("Region");
        await search.Condition(1).TextField("Value").EnterAsync("north");
        await Expect(names).ToHaveTextAsync(["Pine Hollow", "Eagle Ridge"]);

        await search.AddConditionAsync();
        await search.Condition(2).Select("Field").ChooseAsync("Length km");
        await search.Condition(2).Select("Comparison").ChooseAsync("At least");
        await search.Condition(2).NumberField("Value").EnterAsync("10");
        await Expect(names).ToHaveTextAsync(["Eagle Ridge"]);

        // With Or, a trail that meets either condition matches.
        await search.JoinAsync(QueryJoin.Or);
        await Expect(names).ToHaveTextAsync(["Pine Hollow", "Eagle Ridge", "Summit Trail"]);

        await search.RemoveConditionAsync(1);
        await Expect(names).ToHaveTextAsync(["Eagle Ridge", "Summit Trail"]);
    }
}
