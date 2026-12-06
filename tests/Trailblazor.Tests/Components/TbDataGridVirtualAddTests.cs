using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// A virtualized grid keeps the rows being added in a body of their own above the rows it draws as they scroll.
public class TbDataGridVirtualAddTests : BunitContext
{
    private readonly List<Hike> _hikes =
    [
        new() { Id = 1, Name = "Pine Hollow" }, new() { Id = 2, Name = "Eagle Ridge" },
        new() { Id = 3, Name = "Fern Gully" },
    ];

    private readonly List<Hike> _added = [];

    private int _nextId = 10;

    public TbDataGridVirtualAddTests()
    {
        this.AddTrailblazor();
    }

    public sealed class Hike
    {
        public int Id { get; set; }

        public string Name { get; set; } = "";
    }

    [Fact]
    public async Task AddRow_ShouldPinTheNewRowAboveTheRowsAndCountIt_WhenTheGridVirtualizes()
    {
        var cut = RenderHikes(GridEditMode.Row);

        await cut.Tb().Grid("Hikes").AddRowAsync();

        var pinned = cut.Find("tbody[data-part=new-rows] > tr[data-new]");
        Assert.Equal("2", pinned.GetAttribute("aria-rowindex"));
        Assert.Equal("3", RowOf(cut, "1").GetAttribute("aria-rowindex"));
        Assert.Equal("5", cut.Find("table").GetAttribute("aria-rowcount"));
    }

    [Fact]
    public async Task AddRow_ShouldNumberTheNewRowBetweenThePinnedTopRowsAndTheRows_WhenTheGridHasPinnedRows()
    {
        var cut = Render<TbDataGrid<Hike>>(parameters => Configure(parameters, GridEditMode.Row)
            .Add(grid => grid.Items, _hikes).Add(grid => grid.PinnedTopItems, [new Hike { Id = 90, Name = "Top" }])
            .Add(grid => grid.PinnedBottomItems, [new Hike { Id = 91, Name = "Bottom" }]));

        await cut.Tb().Grid("Hikes").AddRowAsync();

        var pinned = cut.FindAll("tr[data-part=pinned-row]");
        Assert.Equal("2", pinned[0].GetAttribute("aria-rowindex"));
        Assert.Equal("3", cut.Find("tr[data-new]").GetAttribute("aria-rowindex"));
        Assert.Equal("4", RowOf(cut, "1").GetAttribute("aria-rowindex"));
        Assert.Equal("7", pinned[1].GetAttribute("aria-rowindex"));
        Assert.Equal("7", cut.Find("table").GetAttribute("aria-rowcount"));
    }

    [Fact]
    public async Task AddRow_ShouldRaiseOnRowAddAndUnpin_WhenTheNewRowIsSaved()
    {
        var cut = RenderHikes(GridEditMode.Row);
        var grid = cut.Tb().Grid("Hikes");
        await grid.AddRowAsync();

        await cut.Find("tr[data-new] td[data-column=Name] input").InputAsync(new ChangeEventArgs { Value = "Cedar Flats" });
        await cut.Find("tr[data-new] [data-part=editor]").TriggerEventAsync("ontbeditkey",
            new GridEditKeyEventArgs { Key = "Enter" });

        Assert.Equal("Cedar Flats", Assert.Single(_added).Name);
        Assert.Empty(cut.FindAll("tbody[data-part=new-rows]"));
        Assert.Equal("2", RowOf(cut, "1").GetAttribute("aria-rowindex"));
        Assert.Equal("5", cut.Find("table").GetAttribute("aria-rowcount"));
    }

