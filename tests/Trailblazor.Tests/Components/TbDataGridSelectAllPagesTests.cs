using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// With SelectAllPages, the header's box selects every row of Items that matches the filters, on every page.
public class TbDataGridSelectAllPagesTests : BunitContext
{
    private static readonly Trail[] Trails = [.. Enumerable.Range(1, 12).Select(id => new Trail(id,
        id % 3 == 0 ? $"Ridge {id}" : $"Hollow {id}"))];

    private IReadOnlyCollection<Trail> _selected = [];

    public TbDataGridSelectAllPagesTests()
    {
        this.AddTrailblazor();
    }

    private sealed record Trail(int Id, string Name)
    {
        public string Kind => Name.Split(' ')[0];
    }

    private IRenderedComponent<TbDataGrid<Trail>> RenderGrid(int? pageSize = 3,
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Trail>>>? more = null) =>
        Render<TbDataGrid<Trail>>(parameters =>
        {
            parameters.Add(grid => grid.Items, Trails).Add(grid => grid.AriaLabel, "Trails")
                .Add(grid => grid.KeySelector, trail => trail.Id).Add(grid => grid.PageSize, pageSize)
                .Add(grid => grid.SelectionMode, SelectionMode.Multiple).Add(grid => grid.SelectAllPages, true)
                .Add(grid => grid.SelectedItemsChanged, (IReadOnlyCollection<Trail> items) => _selected = items)
                .AddChildContent<TbColumn<Trail, object?>>(column => column.Add(name => name.Field, trail => trail.Name)
                    .Add(name => name.Filterable, true))
                .AddChildContent<TbColumn<Trail, object?>>(column => column.Add(kind => kind.Field,
                    trail => trail.Kind).Add(kind => kind.Groupable, true));
            more?.Invoke(parameters);
        });

    [Fact]
    public async Task SelectAll_ShouldSelectEveryPageAndReadOutTheFullCount_WhenThereIsNoFilter()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");

        await grid.SelectAllAsync();

        Assert.Equal(12, _selected.Count);
        host.WaitForAssertion(() => Assert.Contains("12 selected", host.Find("[role=status]").TextContent));
        await grid.GoToPageAsync(3);
        Assert.Equal(grid.Rows, grid.Selected);
        Assert.True(cut.Find("[data-part=select-all]").HasAttribute("checked"));

        await grid.UnselectAsync("Hollow 7");
        await grid.GoToPageAsync(1);

        Assert.True(cut.Find("[data-part=select-all]").HasAttribute("data-mixed"));
    }

    [Fact]
    public async Task SelectAll_ShouldAddOnlyTheRowsTheFilterLeavesAndTakeThemOffAgain_WhenTheRowsAreFiltered()
    {
        var cut = RenderGrid();
        var grid = cut.Tb().Grid("Trails");
        await grid.SelectAsync("Hollow 1");
        await grid.FilterAsync("Name", "ridge");

        await grid.SelectAllAsync();
        Assert.Equal([1, 3, 6, 9, 12], _selected.Select(trail => trail.Id).Order());

        await cut.Find("[data-part=select-all]").ChangeAsync(new ChangeEventArgs { Value = false });
        Assert.Equal([1], _selected.Select(trail => trail.Id));
    }

    [Fact]
    public async Task SelectAll_ShouldSelectTheRowsOfClosedGroups_WhenTheGridGroupsItsRows()
    {
        var cut = RenderGrid(pageSize: null, more: parameters => parameters.Add(grid => grid.Groups, ["Kind"]));
        var grid = cut.Tb().Grid("Trails");
        await grid.CollapseGroupAsync("Kind: Ridge");

        await grid.SelectAllAsync();

        Assert.Equal(12, _selected.Count);
    }

    [Fact]
    public void Render_ShouldThrow_WhenTheGridSelectsEveryRowTheOtherWay()
    {
        var items = Assert.Throws<InvalidOperationException>(() => RenderGrid(
            more: parameters => parameters.Add(grid => grid.AllMatchingChanged, (GridSelection? _) => { })));
        Assert.Contains(nameof(TbDataGrid<Trail>.SelectAllPages), items.Message);

        var provider = Assert.Throws<InvalidOperationException>(() => Render<TbDataGrid<Trail>>(parameters =>
            parameters.Add(grid => grid.SelectAllPages, true).Add(grid => grid.DataProvider,
                (_, _) => Task.FromResult(new GridResult<Trail>(Trails, Trails.Length)))));
        Assert.Contains(nameof(TbDataGrid<Trail>.AllMatching), provider.Message);
    }
}
