namespace Trailblazor.Tests;

public class AxisWindowTests
{
    [Fact]
    public void Follow_ShouldDrawTheViewWithOverscanEitherSide_WhenTheViewLeavesTheWindow()
    {
        var window = new AxisWindow(0, 20).Follow(30, 39, 1000, 10);

        Assert.Equal(new AxisWindow(20, 49), window);
    }

    [Fact]
    public void Follow_ShouldKeepTheWindow_WhenItStillHoldsTheView()
    {
        var window = new AxisWindow(20, 49);

        Assert.Equal(window, window.Follow(25, 44, 1000, 10));
    }

    [Fact]
    public void Follow_ShouldHoldTheWindowWithinTheItems_WhenTheViewIsNearAnEnd()
    {
        Assert.Equal(new AxisWindow(0, 15), AxisWindow.Empty.Follow(-3, 5, 1000, 10));
        Assert.Equal(new AxisWindow(985, 999), AxisWindow.Empty.Follow(995, 1200, 1000, 10));
    }

    [Fact]
    public void Follow_ShouldMoveTheWindow_WhenTheItemsShrinkBelowIt()
    {
        Assert.Equal(new AxisWindow(0, 4), new AxisWindow(0, 20).Follow(0, 10, 5, 10));
        Assert.Equal(AxisWindow.Empty, new AxisWindow(0, 20).Follow(0, 10, 0, 10));
    }

    [Fact]
    public void Count_ShouldCountTheIndexesFromFirstToLast_WhenCalled()
    {
        Assert.Equal(3, new AxisWindow(3, 5).Count);
        Assert.Equal(0, AxisWindow.Empty.Count);
    }
}
