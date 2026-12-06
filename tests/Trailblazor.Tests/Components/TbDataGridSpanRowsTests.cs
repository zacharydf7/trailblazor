using System.IO.Compression;
using System.Xml.Linq;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// A column's SpanRows merges equal values in rows next to each other into one cell.
public class TbDataGridSpanRowsTests : BunitContext
{
    public TbDataGridSpanRowsTests()
    {
        this.AddTrailblazor();
    }

    public sealed record Trail(int Id, string Name, string? Region, int LengthKm, string Grade = "Easy");

    private static readonly Trail[] Trails =
    [
        new(1, "Pine Hollow", "North", 6),
        new(2, "Eagle Ridge", "North", 14, "Hard"),
        new(3, "Cedar Flats", "North", 3),
        new(4, "Summit Gate", "South", 12, "Hard"),
        new(5, "Fern Loop", "South", 5),
        new(6, "Lake Path", "West", 8),
    ];

    private IRenderedComponent<TbDataGrid<Trail>> RenderTrails(
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Trail>>>? configure = null, Trail[]? items = null,
        bool spanRows = true, bool regionEditable = false, bool nameEditable = false) =>
        Render<TbDataGrid<Trail>>(parameters =>
        {
            parameters.Add(grid => grid.Items, items ?? Trails).Add(grid => grid.AriaLabel, "Trails")
                .Add(grid => grid.KeySelector, trail => trail.Id)
                .AddChildContent<TbColumn<Trail, object?>>(column => column.Add(place => place.Field,
                    trail => trail.Region)
                    .Add(place => place.SpanRows, spanRows).Add(place => place.Sortable, true)
                    .Add(place => place.Editable, regionEditable))
                .AddChildContent<TbColumn<Trail, object?>>(column => column.Add(name => name.Field, trail => trail.Name)
                    .Add(name => name.Sortable, true).Add(name => name.Filterable, true)
                    .Add(name => name.Editable, nameEditable))
                .AddChildContent<TbColumn<Trail, object?>>(column => column.Add(km => km.Field, trail => trail.LengthKm)
                    .Add(km => km.Title, "Length"))
                .AddChildContent<TbColumn<Trail, object?>>(column => column.Add(grade => grade.Field,
                    trail => trail.Grade)
                    .Add(grade => grade.Groupable, true));
            configure?.Invoke(parameters);
        });

    private static IElement? RegionCell(IRenderedComponent<TbDataGrid<Trail>> cut, int id) =>
        cut.Find($"tbody tr[data-key='{id}']").QuerySelector(":scope > td[data-column=Region]");

    // Each row's Region cell as the rows it spans, 0 where a merged cell above covers it.
    private static List<int> Spans(IRenderedComponent<TbDataGrid<Trail>> cut) =>
        [.. cut.FindAll("tbody tr[data-part=row]").Select(row => row.QuerySelector(":scope > td[data-column=Region]")
            is { } cell ? int.Parse(cell.GetAttribute("rowspan") ?? "1") : 0)];

    [Fact]
    public void SpanRows_ShouldMergeEqualValuesIntoTheFirstRowsCell_WhenRowsNextToEachOtherShareThem()
    {
        var cut = RenderTrails();

        var north = RegionCell(cut, 1)!;
        Assert.Equal(("3", "3", "merged-cell"),
            (north.GetAttribute("rowspan"), north.GetAttribute("aria-rowspan"), north.GetAttribute("data-part")));
        Assert.Contains("tb-data-grid__cell--merged", north.ClassList);
        Assert.Equal([3, 0, 0, 2, 0, 1], Spans(cut));
        var west = RegionCell(cut, 6)!;
        Assert.Equal((null, null, null),
            (west.GetAttribute("rowspan"), west.GetAttribute("aria-rowspan"), west.GetAttribute("data-part")));
        Assert.DoesNotContain("tb-data-grid__cell--merged", west.ClassList);
    }

