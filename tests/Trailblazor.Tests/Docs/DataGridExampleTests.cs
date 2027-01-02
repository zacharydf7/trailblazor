using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging.Abstractions;
using Trailblazor.Docs.Examples;

namespace Trailblazor.Tests.Docs;

// The data grid page's examples, as the docs show them.
public class DataGridExampleTests : DocsTest
{
    [Fact]
    public void DataGridExample_ShouldPressOnlyThePlannedTrailsButton_WhenAnotherTrailIsPlanned()
    {
        var cut = Render<DataGridExample>();
        cut.Find("button[aria-label='Plan Pine Hollow loop']").Click();
        Assert.Equal("true", cut.Find("button[aria-label='Plan Pine Hollow loop']").GetAttribute("aria-pressed"));

        cut.Find("button[aria-label='Plan Cedar Flats']").Click();

        Assert.Contains("Planning Cedar Flats.", cut.Find("output").TextContent);
        Assert.Equal("false", cut.Find("button[aria-label='Plan Pine Hollow loop']").GetAttribute("aria-pressed"));
    }

    [Fact]
    public async Task TreeGridLoadAgainExample_ShouldShowWhatTheServerHolds_WhenAFolderIsAddedAndAnotherDeleted()
    {
        var cut = Render<TreeGridLoadAgainExample>();
        var grid = cut.Tb().Grid("Folders that change");
        await grid.ExpandAsync("Field notes");

        await cut.Tb().Button("Add a folder to Field notes").ClickAsync();
        await grid.DeleteRowAsync("Spring survey");
        await grid.DeleteRowAsync("Trail maps");

        Assert.Equal(["Field notes", "Autumn survey", "New survey 1", "Trail maps"],
            cut.FindAll("td[data-column=Name]").Select(cell => cell.TextContent.Trim()));
        Assert.Contains("Trail maps is shared, so it can't be deleted.", cut.Markup);
    }

    [Fact]
    public void DataGridPageStateExample_ShouldDrawTheRowsAgain_WhenThePageStateOrAJobChanges()
    {
        var cut = Render<DataGridPageStateExample>();

        cut.Find("input[role=switch]").Change(true);
        var cancels = cut.FindAll("button[aria-label^=Cancel]").Count;
        cut.Find("button[aria-label='Start Route cards']").Click();

        Assert.Equal(3, cancels);
        Assert.Empty(cut.FindAll("button[aria-label='Start Route cards']"));
        Assert.Equal(2, cut.FindAll("button[aria-label^=Start]").Count);
    }

    [Fact]
    public void DataGridFilterExample_ShouldFilterAndCountTheRows_WhenFilterTextIsTyped()
    {
        var announcer = Render<AnnouncerHost>();
        var cut = Render<DataGridFilterExample>();

        Input(cut.Find("table[aria-label=Hikes]"), "Filter Name").Input("ridge");

        cut.WaitForAssertion(() => Assert.Equal(["Eagle Ridge traverse"], Names(cut, "Hikes")));
        Assert.Equal("Filters: Name Contains ridge.", cut.Find("output").TextContent.Trim());
        announcer.WaitForAssertion(() =>
            Assert.Equal("Rows shown: 1.", announcer.FindAll("[role=status] p")[^1].TextContent));
    }

    [Fact]
    public async Task DataGridFilterExample_ShouldShowRowsMeetingEveryColumnsFilter_WhenSeveralAreSet()
    {
        var cut = Render<DataGridFilterExample>();
        var hikes = cut.Tb().Grid("Hikes");

        await cut.Tb().Select("Filter Difficulty").ChooseAsync("Hard");
        await hikes.FilterAsync("Length (km)", "14.2");

        Assert.Equal(["Eagle Ridge traverse"], Names(cut, "Hikes"));
        await hikes.FilterAsync("Length (km)", "11.9");
        Assert.Equal(["Summit Gate"], Names(cut, "Hikes"));
        await hikes.FilterAsync("Length (km)", "");
        Assert.Equal(["Eagle Ridge traverse", "Summit Gate"], Names(cut, "Hikes"));
    }

    [Fact]
    public void DataGridLinksExample_ShouldSortByTheAddress_WhenTheAddressNamesASort()
    {
        var cut = Render<DataGridLinksExample>();
        Assert.Contains("trails.sort=Name", cut.Find("a[data-part=sort]").GetAttribute("href"));

        Services.GetRequiredService<NavigationManager>().NavigateTo("?trails.sort=-LengthKm");

        cut.WaitForAssertion(() => Assert.Equal("Eagle Ridge traverse", cut.Find("tbody td").TextContent.Trim()));
    }

