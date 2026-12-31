using System.Diagnostics.Metrics;
using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.JSInterop;
using Trailblazor.Testing;
using Drive = System.Func<Bunit.BunitContext,
    Bunit.IRenderedComponent<Microsoft.AspNetCore.Components.DynamicComponent>, System.Threading.Tasks.Task>;

namespace Trailblazor.Tests.Contract;

// Every component that renders alone and takes a TelemetryName counts a use under it when a user drives it in bUnit:
// each of its controls clicked, changed, typed in and given Enter, with the content it needs to have controls, or
// driven through its testing helper where that can't reach a use. One with nothing to use, or whose uses are counted
// elsewhere, is listed with the reason. A part that renders only inside a parent, such as a tab or an option, is
// covered by its parent's tests.
public class TelemetryUseContractTests : BunitContext
{
    private const string Name = "contract-name";
    private const string Shows = "it only shows something, with nothing to use";
    private const string Dialog = "it counts as a dialog does: shown each time it opens, then how it closed in "
        + "trailblazor.dialog.closed";

    private const string Value = "it counts a new value, which its choices report without the press that made it";

    // Uses that can't say whether a pointer or the keyboard made them, with the reason.
    private static readonly Dictionary<(Type Component, string Action), string> Untold = new()
    {
        [(typeof(TbAppShell), "close")] = "its drawer reports that it closed, not what closed it",
        [(typeof(TbCommandPalette<string>), "open")] = "the app opens it, or its hotkey, which counts itself",
        [(typeof(TbScheduler<string>), "change_view")] = Value,
        [(typeof(TbThemePicker), "choose_light")] = Value, [(typeof(TbThemePicker), "choose_dark")] = Value,
        [(typeof(TbThemePicker), "choose_system")] = Value,
        [(typeof(TbViewport), "fit")] = Value,
    };

    private const string Clickable =
        ":is(button, a, [role=option], [role^=menuitem], [role=treeitem], [role=row])[blazor\\:onclick]"
        + ":not([disabled])";

    private static readonly EventCallback Ignored = EventCallback.Factory.Create(new object(), () => { });

    // Named components with no use to count, with the reason.
    private static readonly Dictionary<Type, string> NotUsed = new()
    {
        [typeof(TbAvatar)] = Shows, [typeof(TbAvatarGroup)] = Shows, [typeof(TbBadge)] = Shows,
        [typeof(TbBarcode)] = Shows, [typeof(TbQrCode)] = Shows, [typeof(TbSparkline<string>)] = Shows,
        [typeof(TbEmptyState)] = "it only shows a message, and its actions are the app's own buttons",
        [typeof(TbGauge)] = Shows, [typeof(TbLinearGauge)] = Shows, [typeof(TbImage)] = Shows,
        [typeof(TbProgress)] = Shows, [typeof(TbTable)] = Shows, [typeof(TbTimeline)] = Shows,
        [typeof(TbStatistic)] = Shows, [typeof(TbRatingDisplay)] = Shows,
        [typeof(TbWatermark)] = Shows,
        [typeof(TbVirtualList<string>)] = "it shows the app's items, which count themselves, and counts its loads; "
            + "TbVirtualListTests checks them",
        [typeof(TbDropZone<string>)] = "its uses are moves into it and out of it, which need another list of its "
            + "group; TbDropZoneTests checks them",
        [typeof(TbForm)] = "its use is a submit, counted in trailblazor.form.submitted, which TelemetryOutcomeTests "
            + "checks",
        [typeof(TbDrawer)] = Dialog, [typeof(TbHotkeysHelp)] = Dialog,
    };

    // A generic component whose contract type argument, string, gives it nothing to edit, with a model that does.
    private static readonly Dictionary<Type, Type> StandIns = new()
    {
        [typeof(TbModelFields<string>)] = typeof(TbModelFields<Trail>),
    };

