using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Trailblazor.Tests.Components;

// The mover reports a refusal only when the app's CanMove made it, so a sortable or a grid counts no refusal for a move
// that was never the app's to answer.
public class ItemMoverTests : BunitContext
{
    private static readonly string[] Rules = ["Archive", "Block", "Flag"];

    public ItemMoverTests() => this.AddTrailblazor();

    [Theory]
    [InlineData(0, 3, 0)]
    [InlineData(1, 1, 0)]
    [InlineData(0, 2, 1)]
    public async Task MoveAsync_ShouldReportARefusalOnlyFromCanMove_WhenAMoveIsTurnedDown(int from, int to,
        int refusals)
    {
        var refused = 0;
        var mover = new ItemMover<string>(Services.GetRequiredService<IAnnouncer>(),
            Services.GetRequiredService<ITbLocalizer>(), () => refused++);

        var moved = await mover.MoveAsync(() => Rules, from, to,
            _ => Task.FromResult(MoveCheck.Refuse("Archive stays first.")), EventCallback<SortableMove<string>>.Empty,
            rule => rule, moved: null, list: null);

        Assert.False(moved);
        Assert.Equal(refusals, refused);
    }
}