    [Fact]
    public async Task DataGridStateExample_ShouldBringBackTheSortAndFilters_WhenASavedViewIsRestored()
    {
        var cut = Render<DataGridStateExample>();
        await cut.Tb().Select("Filter Surface").ChooseAsync("Dirt");
        Sort(cut, "Name");
        Sort(cut, "Name");
        Button(cut, "Save view").Click();
        Assert.Contains("\"Direction\":\"Descending\"", cut.Find("output").TextContent);

        await cut.Tb().Select("Filter Surface").ChooseAsync("Paved");
        Sort(cut, "Name");
        Sort(cut, "Name");
        Assert.Equal("ascending", cut.Find("th[data-title=Name]").GetAttribute("aria-sort"));
        Assert.Equal(["Cedar Flats", "Lake Shore"], Names(cut, "Saved view"));
        Button(cut, "Restore view").Click();

        Assert.Equal(["Ridge Loop", "Pine Hollow loop", "Fern Gully"], Names(cut, "Saved view"));
        Assert.Equal("Dirt", cut.Tb().Select("Filter Surface").Text);
    }

    [Fact]
    public void DataGridFilterMenuExample_ShouldShowOnlyCampsWithWater_WhenTheWaterSwitchIsTurnedOn()
    {
        var cut = Render<DataGridFilterMenuExample>();

        cut.Find("button[aria-label='Filter Water']").Click();
        cut.Find("[role=switch]").Change(true);

        Assert.Equal(["Aspen Flat", "Dune Point", "Elk Meadow"], Names(cut, "Campsites"));
    }

