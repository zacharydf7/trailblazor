using System.Diagnostics.Metrics;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// Ctrl+Z and Ctrl+Y over the changes of a grid that edits in batches, and Ctrl+D over a range of its cells.
public class TbDataGridUndoTests : BunitContext
{
    public TbDataGridUndoTests()
    {
        this.AddTrailblazor();
    }

    public sealed class Gear(int id, string name, decimal price)
    {
        public int Id { get; } = id;

        public string Name { get; set; } = name;

        public decimal Price { get; set; } = price;

        public string Maker => "Northwind";
    }

    private readonly List<Gear> _gear = [new(1, "Tent", 100), new(2, "Stove", 40), new(3, "Lantern", 25)];

    private readonly List<GridBatchEdit<Gear>> _saved = [];

    private int _nextId = 4;

    // When set, the save handler waits on it, as one sending the changes to a server would.
    private TaskCompletionSource? _server;

    private IRenderedComponent<TbDataGrid<Gear>> RenderGear(Func<Gear, object?, string?>? validatePrice = null,
        string? telemetryName = null, int? pageSize = null) =>
        Render<TbDataGrid<Gear>>(parameters => parameters.Add(grid => grid.Items, _gear)
            .Add(grid => grid.PageSize, pageSize).Add(grid => grid.AriaLabel, "Gear")
            .Add(grid => grid.KeySelector, gear => gear.Id)
            .Add(grid => grid.EditMode, GridEditMode.Batch).Add(grid => grid.CellSelection, true)
            .Add(grid => grid.Deletable, true).Add(grid => grid.NewItem, () => new Gear(_nextId++, "", 1))
            .Add(grid => grid.TelemetryName, telemetryName)
            .Add(grid => grid.OnBatchSave, async (GridBatchEdit<Gear> batch) =>
            {
                _saved.Add(batch);
                if (_server is not null)
                {
                    await _server.Task;
                }

                foreach (var change in batch.Changes.Where(change => change.Column == "Price"))
                {
                    change.Item.Price = (decimal)change.Value!;
                }
            })
            .AddChildContent<TbColumn<Gear, object?>>(column => column.Add(name => name.Field, gear => gear.Name)
                .Add(name => name.Editable, true))
            .AddChildContent<TbColumn<Gear, object?>>(column => column.Add(maker => maker.Field, gear => gear.Maker))
            .AddChildContent<TbColumn<Gear, object?>>(column => column.Add(price => price.Field, gear => gear.Price)
                .Add(price => price.Editable, true).Add(price => price.Validate, validatePrice)));

    private static string Price(IRenderedComponent<TbDataGrid<Gear>> cut, int id) =>
        cut.Find($"tr[data-key='{id}'] td[data-column=Price]").TextContent.Trim();

    private static string Count(IRenderedComponent<TbDataGrid<Gear>> cut) =>
        cut.Find("[data-part=change-count]").TextContent.Trim();

    private static IReadOnlyList<string> Spoken(IRenderedComponent<AnnouncerHost> host) =>
        [.. host.FindAll("[role=status] p, [role=alert] p").Select(p => p.TextContent)];

    private static Task EditPriceAsync(TbGridDriver grid, string row, string price) =>
        grid.EditCellAsync(row, "Price", cell => cell.NumberField("Price").EnterAsync(price));

    [Fact]
    public async Task UndoAsync_ShouldRestoreTheValueAndTheCountAndSaySo_WhenAnEditIsUndone()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderGear();
        var grid = cut.Tb().Grid("Gear");
        await EditPriceAsync(grid, "Tent", "120");
        Assert.Equal("Unsaved changes: 1", Count(cut));

        await grid.UndoAsync();