    // What a component needs, beyond what renders it, to have controls to use.
    private static readonly Dictionary<Type, Dictionary<string, object>> Content = new()
    {
        [typeof(TbAlert)] = new() { ["OnClose"] = Ignored, ["ChildContent"] = Text("Pine trail didn't sync.") },
        [typeof(TbBanner)] = new() { ["OnClose"] = Ignored, ["Title"] = "Notice" },
        [typeof(TbAppShell)] = new()
        {
            ["Header"] = Child<TbAppBar>(("ChildContent", Text("Trail log"))), ["Navigation"] = Text("Trails"),
        },
        [typeof(TbAsyncContent)] = new()
        {
            ["Load"] = (Func<CancellationToken, Task>)(_ => Task.FromException(new IOException("Down"))),
        },
        [typeof(TbBreadcrumbs)] = new()
        {
            ["ChildContent"] = Child<TbBreadcrumb>(("Href", "/"), ("ChildContent", Text("Home"))),
        },
        [typeof(TbCard)] = new() { ["Title"] = "Ridge loop", ["Href"] = "trails" },
        [typeof(TbCarousel)] = new()
        {
            ["ChildContent"] = Children(Child<TbCarouselSlide>(("ChildContent", Text("Pine"))),
                Child<TbCarouselSlide>(("ChildContent", Text("Cedar")))),
        },
        [typeof(TbChart<string>)] = new()
        {
            ["Items"] = new[] { "Pine" }, ["X"] = (Func<string, object?>)(trail => trail),
            ["ChildContent"] = Children(Series("Hikes"), Series("Rides")),
        },
        [typeof(TbPagination)] = new() { ["PageCount"] = 5 },
        [typeof(TbPieChart<string>)] = new()
        {
            ["Items"] = new[] { "Pine", "Cedar" }, ["Label"] = (Func<string, object?>)(trail => trail),
            ["Value"] = (Func<string, object?>)(_ => 1), ["OnSliceClick"] = Ignore<ChartPoint<string>>(),
        },
        [typeof(TbCheckboxGroup<string>)] = new()
        {
            ["Label"] = "Gear", ["ChildContent"] = Child<TbCheckboxItem<string>>(("Value", "Boots"), ("Text", "Boots")),
        },
        [typeof(TbChip)] = new() { ["Text"] = "Open trails", ["OnClick"] = Ignore<MouseEventArgs>() },
        [typeof(TbColorPicker)] = new() { ["Label"] = "Color" },
        [typeof(TbCommandPalette<string>)] = new() { ["Items"] = new[] { "New tab" } },
        [typeof(TbDataGrid<string>)] = new()
        {
            ["Items"] = new[] { "Pine", "Cedar" }, ["AriaLabel"] = "Trails",
            ["ChildContent"] = Child<TbColumn<string, object?>>(("Field",
                (Expression<Func<string, object?>>)(trail => trail)),
                ("Title", "Name"), ("Sortable", true)),
        },
        [typeof(TbDockManager)] = new()
        {
            ["Layout"] = new DockLayout(new DockGroup("trails", "map")),
            ["ChildContent"] = Children(Child<TbDockPanel>(("Id", "trails"), ("Title", "Trails")),
                Child<TbDockPanel>(("Id", "map"), ("Title", "Map"))),
        },
        [typeof(TbListBox<string>)] = Options("Size"),
        [typeof(TbMultiListBox<string>)] = Options("Sizes"),
        [typeof(TbListItem)] = new() { ["OnClick"] = Ignore<MouseEventArgs>(), ["ChildContent"] = Text("Pine") },
        [typeof(TbModelFields<string>)] = new() { ["Model"] = new Trail() },
        [typeof(TbNavMenu)] = new()
        {
            ["ChildContent"] = Child<TbNavLink>(("Href", "trails"), ("ChildContent", Text("Trails"))),
        },
        [typeof(TbOverlay)] = new() { ["CloseOnClick"] = true },
        [typeof(TbPropertyGrid<string>)] = new()
        {
            ["Label"] = "Trail",
            ["Fields"] = new[]
            {
                new PropertyGridField { Name = "Name", Type = typeof(string), Get = () => "Pine", Set = _ => { } },
            },
        },
        [typeof(TbRadioGroup<string>)] = new()
        {
            ["Label"] = "Size", ["ChildContent"] = Child<TbRadio<string>>(("Value", "L"), ("Text", "Large")),
        },
        [typeof(TbSelect<string>)] = Options("Size"),
        [typeof(TbMultiSelect<string>)] = Options("Sizes"),
        [typeof(TbStepper)] = new()
        {
            ["AriaLabel"] = "Booking", ["ActiveKey"] = "Gear",
            ["ChildContent"] = Children(Child<TbStep>(("Title", "Trip"), ("Completed", true)),
                Child<TbStep>(("Title", "Gear"))),
        },
        [typeof(TbTableOfContents)] = new()
        {
            ["ChildContent"] = Child<TbTableOfContentsItem>(("TargetId", "water"), ("Text", "Water")),
        },
        [typeof(TbTransferList<string>)] = new() { ["Label"] = "Crew", ["Items"] = new[] { "Avery", "Blake" } },
        [typeof(TbTreeView<string, string>)] = new()
        {
            ["AriaLabel"] = "Places", ["Items"] = new[] { "North", "South" },
            ["KeySelector"] = (Func<string, string>)(place => place),
            ["ItemText"] = (Func<string, string>)(place => place),
        },
        [typeof(TbTreeSelect<string, string>)] = Places(),
        [typeof(TbMultiTreeSelect<string, string>)] = Places(),
        [typeof(TbAutocomplete<string>)] = new() { ["Label"] = "Trail", ["Items"] = new[] { "Pine", "Cedar" } },
        [typeof(TbCascader<string>)] = new() { ["Label"] = "Region" },
        [typeof(TbFileUpload)] = new() { ["Label"] = "Map" },
        [typeof(TbMarkdownEditor)] = new() { ["Label"] = "Notes" },
        [typeof(TbMentionInput)] = new() { ["Label"] = "Note" },
        [typeof(TbRichTextEditor)] = new() { ["Label"] = "Story" },
        [typeof(TbSlider<int>)] = new() { ["Label"] = "Distance" },
        [typeof(TbRangeSlider<int>)] = new() { ["Label"] = "Distance" },
        [typeof(TbMultiSlider<int>)] = new() { ["Label"] = "Guides", ["Value"] = new[] { 20, 60 } },
        [typeof(TbTagInput)] = new() { ["Label"] = "Tags" },
        [typeof(TbDurationField<TimeSpan>)] = new() { ["Label"] = "Estimate" },
        [typeof(TbMenu)] = new() { ["ChildContent"] = Child<TbMenuItem>(("ChildContent", Text("Export"))) },
        [typeof(TbSpeedDial)] = new()
        {
            ["Label"] = "Add", ["ChildContent"] = Child<TbMenuItem>(("ChildContent", Text("Trail"))),
        },
        [typeof(TbContextMenu)] = new()
        {
            ["Items"] = (RenderFragment<ContextMenuContext>)(_ => Child<TbMenuItem>(("ChildContent", Text("Delete")))),
        },
        [typeof(TbKanban<string>)] = new()
        {
            ["AriaLabel"] = "Trail work",
            ["Columns"] = new[]
            {
                new KanbanColumn<string>("todo", "To do", ["Fix the bridge"]),
                new KanbanColumn<string>("done", "Done", []),
            },
            ["CardTemplate"] = (RenderFragment<string>)(card => Text(card)),
            ["OnMove"] = Ignore<SortableMove<string>>(),
        },
        [typeof(TbSortable<string>)] = new()
        {
            ["Label"] = "Rules", ["Items"] = new[] { "Archive", "Block" },
            ["ItemTemplate"] = (RenderFragment<string>)(rule => Text(rule)),
            ["OnMove"] = Ignore<SortableMove<string>>(),
        },
        [typeof(TbSplitter)] = new()
        {
            ["ChildContent"] = Children(Child<TbSplitterPane>(("Label", "Left"), ("Collapsible", true)),
                Child<TbSplitterPane>(("Label", "Right"))),
        },
    };

