using System.Linq.Expressions;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// The bUnit grid driver's helpers for a row's details, and that a grid in them never answers for the grid around it.
public class TbDataGridDetailDriverTests : BunitContext
{
    public TbDataGridDetailDriverTests()
    {
        this.AddTrailblazor();
        Render<DialogHost>();
    }

    public sealed class Hike
    {
        public string Name { get; set; } = "";

        public int Km { get; set; }

        public string Region { get; init; } = "";

        public IReadOnlyList<Hike> Stages { get; init; } = [];
    }

    private readonly Hike[] _trails =
    [
        new()
        {
            Name = "Cedar Flats", Km = 30, Region = "North",
            Stages = [new() { Name = "Cedar Flats", Km = 1 }, new() { Name = "River path", Km = 2 }],
        },
        new() { Name = "Pine Hollow", Km = 20, Region = "North" },
        new() { Name = "Eagle Ridge", Km = 10, Region = "South" },
    ];

    // Every grid has the same column titles, rows keyed by name and a total, and edits in a form. Only a grid without
    // groups has a pager.
    private static RenderFragment Grid(string name, IReadOnlyList<Hike> items, RenderFragment<Hike>? details = null,
        string[]? groups = null) => builder =>
    {
        builder.OpenComponent<TbDataGrid<Hike>>(0);
        builder.AddComponentParameter(1, nameof(TbDataGrid<Hike>.AriaLabel), name);
        builder.AddComponentParameter(2, nameof(TbDataGrid<Hike>.Items), items);
        builder.AddComponentParameter(3, nameof(TbDataGrid<Hike>.KeySelector), (Func<Hike, object>)(hike => hike.Name));
        builder.AddComponentParameter(4, nameof(TbDataGrid<Hike>.PageSize), groups is null ? 2 : 0);
        builder.AddComponentParameter(5, nameof(TbDataGrid<Hike>.ResizableColumns), true);
        builder.AddComponentParameter(6, nameof(TbDataGrid<Hike>.EditMode), GridEditMode.Form);
        builder.AddComponentParameter(7, nameof(TbDataGrid<Hike>.OnRowEdit),
            EventCallback.Factory.Create<GridRowEdit<Hike>>(builder, edit => edit.Item.Km = (int)edit.Values["Km"]!));
        builder.AddComponentParameter(8, nameof(TbDataGrid<Hike>.DetailTemplate), details);
        builder.AddComponentParameter(9, nameof(TbDataGrid<Hike>.Groups), groups ?? []);
        builder.AddComponentParameter(10, nameof(TbDataGrid<Hike>.GroupTotals), true);
        builder.AddComponentParameter(11, nameof(TbDataGrid<Hike>.ChildContent), (RenderFragment)(columns =>
        {
            columns.OpenComponent<TbColumn<Hike, object?>>(0);
            columns.AddComponentParameter(1, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Name));
            columns.AddComponentParameter(2, nameof(TbColumn<Hike, object?>.Sortable), true);
            columns.AddComponentParameter(3, nameof(TbColumn<Hike, object?>.Filterable), true);
            columns.CloseComponent();
            columns.OpenComponent<TbColumn<Hike, object?>>(4);
            columns.AddComponentParameter(5, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Km));
            columns.AddComponentParameter(6, nameof(TbColumn<Hike, object?>.Sortable), true);
            columns.AddComponentParameter(7, nameof(TbColumn<Hike, object?>.Editable), true);
            columns.AddComponentParameter(8, nameof(TbColumn<Hike, object?>.Aggregate), ColumnAggregate.Sum);
            columns.CloseComponent();
            columns.OpenComponent<TbColumn<Hike, object?>>(9);
            columns.AddComponentParameter(10, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Region));
            columns.AddComponentParameter(11, nameof(TbColumn<Hike, object?>.Groupable), true);
            columns.CloseComponent();
        }));
        builder.CloseComponent();
    };

    private static Expression<Func<Hike, object?>> Field(Expression<Func<Hike, object?>> field) => field;

    private IRenderedComponent<ContainerFragment> RenderTrails() =>
        Render(Grid("Trails", _trails, trail => Grid($"Stages of {trail.Name}", trail.Stages)));

    [Fact]
    public async Task ExpandDetailsAsync_ShouldOpenTheRowsDetailsAndLeaveThemOpen_WhenCalledTwice()
    {
        var cut = RenderTrails();
        var grid = cut.Tb().Grid("Trails");
        Assert.False(grid.IsShowingDetails("Cedar Flats"));

        await grid.ExpandDetailsAsync("Cedar Flats");
        await grid.ExpandDetailsAsync("Cedar Flats");

        Assert.True(grid.IsShowingDetails("Cedar Flats"));
        Assert.False(grid.IsShowingDetails("Pine Hollow"));
        var details = cut.Tb().Within(() => grid.Details("Cedar Flats"));
        Assert.Equal([["Cedar Flats", "1", ""], ["River path", "2", ""]], details.Grid("Stages of Cedar Flats").Rows);
    }

    [Fact]
    public async Task CollapseDetailsAsync_ShouldCloseTheRowsDetails_WhenTheyAreOpen()
    {
        var cut = RenderTrails();
        var grid = cut.Tb().Grid("Trails");
        await grid.ExpandDetailsAsync("Cedar Flats");

        await grid.CollapseDetailsAsync("Cedar Flats");
        await grid.CollapseDetailsAsync("Cedar Flats");

        Assert.False(grid.IsShowingDetails("Cedar Flats"));
        var error = Assert.Throws<InvalidOperationException>(() => grid.Details("Cedar Flats"));
        Assert.Equal("The details of the row with a cell that reads \"Cedar Flats\" are closed; open them with "
            + "ExpandDetailsAsync.", error.Message);
    }

    [Fact]
    public async Task ExpandAsync_ShouldNameTheHelperForDetails_WhenTheRowHasDetailsRatherThanChildRows()
    {
        var cut = RenderTrails();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Grid("Trails").ExpandAsync("Cedar Flats"));

        Assert.Equal("The row with a cell that reads \"Cedar Flats\" has details rather than child rows; use "
            + "ExpandDetailsAsync and CollapseDetailsAsync.", error.Message);
    }

    [Fact]
    public async Task ExpandDetailsAsync_ShouldThrow_WhenTheGridHasNoDetails()
    {
        var cut = Render(Grid("Trails", _trails));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Grid("Trails").ExpandDetailsAsync("Cedar Flats"));

        Assert.Equal("The grid's rows have no details; give it a DetailTemplate.", error.Message);
    }

    [Fact]
    public async Task Grid_ShouldReadAndDriveOnlyItself_WhenARowsDetailsHoldAGridLikeIt()
    {
        var cut = RenderTrails();
        var trails = cut.Tb().Grid("Trails");
        var stages = cut.Tb().Grid("Stages of Cedar Flats");
        await trails.ExpandDetailsAsync("Cedar Flats");
        await stages.SortAsync("Name", descending: true);
        await stages.Element.QuerySelector("th[data-title=Km] [data-part=sort]")!
            .ClickAsync(new MouseEventArgs { ShiftKey = true });
        await stages.ResizeColumnAsync("Km", 150);

        Assert.Equal(["Name", "Km", "Region"], trails.Columns);
        Assert.Equal("Sum 60", trails.Total("Km"));
        Assert.Equal("Sum 3", stages.Total("Km"));

        await trails.SortAsync("Km", descending: true);
        Assert.Equal([["Cedar Flats", "30", "North"], ["Pine Hollow", "20", "North"]], trails.Rows);

        await trails.ResizeColumnAsync("Km", 200);
        await trails.EditCellAsync("Cedar Flats", "Km", cell => cell.NumberField("Km").EnterAsync("31"));
        Assert.Equal(31, _trails[0].Km);
        Assert.Equal(1, _trails[0].Stages[0].Km);

        await trails.GoToPageAsync(2);
        Assert.Equal([["Eagle Ridge", "10", "South"]], trails.Rows);
        await trails.FilterAsync("Name", "Pine");
        Assert.Equal([["Pine Hollow", "20", "North"]], trails.Rows);
    }

    [Fact]
    public async Task EditCellAsync_ShouldEditTheOuterGridsCell_WhenANestedGridsFormIsOpen()
    {
        var cut = RenderTrails();
        await cut.Tb().Grid("Trails").ExpandDetailsAsync("Cedar Flats");
        await cut.Tb().Grid("Stages of Cedar Flats").EditRowAsync("River path");

        await cut.Tb().Grid("Trails").EditCellAsync("Pine Hollow", "Km",
            cell => cell.NumberField("Km").EnterAsync("21"));

        Assert.Equal(21, _trails[1].Km);
        Assert.Equal(2, _trails[0].Stages[1].Km);
    }

    [Fact]
    public async Task GroupTotals_ShouldLeaveOutANestedGridsGroups_WhenBothGridsGroup()
    {
        var cut = Render(Grid("Trails", _trails, trail => Grid("Stages", trail.Stages, groups: ["Region"]), ["Region"]));

        await cut.Tb().Grid("Trails").ExpandDetailsAsync("Cedar Flats");

        Assert.Equal(["Sum 50", "Sum 10"], cut.Tb().Grid("Trails").GroupTotals("Km"));
        Assert.Equal(["Sum 3"], cut.Tb().Grid("Stages").GroupTotals("Km"));
    }
}
