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

    [Fact]
    public void Hidden_ShouldCountTheItemsPastTheShownRowsInEachUnitTheyCover_WhenLanesOverflow()
    {
        (string Name, long Start, long End)[] spans = [("a", 0, 4), ("b", 0, 2), ("c", 1, 4), ("d", 2, 3),
            ("e", 2, 3)];
        var laned = LaneLayout.Assign(spans, span => span.Start, span => span.End);

        var hidden = LaneLayout.Hidden(laned, 2, span => span.Start, span => span.End - 1);

        Assert.Equal(new Dictionary<long, int> { [1] = 1, [2] = 2, [3] = 1 }, hidden);
    }

    [Fact]
    public void Hidden_ShouldBeEmpty_WhenEveryItemFitsInTheShownRows()
    {
        (string Name, long Start, long End)[] spans = [("a", 0, 4), ("b", 0, 2)];
        var laned = LaneLayout.Assign(spans, span => span.Start, span => span.End);

        Assert.Empty(LaneLayout.Hidden(laned, 2, span => span.Start, span => span.End - 1));
    }
}