    // Components whose use their controls alone can't reach in bUnit, such as a link or a popup the browser opens,
    // driven through their testing helpers.
    private static readonly Dictionary<Type, Drive> Drives = new()
    {
        [typeof(TbBreadcrumbs)] = (_, cut) => cut.Find("a").ClickAsync(new()),
        [typeof(TbCard)] = (_, cut) => cut.Find("a").ClickAsync(new()),
        [typeof(TbNavMenu)] = (_, cut) => cut.Find("a").ClickAsync(new()),
        [typeof(TbTableOfContents)] = (_, cut) => cut.Find("a").ClickAsync(new()),
        [typeof(TbAutocomplete<string>)] = (_, cut) => cut.Tb().Autocomplete("Trail").ChooseAsync("Pi", "Pine"),
        [typeof(TbCascader<string>)] = (_, cut) => cut.Tb().Cascader("Region").ChooseAsync("Canada", "Ontario"),
        [typeof(TbColorPicker)] = (_, cut) => cut.Tb().ColorPicker("Color").ChooseAsync("#1f5fad"),
        [typeof(TbFileUpload)] = (_, cut) => cut.Tb().FileUpload("Map").ChooseAsync(
            InputFileContent.CreateFromText("Pine", "map.txt")),
        [typeof(TbMarkdownEditor)] = (_, cut) => cut.Tb().MarkdownEditor("Notes").EnterAsync("Pine"),
        [typeof(TbMentionInput)] = async (_, cut) =>
        {
            await cut.Tb().MentionInput("Note").TypeAsync("Pine");
            await cut.Tb().MentionInput("Note").LeaveAsync();
        },
        [typeof(TbRichTextEditor)] = (_, cut) => cut.Tb().RichTextEditor("Story").EnterAsync("<p>Pine</p>"),
        [typeof(TbSlider<int>)] = (_, cut) => cut.Tb().Slider("Distance").SetAsync(30),
        [typeof(TbRangeSlider<int>)] = (_, cut) => cut.Tb().RangeSlider("Distance").SetAsync(10, 30),
        [typeof(TbMultiSlider<int>)] = (_, cut) => cut.Tb().MultiSlider("Guides").MoveAsync(0, 10),
        [typeof(TbTagInput)] = (_, cut) => cut.Tb().TagInput("Tags").AddAsync("Pine"),
        [typeof(TbSelect<string>)] = (_, cut) => cut.Tb().Select("Size").ChooseAsync("Large"),
        [typeof(TbMultiSelect<string>)] = (_, cut) => cut.Tb().Select("Sizes").ChooseAsync("Large"),
        [typeof(TbTreeSelect<string, string>)] = (_, cut) => cut.Tb().TreeSelect("Place").ChooseAsync("North"),
        [typeof(TbMultiTreeSelect<string, string>)] = (_, cut) => cut.Tb().TreeSelect("Place").CheckAsync("North"),
        [typeof(TbMenu)] = (_, cut) => cut.Tb().Menu("Sample").OpenAsync(),
        [typeof(TbPopover)] = (_, cut) => cut.Tb().Popover("Sample").OpenAsync(),
        [typeof(TbSpeedDial)] = (_, cut) => cut.Tb().Menu("Add").OpenAsync(),
        // Its driver doesn't open it as the browser does, so the script's report of the menu opening is raised here.
        [typeof(TbContextMenu)] = (test, cut) => cut.InvokeAsync(() =>
            ((DotNetObjectReference<MenuEvents>)test.JSInterop.Invocations["createContextMenu"].Single().Arguments[2]!)
            .Value.OnToggle(true)),
        [typeof(TbHotkey)] = (_, cut) => cut.Tb().Hotkey("Sample").PressAsync(),
        [typeof(TbPieChart<string>)] = (_, cut) => cut.Tb().PieChart().ClickSliceAsync("Pine"),
        [typeof(TbAppShell)] = (_, cut) => cut.Find("[data-part=menu-button]").ClickAsync(new()),
        [typeof(TbCommandPalette<string>)] = (_, cut) => cut.Tb().CommandPalette().ChooseAsync("New tab"),
        [typeof(TbOverlay)] = (_, cut) => cut.Tb().Overlay().PressEscapeAsync(),
        [typeof(TbTreeView<string, string>)] = (_, cut) => cut.Tb().Tree().SelectAsync("South"),
        [typeof(TbKanban<string>)] = (_, cut) => cut.Tb().Kanban().MoveToColumnAsync("Fix the bridge", "Done"),
        [typeof(TbSortable<string>)] = (_, cut) => cut.Tb().Sortable().MoveAsync("Archive", 1),
        [typeof(TbSplitter)] = (_, cut) => cut.Tb().Splitter("Resize Left").CollapseAsync(),
        // Its controls are typed into with words that aren't a duration.
        [typeof(TbDurationField<TimeSpan>)] = (_, cut) => cut.Tb().DurationField("Estimate").StepAsync(1),
    };