    [Fact]
    public async Task AddRow_ShouldPinEveryAddedRowNewestFirst_WhenABatchGridVirtualizes()
    {
        var cut = RenderHikes(GridEditMode.Batch);
        var grid = cut.Tb().Grid("Hikes");

        await grid.AddRowAsync();
        await grid.AddRowAsync();

        var pinned = cut.FindAll("tbody[data-part=new-rows] > tr[data-new]");
        Assert.Equal(["2", "3"], pinned.Select(row => row.GetAttribute("aria-rowindex")));
        Assert.Equal("4", RowOf(cut, "1").GetAttribute("aria-rowindex"));
        Assert.Equal("6", cut.Find("table").GetAttribute("aria-rowcount"));
    }

    [Fact]
    public async Task AddRow_ShouldCountTheNewRowInPlaceOfTheEmptyRow_WhenAVirtualizedGridHasNoRows()
    {
        _hikes.Clear();
        var cut = RenderHikes(GridEditMode.Row);
        Assert.Equal("2", cut.Find("table").GetAttribute("aria-rowcount"));

        await cut.Tb().Grid("Hikes").AddRowAsync();

        Assert.Empty(cut.FindAll("[data-part=empty]"));
        Assert.Equal("2", cut.Find("tr[data-new]").GetAttribute("aria-rowindex"));
        Assert.Equal("2", cut.Find("table").GetAttribute("aria-rowcount"));
    }

    [Fact]
    public async Task AddRow_ShouldAddTheRowAndAskTheProviderAgain_WhenAVirtualizedProviderGridSavesIt()
    {
        var asked = 0;
        var cut = Render<TbDataGrid<Hike>>(parameters => Configure(parameters, GridEditMode.Row)
            .Add(grid => grid.DataProvider, (request, _) =>
            {
                asked++;
                return Task.FromResult(new GridResult<Hike>([.. _hikes.Skip(request.StartIndex)], _hikes.Count));
            }));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("tr[data-part=row]")));
        var before = asked;
        await cut.Tb().Grid("Hikes").AddRowAsync();

        await cut.Find("tr[data-new] td[data-column=Name] input").InputAsync(new ChangeEventArgs { Value = "Cedar Flats" });
        await cut.Find("tr[data-new] [data-part=editor]").TriggerEventAsync("ontbeditkey",
            new GridEditKeyEventArgs { Key = "Enter" });

        Assert.Equal("Cedar Flats", Assert.Single(_added).Name);
        cut.WaitForAssertion(() => Assert.True(asked > before));
        cut.WaitForAssertion(() => Assert.Contains("Cedar Flats", cut.Find("tbody:not([data-part])").TextContent));
        Assert.Equal("5", cut.Find("table").GetAttribute("aria-rowcount"));
    }

    private IRenderedComponent<TbDataGrid<Hike>> RenderHikes(GridEditMode mode) =>
        Render<TbDataGrid<Hike>>(parameters => Configure(parameters, mode).Add(grid => grid.Items, _hikes));

    private ComponentParameterCollectionBuilder<TbDataGrid<Hike>> Configure(
        ComponentParameterCollectionBuilder<TbDataGrid<Hike>> parameters, GridEditMode mode) =>
        parameters.Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.KeySelector, hike => hike.Id)
            .Add(grid => grid.Virtualize, true).Add(grid => grid.Height, "20rem").Add(grid => grid.EditMode, mode)
            .Add(grid => grid.NewItem, () => new Hike { Id = _nextId++ })
            .Add(grid => grid.OnRowAdd, (GridRowEdit<Hike> row) =>
            {
                _added.Add(row.Item);
                _hikes.Add(row.Item);
            })
            .Add(grid => grid.OnBatchSave, (GridBatchEdit<Hike> batch) => _hikes.AddRange(batch.Added))
            .AddChildContent<TbColumn<Hike, object?>>(column => column.Add(name => name.Field, hike => hike.Name)
                .Add(name => name.Editable, true));

    private static AngleSharp.Dom.IElement RowOf(IRenderedComponent<TbDataGrid<Hike>> cut, string key) =>
        cut.Find($"tr[data-part=row][data-key='{key}']");
}