        Assert.Equal("100", Price(cut, 1));
        Assert.Equal("Unsaved changes: 0", Count(cut));
        host.WaitForAssertion(() => Assert.Contains("Undid the change to Price in Tent", Spoken(host)));
    }

    [Fact]
    public async Task RedoAsync_ShouldPutTheChangeBackAndSaySo_WhenAnUndoneEditIsRedone()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderGear();
        var grid = cut.Tb().Grid("Gear");
        await EditPriceAsync(grid, "Tent", "120");
        await grid.UndoAsync();

        await grid.RedoAsync();

        Assert.Equal("120", Price(cut, 1));
        Assert.Equal("Unsaved changes: 1", Count(cut));
        host.WaitForAssertion(() => Assert.Contains("Redid the change to Price in Tent", Spoken(host)));
    }

    [Fact]
    public async Task UndoAsync_ShouldGoBackOneStepAtATime_WhenSeveralEditsWereMade()
    {
        var cut = RenderGear();
        var grid = cut.Tb().Grid("Gear");
        await EditPriceAsync(grid, "Tent", "120");
        await EditPriceAsync(grid, "Tent", "130");
        await EditPriceAsync(grid, "Stove", "45");

        await grid.UndoAsync();
        Assert.Equal(["130", "40"], [Price(cut, 1), Price(cut, 2)]);
        await grid.UndoAsync();

        Assert.Equal(["120", "40"], [Price(cut, 1), Price(cut, 2)]);
        Assert.Equal("Unsaved changes: 1", Count(cut));
    }

    [Fact]
    public async Task UndoAsync_ShouldUndoAPasteAsOneStep_WhenItChangedSeveralCells()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderGear();
        var grid = cut.Tb().Grid("Gear");
        await grid.PasteAsync("Tent", "Name", "Tarp\tAcme\t80\nPot\tAcme\t15");
        Assert.Equal("Unsaved changes: 4", Count(cut));

        await grid.UndoAsync();

        Assert.Equal([["Tent", "Northwind", "100"], ["Stove", "Northwind", "40"], ["Lantern", "Northwind", "25"]],
            grid.Rows);
        Assert.Equal("Unsaved changes: 0", Count(cut));
        host.WaitForAssertion(() => Assert.Contains("Undid the change to 4 cells", Spoken(host)));
    }

    [Fact]
    public async Task RedoAsync_ShouldDoNothing_WhenANewChangeFollowsTheUndo()
    {
        var cut = RenderGear();
        var grid = cut.Tb().Grid("Gear");
        await EditPriceAsync(grid, "Tent", "120");
        await grid.UndoAsync();
        await EditPriceAsync(grid, "Stove", "45");

        await grid.RedoAsync();

        Assert.Equal(["100", "45"], [Price(cut, 1), Price(cut, 2)]);
        Assert.Equal("Unsaved changes: 1", Count(cut));
    }

    [Fact]
    public async Task UndoAsync_ShouldDoNothing_WhenTheChangesWereSaved()
    {
        var cut = RenderGear();
        var grid = cut.Tb().Grid("Gear");
        await EditPriceAsync(grid, "Tent", "120");
        await grid.SaveChangesAsync();

        await grid.UndoAsync();

        Assert.Equal("120", Price(cut, 1));
        Assert.Equal("Unsaved changes: 0", Count(cut));
    }

    [Fact]
    public async Task RedoAsync_ShouldDoNothing_WhenTheChangesWereDiscarded()
    {
        var cut = RenderGear();
        var grid = cut.Tb().Grid("Gear");
        await EditPriceAsync(grid, "Tent", "120");
        await EditPriceAsync(grid, "Stove", "45");
        await grid.UndoAsync();
        await grid.DiscardChangesAsync();

        await grid.RedoAsync();
        await grid.UndoAsync();

        Assert.Equal(["100", "40"], [Price(cut, 1), Price(cut, 2)]);
        Assert.Equal("Unsaved changes: 0", Count(cut));
    }

    [Fact]
    public async Task UndoAsync_ShouldLeaveOutTheCellsOfARowAddedAndRemoved_WhenTheRowIsGone()
    {
        var cut = RenderGear();
        var grid = cut.Tb().Grid("Gear");
        await EditPriceAsync(grid, "Stove", "45");
        await grid.AddRowAsync();
        await cut.Find("tr[data-new] td[data-column=Name] input").InputAsync(new ChangeEventArgs { Value = "Tarp" });
        await cut.Find("[data-part=editor]").TriggerEventAsync("ontbeditkey",
            new GridEditKeyEventArgs { Key = "Enter" });
        await grid.DeleteRowAsync("Tarp");

        await grid.UndoAsync();

        Assert.Equal("40", Price(cut, 2));
        Assert.Equal("Unsaved changes: 0", Count(cut));
        Assert.Empty(cut.FindAll("tr[data-new]"));
    }

    [Fact]
    public async Task UndoAsync_ShouldTakeBackAnEditMadeWhileTheBatchWasSaved_WhenTheSaveHasFinished()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderGear();
        var grid = cut.Tb().Grid("Gear");
        await EditPriceAsync(grid, "Tent", "120");
        _server = new();
        var save = cut.InvokeAsync(cut.Instance.SaveChangesAsync);
        await EditPriceAsync(grid, "Stove", "45");
        _server.SetResult();
        await save;
        Assert.Equal("Unsaved changes: 1", Count(cut));

        await grid.UndoAsync();

        Assert.Equal(["120", "40"], [Price(cut, 1), Price(cut, 2)]);
        Assert.Equal("Unsaved changes: 0", Count(cut));
        host.WaitForAssertion(() => Assert.Contains("Undid the change to Price in Stove", Spoken(host)));
        await grid.UndoAsync();
        Assert.Equal("120", Price(cut, 1));
    }

    [Fact]
    public async Task RedoAsync_ShouldKeepTheChangeOnTheReloadedItem_WhenItsRowIsOnAnotherPage()
    {
        var cut = RenderGear(pageSize: 2);
        var grid = cut.Tb().Grid("Gear");
        await EditPriceAsync(grid, "Tent", "120");
        await grid.UndoAsync();
        List<Gear> reloaded = [new(1, "Tent", 100), new(2, "Stove", 40), new(3, "Lantern", 25)];
        cut.Render(parameters => parameters.Add(grid => grid.Items, reloaded));
        await grid.GoToPageAsync(2);

        await grid.RedoAsync();
        await grid.SaveChangesAsync();

        Assert.Same(reloaded[0], _saved.Single().Changes.Single().Item);
    }

    [Fact]
    public async Task Helpers_ShouldThrow_WhenACellsEditIsOpen()
    {
        var cut = RenderGear();
        var grid = cut.Tb().Grid("Gear");
        await grid.SelectCellsAsync("Tent", "Price", "Stove", "Price");
        await cut.Find("tr[data-key='1'] td[data-column=Name]").DoubleClickAsync(new());

        await Assert.ThrowsAsync<InvalidOperationException>(grid.UndoAsync);
        await Assert.ThrowsAsync<InvalidOperationException>(grid.RedoAsync);
        await Assert.ThrowsAsync<InvalidOperationException>(grid.FillDownAsync);
    }

    [Fact]
    public async Task UndoAsync_ShouldThrow_WhenTheGridDoesntEditInBatches()
    {
        var cut = Render<TbDataGrid<Gear>>(parameters => parameters.Add(grid => grid.Items, _gear)
            .Add(grid => grid.AriaLabel, "Gear")
            .AddChildContent<TbColumn<Gear, object?>>(column => column.Add(name => name.Field, gear => gear.Name)
                .Add(name => name.Editable, true)));

        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().Grid("Gear").UndoAsync());
    }

    [Fact]
    public async Task FillDownAsync_ShouldCopyTheFirstRowDownTheRangeAndSaySo_WhenARangeIsSelected()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderGear();
        var grid = cut.Tb().Grid("Gear");
        await EditPriceAsync(grid, "Tent", "90");
        await grid.SelectCellsAsync("Tent", "Maker", "Lantern", "Price");

        await grid.FillDownAsync();

        Assert.Equal(["90", "90", "90"], [Price(cut, 1), Price(cut, 2), Price(cut, 3)]);
        Assert.Equal("Unsaved changes: 3", Count(cut));
        host.WaitForAssertion(() => Assert.Contains("Cells filled: 2", Spoken(host)));
        await grid.SaveChangesAsync();
        Assert.Equal(["1 Price 90", "2 Price 90", "3 Price 90"], _saved.Single().Changes
            .Select(change => $"{change.Item.Id} {change.Column} {change.Value}"));
    }

    [Fact]
    public async Task FillDownAsync_ShouldKeepNothingAndSaySo_WhenOneCellFailsItsCheck()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderGear((gear, price) => gear.Name == "Lantern" && (decimal)price! > 50
            ? "A lantern costs at most 50." : null);
        var grid = cut.Tb().Grid("Gear");
        await grid.SelectCellsAsync("Tent", "Price", "Lantern", "Price");

        await grid.FillDownAsync();

        Assert.Equal(["100", "40", "25"], [Price(cut, 1), Price(cut, 2), Price(cut, 3)]);
        Assert.Equal("Unsaved changes: 0", Count(cut));
        host.WaitForAssertion(() => Assert.Contains("Nothing was filled: A lantern costs at most 50.",
            host.Find("[role=alert]").TextContent));
    }

    [Fact]
    public async Task FillDownAsync_ShouldLeaveARowMarkedDeletedAlone_WhenTheRangeCoversIt()
    {
        var cut = RenderGear();
        var grid = cut.Tb().Grid("Gear");
        await grid.DeleteRowAsync("Stove");
        await grid.SelectCellsAsync("Tent", "Price", "Lantern", "Price");

        await grid.FillDownAsync();

        Assert.Equal(["100", "40", "100"], [Price(cut, 1), Price(cut, 2), Price(cut, 3)]);
    }

    [Fact]
    public async Task UndoAsync_ShouldUndoAFillAsOneStep_WhenItFilledSeveralCells()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderGear();
        var grid = cut.Tb().Grid("Gear");
        await grid.SelectCellsAsync("Tent", "Price", "Lantern", "Price");
        await grid.FillDownAsync();

        await grid.UndoAsync();

        Assert.Equal(["100", "40", "25"], [Price(cut, 1), Price(cut, 2), Price(cut, 3)]);
        Assert.Equal("Unsaved changes: 0", Count(cut));
        host.WaitForAssertion(() => Assert.Contains("Undid the change to 2 cells", Spoken(host)));
    }

    [Fact]
    public async Task FillDownAsync_ShouldThrow_WhenNoRangeIsSelected()
    {
        var cut = RenderGear();

        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().Grid("Gear").FillDownAsync());
    }

    [Fact]
    public async Task Labels_ShouldWordWhatUndoRedoAndFillDownSay_WhenGiven()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderGear();
        cut.Render(parameters => parameters.Add(grid => grid.Labels, new DataGridLabels
        {
            Undid = "Back: {0} of {1}",
            Redid = "Again: {0} of {1}",
            UndidCells = "Back: {0}",
            Filled = "Copied down: {0}",
        }));
        var grid = cut.Tb().Grid("Gear");
        await EditPriceAsync(grid, "Tent", "120");
        await grid.UndoAsync();
        await grid.RedoAsync();
        await grid.SelectCellsAsync("Tent", "Price", "Lantern", "Price");
        await grid.FillDownAsync();
        await grid.UndoAsync();

        host.WaitForAssertion(() => Assert.Equal(["Back: Price of Tent", "Again: Price of Tent", "Copied down: 2",
            "Back: 2"], Spoken(host)));
    }

    [Fact]
    public async Task Labels_ShouldWordARedoOfSeveralCellsAFailedFillAndAPasteOfSeveralCells_WhenGiven()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderGear((gear, price) => gear.Name == "Lantern" && (decimal)price! > 50 ? "Too dear." : null);
        cut.Render(parameters => parameters.Add(grid => grid.Labels,
            new DataGridLabels { RedidCells = "Again: {0}", FillRejected = "Not filled: {0}" }));
        var prices = Render<TbDataGrid<Gear>>(parameters => parameters.Add(grid => grid.Items, _gear)
            .Add(grid => grid.AriaLabel, "Prices").Add(grid => grid.KeySelector, gear => gear.Id)
            .Add(grid => grid.OnCellEdit, (GridCellEdit<Gear> _) => { })
            .Add(grid => grid.Labels, new DataGridLabels { PasteRejected = "Not pasted: {0}", PasteOneCell = "One." })
            .AddChildContent<TbColumn<Gear, object?>>(column => column.Add(name => name.Field, gear => gear.Name)
                .Add(name => name.Editable, true)));
        var grid = cut.Tb().Grid("Gear");
        await grid.SelectCellsAsync("Tent", "Price", "Lantern", "Price");
        await grid.FillDownAsync();
        await grid.SelectCellsAsync("Tent", "Name", "Lantern", "Name");
        await grid.FillDownAsync();
        await grid.UndoAsync();

        await grid.RedoAsync();
        await prices.Tb().Grid("Prices").PasteAsync("Tent", "Name", "Tarp\tPot");

        host.WaitForAssertion(() =>
        {
            Assert.Contains("Again: 2", Spoken(host));
            Assert.Contains("Not filled: Too dear.", Spoken(host));
            Assert.Contains("Not pasted: One.", Spoken(host));
        });
    }

    [Fact]
    public async Task TelemetryName_ShouldCountEachUndoRedoAndFillDown_WhenGiven()
    {
        var meters = Services.GetRequiredService<IMeterFactory>();
        using var used = new MetricCollector<long>(meters, "Trailblazor", "trailblazor.control.used");
        var cut = RenderGear(telemetryName: "gear");
        var grid = cut.Tb().Grid("Gear");
        await grid.SelectCellsAsync("Tent", "Price", "Stove", "Price");

        await grid.FillDownAsync();
        await grid.UndoAsync();
        await grid.RedoAsync();

        Assert.Equal(["fill_down", "undo", "redo"], used.GetMeasurementSnapshot()
            .Where(measurement => Equals(measurement.Tags["trailblazor.telemetry_name"], "gear"))
            .Select(measurement => measurement.Tags["trailblazor.action"]));
    }
}
