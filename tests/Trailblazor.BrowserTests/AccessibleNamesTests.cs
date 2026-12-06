using System.Text.RegularExpressions;
using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests;

// The helpers read and find names written over several lines, beside marks hidden from screen readers, by their words,
// as the bUnit helpers do.
public class AccessibleNamesTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldReadAndChooseNamesAsOneLine_WhenTabsStepsAndTrailsRunOverSeveralLines(
        string browser)
    {
        var page = await OpenAsync(browser, "/accessible-names");
        var tabs = page.Tb().Tabs("Sheets");
        var stepper = page.Tb().Stepper("Trip booking");
        var trail = page.Tb().Breadcrumbs("Path");

        await tabs.SelectAsync("Trail maps");
        await stepper.GoToAsync("Trip details");
        await trail.FollowAsync("All projects");

        Assert.Equal(["Overview", "Trail maps"], await tabs.TabsAsync());
        Assert.Equal("Trail maps", await tabs.SelectedAsync());
        Assert.Equal(["Gear", "Trip details"], await stepper.StepsAsync());
        Assert.Equal("Trip details", await stepper.CurrentAsync());
        Assert.Equal(["All projects", "Trail maps"], await trail.ItemsAsync());
        Assert.Equal("Trail maps", await trail.CurrentAsync());
        await Expect(page.GetByTestId("last")).ToHaveTextAsync("All projects");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldReadAndFindNamesAsOneLine_WhenChipsListsRibbonsAndDocksRunOverSeveralLines(
        string browser)
    {
        var page = await OpenAsync(browser, "/accessible-names");
        var filters = page.Tb().ChipGroup("Filters");
        var dock = page.Tb().Dock("Desk");

        await filters.Chip("North ridge").ClickAsync();
        await page.Tb().List("Campsites").ClickAsync("Pine Hollow");
        await dock.SelectAsync("Trail notes");

        Assert.Equal(["North ridge"], await filters.ChipsAsync());
        Assert.True(await filters.Chip("North ridge").IsSelectedAsync());
        Assert.Equal(["Pine Hollow"], await page.Tb().List("Campsites").ItemsAsync());
        await Expect(page.GetByTestId("last")).ToHaveTextAsync("Pine Hollow");
        Assert.Equal(["Write notes"], await page.Tb().Ribbon("Planner").GroupsAsync());
        Assert.Equal(["Trails", "Trail notes"], await dock.PanelsAsync());
        Assert.Equal(["Trail notes"], await dock.ShowingAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldReadAndFindTitlesAndItemsAsOneLine_WhenBoardsListsAndTagsRunOverSeveralLines(
        string browser)
    {
        var page = await OpenAsync(browser, "/accessible-names");
        var board = page.Tb().Kanban("Crew board");
        var tags = page.Tb().TagInput("Features");

        await page.Tb().Sortable("Packing steps").MoveAsync("Pack the Stove", 0);
        var before = await tags.TagsAsync();
        await tags.RemoveAsync("North ridge");

        Assert.Equal(["To do", "Done"], await board.ColumnsAsync());
        Assert.Equal(["North crew"], await board.LanesAsync());
        Assert.False(await board.IsCollapsedAsync("To do"));
        Assert.Equal(["Pack the Stove", "Pack the Tent"], await page.Tb().Sortable("Packing steps").ItemsAsync());
        Assert.Equal("Pine photo", await page.Tb().DropZone("Cover").ItemAsync());
        Assert.Equal(["North ridge", "Shade"], before);
        Assert.Equal(["Shade"], await tags.TagsAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldChooseByNamesAsOneLine_WhenCommandsChoicesMessagesAndHeadingsRunOverSeveralLines(
        string browser)
    {
        var page = await OpenAsync(browser, "/accessible-names");
        var palette = page.Tb().CommandPalette("Commands");

        await page.GetByRole(AriaRole.Button, new() { Name = "Open commands" }).ClickAsync();
        var results = await palette.ResultsAsync();
        await palette.ChooseAsync("Open Pine");
        await Expect(page.GetByTestId("last")).ToHaveTextAsync("Pine");
        await page.Tb().Cascader("Place").ChooseAsync("New Zealand", "Otago");
        await page.Tb().Button("Check").ClickAsync();
        await page.Tb().ValidationSummary().FollowAsync("Pick a trail.");
        await Expect(page.GetByLabel("Trail", new() { Exact = true })).ToBeFocusedAsync();
        await page.Tb().Chat("Trip planning").ChooseSuggestionAsync("Not yet");
        await page.Tb().Grid("Hikes").CollapseGroupAsync("Easy hikes");

        Assert.Equal(["Open Pine"], results);
        await Expect(page.GetByTestId("state")).ToContainTextAsync("; ot;");
        await Expect(page.GetByTestId("last")).ToHaveTextAsync(new Regex(@"^Not\s+yet$"));
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Easy hikes", Exact = false }).First)
            .ToHaveAttributeAsync("aria-expanded", "false");
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task NavMenu_ShouldFindTheMenuAndFollowAndReadALinkAsOneLine_WhenTheirTextRunsOverSeveralLines(
        string browser)
    {
        var page = await OpenAsync(browser, "/accessible-names");
        var menu = page.Tb().NavMenu("Trail guide");

        await menu.FollowAsync("Trail maps");

        await Expect(page).ToHaveURLAsync(new Regex("/accessible-names/maps$"));
        Assert.Equal("Trail maps", await menu.CurrentAsync());
    }

    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Helpers_ShouldFindAndReadTitlesAsOneLine_WhenDialogsStatisticsAndTermsRunOverSeveralLines(
        string browser)
    {
        var page = await OpenAsync(browser, "/accessible-names");

        await page.Tb().Button("Open trip").ClickAsync();

        Assert.Equal("Trip details", await page.Tb().Dialog("Trip details").TitleAsync());
        Assert.Equal("42", await page.Tb().Statistic("Total distance").ValueAsync());
        Assert.Equal("No trails", await page.Tb().EmptyState("No trails").TitleAsync());
        Assert.Equal(["Start point"], await page.Tb().DescriptionList().TermsAsync());
        Assert.Equal("Cedar Flats", await page.Tb().DescriptionList().ValueOfAsync("Start point"));
    }
}
