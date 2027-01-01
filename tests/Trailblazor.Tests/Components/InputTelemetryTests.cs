using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.Internal.Events;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

// Checks trailblazor.input for the uses that TelemetryUseContractTests can't reach with a click alone.
public class InputTelemetryTests : BunitContext
{
    private readonly TelemetryRecorder _telemetry;

    public InputTelemetryTests()
    {
        this.AddTrailblazor();
        _telemetry = this.CollectTelemetry();
    }

    [Theory, InlineData(1, "pointer"), InlineData(0, "keyboard")]
    public async Task Button_ShouldSayWhatPressedIt_WhenGivenAClicksDetail(long detail, string input)
    {
        var cut = Render<TbButton>(parameters => parameters.Add(button => button.TelemetryName, "export-csv")
            .AddChildContent("Export"));

        await cut.Find("button").ClickAsync(new MouseEventArgs { Detail = detail });

        Assert.Equal(input, Assert.Single(_telemetry.Used("export-csv")).Input);
    }

    [Theory, InlineData(1, "pointer"), InlineData(0, "keyboard")]
    public async Task ToggleItem_ShouldSayWhatPressedIt_WhenGivenAClicksDetail(long detail, string input)
    {
        var cut = Render<TbToggleGroup<string>>(parameters => parameters.Add(group => group.AriaLabel, "Units")
            .AddChildContent<TbToggleItem<string>>(item => item.Add(choice => choice.Value, "km")
                .Add(choice => choice.Text, "Kilometers").Add(choice => choice.TelemetryName, "units-km")));

        await cut.Find("button").ClickAsync(new MouseEventArgs { Detail = detail });

        Assert.Equal(input, Assert.Single(_telemetry.Used("units-km")).Input);
    }

    [Fact]
    public async Task TreeView_ShouldTellItsKeysFromItsClicks_WhenAUserOpensAndSelectsRows()
    {
        var cut = Render<TbTreeView<string, string>>(parameters => parameters.Add(tree => tree.AriaLabel, "Places")
            .Add(tree => tree.TelemetryName, "places").Add(tree => tree.SelectionMode, SelectionMode.Single)
            .Add(tree => tree.Items, ["North", "South"]).Add(tree => tree.KeySelector, place => place)
            .Add(tree => tree.ItemText, place => place)
            .Add(tree => tree.ChildrenSelector, place => place == "North" ? ["Ridge"] : []));
        var events = ((DotNetObjectReference<TreeViewEvents>)JSInterop.Invocations["createTreeView"].Single()
            .Arguments[1]!).Value;

        await cut.InvokeAsync(() => events.OnKey("North", "ArrowRight", false, false));
        await cut.InvokeAsync(() => events.OnKey("North", " ", false, false));
        await cut.Tb().Tree().Item("South").ClickAsync(new() { Detail = 1 });

        Assert.Equal([("expand", "keyboard"), ("select", "keyboard"), ("select", "pointer")],
            _telemetry.Used("places").Select(use => (use.Action, use.Input)));
    }

    [Fact]
    public async Task TreeView_ShouldTellItsKeysFromItsClicks_WhenARowsTextChecksIt()
    {
        var cut = Render<TbTreeView<string, string>>(parameters => parameters.Add(tree => tree.AriaLabel, "Gear")
            .Add(tree => tree.TelemetryName, "gear").Add(tree => tree.SelectionMode, SelectionMode.None)
            .Add(tree => tree.Checkable, true).Add(tree => tree.Items, ["Stove"]));
        var events = ((DotNetObjectReference<TreeViewEvents>)JSInterop.Invocations["createTreeView"].Single()
            .Arguments[1]!).Value;

        await cut.InvokeAsync(() => events.OnKey("Stove", "Enter", false, false));
        await cut.Tb().Tree().Item("Stove").ClickAsync(new() { Detail = 1 });

        Assert.Equal([("check", "keyboard"), ("check", "pointer")],
            _telemetry.Used("gear").Select(use => (use.Action, use.Input)));
    }

