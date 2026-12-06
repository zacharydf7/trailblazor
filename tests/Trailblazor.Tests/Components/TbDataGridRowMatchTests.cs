using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// The bUnit grid driver's row matches: by a cell in any column, by a column's cell, and by key.
public class TbDataGridRowMatchTests : BunitContext
{
    public TbDataGridRowMatchTests() => this.AddTrailblazor();

    public sealed class Leg
    {
        public int Id { get; init; }

        public string From { get; set; } = "";

        public string To { get; set; } = "";
    }

    private readonly List<Leg> _legs =
    [
        new() { Id = 1, From = "Oslo", To = "Bergen" },
        new() { Id = 2, From = "Bergen", To = "Oslo" },
        new() { Id = 3, From = "Oslo", To = "Tromsø" },
    ];

    private readonly List<GridCellEdit<Leg>> _edits = [];

    [Fact]
    public void Row_ShouldFindTheRowWhoseColumnHasTheText_WhenGivenAColumn()
    {
        var grid = RenderLegs().Tb().Grid("Legs");

        Assert.Equal("2", grid.Row("To", "Oslo").GetAttribute("data-key"));
    }

    [Fact]
    public void RowByKey_ShouldFindTheRow_WhenRowsShareEveryText()
    {
        var grid = RenderLegs().Tb().Grid("Legs");

        Assert.Equal("Tromsø", grid.RowByKey("3").QuerySelector("td[data-column=To]")!.TextContent.Trim());
    }

    [Theory]
    [InlineData(null, "3 rows have a cell that reads \"Oslo\"; match it by a column's cell or by its key.")]
    [InlineData("From", "2 rows have a From cell that reads \"Oslo\"; match it by a column's cell or by its key.")]
    public void Row_ShouldThrowNamingTheOtherMatches_WhenSeveralRowsMatch(string? column, string message)
    {
        var grid = RenderLegs().Tb().Grid("Legs");

        var error = Assert.Throws<InvalidOperationException>(() => column is null ? grid.Row("Oslo")
            : grid.Row(column, "Oslo"));

        Assert.Equal(message, error.Message);
    }

    [Fact]
    public void RowByKey_ShouldThrow_WhenNoRowHasTheKey()
    {
        var grid = RenderLegs().Tb().Grid("Legs");

        Assert.Equal("No row has the key \"9\".",
            Assert.Throws<InvalidOperationException>(() => grid.RowByKey("9")).Message);
    }

    [Fact]
    public async Task EditCellAsync_ShouldEditTheRowsTheMatchesTellApart_WhenGivenAColumnOrAKey()
    {
        var cut = RenderLegs();
        var grid = cut.Tb().Grid("Legs");

        await grid.EditCellAsync(GridRowMatch.Cell("To", "Oslo"), "From",
            cell => cell.TextField("From").EnterAsync("Bodø"));
        await grid.EditCellAsync(GridRowMatch.Key("3"), "From", cell => cell.TextField("From").EnterAsync("Narvik"));

        Assert.Equal([["Oslo", "Bergen"], ["Bodø", "Oslo"], ["Narvik", "Tromsø"]], grid.Rows);
        Assert.Equal([2, 3], _edits.Select(edit => edit.Item.Id));
    }

    [Fact]
    public async Task EditCellAsync_ShouldFindAndEditARowFarDown_WhenTheGridIsVirtualized()
    {
        _legs.Clear();
        _legs.AddRange(Enumerable.Range(1, 10_000).Select(id => new Leg { Id = id, From = $"Stop {id}", To = "Oslo" }));
        var cut = RenderLegs(virtualize: true);
        var grid = cut.Tb().Grid("Legs");

        await grid.EditCellAsync(GridRowMatch.Cell("From", "Stop 5000"), "To",
            cell => cell.TextField("To").EnterAsync("Bergen"));

        Assert.Equal("Bergen", grid.RowByKey("5000").QuerySelector("td[data-column=To]")!.TextContent.Trim());
        Assert.Equal(5000, Assert.Single(_edits).Item.Id);
    }

    [Fact]
    public async Task EditCellAsync_ShouldWalkBackFromTheTop_WhenTheRowIsAboveTheRowsDrawn()
    {
        _legs.Clear();
        _legs.AddRange(Enumerable.Range(1, 10_000).Select(id => new Leg { Id = id, From = $"Stop {id}", To = "Oslo" }));
        var grid = RenderLegs(virtualize: true).Tb().Grid("Legs");
        await grid.EditCellAsync("Stop 5000", "To", cell => cell.TextField("To").EnterAsync("Bergen"));

        await grid.EditCellAsync("Stop 10", "To", cell => cell.TextField("To").EnterAsync("Narvik"));

        Assert.Equal([5000, 10], _edits.Select(edit => edit.Item.Id));
    }

    private IRenderedComponent<TbDataGrid<Leg>> RenderLegs(bool virtualize = false) =>
        Render<TbDataGrid<Leg>>(parameters => parameters.Add(grid => grid.Items, _legs)
            .Add(grid => grid.AriaLabel, "Legs").Add(grid => grid.KeySelector, leg => leg.Id)
            .Add(grid => grid.Virtualize, virtualize).Add(grid => grid.Height, virtualize ? "20rem" : null)
            .Add(grid => grid.OnCellEdit, (GridCellEdit<Leg> edit) =>
            {
                _edits.Add(edit);
                if (edit.Column == "From")
                {
                    edit.Item.From = (string)edit.Value!;
                }
                else
                {
                    edit.Item.To = (string)edit.Value!;
                }
            })
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Leg, object?>>(0);
                builder.AddComponentParameter(1, nameof(TbColumn<Leg, object?>.Field), Field(leg => leg.From));
                builder.AddComponentParameter(2, nameof(TbColumn<Leg, object?>.Editable), true);
                builder.CloseComponent();
                builder.OpenComponent<TbColumn<Leg, object?>>(3);
                builder.AddComponentParameter(4, nameof(TbColumn<Leg, object?>.Field), Field(leg => leg.To));
                builder.AddComponentParameter(5, nameof(TbColumn<Leg, object?>.Editable), true);
                builder.CloseComponent();
            })));

    private static Expression<Func<Leg, object?>> Field(Expression<Func<Leg, object?>> field) => field;
}