    [Fact]
    public async Task DataGridExample_ShouldShowItsFirstPageOfRows_WhenRenderedStatically()
    {
        await using var renderer = new HtmlRenderer(Services, NullLoggerFactory.Instance);

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<DataGridExample>()).ToHtmlString());

        Assert.Contains("Pine Hollow loop", html);
        Assert.DoesNotContain("Lake camp", html);
    }

    [Fact]
    public void EmptyExample_ShouldShowTheDefaultMessageAndItsOwnContent_WhenThereAreNoRows()
    {
        var cut = Render<DataGridEmptyExample>();

        var messages = cut.FindAll("[data-part=empty]");

        Assert.Equal("Nothing to show.", messages[0].TextContent.Trim());
        Assert.Contains("Trips you save show here.", messages[1].TextContent);
    }

    [Fact]
    public void EmptyExample_ShouldShowTheRow_WhenATripIsPlanned()
    {
        var cut = Render<DataGridEmptyExample>();

        Button(cut, "Plan a trip").Click();

        Assert.Equal(["Pine Hollow loop"], Names(cut, "Saved trips"));
    }

    [Fact]
    public void LoadingExample_ShouldShowTheMessageThenTheRows_WhenLoaded()
    {
        var cut = Render<DataGridLoadingExample>();

        Button(cut, "Load the camps").Click();

        Assert.NotNull(cut.Find("[data-part=loading]"));
        Assert.Equal("true", cut.Find("table").GetAttribute("aria-busy"));
        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("[data-part=row]").Count), TimeSpan.FromSeconds(5));
        Assert.Empty(cut.FindAll("[data-part=loading]"));
    }

    [Fact]
    public void FailedLoadExample_ShouldOfferToTryAgainAndSayWhy_WhenALoadFails()
    {
        var cut = Render<DataGridFailedLoadExample>();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-part=row]").Count), TimeSpan.FromSeconds(5));

        cut.Find("input[type=checkbox]").Change(true);
        Button(cut, "Load again").Click();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-part=failed]")), TimeSpan.FromSeconds(5));
        Assert.Equal("Failed loads: 1", cut.Find("output").TextContent.Trim());
        Assert.False(cut.Find("input[type=checkbox]").HasAttribute("checked"));

        cut.Find("[data-part=failed] button").Click();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-part=row]").Count), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void FailedContentExample_ShouldShowTheAppsMessageAndLoad_WhenTriedAgainOnceOnline()
    {
        var cut = Render<DataGridFailedContentExample>();
        cut.WaitForAssertion(() => Assert.Contains("The patrol log is offline. Check the radio link",
            cut.Find("[data-part=failed]").TextContent), TimeSpan.FromSeconds(5));

        cut.Find("input[type=checkbox]").Change(true);
        Button(cut, "Try again").Click();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-part=row]").Count), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task RowClickExample_ShouldOpenTheMapWithoutSelecting_WhenARowIsClicked()
    {
        var cut = Render<DataGridRowClickExample>();

        await cut.Tb().Grid("Trail maps").ClickRowAsync("Cedar Flats");

        Assert.Equal("Map open: Cedar Flats. Chosen: 0.", cut.Find("output").TextContent.Trim());
    }

    [Fact]
    public void RowClickExample_ShouldOpenTheMap_WhenTheRowsButtonIsClicked()
    {
        var cut = Render<DataGridRowClickExample>();

        cut.Find("button[aria-label='Open the map of Summit Gate']").Click();

        Assert.Contains("Map open: Summit Gate.", cut.Find("output").TextContent);
    }

    [Fact]
    public void VirtualDetailExample_ShouldOpenTheHikesDetailsInADrawerNamedForIt_WhenItsButtonIsClicked()
    {
        var cut = Render<DataGridVirtualDetailExample>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("button[aria-label='Details for hike 2']")),
            TimeSpan.FromSeconds(5));
        var button = cut.Find("button[aria-label='Details for hike 2']");
        Assert.Empty(cut.FindAll("dialog"));

        button.Click();

        var drawer = cut.Find("dialog");
        Assert.Equal("dialog", button.GetAttribute("aria-haspopup"));
        Assert.Equal("Hike 2", drawer.QuerySelector("h2")!.TextContent.Trim());
        Assert.Contains("Cedar Flats", drawer.TextContent);
    }

    [Fact]
    public async Task VirtualGroupsExample_ShouldShowAYearsHikesUnderItsHeading_WhenATrailAndAYearInItOpen()
    {
        var cut = Render<DataGridVirtualGroupsExample>();
        var grid = cut.Tb().Grid("Hikes by trail");
        cut.WaitForAssertion(() => Assert.Equal(6, cut.FindAll("tr[data-part=group]").Count));

        await grid.ExpandGroupAsync("Trail: Cedar Flats");
        await grid.ExpandGroupAsync("Year: 2016");

        var heading = cut.FindAll("tr[data-part=group]")
            .Single(line => line.TextContent.Contains("Year: 2016", StringComparison.Ordinal));
        var first = heading.NextElementSibling!;
        Assert.Equal("1004", first.QuerySelector("td[data-column=Id]")!.TextContent.Trim());
        Assert.Equal(int.Parse(heading.GetAttribute("aria-rowindex")!) + 1,
            int.Parse(first.GetAttribute("aria-rowindex")!));
    }

    [Fact]
    public async Task VirtualProviderTreeExample_ShouldShowAHikesLegsUnderIt_WhenItOpens()
    {
        var cut = Render<TreeGridVirtualProviderExample>();
        var grid = cut.Tb().Grid("Hikes and their legs");
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("tr[data-key='1']")));

        await grid.ExpandAsync("Eagle Ridge traverse #1");

        var hike = cut.Find("tr[data-key='1']");
        var first = hike.NextElementSibling!;
        Assert.Equal("Leg 1", first.QuerySelector("td[data-column=Name]")!.TextContent.Trim());
        Assert.Equal("2", first.GetAttribute("aria-level"));
        Assert.Equal(int.Parse(hike.GetAttribute("aria-rowindex")!) + 1,
            int.Parse(first.GetAttribute("aria-rowindex")!));
    }

    [Fact]
    public void ColumnsExample_ShouldOrderGradesByRank_WhenSortedFromTheStart()
    {
        var cut = Render<DataGridColumnsExample>();

        Assert.Equal(["Cedar Flats", "Pine Hollow loop", "Eagle Ridge traverse"], Names(cut, "Trail grades"));
    }

    [Fact]
    public void RowClassExample_ShouldMarkOnlyTheClosedTrail_WhenRendered()
    {
        var cut = Render<DataGridRowClassExample>();

        var closed = cut.FindAll("tr.closed-trail");

        Assert.Contains("Cedar Flats", Assert.Single(closed).TextContent);
    }

    [Fact]
    public void HeightExample_ShouldGoToTheRowsPage_WhenAskedForTheLastMarker()
    {
        var cut = Render<DataGridHeightExample>();
        Assert.Empty(cut.FindAll("tr[data-key='60']"));

        Button(cut, "Go to the last marker").Click();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("tr[data-key='60']")));
    }

    [Fact]
    public void LabelsExample_ShouldUseItsOwnWords_WhenRendered()
    {
        var cut = Render<DataGridLabelsExample>();

        Assert.NotNull(cut.Find("input[aria-label='Choose every hut on this page']"));
        Assert.Contains("Huts per page", cut.Markup);
    }

    [Fact]
    public async Task FilterByExample_ShouldFindAPeak_WhenItsLocalNameIsTyped()
    {
        var cut = Render<DataGridFilterByExample>();

        await cut.Tb().Grid("Peaks").FilterAsync("Name", "cervino");

        Assert.Equal(["Matterhorn"], Names(cut, "Peaks"));
    }

    [Fact]
    public async Task EditTemplateExample_ShouldSaveTheRatingAndRefuseNoStars_WhenTheCellIsEdited()
    {
        var cut = Render<DataGridEditTemplateExample>();
        var cell = () => cut.Tb().Grid("Trail ratings").Cell("Cedar Flats", "Scenery");
        var enter = () => cut.Find("[data-part=editor]").TriggerEventAsync("ontbeditkey",
            new GridEditKeyEventArgs { Key = "Enter" });

        await cell().DoubleClickAsync(new());
        await cut.Tb().Rating("Scenery of Cedar Flats").ClearAsync();
        await enter();
        Assert.Contains("Give the trail at least one star.", cut.Find("[data-part=editor]").TextContent);
        await cut.Tb().Rating("Scenery of Cedar Flats").RateAsync(5);
        await enter();

        Assert.Equal("5 of 5 stars", cell().TextContent.Trim());
        Assert.Equal("Rated Cedar Flats 5 of 5 stars.", cut.Find("output").TextContent);
    }

    [Fact]
    public void RowVersionExample_ShouldSortTheRowsAgain_WhenATrailChangesInPlace()
    {
        var cut = Render<DataGridRowVersionExample>();
        Assert.Equal(["Pine Hollow loop", "Eagle Ridge traverse", "Cedar Flats"], Names(cut, "Hike counts"));

        Button(cut, "Log a hike on Cedar Flats").Click();
        Button(cut, "Log a hike on Cedar Flats").Click();

        Assert.Equal(["Pine Hollow loop", "Cedar Flats", "Eagle Ridge traverse"], Names(cut, "Hike counts"));
    }

    [Fact]
    public async Task ReplaceItemExample_ShouldShowTheReportWithoutALoad_WhenItIsSaved()
    {
        var cut = Render<DataGridReplaceItemExample>();
        var trails = cut.Tb().Grid("Trail conditions");
        await trails.WaitForRowsAsync();
        await trails.ChooseRowActionAsync("Eagle Ridge traverse", "Report");

        await cut.Tb().TextField("Condition").EnterAsync("Clear");
        await cut.Tb().Button("Save").ClickAsync();

        Assert.False(trails.IsBusy);
        Assert.Equal("Clear", trails.Cell("Eagle Ridge traverse", "Condition").TextContent.Trim());
    }

    [Fact]
    public void ComponentPage_ShouldGroupTheKeysAndKeepFeaturesOutOfAccessibility_WhenShowingTheDataGrid()
    {
        var cut = ComponentPage("data-grid");
        var accessibility = cut.Find("ul[aria-label=Accessibility]").TextContent;

        Assert.Contains("With cell navigation", cut.Markup);
        Assert.Contains("On a row's move handle", cut.Markup);
        Assert.Contains("ClickRowAsync", cut.Find("ul[aria-label='Testing tips']").TextContent);
        Assert.DoesNotContain("OnMove", accessibility);
        Assert.DoesNotContain("PageSizes", accessibility);
    }

    private static void Sort<T>(IRenderedComponent<T> cut, string column) where T : IComponent =>
        cut.Find($"th[data-title='{column}'] [data-part=sort]").Click();

    private static IReadOnlyList<string> Names<T>(IRenderedComponent<T> cut, string grid) where T : IComponent =>
        Texts(cut.FindAll($"table[aria-label='{grid}'] tbody td[data-column=Name]"));
}