    [Fact]
    public async Task DockManager_ShouldTellItsKeysFromItsDrags_WhenItsScriptReportsThem()
    {
        var cut = Render<TbDockManager>(parameters => parameters.Add(dock => dock.AriaLabel, "Hike")
            .Add(dock => dock.TelemetryName, "hike-desk").Add(dock => dock.Layout, new DockLayout(new DockSplit(
                new DockGroup("map", "notes"), new DockGroup("weather"))))
            .AddChildContent<TbDockPanel>(map => map.Add(panel => panel.Id, "map").Add(panel => panel.Title, "Map"))
            .AddChildContent<TbDockPanel>(notes => notes.Add(panel => panel.Id, "notes")
                .Add(panel => panel.Title, "Notes"))
            .AddChildContent<TbDockPanel>(weather => weather.Add(panel => panel.Id, "weather")
                .Add(panel => panel.Title, "Weather")));
        var report = ((DotNetObjectReference<DockReport>)JSInterop.Invocations["attachDock"].Single()
            .Arguments[1]!).Value;

        await cut.InvokeAsync(() => report.OnSelect("notes"));
        await cut.InvokeAsync(() => report.OnMove("notes", "weather", "Top"));

        Assert.Equal(["keyboard", "pointer"], _telemetry.Used("hike-desk").Select(use => use.Input));
    }

    [Fact]
    public async Task Tab_ShouldCountAsTheKeyboard_WhenAKeySelectsOrClosesIt()
    {
        var cut = Render<TbTabs>(parameters => parameters.AddChildContent<TbTab>(tab => tab.Add(map => map.Text, "Map"))
            .AddChildContent<TbTab>(tab => tab.Add(notes => notes.Text, "Notes")
                .Add(notes => notes.TelemetryName, "notes-tab").Add(notes => notes.OnClose, () => { })));
        var script = Listener<TabOrder>("attachTabs");
        var id = cut.FindAll("[role=tab]")[1].Id!;

        await cut.InvokeAsync(() => script.OnSelect(id));
        await cut.InvokeAsync(() => script.OnClose(id));

        Assert.Equal([(null, "keyboard"), ("close", "keyboard")], Uses("notes-tab"));
    }

    [Fact]
    public async Task Splitter_ShouldCountAsTheKeyboard_WhenAKeyCollapsesAPane()
    {
        var cut = Render<TbSplitter>(parameters => parameters.Add(splitter => splitter.TelemetryName, "map-split")
            .AddChildContent<TbSplitterPane>(pane => pane.Add(map => map.Label, "Map")
                .Add(map => map.Collapsible, true))
            .AddChildContent<TbSplitterPane>(pane => pane.Add(notes => notes.Label, "Notes")));
        var script = Listener<SplitterReport>("attachSplitter");

        await cut.InvokeAsync(() => script.OnToggle(cut.Find("[data-part=pane]").Id!));

        Assert.Equal([("collapse", "keyboard")], Uses("map-split"));
    }

    [Fact]
    public async Task Scheduler_ShouldCountAsTheKeyboard_WhenAKeyMovesPastTheShownDays()
    {
        var cut = Render<TbScheduler<DateTime>>(parameters => parameters
            .Add(scheduler => scheduler.TelemetryName, "bookings").Add(scheduler => scheduler.Date, new(2026, 3, 10))
            .Add(scheduler => scheduler.ItemStart, start => start)
            .Add(scheduler => scheduler.ItemEnd, start => start.AddHours(1))
            .Add(scheduler => scheduler.ItemText, _ => "Trail crew"));

        await cut.InvokeAsync(() => Listener<SchedulerEvents>("attachScheduler").OnShowDate(new(2026, 3, 17)));

        Assert.Equal([("page", "keyboard")], Uses("bookings"));
    }

