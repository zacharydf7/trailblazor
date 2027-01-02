using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components.Rendering;
using Trailblazor.Internal.Events;

namespace Trailblazor.Tests.Components;

// A row has eight editable columns, each followed by five plain ones, and the first ten columns are in view.
public class TbDataGridColumnsEditTests : BunitContext
{
    public TbDataGridColumnsEditTests()
    {
        this.AddTrailblazor();
    }

    public sealed class Station
    {
        public int Id { get; init; }

        public string A { get; set; } = "a";

        public string B { get; set; } = "b";

        public string C { get; set; } = "c";

        public string D { get; set; } = "d";

        public string E { get; set; } = "e";

        public string F { get; set; } = "f";

        public string G { get; set; } = "g";

        public string H { get; set; } = "h";
    }

    private readonly Station[] _stations = [new() { Id = 1 }, new() { Id = 2 }];

    private static readonly string[] InView =
        ["A", "A0", "A1", "A2", "A3", "A4", "B", "B0", "B1", "B2", "B3", "B4"];

    [Fact]
    public async Task RowEdit_ShouldKeepTheFieldsTabReachesNextAndTheLastColumnDrawn_WhenTheyAreOutOfView()
    {
        var cut = RenderStations();
        Assert.Equal(["column-spacer", .. InView, "column-spacer"], Keys(cut, "thead tr:last-child"));

        await cut.InvokeAsync(() => cut.Instance.StartEditAsync(_stations[0], "A"));

        string[] atFirst = ["column-spacer", .. InView, "C", "column-spacer", "H", "column-spacer", "H4", "column-spacer"];
        Assert.Equal(atFirst, Keys(cut, "thead tr:last-child"));
        Assert.Equal(atFirst, Keys(cut, "tr[data-key='1']"));
        Assert.Equal(atFirst, Keys(cut, "tr[data-key='2']"));
        Assert.Equal(["0px", $"{29 * 160}px", $"{4 * 160}px", "0px"], cut.FindAll("col:not([data-column])")
            .Select(col => col.GetAttribute("style")!.Replace("width: ", "")));
        Assert.Single(cut.FindAll("tr[data-key='1'] td[data-column=H4] [data-part=row-save]"));

        await Editor(cut, "H").TriggerEventAsync("ontbfocusenter", new FieldFocusEventArgs { CrossesField = true });

        Assert.Equal(["column-spacer", .. InView, "column-spacer", "F", "column-spacer", "G", "column-spacer", "H",
            "column-spacer", "H4", "column-spacer"], Keys(cut, "tr[data-key='2']"));
    }

    [Fact]
    public async Task RowEdit_ShouldKeepItsFocusedFieldDrawn_WhenItScrollsOutOfView()
    {
        var cut = RenderStations();
        await cut.InvokeAsync(() => cut.Instance.StartEditAsync(_stations[0], "B"));

        await cut.Find("table").TriggerEventAsync("ontbcolumnwindow", new ColumnWindowEventArgs { First = 30, Last = 35 });

        Assert.Contains("B", Keys(cut, "tr[data-key='1']"));
        Assert.DoesNotContain("B0", Keys(cut, "tr[data-key='1']"));

        await cut.InvokeAsync(cut.Instance.CancelEditAsync);

        Assert.DoesNotContain("B", Keys(cut, "thead tr:last-child"));
        Assert.DoesNotContain("B", Keys(cut, "tr[data-key='2']"));
    }

    // A field drawn again takes focus if the edit started in it.
    [Fact]
    public async Task RowEdit_ShouldKeepTheFieldItStartedInDrawn_WhenFocusHasMovedFarFromIt()
    {
        var cut = RenderStations();
        await cut.InvokeAsync(() => cut.Instance.StartEditAsync(_stations[0], "D"));

        await Editor(cut, "H").TriggerEventAsync("ontbfocusenter", new FieldFocusEventArgs { CrossesField = true });

        Assert.Contains("D", Keys(cut, "tr[data-key='1']"));
        Assert.DoesNotContain("E", Keys(cut, "tr[data-key='1']"));
    }

