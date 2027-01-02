using System.Diagnostics.Metrics;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Trailblazor.Internal.Events;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// Cells pasted into a grid that edits in batches, such as rows copied from a spreadsheet, or one value pasted into a
// grid that edits a cell at a time.
public class TbDataGridPasteTests : BunitContext
{
    public TbDataGridPasteTests()
    {
        this.AddTrailblazor();
    }

    public enum Difficulty
    {
        Easy,
        Hard,
    }

    public sealed class Hike(int id, string name, int lengthKm)
    {
        public int Id { get; } = id;

        public string Name { get; set; } = name;

        public int LengthKm { get; set; } = lengthKm;

        public Difficulty Difficulty { get; set; }

        public string Region => "North";
    }

    private readonly List<Hike> _hikes = [new(1, "Pine Hollow", 6), new(2, "Eagle Ridge", 14), new(3, "Cedar Loop", 3)];

    private readonly List<GridBatchEdit<Hike>> _saved = [];

    private IRenderedComponent<TbDataGrid<Hike>> RenderHikes(GridEditMode mode = GridEditMode.Batch) =>
        Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, _hikes)
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.KeySelector, hike => hike.Id)
            .Add(grid => grid.EditMode, mode).Add(grid => grid.CellSelection, true)
            .Add(grid => grid.OnBatchSave, (GridBatchEdit<Hike> batch) => _saved.Add(batch))
            .AddChildContent<TbColumn<Hike, object?>>(column => column.Add(name => name.Field, hike => hike.Name)
                .Add(name => name.Editable, true))
            .AddChildContent<TbColumn<Hike, object?>>(column => column.Add(region => region.Field, hike => hike.Region))
            .AddChildContent<TbColumn<Hike, object?>>(column => column.Add(length => length.Field,
                hike => hike.LengthKm)
                .Add(length => length.Editable, true))
            .AddChildContent<TbColumn<Hike, object?>>(column => column.Add(level => level.Field,
                hike => hike.Difficulty)
                .Add(level => level.Editable, true)));

    private async Task<List<string>> SavedAsync(IRenderedComponent<TbDataGrid<Hike>> cut)
    {
        await cut.InvokeAsync(cut.Instance.SaveChangesAsync);
        return [.. _saved.SelectMany(batch => batch.Changes).Select(change => $"{change.Item.Id} {change.Column} "
            + $"{change.Value}")];
    }

    [Fact]
    public async Task PasteAsync_ShouldKeepEachCellAsAChangeAndSkipReadOnlyColumns_WhenRowsComeFromASpreadsheet()
    {
        var cut = RenderHikes();

        await cut.Tb().Grid("Hikes").PasteAsync("Pine Hollow", "Name", "Pine Top\tSouth\t7\nEagle Bend\tEast\t15\r\n");

        Assert.Equal(["1 Name Pine Top", "1 LengthKm 7", "2 Name Eagle Bend", "2 LengthKm 15"], await SavedAsync(cut));
    }

    [Fact]
    public async Task Paste_ShouldReadTheTextAsOne_WhenItComesInParts()
    {
        var cut = RenderHikes();
        Task SendAsync(string text, bool continues) => cut.Find("table").TriggerEventAsync("ontbcellspaste",
            new CellsPasteEventArgs { Row = "1", Column = "Name", Text = text, Continues = continues });

        await SendAsync("Pine T", continues: true);
        await SendAsync("op\tSouth\t1", continues: true);
        await SendAsync("7\nEagle Bend", continues: false);
        // The next paste starts afresh.
        await SendAsync("Pine End", continues: false);

        Assert.Equal(["1 Name Pine End", "1 LengthKm 17", "2 Name Eagle Bend"], await SavedAsync(cut));
    }

    [Fact]
    public async Task PasteAsync_ShouldStopAtTheLastRowAndColumn_WhenThePasteRunsPastThem()
    {
        var cut = RenderHikes();

        await cut.Tb().Grid("Hikes").PasteAsync("Cedar Loop", "Length km", "4\thard\tmore\n5\teasy");

        Assert.Equal(["3 LengthKm 4", "3 Difficulty Hard"], await SavedAsync(cut));
    }

    [Fact]
    public async Task PasteAsync_ShouldFillTheRange_WhenOneValueIsPastedOverIt()
    {
        var cut = RenderHikes();
        var grid = cut.Tb().Grid("Hikes");
        await grid.SelectCellsAsync("Pine Hollow", "Length km", "Eagle Ridge", "Length km");

        await grid.PasteAsync("Pine Hollow", "Length km", "9");

        Assert.Equal(["1 LengthKm 9", "2 LengthKm 9"], await SavedAsync(cut));
    }

    [Fact]
    public async Task PasteAsync_ShouldKeepNothingAndSaySo_WhenACellCantHoldItsValue()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderHikes();

        await cut.Tb().Grid("Hikes").PasteAsync("Pine Hollow", "Name", "Pine Top\tSouth\tfar\nEagle Bend\tEast\t15");

        Assert.Empty(await SavedAsync(cut));
        host.WaitForAssertion(() => Assert.Contains("Nothing was pasted: Length km can't hold that value.",
            host.Find("[role=alert]").TextContent));
    }

    [Fact]
    public async Task PasteAsync_ShouldThrow_WhenTheGridEditsByRow()
    {
        var cut = RenderHikes(GridEditMode.Row);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            cut.Tb().Grid("Hikes").PasteAsync("Pine Hollow", "Name", "Pine Top"));
    }

    private readonly List<GridCellEdit<Hike>> _edits = [];

    // A grid that edits a cell at a time, whose handler turns down any length over 50.
    private IRenderedComponent<TbDataGrid<Hike>> RenderCellEdits(string? telemetryName = null) =>
        Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, _hikes)
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.KeySelector, hike => hike.Id)
            .Add(grid => grid.TelemetryName, telemetryName)
            .Add(grid => grid.OnCellEdit, (GridCellEdit<Hike> edit) =>
            {
                _edits.Add(edit);
                edit.Error = edit.Value is > 50 ? "No hike here is that long." : null;
            })
            .AddChildContent<TbColumn<Hike, object?>>(column => column.Add(name => name.Field, hike => hike.Name)
                .Add(name => name.Editable, true))
            .AddChildContent<TbColumn<Hike, object?>>(column => column.Add(length => length.Field,
                hike => hike.LengthKm)
                .Add(length => length.Editable, true)));

    [Fact]
    public async Task PasteAsync_ShouldSaveTheCellThroughOnCellEditAndSaySo_WhenTheGridEditsACellAtATime()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderCellEdits();

        await cut.Tb().Grid("Hikes").PasteAsync("Eagle Ridge", "Length km", "15\r\n");

        Assert.Equal(["2 LengthKm 15"], _edits.Select(edit => $"{edit.Item.Id} {edit.Column} {edit.Value}"));
        Assert.Empty(cut.FindAll("[data-part=editor]"));
        host.WaitForAssertion(() => Assert.Contains("Cells pasted: 1", host.Find("[role=status]").TextContent));
    }

    [Fact]
    public async Task PasteAsync_ShouldLeaveTheCellOpenShowingWhy_WhenOnCellEditTurnsThePastedValueDown()
    {
        var cut = RenderCellEdits();

        await cut.Tb().Grid("Hikes").PasteAsync("Eagle Ridge", "Length km", "70");

        Assert.Single(_edits);
        var editor = cut.Find("tr[data-key='2'] td[data-column=LengthKm] [data-part=editor]");
        Assert.Equal("70", editor.QuerySelector("input")!.GetAttribute("value"));
        Assert.Contains("No hike here is that long.", editor.TextContent);
    }

    [Fact]
    public async Task PasteAsync_ShouldPasteNothingAndSaySo_WhenACellAtATimeGridIsGivenSeveralCells()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderCellEdits();

        await cut.Tb().Grid("Hikes").PasteAsync("Eagle Ridge", "Name", "Eagle Bend\t15");

        Assert.Empty(_edits);
        host.WaitForAssertion(() => Assert.Contains("Nothing was pasted: Paste one cell at a time.",
            host.Find("[role=alert]").TextContent));
    }

    [Fact]
    public async Task PasteAsync_ShouldPasteNothingAndSaySo_WhenTheCellCantReadTheText()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderCellEdits();

        await cut.Tb().Grid("Hikes").PasteAsync("Eagle Ridge", "Length km", "far");

        Assert.Empty(_edits);
        Assert.Empty(cut.FindAll("[data-part=editor]"));
        host.WaitForAssertion(() => Assert.Contains("Nothing was pasted: Length km can't hold that value.",
            host.Find("[role=alert]").TextContent));
    }

    [Fact]
    public async Task TelemetryName_ShouldCountAPasteAndThenAnEdit_WhenTheGridEditsACellAtATime()
    {
        var meters = Services.GetRequiredService<IMeterFactory>();
        using var used = new MetricCollector<long>(meters, "Trailblazor", "trailblazor.control.used");
        var cut = RenderCellEdits(telemetryName: "hikes");

        await cut.Tb().Grid("Hikes").PasteAsync("Eagle Ridge", "Length km", "15");

        Assert.Equal(["paste", "edit"], used.GetMeasurementSnapshot()
            .Where(measurement => Equals(measurement.Tags["trailblazor.telemetry_name"], "hikes"))
            .Select(measurement => measurement.Tags["trailblazor.action"]));
    }
}