    [Fact]
    public void SpanRows_ShouldGiveEveryCellItsColumnIndex_WhenARowLeavesOutACoveredCell()
    {
        var cut = RenderTrails(parameters => parameters.Add(grid => grid.SelectionMode, SelectionMode.Multiple));

        var covered = cut.Find("tbody tr[data-key='2']");
        Assert.Equal(["Name", "LengthKm", "Grade"],
            covered.QuerySelectorAll("td[data-column]").Select(cell => cell.GetAttribute("data-column")));
        Assert.Equal(["3", "4", "5"],
            covered.QuerySelectorAll("td[data-column]").Select(cell => cell.GetAttribute("aria-colindex")));
        Assert.Equal(["2", "3", "4", "5"],
            cut.FindAll("thead th[data-column]").Select(header => header.GetAttribute("aria-colindex")));
        Assert.Equal("2", RegionCell(cut, 1)!.GetAttribute("aria-colindex"));
    }

    [Fact]
    public void SpanRows_ShouldLeaveColumnIndexesOut_WhenNoColumnMerges()
    {
        var cut = RenderTrails(spanRows: false);

        Assert.All(cut.FindAll("td[data-column], th[data-column]"),
            cell => Assert.Null(cell.GetAttribute("aria-colindex")));
        Assert.All(cut.FindAll("td[data-column]"), cell => Assert.Null(cell.GetAttribute("rowspan")));
    }

    [Fact]
    public void SpanRows_ShouldMergeEachColumnOnItsOwn_WhenTwoColumnsNextToEachOtherMerge()
    {
        Trail[] items =
        [
            new(1, "Pine Hollow", "North", 6), new(2, "Eagle Ridge", "North", 14),
            new(3, "Cedar Flats", "North", 3, "Hard"), new(4, "Summit Gate", "South", 12, "Hard"),
            new(5, "Fern Loop", "South", 5, "Hard"),
        ];
        var cut = Render<TbDataGrid<Trail>>(parameters => parameters.Add(grid => grid.Items, items)
            .Add(grid => grid.AriaLabel, "Trails").Add(grid => grid.KeySelector, trail => trail.Id)
            .AddChildContent<TbColumn<Trail, object?>>(column => column.Add(place => place.Field, trail => trail.Region)
                .Add(place => place.SpanRows, true))
            .AddChildContent<TbColumn<Trail, object?>>(column => column.Add(grade => grade.Field, trail => trail.Grade)
                .Add(grade => grade.SpanRows, true))
            .AddChildContent<TbColumn<Trail, object?>>(column => column.Add(name => name.Field, trail => trail.Name)));

        Assert.Equal([3, 0, 0, 2, 0], Spans(cut));
        Assert.Equal(["2", "0", "3", "0", "0"], cut.FindAll("tbody tr[data-part=row]").Select(row =>
            row.QuerySelector(":scope > td[data-column=Grade]")?.GetAttribute("rowspan") ?? "0"));
        var bothCovered = cut.Find("tbody tr[data-key='2']").QuerySelectorAll("td");
        Assert.Equal(["Name"], bothCovered.Select(cell => cell.GetAttribute("data-column")));
        Assert.Equal(["3"], bothCovered.Select(cell => cell.GetAttribute("aria-colindex")));
        Assert.Equal(["South", "Hard", "Fern Loop"], cut.Tb().Grid("Trails").Rows[4]);
    }

    [Fact]
    public void Rows_ShouldReadAMergedCellInEveryRowItSpans_WhenCellsMerge()
    {
        var cut = RenderTrails();
        var grid = cut.Tb().Grid("Trails");

        Assert.Equal(["North", "North", "North", "South", "South", "West"], grid.Rows.Select(row => row[0]));
        Assert.Equal(["North", "Cedar Flats", "3", "Easy"], grid.Rows[2]);
        Assert.Same(RegionCell(cut, 1), grid.Cell("Cedar Flats", "Region"));
        Assert.Same(RegionCell(cut, 4), grid.Cell("Fern Loop", "Region"));
    }

    [Fact]
    public async Task SortAsync_ShouldMergeTheRowsInTheirNewOrder_WhenTheRowsSort()
    {
        Trail[] mixed = [Trails[0], Trails[3], Trails[1], Trails[5], Trails[2]];
        var cut = RenderTrails(items: mixed);
        Assert.Equal([1, 1, 1, 1, 1], Spans(cut));

        await cut.Tb().Grid("Trails").SortAsync("Region");

        Assert.Equal([3, 0, 0, 1, 1], Spans(cut));
        Assert.Equal(["North", "North", "North", "South", "West"], cut.Tb().Grid("Trails").Rows.Select(row => row[0]));
    }

