using System.IO.Compression;
using System.Xml.Linq;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbDataGridPinnedRowsTests : BunitContext
{
    public TbDataGridPinnedRowsTests()
    {
        this.AddTrailblazor();
    }

    public sealed record Hike(int Id, string Name, int LengthKm);

    private static readonly Hike[] Hikes =
    [
        new(1, "Pine Hollow", 6),
        new(2, "Eagle Ridge", 14),
        new(3, "Cedar Flats", 3),
        new(4, "Summit Gate", 12),
    ];

    private static readonly Hike Target = new(-1, "Target", 10);
    private static readonly Hike Budget = new(-2, "Budget", 40);

    private IRenderedComponent<TbDataGrid<Hike>> RenderHikes(
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Hike>>>? configure = null,
        Action<ComponentParameterCollectionBuilder<TbColumn<Hike, object?>>>? length = null, Hike[]? items = null,
        Hike[]? top = null) =>
        Render<TbDataGrid<Hike>>(parameters =>
        {
            parameters.Add(grid => grid.Items, items ?? Hikes).Add(grid => grid.AriaLabel, "Hikes")
                .Add(grid => grid.KeySelector, hike => hike.Id).Add(grid => grid.PinnedTopItems, top ?? [Target])
                .Add(grid => grid.PinnedBottomItems, [Budget])
                .AddChildContent<TbColumn<Hike, object?>>(column => column.Add(name => name.Field, hike => hike.Name)
                    .Add(name => name.Sortable, true).Add(name => name.Filterable, true))
                .AddChildContent<TbColumn<Hike, object?>>(column =>
                {
                    column.Add(km => km.Field, hike => hike.LengthKm).Add(km => km.Title, "Length");
                    length?.Invoke(column);
                });
            configure?.Invoke(parameters);
        });

    private static List<List<string>> SheetRows(byte[] workbook)
    {
        XNamespace sheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        using var zip = new ZipArchive(new MemoryStream(workbook));
        return [.. XDocument.Load(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open()).Descendants(sheet + "row")
            .Select(row => row.Elements(sheet + "c").Select(cell => cell.Value).ToList())];
    }

    [Fact]
    public void PinnedRows_ShouldShowAboveAndBelowTheRowsWithBlankLeadCells_WhenGiven()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.RowClass, hike => hike.Id < 0 ? "goal" : null));
        var grid = cut.Tb().Grid("Hikes");

        Assert.Equal([["Target", "10"]], grid.PinnedTopRows);
        Assert.Equal([["Budget", "40"]], grid.PinnedBottomRows);
        Assert.Equal(4, grid.RowCount);
        var top = cut.Find("thead > tr:last-child");
        Assert.Equal("pinned-row", top.GetAttribute("data-part"));
        Assert.Equal(["tb-data-grid__pinned-row", "goal"], top.ClassList);
        Assert.Equal("pinned-row", cut.Find("tfoot > tr").GetAttribute("data-part"));
        Assert.Empty(top.QuerySelectorAll("input"));
        Assert.Null(top.GetAttribute("aria-selected"));
        Assert.Equal(cut.FindAll("thead > tr:first-child > th").Count, top.Children.Length);
    }

    [Fact]
    public void PinnedBottomRows_ShouldComeBeforeTheTotals_WhenAColumnHasAnAggregate()
    {
        var cut = RenderHikes(length: column => column.Add(km => km.Aggregate, ColumnAggregate.Sum));

        Assert.Equal(["pinned-row", "totals"], cut.FindAll("tfoot > tr").Select(row => row.GetAttribute("data-part")));
        Assert.Equal("Sum 35", cut.Tb().Grid("Hikes").Total("Length"));
    }

    [Fact]
    public async Task SortAsync_ShouldLeaveThePinnedRowsWhereTheyAre_WhenTheRowsSort()
    {
        var cut = RenderHikes();
        var grid = cut.Tb().Grid("Hikes");

        await grid.SortAsync("Name", descending: true);

        Assert.Equal(["Summit Gate", "Pine Hollow", "Eagle Ridge", "Cedar Flats"], grid.Rows.Select(row => row[0]));
        Assert.Equal([["Target", "10"]], grid.PinnedTopRows);
        Assert.Equal([["Budget", "40"]], grid.PinnedBottomRows);
    }

    [Fact]
    public async Task GoToPageAsync_ShouldShowThePinnedRowsOnEveryPageWithoutCountingThem_WhenTheRowsArePaged()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.PageSize, 3));
        var grid = cut.Tb().Grid("Hikes");

        await grid.GoToPageAsync(2);

        Assert.Equal([["Summit Gate", "12"]], grid.Rows);
        Assert.Equal([["Target", "10"]], grid.PinnedTopRows);
        Assert.Equal([["Budget", "40"]], grid.PinnedBottomRows);
        Assert.Equal((2, "4–4 of 4"), (grid.Page, grid.RangeText));
    }

    [Fact]
    public void Page_ShouldBeTheFirstWithNoRangeText_WhenTheGridHasNoPager()
    {
        var grid = RenderHikes().Tb().Grid("Hikes");

        Assert.Equal((1, null), (grid.Page, grid.RangeText));
    }

    [Fact]
    public async Task FilterAsync_ShouldLeaveThePinnedRowsShown_WhenNoRowMatches()
    {
        var cut = RenderHikes();
        var grid = cut.Tb().Grid("Hikes");

        await grid.FilterAsync("Name", "Budget");

        Assert.Equal(0, grid.RowCount);
        Assert.Equal([["Target", "10"]], grid.PinnedTopRows);
        Assert.Equal([["Budget", "40"]], grid.PinnedBottomRows);
    }

    [Fact]
    public void Virtualize_ShouldNumberThePinnedRowsBetweenTheHeadersTheRowsAndTheTotals_WhenTheGridVirtualizes()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Virtualize, true)
                .Add(grid => grid.Height, "10rem"),
            length => length.Add(km => km.Aggregate, ColumnAggregate.Sum), top: [Target, Budget]);

        // The header and filter rows come first, then two pinned rows, four rows, one pinned row and the totals.
        Assert.Equal("10", cut.Find("table").GetAttribute("aria-rowcount"));
        Assert.Equal(["1", "2", "3", "4"], cut.FindAll("thead > tr").Select(row => row.GetAttribute("aria-rowindex")));
        Assert.Equal("5", cut.Find("tbody tr[data-key='1']").GetAttribute("aria-rowindex"));
        Assert.Equal("8", cut.Find("tbody tr[data-key='4']").GetAttribute("aria-rowindex"));
        Assert.Equal(["9", "10"], cut.FindAll("tfoot > tr").Select(row => row.GetAttribute("aria-rowindex")));
    }

    [Fact]
    public void Virtualize_ShouldNumberTheEmptyRowAfterThePinnedRows_WhenNoRowsAreHeld()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Virtualize, true)
            .Add(grid => grid.Height, "10rem"), items: []);

        Assert.Equal("5", cut.Find("table").GetAttribute("aria-rowcount"));
        Assert.Equal("3", cut.Find("thead > tr[data-part=pinned-row]").GetAttribute("aria-rowindex"));
        Assert.Equal("4", cut.Find("[data-part=empty]").GetAttribute("aria-rowindex"));
        Assert.Equal("5", cut.Find("tfoot > tr").GetAttribute("aria-rowindex"));
    }

    [Fact]
    public void PinnedRows_ShouldLeaveRowIndexesToThePageOrder_WhenTheGridDoesNotVirtualize()
    {
        var cut = RenderHikes();

        Assert.Null(cut.Find("table").GetAttribute("aria-rowcount"));
        Assert.Empty(cut.FindAll("tr[aria-rowindex]"));
    }

    [Fact]
    public async Task SelectAll_ShouldLeaveThePinnedRowsUnselected_WhenEveryRowIsSelected()
    {
        IReadOnlyCollection<Hike>? selected = null;
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItemsChanged, items => selected = items));

        await cut.Find("[data-part=select-all]").ChangeAsync(new ChangeEventArgs { Value = true });

        Assert.Equal(4, selected!.Count);
        Assert.DoesNotContain(Target, selected);
        Assert.Empty(cut.FindAll("[data-part=pinned-row][aria-selected], [data-part=pinned-row] input"));
    }

    [Fact]
    public async Task SelectCellsAsync_ShouldLeaveThePinnedRowsOutOfTheRange_WhenTheRangeCoversEveryRow()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.CellSelection, true));
        var grid = cut.Tb().Grid("Hikes");

        await grid.SelectCellsAsync("Pine Hollow", "Name", "Summit Gate", "Length");

        Assert.Equal(8, cut.FindAll("td[aria-selected=true]").Count);
        Assert.Empty(cut.FindAll("[data-part=pinned-row] td[aria-selected]"));
        Assert.Equal([["Pine Hollow", "6"], ["Eagle Ridge", "14"], ["Cedar Flats", "3"], ["Summit Gate", "12"]],
            grid.SelectedCells);
    }

    [Fact]
    public void PinnedRows_ShouldOfferNoEdit_WhenAColumnIsEditable()
    {
        var cut = RenderHikes(parameters => parameters
                .Add(grid => grid.OnCellEdit, (GridCellEdit<Hike> _) => { }),
            length => length.Add(km => km.Editable, true));

        Assert.NotEmpty(cut.FindAll("tbody td[data-editable]"));
        var pinned = cut.Find("thead [data-part=pinned-row] td[data-column=LengthKm]");
        Assert.False(pinned.HasAttribute("data-editable"));
        Assert.Throws<MissingEventHandlerException>(() => pinned.DoubleClick());
    }

    [Fact]
    public void PinnedRows_ShouldOfferNoDeleteOrClickAndStayOutOfTheGroups_WhenTheGridHasThem()
    {
        var cut = RenderHikes(parameters => parameters
            .Add(grid => grid.OnRowDelete, (GridRowDelete<Hike> _) => { })
            .Add(grid => grid.OnRowClick, (Hike _) => { }).Add(grid => grid.Groups, ["LengthKm"]),
            length => length.Add(km => km.Groupable, true));

        Assert.NotEmpty(cut.FindAll("tbody [data-part=group]"));
        Assert.NotEmpty(cut.FindAll("tbody [data-part=delete]"));
        var pinned = cut.Find("thead [data-part=pinned-row]");
        Assert.Empty(pinned.QuerySelectorAll("[data-part=delete]"));
        Assert.Throws<MissingEventHandlerException>(() => pinned.TriggerEvent("ontbrowclick", new EventArgs()));
        Assert.Equal([["Target", "10"]], cut.Tb().Grid("Hikes").PinnedTopRows);
    }

    [Fact]
    public async Task Export_ShouldLeaveOutThePinnedRows_WhenExportPinnedRowsIsOff()
    {
        var cut = RenderHikes();

        var csv = await cut.InvokeAsync(() => cut.Instance.ExportCsvAsync());
        var sheet = SheetRows(await cut.InvokeAsync(() => cut.Instance.ExportExcelAsync()));
        var pdf = PdfText.TextOf(await cut.InvokeAsync(() => cut.Instance.ExportPdfAsync())).Single();

        Assert.Equal(["Name,Length", "Pine Hollow,6", "Eagle Ridge,14", "Cedar Flats,3", "Summit Gate,12", ""],
            csv.Split("\r\n"));
        Assert.Equal(["Name", "Pine Hollow", "Eagle Ridge", "Cedar Flats", "Summit Gate"], sheet.Select(row => row[0]));
        Assert.DoesNotContain("Target", pdf);
        Assert.DoesNotContain("Budget", pdf);
    }

    [Fact]
    public async Task ExportCsvAsync_ShouldWriteThePinnedTopRowsFirstAndTheBottomRowsLast_WhenExportPinnedRowsIsOn()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.ExportPinnedRows, true)
            .Add(grid => grid.State, new GridState
            {
                Sorts = [new GridSort("Name", SortDirection.Ascending)],
                Filters = [new GridFilter("Name", FilterOperator.Contains, "a")],
            }));

        var shown = await cut.InvokeAsync(() => cut.Instance.ExportCsvAsync());
        var all = await cut.InvokeAsync(() => cut.Instance.ExportCsvAsync(GridExportRows.All));

        Assert.Equal(["Name,Length", "Target,10", "Cedar Flats,3", "Eagle Ridge,14", "Summit Gate,12", "Budget,40", ""],
            shown.Split("\r\n"));
        Assert.Equal(["Name,Length", "Target,10", "Cedar Flats,3", "Eagle Ridge,14", "Pine Hollow,6", "Summit Gate,12",
            "Budget,40", ""], all.Split("\r\n"));
    }

    [Fact]
    public async Task ExportExcelAsync_ShouldWritePinnedRowsAroundTheRowsAndOutOfTheTotals_WhenExportPinnedRowsIsOn()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.ExportPinnedRows, true),
            length => length.Add(km => km.Aggregate, ColumnAggregate.Sum));

        var sheet = SheetRows(await cut.InvokeAsync(() => cut.Instance.ExportExcelAsync()));

        Assert.Equal([["Name", "Length"], ["Target", "10"], ["Pine Hollow", "6"], ["Eagle Ridge", "14"],
            ["Cedar Flats", "3"], ["Summit Gate", "12"], ["Budget", "40"], ["Totals", "35"]], sheet);
    }

    [Fact]
    public async Task ExportPdfAsync_ShouldWritePinnedRowsOutsideTheGroupsAndBeforeTheTotals_WhenExportPinnedRowsIsOn()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.ExportPinnedRows, true)
                .Add(grid => grid.Groups, ["LengthKm"]),
            length => length.Add(km => km.Groupable, true).Add(km => km.Aggregate, ColumnAggregate.Sum),
            items: [Hikes[0], Hikes[2]]);

        var pdf = await cut.InvokeAsync(() => cut.Instance.ExportPdfAsync());

        Assert.Equal(["Hikes", "Name", "Length", "Target", "10", "Length: 3 · Rows: 1", "Cedar Flats", "3",
            "Length: 6 · Rows: 1", "Pine Hollow", "6", "Budget", "40", "Totals", "Sum 9", "1 / 1"],
            PdfText.TextOf(pdf).Single());
    }

    [Fact]
    public async Task ExportCsvAsync_ShouldLeaveOutThePinnedRows_WhenAskedForTheSelectedRows()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.ExportPinnedRows, true)
            .Add(grid => grid.SelectionMode, SelectionMode.Multiple)
            .Add(grid => grid.SelectedItems, new HashSet<Hike> { Hikes[1] }));

        var csv = await cut.InvokeAsync(() => cut.Instance.ExportCsvAsync(GridExportRows.Selected));

        Assert.Equal(["Name,Length", "Eagle Ridge,14", ""], csv.Split("\r\n"));
    }

    [Fact]
    public async Task ExportMenu_ShouldDownloadThePinnedRowsUnlessOnlySelectedRows_WhenExportPinnedRowsIsOn()
    {
        var cut = RenderHikes(parameters => parameters.Add(grid => grid.Exportable, true)
            .Add(grid => grid.ExportPinnedRows, true).Add(grid => grid.SelectionMode, SelectionMode.Multiple));
        var downloads = Services.GetRequiredService<FakeBrowserService>().Downloads;

        cut.FindAll("tbody tr input[type=checkbox]")[1].Change(true);
        await cut.Tb().Menu("Export").ChooseAsync("CSV");
        await cut.Tb().Menu("Export").ChooseAsync("Selected rows only");
        await cut.Tb().Menu("Export").ChooseAsync("CSV");

        Assert.Equal(["﻿Name,Length", "Target,10", "Pine Hollow,6", "Eagle Ridge,14", "Cedar Flats,3",
            "Summit Gate,12", "Budget,40", ""], downloads[0].Text.Split("\r\n"));
        Assert.Equal(["﻿Name,Length", "Eagle Ridge,14", ""], downloads[1].Text.Split("\r\n"));
    }

    [Fact]
    public void PinnedRows_ShouldDrawOnlyTheColumnsInViewWithTheirPins_WhenTheGridVirtualizesColumns()
    {
        var cut = Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, Hikes)
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.KeySelector, hike => hike.Id)
            .Add(grid => grid.VirtualizeColumns, true).Add(grid => grid.PinnedTopItems, [Target])
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Hike, object?>>(0);
                builder.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field),
                    (System.Linq.Expressions.Expression<Func<Hike, object?>>)(hike => hike.Name));
                builder.AddAttribute(2, nameof(TbColumn<Hike, object?>.Pinned), ColumnPin.Start);
                builder.CloseComponent();
                for (var at = 0; at < 30; at++)
                {
                    var sensor = at;
                    builder.OpenComponent<TbTemplateColumn<Hike>>(3);
                    builder.SetKey(sensor);
                    builder.AddAttribute(4, nameof(TbTemplateColumn<Hike>.Id), $"s{sensor}");
                    builder.AddAttribute(5, nameof(TbTemplateColumn<Hike>.CellTemplate),
                        (RenderFragment<Hike>)(hike => cell => cell.AddContent(0, hike.LengthKm + sensor)));
                    builder.CloseComponent();
                }
            })));

        static List<string?> Keys(AngleSharp.Dom.IElement row) =>
            [.. row.Children.Select(cell => cell.GetAttribute("data-column") ?? cell.GetAttribute("data-part"))];
        var pinned = cut.Find("[data-part=pinned-row]");
        Assert.Equal(Keys(cut.Find("tbody > tr")), Keys(pinned));
        Assert.Contains("column-spacer", Keys(pinned));
        Assert.Equal("start", pinned.QuerySelector("td[data-column=Name]")!.GetAttribute("data-pinned"));
        Assert.Equal("Target", pinned.QuerySelector("td[data-column=Name]")!.TextContent.Trim());
    }
}
