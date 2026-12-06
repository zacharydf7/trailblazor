using Bunit;
using Microsoft.AspNetCore.Components;

namespace Trailblazor.Tests.Components;

public class TbDataGridStackTests : BunitContext
{
    public TbDataGridStackTests()
    {
        this.AddTrailblazor();
    }

    public sealed record Hike(int Id, string Name, int LengthKm);

    private static readonly Hike[] Hikes = [new(1, "Pine Hollow", 6), new(2, "Eagle Ridge", 14)];

    private IRenderedComponent<TbDataGrid<Hike>> RenderHikes(Breakpoint? below,
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Hike>>>? configure = null) =>
        Render<TbDataGrid<Hike>>(parameters =>
        {
            parameters.Add(grid => grid.Items, Hikes).Add(grid => grid.AriaLabel, "Hikes")
                .Add(grid => grid.KeySelector, hike => hike.Id).Add(grid => grid.StackBelow, below)
                .AddChildContent<TbColumn<Hike, object?>>(column => column.Add(name => name.Field, hike => hike.Name)
                    .Add(name => name.Filterable, true))
                .AddChildContent<TbColumn<Hike, object?>>(column => column.Add(km => km.Field, hike => hike.LengthKm)
                    .Add(km => km.Title, "Length").Add(km => km.Aggregate, ColumnAggregate.Sum));
            configure?.Invoke(parameters);
        });

    [Theory]
    [InlineData(Breakpoint.Sm, "tb-data-grid--stack-below-sm")]
    [InlineData(Breakpoint.Lg, "tb-data-grid--stack-below-lg")]
    public void Render_ShouldSetTheStackClass_WhenGivenStackBelow(Breakpoint below, string modifier)
    {
        var cut = RenderHikes(below);

        Assert.Equal(modifier, cut.Find("[data-part=grid]").ClassList
            .SingleOrDefault(name => name.StartsWith("tb-data-grid--stack-below", StringComparison.Ordinal)));
    }

    [Fact]
    public void Render_ShouldLabelEachColumnsCellsWithItsHeading_WhenGivenStackBelow()
    {
        var cut = RenderHikes(Breakpoint.Md, parameters => parameters.Add(grid => grid.SelectionMode,
            SelectionMode.Multiple).Add(grid => grid.PinnedTopItems, [new Hike(-1, "Target", 10)]));

        Assert.All(cut.FindAll("tbody tr[data-part=row]"), row => Assert.Equal(["Name", "Length"],
            row.QuerySelectorAll("td[data-column]").Select(cell => cell.GetAttribute("data-label"))));
        Assert.Null(cut.Find("tbody td[data-part=select]").GetAttribute("data-label"));
        foreach (var row in new[] { "[data-part=filters]", "[data-part=pinned-row]", "[data-part=totals]" })
        {
            Assert.Equal(["Name", "Length"], cut.FindAll($"{row} > td[data-column]")
                .Select(cell => cell.GetAttribute("data-label")));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Breakpoint.Xs)]
    public void Render_ShouldLeaveTheCellsUnlabeledAndTheGridUnstacked_WhenGivenNoStackBelowOrXs(Breakpoint? below)
    {
        var cut = RenderHikes(below);

        Assert.Empty(cut.FindAll("[data-label]"));
        Assert.DoesNotContain(cut.Find("[data-part=grid]").ClassList,
            name => name.StartsWith("tb-data-grid--stack-below", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Render_ShouldThrow_WhenAGridThatVirtualizesItsRowsOrColumnsStacks(bool rows)
    {
        void Virtualize(ComponentParameterCollectionBuilder<TbDataGrid<Hike>> parameters)
        {
            if (rows)
            {
                parameters.Add(grid => grid.Virtualize, true).Add(grid => grid.Height, "10rem");
            }
            else
            {
                parameters.Add(grid => grid.VirtualizeColumns, true);
            }
        }

        var error = Assert.Throws<InvalidOperationException>(() => RenderHikes(Breakpoint.Sm, Virtualize));

        Assert.Contains("can't stack its rows", error.Message, StringComparison.Ordinal);
        RenderHikes(Breakpoint.Xs, Virtualize);
    }
}