    [Fact]
    public async Task RowEdit_ShouldDrawAndFocusTheFieldToFix_WhenItsColumnIsOutOfView()
    {
        _stations[0].E = "";
        var cut = RenderStations();
        await cut.InvokeAsync(() => cut.Instance.StartEditAsync(_stations[0], "A"));
        Assert.DoesNotContain("E", Keys(cut, "tr[data-key='1']"));
        await Editor(cut, "A").QuerySelector("input")!.InputAsync("Changed");

        await cut.Find("[data-part=row-save]").ClickAsync(new());

        Assert.Contains("Fill this in.", cut.Find("tr[data-key='1'] td[data-column=E]").TextContent);
        cut.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, call =>
            call.Identifier == "focusFirstError" && Equals(call.Arguments.Single(), Editor(cut, "E").Id)));
    }

    [Fact]
    public async Task CellEdit_ShouldKeepTheCellsTabReachesNextDrawn_WhenTheyAreOutOfView()
    {
        var cut = RenderStations(GridEditMode.Cell);

        await cut.InvokeAsync(() => cut.Instance.StartEditAsync(_stations[0], "B"));

        Assert.Equal(["column-spacer", .. InView, "C", "column-spacer", "D", "column-spacer", "H", "column-spacer"],
            Keys(cut, "tr[data-key='1']"));
    }

    private IRenderedComponent<TbDataGrid<Station>> RenderStations(GridEditMode mode = GridEditMode.Row) =>
        Render<TbDataGrid<Station>>(parameters => parameters.Add(grid => grid.Items, _stations)
            .Add(grid => grid.AriaLabel, "Stations").Add(grid => grid.KeySelector, station => station.Id)
            .Add(grid => grid.VirtualizeColumns, true).Add(grid => grid.EditMode, mode)
            .Add(grid => grid.ChildContent, Columns));

    private static void Columns(RenderTreeBuilder builder)
    {
        Expression<Func<Station, object?>>[] fields = [station => station.A, station => station.B, station => station.C,
            station => station.D, station => station.E, station => station.F, station => station.G, station => station.H];
        foreach (var (at, field) in fields.Index())
        {
            var name = ((char)('A' + at)).ToString();
            builder.OpenComponent<TbColumn<Station, object?>>(0);
            builder.SetKey(name);
            builder.AddComponentParameter(1, nameof(TbColumn<Station, object?>.Field), field);
            builder.AddComponentParameter(2, nameof(TbColumn<Station, object?>.Editable), true);
            builder.AddComponentParameter(3, nameof(TbColumn<Station, object?>.Validate),
                (Func<Station, object?, string?>)((_, value) => value is null or "" ? "Fill this in." : null));
            builder.CloseComponent();
            for (var plain = 0; plain < 5; plain++)
            {
                builder.OpenComponent<TbTemplateColumn<Station>>(4);
                builder.SetKey($"{name}{plain}");
                builder.AddComponentParameter(5, nameof(TbTemplateColumn<Station>.Id), $"{name}{plain}");
                builder.AddComponentParameter(6, nameof(TbTemplateColumn<Station>.Title), $"{name}{plain}");
                builder.CloseComponent();
            }
        }
    }

    private static List<string?> Keys(IRenderedComponent<TbDataGrid<Station>> cut, string row) =>
        [.. cut.FindAll($"{row} > *").Select(cell => cell.GetAttribute("data-column") ?? cell.GetAttribute("data-part"))];

    private static AngleSharp.Dom.IElement Editor(IRenderedComponent<TbDataGrid<Station>> cut, string column) =>
        cut.Find($"tr[data-key='1'] td[data-column={column}] [data-part=editor]");
}