    public TelemetryUseContractTests()
    {
        this.AddTrailblazor();
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    private static IEnumerable<Type> Named => ComponentContractTests.Components.Select(row => row.Data)
        .Where(type => type.GetProperty(nameof(TbButton.TelemetryName)) is not null);

    public static TheoryData<Type> Used => new(Named.Where(type => !NotUsed.ContainsKey(type)));

    [Theory, MemberData(nameof(Used))]
    public async Task TelemetryName_ShouldCountAUse_WhenAUserDrivesTheComponent(Type component)
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var cut = Render<DynamicComponent>(parameters => parameters
            .Add(host => host.Type, StandIns.GetValueOrDefault(component, component))
            .Add(host => host.Parameters, ParametersOf(component)));

        await (Drives.TryGetValue(component, out var drive) ? drive(this, cut)
            : ContractRules.UseEveryControlAsync(cut));

        Assert.Contains(Name,
            used.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.telemetry_name"]));
    }

    [Theory, MemberData(nameof(Used))]
    public async Task Click_ShouldSayTheKeyboardMadeIt_WhenItHasNoDetail(Type component)
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var cut = Render<DynamicComponent>(parameters => parameters
            .Add(host => host.Type, StandIns.GetValueOrDefault(component, component))
            .Add(host => host.Parameters, ParametersOf(component)));

        for (var at = 0; at < cut.FindAll(Clickable).Count; at++)
        {
            await cut.FindAll(Clickable)[at].ClickAsync(new MouseEventArgs());
        }

        // A field counts change for its new value, whatever set it.
        var untold = used.GetMeasurementSnapshot().Select(use => use.Tags)
            .Where(tags => Equals(tags["trailblazor.telemetry_name"], Name)
                && !Equals(tags.GetValueOrDefault("trailblazor.input"), "keyboard"))
            .Select(tags => $"{tags.GetValueOrDefault("trailblazor.action")}").Where(action => action != "change");
        Assert.Equal(Untold.Keys.Where(use => use.Component == component).Select(use => use.Action).Order(),
            untold.Distinct().Order());
    }

