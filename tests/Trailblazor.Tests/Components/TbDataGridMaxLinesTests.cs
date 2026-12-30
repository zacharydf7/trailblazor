using Bunit;
using Microsoft.AspNetCore.Components;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// A column's MaxLines cuts its text off, which a browser does with styles, so every cell still holds the whole text.
public class TbDataGridMaxLinesTests : BunitContext
{
    private static readonly DateOnly Opens = new(2027, 5, 1);

    public TbDataGridMaxLinesTests() => this.AddTrailblazor();

    private IRenderedComponent<TbDataGrid<Trail>> RenderTrails(int? maxLines) => Render<TbDataGrid<Trail>>(
        parameters => parameters.Add(grid => grid.Items, [new(1, Opens)]).Add(grid => grid.AriaLabel, "Trails")
            .Add(grid => grid.KeySelector, trail => trail.Id).Add(grid => grid.PinnedTopItems, [new(2, Opens)])
            .AddChildContent<TbColumn<Trail, DateOnly>>(column => column.Add(opens => opens.Field, trail => trail.Opens)
                .Add(opens => opens.Format, "yyyy-MM").Add(opens => opens.MaxLines, maxLines)));

    [Theory]
    [InlineData(1, "tb-text--truncate", null)]
    [InlineData(2, "tb-text--clamp", "--_tb-text-lines: 2")]
    public void Cell_ShouldHoldItsWholeFormattedTextInACutOffPart_WhenTheColumnHasMaxLines(int maxLines, string style,
        string? lines)
    {
        var cut = RenderTrails(maxLines);

        var texts = cut.FindAll("[data-part=cell-text]");
        Assert.Equal(["2027-05", "2027-05"], texts.Select(text => text.TextContent));
        Assert.All(texts, text => Assert.Contains(style, text.ClassList));
        Assert.All(texts, text => Assert.Equal(lines, text.GetAttribute("style")));
        Assert.Equal("300", cut.Find("table").GetAttribute("data-show-delay"));
    }

    [Fact]
    public async Task ExportCsvAsync_ShouldWriteTheWholeText_WhenTheColumnHasMaxLines()
    {
        var cut = RenderTrails(maxLines: 1);

        var csv = await cut.InvokeAsync(() => cut.Instance.ExportCsvAsync());

        Assert.Equal(["Opens", "2027-05"], csv.Split("\r\n").Take(2));
    }

    [Fact]
    public void Cell_ShouldHoldItsTextAlone_WhenTheColumnHasNoMaxLines()
    {
        var cut = RenderTrails(maxLines: null);

        Assert.Empty(cut.FindAll("[data-part=cell-text]"));
        Assert.False(cut.Find("table").HasAttribute("data-show-delay"));
    }

    // The tooltip's script reads the mark, so a tap on cut-off text is left to a row that takes it.
    [Theory]
    [InlineData(true, SelectionMode.None, true, true)]
    [InlineData(false, SelectionMode.Single, true, true)]
    [InlineData(false, SelectionMode.Single, false, false)]
    [InlineData(false, SelectionMode.None, true, false)]
    public void Table_ShouldSayThatItsRowsTakeClicks_WhenAClickRaisesOnRowClickOrSelects(bool hasOnRowClick,
        SelectionMode selection, bool rowClickSelects, bool takesClicks)
    {
        var cut = Render<TbDataGrid<Trail>>(parameters =>
        {
            parameters.Add(grid => grid.Items, [new(1, Opens)]).Add(grid => grid.AriaLabel, "Trails")
                .Add(grid => grid.SelectionMode, selection).Add(grid => grid.RowClickSelects, rowClickSelects);
            if (hasOnRowClick)
            {
                parameters.Add(grid => grid.OnRowClick, _ => { });
            }
        });

        Assert.Equal(takesClicks, cut.Find("table").HasAttribute("data-row-clicks"));
    }

    [Fact]
    public void MaxLines_ShouldThrow_WhenItIsBelowOne() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderTrails(maxLines: 0));

    private sealed record Trail(int Id, DateOnly Opens);
}