    [Fact]
    public async Task Tour_ShouldCountAsTheKeyboard_WhenEscapeSkipsIt()
    {
        var cut = Render<TbTour>(parameters => parameters.Add(tour => tour.TelemetryName, "first-hike")
            .Add(tour => tour.Steps, [new TourStep("Pick a trail", "Start with a short one.")])
            .Add(tour => tour.Open, true));

        await cut.InvokeAsync(Listener<TourEvents>("createTour").OnEscape);

        Assert.Equal([("skip", "keyboard")], Uses("first-hike"));
    }

    [Theory, InlineData(true, "save"), InlineData(false, "cancel")]
    public async Task InPlaceEditor_ShouldCountAsTheKeyboard_WhenAKeySavesOrCancels(bool saves, string action)
    {
        var cut = Render<TbInPlaceEditor<string>>(parameters => parameters.Add(editor => editor.Label, "Trail name")
            .Add(editor => editor.TelemetryName, "trail-name").Add(editor => editor.Value, "Pine Hollow")
            .Add(editor => editor.OnSave, _ => Task.FromResult(true))
            .Add(editor => editor.Editor, _ => builder => builder.AddMarkupContent(0, "<input>")));
        await cut.Tb().InPlaceEditor("Trail name").EditAsync();
        var script = Listener<InPlaceEditorEvents>("attachInPlaceEditor");

        await cut.InvokeAsync(saves ? script.OnSave : script.OnCancel);

        Assert.Equal((action, "keyboard"), Uses("trail-name").Last());
    }

    // The browser sends the word, so the tag takes only the two it can be.
    [Theory]
    [InlineData("keyboard", "keyboard")]
    [InlineData("pointer", "pointer")]
    [InlineData("anything else", "pointer")]
    public async Task DataGrid_ShouldSayWhatClickedTheRow_WhenARowIsOpened(string sent, string input)
    {
        var cut = Render<TbDataGrid<string>>(parameters => parameters.Add(grid => grid.AriaLabel, "Trails")
            .Add(grid => grid.TelemetryName, "trails").Add(grid => grid.Items, ["Pine"])
            .Add(grid => grid.OnRowClick, _ => { })
            .AddChildContent<TbColumn<string, string>>(column => column.Add(name => name.Field, trail => trail)
                .Add(name => name.Title, "Name")));

        await cut.Tb().Grid().Row("Pine").TriggerEventAsync("ontbrowclick",
            new RowClickEventArgs { Input = sent });

        Assert.Equal([("activate", input)], _telemetry.Used("trails").Select(use => (use.Action, use.Input)));
    }

    [Fact]
    public async Task DataGrid_ShouldTellADragFromAResizeInTheColumnsMenu_WhenAColumnChangesWidth()
    {
        var cut = Render<TbDataGrid<string>>(parameters => parameters.Add(grid => grid.AriaLabel, "Trails")
            .Add(grid => grid.TelemetryName, "trails").Add(grid => grid.Items, ["Pine"])
            .Add(grid => grid.ResizableColumns, true)
            .AddChildContent<TbColumn<string, string>>(column => column.Add(name => name.Field, trail => trail)
                .Add(name => name.Title, "Name")));
        Task ReportWidthAsync() => cut.Find("table").TriggerEventAsync("ontbcolumnwidths",
            new ColumnWidthsEventArgs { Widths = new() { ["Name"] = 160 } });

        await ReportWidthAsync();
        await cut.FindAll("[role=menuitem]").First(item => item.TextContent.Contains("to its content"))
            .ClickAsync(new() { Detail = 0 });
        await ReportWidthAsync();
        await ReportWidthAsync();

        Assert.Equal(["pointer", "keyboard", "pointer"], _telemetry.Used("trails").Select(use => use.Input));
    }

    private T Listener<T>(string attach) where T : class =>
        ((DotNetObjectReference<T>)JSInterop.Invocations[attach].Single().Arguments[1]!).Value;

    private IEnumerable<(string? Action, string? Input)> Uses(string name) =>
        _telemetry.Used(name).Select(use => (use.Action, use.Input));

    protected override void Dispose(bool disposing)
    {
        _telemetry.Dispose();
        base.Dispose(disposing);
    }
}