    [Fact]
    public void Tables_ShouldNameOnlyNamedComponents_WhenRead()
    {
        var named = Named.ToHashSet();

        Assert.Empty(NotUsed.Keys.Concat(Content.Keys).Concat(Drives.Keys).Concat(StandIns.Keys)
            .Where(type => !named.Contains(type)).Select(type => type.Name));
        Assert.Empty(NotUsed.Keys.Where(type => Content.ContainsKey(type) || Drives.ContainsKey(type))
            .Select(type => type.Name));
    }

    private static Dictionary<string, object> ParametersOf(Type component)
    {
        var parameters = ValueContractTests.BaseParameters(component);
        parameters[nameof(TbButton.TelemetryName)] = Name;
        foreach (var (name, value) in Content.GetValueOrDefault(component) ?? [])
        {
            parameters[name] = value;
        }

        return parameters;
    }

    private static RenderFragment Text(string text) => builder => builder.AddContent(0, text);

    private static RenderFragment Children(params RenderFragment[] children) => builder =>
    {
        foreach (var child in children)
        {
            builder.AddContent(0, child);
        }
    };

    private static RenderFragment Child<T>(params (string Name, object? Value)[] parameters) where T : IComponent =>
        builder =>
        {
            builder.OpenComponent<T>(0);
            foreach (var (name, value) in parameters)
            {
                builder.AddComponentParameter(1, name, value);
            }

            builder.CloseComponent();
        };

    private static RenderFragment Series(string name) => Child<TbBarSeries<string>>(("Name", name),
        ("Value", (Func<string, object?>)(_ => 1)));

    private static EventCallback<T> Ignore<T>() => EventCallback.Factory.Create<T>(new object(), _ => { });

    private static Dictionary<string, object> Options(string label) => new()
    {
        ["Label"] = label, ["ChildContent"] = Child<TbOption<string>>(("Value", "L"), ("ChildContent", Text("Large"))),
    };

    private static Dictionary<string, object> Places() => new()
    {
        ["Label"] = "Place", ["Items"] = new[] { "North", "South" },
        ["ItemText"] = (Func<string, string>)(place => place), ["KeySelector"] = (Func<string, string>)(place => place),
    };

    internal sealed class Trail
    {
        public string Name { get; set; } = "Pine";
    }
}