    [Fact]
    public void SpanRows_ShouldStartAgain_WhenAGroupHeadingComesBetweenTheRows()
    {
        var cut = RenderTrails(parameters => parameters.Add(grid => grid.Groups, ["Grade"]));

        // Easy holds Pine Hollow, Cedar Flats, Fern Loop and Lake Path; Hard holds Eagle Ridge and Summit Gate.
        Assert.Equal([2, 0, 1, 1, 1, 1], Spans(cut));
        Assert.Equal(["1", "3", "5", "6", "2", "4"],
            cut.FindAll("tbody tr[data-part=row]").Select(row => row.GetAttribute("data-key")));
    }

    [Fact]
    public async Task GoToPageAsync_ShouldMergeOnlyTheRowsOfThePageShown_WhenTheRowsArePaged()
    {
        var cut = RenderTrails(parameters => parameters.Add(grid => grid.PageSize, 2));
        Assert.Equal([2, 0], Spans(cut));

        await cut.Tb().Grid("Trails").GoToPageAsync(2);

        Assert.Equal([1, 1], Spans(cut));
        Assert.Equal(["North", "South"], cut.Tb().Grid("Trails").Rows.Select(row => row[0]));
    }

    [Fact]
    public void SpanRows_ShouldLeaveEmptyValuesAndPinnedRowsUnmerged_WhenTheyMatchTheRowsBeside()
    {
        Trail[] items =
            [new(1, "Pine Hollow", null, 6), new(2, "Eagle Ridge", null, 14), new(3, "Cedar Flats", "North", 3)];
        var cut = RenderTrails(parameters => parameters
            .Add(grid => grid.PinnedTopItems, [new(-1, "Target", "North", 9)])
            .Add(grid => grid.PinnedBottomItems, [new(-2, "Budget", "North", 30)]), items);

        Assert.Equal([1, 1, 1], Spans(cut));
        Assert.Empty(cut.FindAll("[data-part=pinned-row] td[rowspan]"));
    }

    [Fact]
    public void SpanRows_ShouldMergeNothing_WhenTheGridVirtualizes()
    {
        var cut = RenderTrails(parameters => parameters.Add(grid => grid.Virtualize, true)
            .Add(grid => grid.Height, "20rem"));

        Assert.Equal(6, cut.FindAll("tbody td[data-column=Region]").Count);
        Assert.Empty(cut.FindAll("td[rowspan]"));
    }

    [Fact]
    public void SpanRows_ShouldMergeNothing_WhenTheGridStacksItsRows()
    {
        var cut = RenderTrails(parameters => parameters.Add(grid => grid.StackBelow, Breakpoint.Md));

        Assert.Empty(cut.FindAll("td[rowspan]"));
    }

    [Fact]
    public void SpanRows_ShouldMergeNothing_WhenTheGridIsATree()
    {
        var cut = RenderTrails(parameters => parameters.Add(grid => grid.ChildrenSelector, _ => null));

        Assert.Empty(cut.FindAll("td[rowspan]"));
    }

    [Theory]
    [InlineData("sort", new[] { 2, 0, 1, 1, 1, 1 })]
    [InlineData("filter", new[] { 2, 0, 1, 1 })]
    [InlineData("group", new[] { 2, 0, 1, 1, 1, 1 })]
    public async Task SpanRows_ShouldMergeOnceDraggingIsOff_WhenASortFilterOrGroupTurnsItOff(string change, int[] spans)
    {
        var cut = RenderTrails(parameters => parameters.Add(grid => grid.OnMove, (SortableMove<Trail> _) => { }));
        var grid = cut.Tb().Grid("Trails");
        Assert.Empty(cut.FindAll("td[rowspan]"));

        await (change switch
        {
            "sort" => grid.SortAsync("Name"),
            // Eagle Ridge, Cedar Flats, Summit Gate and Lake Path have an "a".
            "filter" => grid.FilterAsync("Name", "a"),
            _ => cut.InvokeAsync(() => cut.Render(parameters => parameters.Add(grid => grid.Groups, ["Grade"]))),
        });

        Assert.Equal(spans, Spans(cut));
    }

    [Fact]
    public void SpanRows_ShouldMergeNothing_WhenTheUserCanEditTheColumn()
    {
        var cut = RenderTrails(parameters => parameters.Add(grid => grid.OnCellEdit, (GridCellEdit<Trail> _) => { }),
            regionEditable: true);

        Assert.Equal(6, cut.FindAll("tbody td[data-column=Region]").Count);
        Assert.Empty(cut.FindAll("td[rowspan]"));
    }

