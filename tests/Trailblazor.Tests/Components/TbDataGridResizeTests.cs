using System.Diagnostics.Metrics;
using System.Linq.Expressions;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbDataGridResizeTests : BunitContext
{
    public TbDataGridResizeTests()
    {
        this.AddTrailblazor();
    }

    public sealed record Hike(int Id, string Name, string Region, string Notes);

    private static IReadOnlyList<Hike> Hikes =>
    [
        new(1, "Pine Hollow", "North ridge", "Shaded"),
        new(2, "Eagle Ridge", "High peaks", "Exposed"),
    ];

    private List<GridState> States { get; } = [];

    private IRenderedComponent<TbDataGrid<Hike>> RenderHikes(bool resizable = true, GridState? state = null) =>
        Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, Hikes)
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.KeySelector, hike => hike.Id)
            .Add(grid => grid.ResizableColumns, resizable).Add(grid => grid.State, state)
            .Add(grid => grid.StateChanged, (GridState next) => States.Add(next))
            .Add(grid => grid.ChildContent, (RenderFragment)Columns));

    private static void Columns(RenderTreeBuilder builder)
    {
        builder.OpenComponent<TbColumn<Hike, object?>>(0);
        builder.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field),
            (Expression<Func<Hike, object?>>)(hike => hike.Name));
        builder.AddAttribute(2, nameof(TbColumn<Hike, object?>.MinWidth), "8rem");
        builder.CloseComponent();
        builder.OpenComponent<TbColumn<Hike, object?>>(3);
        builder.AddAttribute(4, nameof(TbColumn<Hike, object?>.Field),
            (Expression<Func<Hike, object?>>)(hike => hike.Region));
        builder.AddAttribute(5, nameof(TbColumn<Hike, object?>.Width), "10rem");
        builder.CloseComponent();
        builder.OpenComponent<TbColumn<Hike, object?>>(6);
        builder.AddAttribute(7, nameof(TbColumn<Hike, object?>.Field),
            (Expression<Func<Hike, object?>>)(hike => hike.Notes));
        builder.AddAttribute(8, nameof(TbColumn<Hike, object?>.Resizable), false);
        builder.CloseComponent();
    }

    private static string? StyleOf(IRenderedComponent<TbDataGrid<Hike>> cut, string column) =>
        cut.Find($"th[data-column={column}]").GetAttribute("style");

    [Fact]
    public void Render_ShouldKeepRoomForAFewWordsInColumnsOfText_WhenColumnsArentResizable()
    {
        var cut = Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, Hikes)
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.KeySelector, hike => hike.Id)
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                Column(builder, 0, hike => hike.Name);
                Column(builder, 10, hike => hike.Region, nameof(TbColumnBase<Hike>.Width), "10rem");
                Column(builder, 20, hike => hike.Notes, nameof(TbColumnBase<Hike>.MinWidth), "5rem");
                Column(builder, 30, hike => hike.Id);
            })));

        // Name is text with no Width, so it keeps 8rem, and Region's Width says how wide it means to be. Notes' own
        // MinWidth always counts, and Id is a number, which doesn't wrap, so it has no minimum.
        Assert.Equal("min-inline-size: 8rem", StyleOf(cut, "Name"));
        Assert.Equal("width: 10rem", StyleOf(cut, "Region"));
        Assert.Equal("min-inline-size: 5rem", StyleOf(cut, "Notes"));
        Assert.Null(StyleOf(cut, "Id"));

        static void Column(RenderTreeBuilder builder, int sequence, Expression<Func<Hike, object?>> field,
            string? name = null, string? value = null)
        {
            builder.OpenComponent<TbColumn<Hike, object?>>(sequence);
            builder.AddAttribute(sequence + 1, nameof(TbColumn<Hike, object?>.Field), field);
            if (name is not null)
            {
                builder.AddAttribute(sequence + 2, name, value);
            }

            builder.CloseComponent();
        }
    }

    [Fact]
    public void Render_ShouldGiveAColumnNoMinimum_WhenColumnsAreDrawnOnlyInViewAndItCantBeResized()
    {
        var cut = Render<TbDataGrid<Hike>>(parameters => parameters.Add(grid => grid.Items, Hikes)
            .Add(grid => grid.AriaLabel, "Hikes").Add(grid => grid.KeySelector, hike => hike.Id)
            .Add(grid => grid.VirtualizeColumns, true).Add(grid => grid.ResizableColumns, true)
            .Add(grid => grid.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<TbColumn<Hike, object?>>(0);
                builder.AddAttribute(1, nameof(TbColumn<Hike, object?>.Field),
                    (Expression<Func<Hike, object?>>)(hike => hike.Notes));
                builder.AddAttribute(2, nameof(TbColumn<Hike, object?>.MinWidth), "12rem");
                builder.AddAttribute(3, nameof(TbColumn<Hike, object?>.Resizable), false);
                builder.CloseComponent();
            })));

        // The grid works each column's place out from its pixel width, so nothing may draw it wider.
        Assert.Equal("width: 160px", StyleOf(cut, "Notes"));
    }

    [Fact]
    public void Render_ShouldGiveEachResizableColumnAMenuAndAnEdge_WhenColumnsAreResizable()
    {
        var cut = RenderHikes();

        Assert.Equal(2, cut.FindAll("[data-part=resize]").Count);
        var menus = cut.FindAll("[data-part=column-menu] button[aria-label]");
        Assert.Equal(["Options for Name", "Options for Region"],
            menus.Select(button => button.GetAttribute("aria-label")));
        Assert.Contains("min-inline-size: 8rem", StyleOf(cut, "Name"));
        Assert.DoesNotContain("tb-data-grid__table--fixed", cut.Find("table").ClassList);
    }

    [Fact]
    public void Render_ShouldOfferNoResizing_WhenColumnsArentResizable()
    {
        var cut = RenderHikes(resizable: false);

        Assert.Empty(cut.FindAll("[data-part=resize]"));
        Assert.Empty(cut.FindAll("[data-part=column-menu]"));
        Assert.Equal("width: 10rem", StyleOf(cut, "Region"));
    }

    [Fact]
    public async Task ColumnWidthsEvent_ShouldFixEveryColumnAndKeepTheWidthsInTheState_WhenRaised()
    {
        var cut = RenderHikes();

        await cut.Find("table").TriggerEventAsync("ontbcolumnwidths", new ColumnWidthsEventArgs
        {
            Widths = new() { ["Name"] = 180.4, ["Region"] = 160, ["Notes"] = 120, ["Gone"] = 90 },
        });

        Assert.Equal(new Dictionary<string, double> { ["Name"] = 180, ["Region"] = 160, ["Notes"] = 120 },
            States.Single().ColumnWidths);
        Assert.Contains("tb-data-grid__table--fixed", cut.Find("table").ClassList);
        Assert.StartsWith("width: 180px", StyleOf(cut, "Name"));
        Assert.Equal("160", cut.Find("th[data-column=Region]").GetAttribute("data-width"));
    }

    [Fact]
    public void Render_ShouldPreferTheWidthsRatherThanFixThem_WhenAColumnHasNoWidth()
    {
        var cut = RenderHikes(state: new() { ColumnWidths = new Dictionary<string, double>
        {
            ["Name"] = 150, ["Region"] = 160,
        } });

        Assert.DoesNotContain("tb-data-grid__table--fixed", cut.Find("table").ClassList);
        Assert.StartsWith("width: 150px", StyleOf(cut, "Name"));
        Assert.Equal("150", cut.Find("th[data-column=Name]").GetAttribute("data-width"));
    }

    [Fact]
    public async Task ResizeColumnAsync_ShouldKeepTheOtherColumnsWidths_WhenCalled()
    {
        var cut = RenderHikes(state: new() { ColumnWidths = new Dictionary<string, double>
        {
            ["Name"] = 150, ["Region"] = 160, ["Notes"] = 120,
        } });

        await cut.Tb().Grid("Hikes").ResizeColumnAsync("Region", 200);

        Assert.Equal(new Dictionary<string, double> { ["Name"] = 150, ["Region"] = 200, ["Notes"] = 120 },
            States.Single().ColumnWidths);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Grid("Hikes").ResizeColumnAsync("Notes", 90));
    }

    [Fact]
    public async Task ColumnMenu_ShouldAskTheScriptToFitTheColumnAndReadItOut_WhenFitToContentIsChosen()
    {
        var script = JSInterop.SetupModule("./_content/Trailblazor/data-grid.js")
            .SetupModule("createDataGrid", _ => true);
        script.Mode = JSRuntimeMode.Loose;
        var host = Render<AnnouncerHost>();
        var cut = RenderHikes();

        await cut.Tb().Menu("Options for Region").ChooseAsync("Fit Region to its content");

        Assert.Equal(["Region"], script.Invocations["fitColumn"].Single().Arguments);
        Assert.Equal(["Region fitted to its content"], host.FindAll("[role=status] p").Select(p => p.TextContent));
    }

    [Fact]
    public async Task ColumnMenu_ShouldGiveTheColumnsBackTheirWidths_WhenResetIsChosen()
    {
        var cut = RenderHikes(state: new() { ColumnWidths = new Dictionary<string, double> { ["Name"] = 150 } });

        await cut.Tb().Menu("Options for Name").ChooseAsync("Reset column widths");

        Assert.Empty(States.Single().ColumnWidths);
        Assert.DoesNotContain("tb-data-grid__table--fixed", cut.Find("table").ClassList);
        Assert.Equal("width: 10rem; min-inline-size: 8rem", StyleOf(cut, "Region"));
    }

    // As the script reports Alt+R on a header: every drawn column's width, and the column's narrowest.
    private static Task StartKeyResizeAsync(IRenderedComponent<TbDataGrid<Hike>> cut, string column) =>
        cut.Find("table").TriggerEventAsync("ontbcolumnkeyresize", new ColumnKeyResizeEventArgs
        {
            Column = column, Action = "start", MinWidth = 128,
            Widths = new() { ["Name"] = 150.4, ["Region"] = 160, ["Notes"] = 120 },
        });

    private static Task KeyResizeAsync(IRenderedComponent<TbDataGrid<Hike>> cut, string column, string action,
        bool shift = false, bool rightToLeft = false) =>
        cut.Find("table").TriggerEventAsync("ontbcolumnkeyresize", new ColumnKeyResizeEventArgs
        {
            Column = column, Action = action, ShiftKey = shift, RightToLeft = rightToLeft,
        });

    private static string[] Announced(IRenderedComponent<AnnouncerHost> host) =>
        [.. host.FindAll("[role=status] p").Select(p => p.TextContent)];

    [Fact]
    public async Task ColumnMenu_ShouldAskTheScriptToStartAResizeWithTheKeys_WhenResizeIsChosen()
    {
        var script = JSInterop.SetupModule("./_content/Trailblazor/data-grid.js")
            .SetupModule("createDataGrid", _ => true);
        script.Mode = JSRuntimeMode.Loose;
        var cut = RenderHikes();

        await cut.Tb().Menu("Options for Region").ChooseAsync("Resize Region");

        Assert.Equal(["Region"], script.Invocations["startKeyResize"].Single().Arguments);
    }

    [Fact]
    public async Task KeyResize_ShouldMarkTheHeaderFixTheWidthsAndReadOutTheKeys_WhenStarted()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderHikes();

        await StartKeyResizeAsync(cut, "Name");

        Assert.True(cut.Find("th[data-column=Name]").HasAttribute("data-resizing"));
        Assert.False(cut.Find("th[data-column=Region]").HasAttribute("data-resizing"));
        Assert.Equal("Alt+R", cut.Find("th[data-column=Name]").GetAttribute("aria-keyshortcuts"));
        Assert.Null(cut.Find("th[data-column=Notes]").GetAttribute("aria-keyshortcuts"));
        Assert.Contains("tb-data-grid__table--fixed", cut.Find("table").ClassList);
        Assert.StartsWith("width: 150px", StyleOf(cut, "Name"));
        Assert.Equal(["Resizing Name, 150 pixels. Left and Right change the width, Enter keeps it, Escape cancels."],
            Announced(host));
        Assert.Empty(States);
    }

    [Fact]
    public async Task KeyResize_ShouldStepTheWidthAndReadItOut_WhenLeftOrRightIsPressed()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderHikes();
        await StartKeyResizeAsync(cut, "Name");

        await KeyResizeAsync(cut, "Name", "right");
        await KeyResizeAsync(cut, "Name", "right", shift: true);
        await KeyResizeAsync(cut, "Name", "left");
        await KeyResizeAsync(cut, "Name", "left", shift: true);

        Assert.Equal(["166 pixels", "230 pixels", "214 pixels", "150 pixels"], Announced(host)[1..]);
        Assert.StartsWith("width: 150px", StyleOf(cut, "Name"));
        Assert.StartsWith("width: 160px", StyleOf(cut, "Region"));
        Assert.Empty(States);
    }

    [Fact]
    public async Task KeyResize_ShouldStopAtTheColumnsMinimum_WhenNarrowedPastIt()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderHikes();
        await StartKeyResizeAsync(cut, "Name");

        await KeyResizeAsync(cut, "Name", "left", shift: true);
        await KeyResizeAsync(cut, "Name", "left");

        Assert.Equal(["128 pixels", "128 pixels"], Announced(host)[1..]);
        Assert.StartsWith("width: 128px", StyleOf(cut, "Name"));
    }

    [Fact]
    public async Task KeyResize_ShouldWidenWithLeftAndNarrowWithRight_WhenTheGridReadsRightToLeft()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderHikes();
        await StartKeyResizeAsync(cut, "Region");

        await KeyResizeAsync(cut, "Region", "left", rightToLeft: true);
        await KeyResizeAsync(cut, "Region", "left", rightToLeft: true);
        await KeyResizeAsync(cut, "Region", "right", rightToLeft: true);

        Assert.Equal(["176 pixels", "192 pixels", "176 pixels"], Announced(host)[1..]);
    }

    [Fact]
    public async Task KeyResize_ShouldGiveTheWidthsBackWithoutTellingTheApp_WhenCanceled()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderHikes();
        await StartKeyResizeAsync(cut, "Region");
        await KeyResizeAsync(cut, "Region", "right");

        await KeyResizeAsync(cut, "Region", "cancel");
        await KeyResizeAsync(cut, "Region", "right");

        Assert.Equal("Resize canceled", Announced(host)[^1]);
        Assert.Empty(cut.FindAll("th[data-resizing]"));
        Assert.DoesNotContain("tb-data-grid__table--fixed", cut.Find("table").ClassList);
        Assert.Equal("width: 10rem; min-inline-size: 8rem", StyleOf(cut, "Region"));
        Assert.Empty(States);
    }

    [Fact]
    public async Task KeyResize_ShouldKeepTheWidthTellTheAppOnceAndCountIt_WhenKept()
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var host = Render<AnnouncerHost>();
        var cut = RenderHikes();
        cut.Render(parameters => parameters.Add(grid => grid.TelemetryName, "hikes"));
        await StartKeyResizeAsync(cut, "Name");
        await KeyResizeAsync(cut, "Name", "right");
        await KeyResizeAsync(cut, "Name", "right");

        await KeyResizeAsync(cut, "Name", "keep");
        await KeyResizeAsync(cut, "Name", "keep");

        Assert.Equal(new Dictionary<string, double> { ["Name"] = 182, ["Region"] = 160, ["Notes"] = 120 },
            States.Single().ColumnWidths);
        Assert.Equal("Name is 182 pixels", Announced(host)[^1]);
        Assert.Empty(cut.FindAll("th[data-resizing]"));
        Assert.Equal(["resize"],
            used.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.action"]));
    }

    [Fact]
    public async Task KeyResize_ShouldDoNothing_WhenTheColumnCantBeResized()
    {
        var host = Render<AnnouncerHost>();
        var cut = RenderHikes();

        await StartKeyResizeAsync(cut, "Notes");
        await KeyResizeAsync(cut, "Notes", "right");

        Assert.Empty(cut.FindAll("th[data-resizing]"));
        Assert.DoesNotContain("tb-data-grid__table--fixed", cut.Find("table").ClassList);
        Assert.Empty(Announced(host));
    }

    [Fact]
    public async Task ResizeColumnWithKeysAsync_ShouldStepFromTheWidthTheGridKept_WhenCalled()
    {
        var cut = RenderHikes(state: new() { ColumnWidths = new Dictionary<string, double>
        {
            ["Name"] = 150, ["Region"] = 160, ["Notes"] = 120,
        } });

        await cut.Tb().Grid("Hikes").ResizeColumnWithKeysAsync("Region", 2);
        await cut.Tb().Grid("Hikes").ResizeColumnWithKeysAsync("Region", -1);

        Assert.Equal([192, 176], States.Select(state => state.ColumnWidths["Region"]));
        Assert.Equal(new Dictionary<string, double> { ["Name"] = 150, ["Region"] = 176, ["Notes"] = 120 },
            States[^1].ColumnWidths);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Grid("Hikes").ResizeColumnWithKeysAsync("Notes", 1));
    }

    [Fact]
    public void GridState_ShouldKeepItsColumnWidthsAndCompareThem_WhenReadBackFromJson()
    {
        var state = new GridState { ColumnWidths = new Dictionary<string, double> { ["Name"] = 150, ["Region"] = 90 } };

        var read = JsonSerializer.Deserialize<GridState>(JsonSerializer.Serialize(state));

        Assert.Equal(state, read);
        Assert.NotEqual(state, read! with { ColumnWidths = new Dictionary<string, double> { ["Name"] = 150 } });
        Assert.Empty(JsonSerializer.Deserialize<GridState>("""{"ColumnWidths":null}""")!.ColumnWidths);
    }
}
