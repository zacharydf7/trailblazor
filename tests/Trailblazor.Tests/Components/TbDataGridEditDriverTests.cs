using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// The bUnit grid driver's helpers that edit a cell or a row, in each of the grid's edit modes.
public class TbDataGridEditDriverTests : BunitContext
{
    public TbDataGridEditDriverTests()
    {
        this.AddTrailblazor();
        Render<DialogHost>();
    }

    public sealed class Hike
    {
        public int Id { get; init; }

        public string Name { get; set; } = "";

        public int LengthKm { get; set; }

        public string Region { get; init; } = "";
    }

    private readonly List<Hike> _hikes =
    [
        new() { Id = 1, Name = "Pine Hollow", LengthKm = 6, Region = "North" },
        new() { Id = 2, Name = "Eagle Ridge", LengthKm = 14, Region = "South" },
    ];

    private readonly List<GridCellEdit<Hike>> _cellEdits = [];

    private readonly List<GridRowEdit<Hike>> _rowEdits = [];

    private readonly List<GridBatchEdit<Hike>> _batches = [];

    private Func<Task> _saving = () => Task.CompletedTask;

    private string? _refusal;

    [Theory]
    [InlineData(GridEditMode.Cell)]
    [InlineData(GridEditMode.Row)]
    [InlineData(GridEditMode.Form)]
    public async Task EditCellAsync_ShouldSaveTheValueAndRaiseTheEditEvent_WhenGivenEachSavingMode(GridEditMode mode)
    {
        var cut = RenderHikes(mode);

        await cut.Tb().Grid("Hikes").EditCellAsync("Eagle Ridge", "Length (km)",
            cell => cell.NumberField("Length (km)").EnterAsync("15"));

        Assert.Equal("15", cut.Tb().Grid("Hikes").Cell("Eagle Ridge", "Length (km)").TextContent.Trim());
        Assert.Equal(15, mode == GridEditMode.Cell ? Assert.Single(_cellEdits).Value
            : Assert.Single(_rowEdits).Values["LengthKm"]);
    }

    [Fact]
    public async Task EditCellAsync_ShouldKeepTheValueAsAChange_WhenTheGridEditsInBatches()
    {
        var cut = RenderHikes(GridEditMode.Batch);
        var grid = cut.Tb().Grid("Hikes");

        await grid.EditCellAsync("Eagle Ridge", "Name", cell => cell.TextField("Name").EnterAsync("Eagle Loop"));
        await grid.SaveChangesAsync();

        Assert.Equal("Eagle Loop", Assert.Single(Assert.Single(_batches).Changes).Value);
    }

    [Theory]
    [InlineData(GridEditMode.Cell)]
    [InlineData(GridEditMode.Row)]
    [InlineData(GridEditMode.Form)]
    [InlineData(GridEditMode.Batch)]
    public async Task CancelCellEditAsync_ShouldLeaveTheValue_WhenGivenEachMode(GridEditMode mode)
    {
        var cut = RenderHikes(mode);
        var grid = cut.Tb().Grid("Hikes");

        await grid.CancelCellEditAsync("Eagle Ridge", "Name", cell => cell.TextField("Name").EnterAsync("Eagle Loop"));

        Assert.Equal("Eagle Ridge", grid.Cell("Eagle Ridge", "Name").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-part=editor]"));
        Assert.Equal((0, 0), (_cellEdits.Count, _rowEdits.Count));
    }

    [Fact]
    public async Task EditCellAsync_ShouldWaitForTheAppsSave_WhenOnCellEditIsSlow()
    {
        var save = new TaskCompletionSource();
        _saving = () => save.Task;
        var cut = RenderHikes(GridEditMode.Cell);

        var edit = cut.Tb().Grid("Hikes").EditCellAsync("Eagle Ridge", "Length (km)",
            cell => cell.NumberField("Length (km)").EnterAsync("15"));
        Assert.False(edit.IsCompleted);
        Assert.True(cut.Find("[data-part=grid]").HasAttribute("data-saving"));
        save.SetResult();
        await edit;

        Assert.Single(_cellEdits);
        Assert.False(cut.Find("[data-part=grid]").HasAttribute("data-saving"));
    }

    [Theory]
    [InlineData(GridEditMode.Row)]
    [InlineData(GridEditMode.Form)]
    public async Task EditRowAsync_ShouldSaveEveryFieldAndRaiseOnRowEdit_WhenSaved(GridEditMode mode)
    {
        var cut = RenderHikes(mode);

        var edit = await cut.Tb().Grid("Hikes").EditRowAsync("Eagle Ridge");
        await edit.Tb().TextField("Name").EnterAsync("Eagle Loop");
        await edit.Tb().NumberField("Length (km)").EnterAsync("15");
        await edit.SaveAsync();

        Assert.Equal(new Dictionary<string, object?> { ["Name"] = "Eagle Loop", ["LengthKm"] = 15 },
            Assert.Single(_rowEdits).Values);
        Assert.Equal(["Eagle Loop", "15", "South"], cut.Tb().Grid("Hikes").Rows[1]);
    }