    [Fact]
    public async Task ExpandAsync_ShouldEndTheMergedCellAtTheRowWithOpenDetails_WhenARowsDetailsOpen()
    {
        var cut = RenderTrails(parameters => parameters
            .Add(grid => grid.DetailTemplate, trail => builder => builder.AddContent(0, $"{trail.Name} notes")));
        Assert.Equal([3, 0, 0, 2, 0, 1], Spans(cut));

        await cut.Find("tr[data-key='2'] [data-part=detail-toggle]").ClickAsync(new());

        Assert.Equal([2, 0, 1, 2, 0, 1], Spans(cut));
        Assert.Equal("detail", cut.Find("tbody tr[data-key='2']").NextElementSibling!.GetAttribute("data-part"));
    }

    [Fact]
    public async Task EditRowAsync_ShouldDrawTheEditedRowsOwnCells_WhenItsRowIsCovered()
    {
        var cut = RenderTrails(parameters => parameters.Add(grid => grid.EditMode, GridEditMode.Row)
            .Add(grid => grid.OnRowEdit, (GridRowEdit<Trail> _) => { }), nameEditable: true);

        var edit = await cut.Tb().Grid("Trails").EditRowAsync("Eagle Ridge");

        Assert.Equal([1, 1, 1, 2, 0, 1], Spans(cut));
        Assert.Equal("North", RegionCell(cut, 2)!.TextContent.Trim());
        await edit.CancelAsync();
        Assert.Equal([3, 0, 0, 2, 0, 1], Spans(cut));
    }

    [Fact]
    public async Task DeleteRowAsync_ShouldDrawTheMarkedRowsOwnCells_WhenABatchGridMarksACoveredRowDeleted()
    {
        var cut = RenderTrails(parameters => parameters.Add(grid => grid.EditMode, GridEditMode.Batch)
            .Add(grid => grid.Deletable, true).Add(grid => grid.OnBatchSave, (GridBatchEdit<Trail> _) => { }));

        await cut.Tb().Grid("Trails").DeleteRowAsync("Eagle Ridge");

        Assert.Equal([1, 1, 1, 2, 0, 1], Spans(cut));
        Assert.Equal("North", RegionCell(cut, 2)!.TextContent.Trim());
    }

    [Fact]
    public async Task SelectCellsAsync_ShouldMarkAMergedCellInTheRange_WhenARowItSpansIsInIt()
    {
        var cut = RenderTrails(parameters => parameters.Add(grid => grid.CellSelection, true));
        var grid = cut.Tb().Grid("Trails");

        await grid.SelectCellsAsync("Cedar Flats", "Name", "Summit Gate", "Region");

        Assert.Contains("tb-data-grid__cell--in-range", RegionCell(cut, 1)!.ClassList);
        Assert.Equal("true", RegionCell(cut, 1)!.GetAttribute("aria-selected"));
        Assert.Contains("tb-data-grid__cell--in-range", RegionCell(cut, 4)!.ClassList);
        Assert.Equal([["North", "Cedar Flats"], ["South", "Summit Gate"]], grid.SelectedCells);
    }

    [Fact]
    public async Task Export_ShouldWriteTheValueInEveryRowOfEachFile_WhenCellsMerge()
    {
        var cut = RenderTrails();

        var csv = await cut.InvokeAsync(() => cut.Instance.ExportCsvAsync());
        var workbook = await cut.InvokeAsync(() => cut.Instance.ExportExcelAsync());
        var pdf = PdfText.TextOf(await cut.InvokeAsync(() => cut.Instance.ExportPdfAsync())).Single();

        string[] regions = ["Region", "North", "North", "North", "South", "South", "West"];
        Assert.Equal(regions, csv.Split("\r\n").SkipLast(1).Select(line => line.Split(',')[0]));
        XNamespace sheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        using var zip = new ZipArchive(new MemoryStream(workbook));
        var rows = XDocument.Load(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open()).Descendants(sheet + "row");
        Assert.Equal(regions, rows.Select(row => row.Elements(sheet + "c").First().Value));
        Assert.Equal((3, 2), (pdf.Count(text => text == "North"), pdf.Count(text => text == "South")));
    }
}
