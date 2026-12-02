using Bunit;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class DropZoneScenarioTests : BunitContext
{
    public DropZoneScenarioTests() => this.AddTrailblazor();

    [Fact]
    public async Task Cover_ShouldTakeThePhotoAndGiveItBack_WhenAPhotoIsMovedInAndOut()
    {
        var cut = Render<DropZoneExample>();
        var photos = cut.Tb().Sortable("Photos");
        var cover = cut.Tb().DropZone("Cover");
        Assert.Equal("Pine trail", cover.Item);

        // MoveToListAsync chooses Move to Cover from the photo's handle menu, as a user who can't drag does.
        await photos.MoveToListAsync("Lake path", "Cover");

        Assert.Equal("Lake path", cover.Item);
        // The photo the cover held goes back to the end of the list.
        Assert.Equal(["Ridge at dawn", "Old mill", "Pine trail"], photos.Items);

        await cover.MoveToListAsync("Photos");

        Assert.Null(cover.Item);
        Assert.Equal(["Ridge at dawn", "Old mill", "Pine trail", "Lake path"], photos.Items);
    }
}
