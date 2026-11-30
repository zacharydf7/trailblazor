using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Docs.Examples;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Docs.Scenarios;

// The page of this component shows the body of this test, so it has to read well without the class around it.
public class KanbanScenarioTests : BunitContext
{
    public KanbanScenarioTests() => this.AddTrailblazor();

    [Fact]
    public async Task TrailWork_ShouldMoveCardsAndSayWhenDoingGoesOverItsLimit_WhenCardsAreMovedToAColumn()
    {
        var cut = Render<KanbanExample>();
        var work = cut.Tb().Kanban("Trail work");

        // MoveToColumnAsync uses the card's handle menu, as a user who can't drag does.
        await work.MoveToColumnAsync("Clear fallen trees", "Doing");
        Assert.Equal(["Fix the footbridge", "Clear fallen trees"], work.Cards("Doing"));
        Assert.Equal(["Repaint blazes"], work.Cards("To do"));

        // Doing takes two cards at most, so a third takes it over its limit, which screen readers hear.
        await work.MoveToColumnAsync("Repaint blazes", "Doing");
        Assert.Equal(["Fix the footbridge", "Clear fallen trees", "Repaint blazes"], work.Cards("Doing"));
        Assert.True(work.IsFull("Doing"));
        Assert.Contains("Doing is over its limit of 2.", Services.GetRequiredService<FakeAnnouncer>().Polite);
    }
}
