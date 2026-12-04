using Bunit;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class BadgeScenarioTests : BunitContext
{
    public BadgeScenarioTests() => this.AddTrailblazor();

    [Fact]
    public async Task Inbox_ShouldHideItsCount_WhenEverythingIsMarkedRead()
    {
        var cut = Render<BadgeVisibleExample>();
        // The badge is hidden from screen readers, so the button's AriaLabel says the count.
        Assert.Equal(5, cut.Tb().Badge("Inbox, 5 unread").Count);

        await cut.Tb().Button("Mark all read").ClickAsync();

        Assert.False(cut.Tb().Badge("Inbox").IsShown);
    }
}
