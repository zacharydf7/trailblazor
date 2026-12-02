using Trailblazor.Testing.Playwright;

namespace Trailblazor.BrowserTests.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class DropZoneScenarioTests(BrowserFixture fixture) : BrowserTest(fixture)
{
    [Theory, ClassData(typeof(AllBrowsers))]
    public async Task Cover_ShouldTakeThePhotoAndGiveItBack_WhenAPhotoIsMovedInAndOut(string browser)
    {
        var page = await OpenAsync(browser, "/examples/drop-zone/slot");
        var photos = page.Tb().Sortable("Photos");
        var cover = page.Tb().DropZone("Cover");
        Assert.Equal("Pine trail", await cover.ItemAsync());

        // MoveToListAsync chooses Move to Cover from the photo's handle menu, as a user who can't drag does.
        await photos.MoveToListAsync("Lake path", "Cover");

        Assert.Equal("Lake path", await cover.ItemAsync());
        // The photo the cover held goes back to the end of the list.
        Assert.Equal(["Ridge at dawn", "Old mill", "Pine trail"], await photos.ItemsAsync());

        await cover.MoveToListAsync("Photos");

        Assert.Null(await cover.ItemAsync());
        Assert.Equal(["Ridge at dawn", "Old mill", "Pine trail", "Lake path"], await photos.ItemsAsync());
    }
}
