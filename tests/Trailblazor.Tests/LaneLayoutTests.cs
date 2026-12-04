namespace Trailblazor.Tests;

public class LaneLayoutTests
{
    private static List<(string Name, int Lane, int Width, int Lanes)> Lay(
        params (string Name, long Start, long End)[] spans) =>
        [.. LaneLayout.Assign(spans, span => span.Start, span => span.End)
            .Select(laid => (laid.Item.Name, laid.Lane, laid.Width, laid.Lanes)).OrderBy(laid => laid.Name)];

    [Fact]
    public void Assign_ShouldGiveEachSpanTheFirstFreeLaneOfItsCluster_WhenSpansOverlap()
    {
        var laid = Lay(("a", 0, 10), ("b", 5, 15), ("c", 10, 20));

        Assert.Equal([("a", 0, 1, 2), ("b", 1, 1, 2), ("c", 0, 1, 2)], laid);
    }

    [Fact]
    public void Assign_ShouldWidenASpanIntoTheFreeLanesAfterIt_WhenNothingThereOverlapsIt()
    {
        var laid = Lay(("a", 0, 10), ("b", 0, 4), ("c", 0, 4), ("d", 4, 10));

        Assert.Equal([("a", 0, 1, 3), ("b", 1, 1, 3), ("c", 2, 1, 3), ("d", 1, 2, 3)], laid);
    }

    [Fact]
    public void Assign_ShouldStartANewClusterWithOneLane_WhenASpanStartsAsTheLastOneEnds()
    {
        var laid = Lay(("a", 0, 5), ("b", 2, 5), ("c", 5, 10));

        Assert.Equal([("a", 0, 1, 2), ("b", 1, 1, 2), ("c", 0, 1, 1)], laid);
    }
}