    [Theory]
    [InlineData(GridEditMode.Row)]
    [InlineData(GridEditMode.Form)]
    public async Task EditRowAsync_ShouldLeaveTheRow_WhenCanceled(GridEditMode mode)
    {
        var cut = RenderHikes(mode);

        var edit = await cut.Tb().Grid("Hikes").EditRowAsync("Eagle Ridge");
        await edit.Tb().TextField("Name").EnterAsync("Eagle Loop");
        await edit.CancelAsync();

        Assert.Empty(_rowEdits);
        Assert.Equal(["Eagle Ridge", "14", "South"], cut.Tb().Grid("Hikes").Rows[1]);
        await Assert.ThrowsAsync<InvalidOperationException>(edit.SaveAsync);
    }

    [Fact]
    public async Task EditRowAsync_ShouldThrowAndCloseTheCell_WhenTheGridEditsCells()
    {
        var cut = RenderHikes(GridEditMode.Cell);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Grid("Hikes").EditRowAsync("Eagle Ridge"));

        Assert.Contains("EditCellAsync", error.Message);
        Assert.Empty(cut.FindAll("[data-part=editor]"));
    }

    [Fact]
    public async Task EditCellAsync_ShouldThrow_WhenTheCellIsNotEditable()
    {
        var cut = RenderHikes(GridEditMode.Cell);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().Grid("Hikes")
            .EditCellAsync("Eagle Ridge", "Region", _ => Task.CompletedTask));

        Assert.Contains("Editable", error.Message);
    }

    [Theory]
    [InlineData("Enter")]
    [InlineData("Escape")]
    public async Task Edit_ShouldCountItsEndInDataEdits_WhenSavedOrCanceled(string key)
    {
        var cut = RenderHikes(GridEditMode.Cell);
        await cut.Find("tr[data-key='2'] td[data-column=Name]").DoubleClickAsync(new());
        Assert.Equal("0", cut.Find("[data-part=grid]").GetAttribute("data-edits"));

        await cut.Find("[data-part=editor]").TriggerEventAsync("ontbeditkey",
            new Trailblazor.Internal.Events.GridEditKeyEventArgs { Key = key });

        Assert.Equal("1", cut.Find("[data-part=grid]").GetAttribute("data-edits"));
    }

    [Fact]
    public async Task Edit_ShouldCountARefusedSaveInDataEdits_WhenTheAppTurnsItDown()
    {
        _refusal = "The ridge is closed.";
        var cut = RenderHikes(GridEditMode.Cell);

        await cut.Tb().Grid("Hikes").EditCellAsync("Eagle Ridge", "Name",
            cell => cell.TextField("Name").EnterAsync("Eagle Loop"));

        Assert.Equal("1", cut.Find("[data-part=grid]").GetAttribute("data-edits"));
        Assert.Equal("The ridge is closed.", cut.Tb().TextField("Name").Error);
    }

    private IRenderedComponent<TbDataGrid<Hike>> RenderHikes(GridEditMode mode) =>
        Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, _hikes)
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.KeySelector, hike => hike.Id)
            .Add(grid => grid.EditMode, mode)
            .Add(grid => grid.OnCellEdit, async (GridCellEdit<Hike> edit) =>
            {
                await _saving();
                if (_refusal is not null)
                {
                    edit.Error = _refusal;
                    return;
                }

                _cellEdits.Add(edit);
                Apply(edit.Item, edit.Column, edit.Value);
            })
            .Add(grid => grid.OnRowEdit, (GridRowEdit<Hike> row) =>
            {
                _rowEdits.Add(row);
                foreach (var (column, value) in row.Values)
                {
                    Apply(row.Item, column, value);
                }
            })
            .Add(grid => grid.OnBatchSave, (GridBatchEdit<Hike> batch) => _batches.Add(batch))
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Hike, object?>>(0);
                builder.AddComponentParameter(1, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Name));
                builder.AddComponentParameter(2, nameof(TbColumn<Hike, object?>.Editable), true);
                builder.CloseComponent();
                builder.OpenComponent<TbColumn<Hike, object?>>(3);
                builder.AddComponentParameter(4, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.LengthKm));
                builder.AddComponentParameter(5, nameof(TbColumn<Hike, object?>.Title), "Length (km)");
                builder.AddComponentParameter(6, nameof(TbColumn<Hike, object?>.Editable), true);
                builder.CloseComponent();
                builder.OpenComponent<TbColumn<Hike, object?>>(7);
                builder.AddComponentParameter(8, nameof(TbColumn<Hike, object?>.Field), Field(hike => hike.Region));
                builder.CloseComponent();
            })));

    private static void Apply(Hike hike, string column, object? value)
    {
        if (column == "Name")
        {
            hike.Name = (string)value!;
        }
        else
        {
            hike.LengthKm = (int)value!;
        }
    }

    private static Expression<Func<Hike, object?>> Field(Expression<Func<Hike, object?>> field) => field;
}
