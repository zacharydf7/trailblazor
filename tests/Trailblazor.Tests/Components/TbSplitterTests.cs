using System.Diagnostics.Metrics;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;

namespace Trailblazor.Tests.Components;

public class TbSplitterTests : BunitContext
{
    public TbSplitterTests()
    {
        this.AddTrailblazor();
    }

    [Fact]
    public void Render_ShouldPutANamedSeparatorBetweenEachPair_WhenGivenPanes()
    {
        var cut = RenderSplitter(new Pane("Trails", 25), new Pane("Map"), new Pane("Details", 25));

        var separators = cut.FindAll("[role=separator]");
        Assert.Equal(["Resize Trails", "Resize Map"],
            separators.Select(separator => separator.GetAttribute("aria-label")));
        Assert.Equal(["25", "50"], separators.Select(separator => separator.GetAttribute("aria-valuenow")));
        Assert.Equal(cut.FindAll("[data-part=pane]")[0].Id, separators[0].GetAttribute("aria-controls"));
        Assert.Equal("vertical", separators[0].GetAttribute("aria-orientation"));
    }

    [Fact]
    public void Render_ShouldGiveACollapsedPanesShareToTheOthers_WhenOneIsCollapsed()
    {
        var cut = RenderSplitter(new Pane("Trails", 25, Collapsed: true), new Pane("Map"), new Pane("Details", 25));

        var panes = cut.FindAll("[data-part=pane]");
        Assert.True(panes[0].HasAttribute("data-collapsed"));
        Assert.Equal([true, false, false], panes.Select(pane => pane.HasAttribute("inert")));
        Assert.Contains("flex-grow: 0;", panes[0].GetAttribute("style"));
        Assert.Equal("0", cut.FindAll("[role=separator]")[0].GetAttribute("aria-valuenow"));
        Assert.Equal("75", cut.FindAll("[role=separator]")[1].GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void Render_ShouldKeepEachPaneWithinItsLimits_WhenItsSizeIsOutside()
    {
        var cut = RenderSplitter(new Pane("Left", 60, MaxSize: 40), new Pane("Right"));

        var separator = cut.Find("[role=separator]");
        Assert.Equal("40", separator.GetAttribute("aria-valuemax"));
        Assert.Equal("40", separator.GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void Render_ShouldNotReportCollapsed_WhenTheParentSetsIt()
    {
        var reports = new List<bool>();
        var cut = RenderSplitter(new Pane("Left", 30, Collapsible: true, Collapsed: true, OnCollapsed: reports.Add),
            new Pane("Right"));

        cut.Render(parameters => parameters.Add(splitter => splitter.ChildContent, builder =>
        {
            AddPane(builder, new Pane("Left", 30, Collapsible: true, OnCollapsed: reports.Add));
            AddPane(builder, new Pane("Right"));
        }));

        Assert.False(cut.Find("[data-part=pane]").HasAttribute("data-collapsed"));
        Assert.Empty(reports);
    }

    [Fact]
    public void Render_ShouldStartTheRangeAtZero_WhenThePaneCanCollapse()
    {
        var cut = RenderSplitter(new Pane("Left", 30, Collapsible: true, MinSize: 15), new Pane("Right"));

        Assert.Equal("0", cut.Find("[role=separator]").GetAttribute("aria-valuemin"));
    }

    [Fact]
    public async Task Resize_ShouldKeepTheNewSizes_WhenThePanesAreRenderedAgainWithTheirOldSize()
    {
        var sizes = new List<double?>();
        var module = SetUpScript();
        var cut = RenderSplitter(new Pane("Left", 30, OnSize: sizes.Add), new Pane("Right"));
        var report = (DotNetObjectReference<SplitterReport>)module.Invocations["attachSplitter"].Single().Arguments[1]!;

        await cut.InvokeAsync(() => report.Value.OnResize(PaneIds(cut), [45, 55], 1));
        cut.Render();

        Assert.Equal([45d], sizes);
        Assert.Equal("45", cut.Find("[role=separator]").GetAttribute("aria-valuenow"));
    }

    [Fact]
    public async Task Resize_ShouldMarkTheReportOnlyWithEverySize_WhenAPanesBindingRendersThePageMidway()
    {
        var module = SetUpScript();
        string? markedWhileSizing = null;
        IRenderedComponent<BoundPanes>? cut = null;
        cut = Render<BoundPanes>(parameters => parameters.Add(host => host.OnRightSize,
            () => markedWhileSizing = cut!.Find("[data-part=splitter]").GetAttribute("data-report")));
        var report = (DotNetObjectReference<SplitterReport>)module.Invocations["attachSplitter"].Single().Arguments[1]!;

        await cut.InvokeAsync(() => report.Value.OnResize(PaneIds(cut.FindComponent<TbSplitter>()), [40, 60], 7));

        // The left pane's binding rendered the page before the right pane had its size.
        Assert.Equal("0", markedWhileSizing);
        Assert.Equal("7", cut.Find("[data-part=splitter]").GetAttribute("data-report"));
    }

    [Theory]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 1)]
    public async Task Toggle_ShouldCollapseThePaneBeforeOrElseAfter_WhenEnterIsPressed(bool first, bool second,
        int collapsed)
    {
        var module = SetUpScript();
        var cut = RenderSplitter(new Pane("Left", 30, Collapsible: first), new Pane("Right", Collapsible: second));
        var report = (DotNetObjectReference<SplitterReport>)module.Invocations["attachSplitter"].Single().Arguments[1]!;
        var toggles = cut.Find("[role=separator]").GetAttribute("data-toggles");

        await cut.InvokeAsync(() => report.Value.OnToggle(PaneIds(cut)[0]));

        Assert.Equal(PaneIds(cut)[collapsed], toggles);
        Assert.True(cut.FindAll("[data-part=pane]")[collapsed].HasAttribute("data-collapsed"));
    }

    [Fact]
    public async Task Toggle_ShouldCountTheToggleOnceCollapsedChangedHasFinished_WhenTheHandlerIsSlow()
    {
        var module = SetUpScript();
        var changed = new TaskCompletionSource();
        var cut = Render<TbSplitter>(parameters => parameters
            .AddChildContent<TbSplitterPane>(pane => pane.Add(p => p.Label, "Left").Add(p => p.Collapsible, true)
                .Add(p => p.CollapsedChanged, (bool _) => changed.Task))
            .AddChildContent<TbSplitterPane>(pane => pane.Add(p => p.Label, "Right")));
        var report = (DotNetObjectReference<SplitterReport>)module.Invocations["attachSplitter"].Single().Arguments[1]!;
        string? Commits() => cut.Find("[data-part=splitter]").GetAttribute("data-commits");

        var toggling = cut.InvokeAsync(() => report.Value.OnToggle(PaneIds(cut)[0]));
        // The app can render the splitter while its handler runs, which mustn't show the toggle counted yet.
        cut.Render();
        var pending = Commits();
        await cut.InvokeAsync(changed.SetResult);
        await toggling;

        Assert.Equal(("0", "1"), (pending, Commits()));
    }

    [Fact]
    public async Task Toggle_ShouldRestoreThePaneBeforeFirst_WhenTheLastPaneIsCollapsedToo()
    {
        var module = SetUpScript();
        var cut = RenderSplitter(new Pane("Left", 30, Collapsible: true, Collapsed: true),
            new Pane("Right", Collapsible: true, Collapsed: true));
        var report = (DotNetObjectReference<SplitterReport>)module.Invocations["attachSplitter"].Single().Arguments[1]!;
        string? Toggles() => cut.Find("[role=separator]").GetAttribute("data-toggles");
        Assert.Equal(PaneIds(cut)[0], Toggles());

        await cut.InvokeAsync(() => report.Value.OnToggle(PaneIds(cut)[0]));
        Assert.False(cut.FindAll("[data-part=pane]")[0].HasAttribute("data-collapsed"));
        Assert.True(cut.FindAll("[data-part=pane]")[1].HasAttribute("data-collapsed"));
        Assert.Equal(PaneIds(cut)[1], Toggles());

        await cut.InvokeAsync(() => report.Value.OnToggle(PaneIds(cut)[0]));
        Assert.False(cut.FindAll("[data-part=pane]")[1].HasAttribute("data-collapsed"));
    }

    [Fact]
    public async Task Toggle_ShouldCollapseThePaneBefore_WhenAMiddlePaneAfterItIsCollapsed()
    {
        var module = SetUpScript();
        var cut = RenderSplitter(new Pane("Left", 30, Collapsible: true),
            new Pane("Middle", 30, Collapsible: true, Collapsed: true), new Pane("Right"));
        var report = (DotNetObjectReference<SplitterReport>)module.Invocations["attachSplitter"].Single().Arguments[1]!;

        await cut.InvokeAsync(() => report.Value.OnToggle(PaneIds(cut)[0]));

        Assert.True(cut.FindAll("[data-part=pane]")[0].HasAttribute("data-collapsed"));
        Assert.True(cut.FindAll("[data-part=pane]")[1].HasAttribute("data-collapsed"));
    }

    [Fact]
    public async Task Toggle_ShouldRestoreThePaneAtItsOwnSize_WhenTheOthersWereResizedWhileItWasCollapsed()
    {
        var module = SetUpScript();
        var cut = RenderSplitter(new Pane("Trails", 25, Collapsible: true), new Pane("Map"), new Pane("Details", 25));
        var report = (DotNetObjectReference<SplitterReport>)module.Invocations["attachSplitter"].Single().Arguments[1]!;
        var ids = PaneIds(cut);

        await cut.InvokeAsync(() => report.Value.OnToggle(ids[0]));
        await cut.InvokeAsync(() => report.Value.OnResize(ids, [0, 60, 40], 1));
        await cut.InvokeAsync(() => report.Value.OnToggle(ids[0]));

        Assert.Equal(["25", "45"],
            cut.FindAll("[role=separator]").Select(separator => separator.GetAttribute("aria-valuenow")));
    }

    [Fact]
    public async Task Resize_ShouldHoldAPaneAtItsLimit_WhenAnotherPaneIsCollapsed()
    {
        var module = SetUpScript();
        var cut = RenderSplitter(new Pane("Trails", 25, Collapsible: true), new Pane("Map", MinSize: 20),
            new Pane("Details", 25));
        var report = (DotNetObjectReference<SplitterReport>)module.Invocations["attachSplitter"].Single().Arguments[1]!;
        var ids = PaneIds(cut);
        await cut.InvokeAsync(() => report.Value.OnToggle(ids[0]));
        var map = () => cut.FindAll("[role=separator]")[1];

        // With Trails collapsed, Map's 20% of the whole is 26.67% of the 75% left open.
        Assert.Equal("27", map().GetAttribute("aria-valuemin"));
        Assert.Equal("26.67", cut.FindAll("[data-part=pane]")[1].GetAttribute("data-min"));
        await cut.InvokeAsync(() => report.Value.OnResize(ids, [0, 26.67, 73.33], 1));
        Assert.Equal("27", map().GetAttribute("aria-valuenow"));
        await cut.InvokeAsync(() => report.Value.OnToggle(ids[0]));

        Assert.Equal("25", cut.FindAll("[role=separator]")[0].GetAttribute("aria-valuenow"));
        Assert.Equal("20", map().GetAttribute("aria-valuenow"));
    }

    // The panes' sizes in percent, then their smallest and largest pixels, the length the browser reports, and what the
    // separators then say: the sizes, smallest and largest of the panes before them.
    [Theory]
    [InlineData("20|80", "240|", "|", 1000, "24", "24", "100")]
    [InlineData("20|80", "240|", "|", 2400, "20", "10", "100")]
    [InlineData("30|70", "|", "300|", 2000, "15", "0", "15")]
    // Every pane has a MaxPixels, so none of them counts.
    [InlineData("30|70", "|", "300|300", 2000, "30", "0", "100")]
    // Too small for both, which share the room in proportion.
    [InlineData("50|50", "300|500", "|", 400, "38", "38", "100")]
    // The first pane takes room from the others, which pushes the second below its own limit too.
    [InlineData("10|20|70", "400|180|", "|", 1000, "40|18", "40|18", "100|100")]
    [InlineData("60|20|20", "|200|", "300|", 1000, "30|35", "0|20", "30|100")]
    // The second pane was dragged down to nothing, and fills what the first one's MaxPixels leaves.
    [InlineData("100|0", "|", "400|", 1000, "40", "0", "40")]
    public async Task MinPixelsAndMaxPixels_ShouldLimitThePanes_WhenTheBrowserReportsTheirLength(string sizes,
        string least, string most, double length, string now, string smallest, string largest)
    {
        var module = SetUpScript();
        var (min, max) = (least.Split('|'), most.Split('|'));
        var cut = RenderSplitter([.. sizes.Split('|').Select((size, index) => new Pane($"Pane {index}", Number(size),
            MinPixels: Number(min.ElementAtOrDefault(index)), MaxPixels: Number(max.ElementAtOrDefault(index))))]);
        var report = (DotNetObjectReference<SplitterReport>)module.Invocations["attachSplitter"].Single().Arguments[1]!;

        await cut.InvokeAsync(() => report.Value.OnMeasure(length));

        string Read(string attribute) => string.Join('|', cut.FindAll("[role=separator]")
            .Select(separator => separator.GetAttribute(attribute)));
        Assert.Equal((now, smallest, largest), (Read("aria-valuenow"), Read("aria-valuemin"), Read("aria-valuemax")));

        static double? Number(string? text) =>
            string.IsNullOrEmpty(text) ? null : double.Parse(text, CultureInfo.InvariantCulture);
    }

    [Theory]
    // Both limits fit, so the larger of the first pane's counts.
    [InlineData(1000, "40", "30", "60")]
    // They don't, so the first pane keeps its MinSize and the second gets what that leaves.
    [InlineData(700, "30", "30", "70")]
    // The first pane's MinPixels asks for more than its MinSize, but its part of the room is less.
    [InlineData(300, "30", "30", "70")]
    public async Task MinPixels_ShouldLeaveRoomForEveryPane_WhenAPaneHasAMinSizeToo(double length, string now,
        string smallest, string smallestOfTheSecond)
    {
        var module = SetUpScript();
        var cut = RenderSplitter(new Pane("Left", 50, MinSize: 30, MinPixels: 150),
            new Pane("Right", 50, MinPixels: 600));
        var report = (DotNetObjectReference<SplitterReport>)module.Invocations["attachSplitter"].Single().Arguments[1]!;

        await cut.InvokeAsync(() => report.Value.OnMeasure(length));

        var separator = cut.Find("[role=separator]");
        Assert.Equal((now, smallest, smallestOfTheSecond), (separator.GetAttribute("aria-valuenow"),
            separator.GetAttribute("aria-valuemin"), cut.FindAll("[data-part=pane]")[1].GetAttribute("data-min")));
    }

    [Fact]
    public async Task MaxPixels_ShouldLeaveTheNextPaneAtItsLargest_WhenThatPaneFillsPastItsMaxSize()
    {
        var module = SetUpScript();
        var cut = RenderSplitter(new Pane("Main", MaxSize: 80), new Pane("Notes", 20, MaxPixels: 300));
        var report = (DotNetObjectReference<SplitterReport>)module.Invocations["attachSplitter"].Single().Arguments[1]!;

        await cut.InvokeAsync(() => report.Value.OnMeasure(2000));

        var separator = cut.Find("[role=separator]");
        Assert.Equal(("85", "85"), (separator.GetAttribute("aria-valuenow"), separator.GetAttribute("aria-valuemax")));
    }

    [Fact]
    public async Task Resize_ShouldKeepTheSizeOfAPaneHeldAtItsMaxPixels_WhenOtherPanesAreResized()
    {
        var module = SetUpScript();
        var held = new List<double?>();
        var cut = RenderSplitter(new Pane("Left", 20, MaxPixels: 300, OnSize: held.Add), new Pane("Map", 40),
            new Pane("Details", 40));
        var report = (DotNetObjectReference<SplitterReport>)module.Invocations["attachSplitter"].Single().Arguments[1]!;
        await cut.InvokeAsync(() => report.Value.OnMeasure(2500));

        await cut.InvokeAsync(() => report.Value.OnResize(PaneIds(cut), [12, 50, 38], 1));
        Assert.Equal(["12", "50"], cut.FindAll("[role=separator]").Select(each => each.GetAttribute("aria-valuenow")));

        await cut.InvokeAsync(() => report.Value.OnMeasure(1000));
        Assert.Empty(held);
        Assert.Equal("19", cut.Find("[role=separator]").GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void MinPixels_ShouldTellTheScript_WhenSetAfterTheFirstRender()
    {
        SetUpScript();
        double? least = null;
        var cut = Render<TbSplitter>(parameters => parameters.Add(splitter => splitter.ChildContent, builder =>
        {
            AddPane(builder, new Pane("Left", MinPixels: least));
            AddPane(builder, new Pane("Right"));
        }));

        least = 240;
        cut.Render();

        Assert.Equal("", cut.Find("[data-part=splitter]").GetAttribute("data-pixel-limits"));
    }

    [Fact]
    public async Task MinPixels_ShouldTurnOffTheGripsSmallerStep_WhenThePaneIsAtIt()
    {
        var module = SetUpScript();
        var cut = RenderSplitter(new Pane("Left", 20, MinPixels: 240), new Pane("Right"));
        var report = (DotNetObjectReference<SplitterReport>)module.Invocations["attachSplitter"].Single().Arguments[1]!;

        await cut.InvokeAsync(() => report.Value.OnMeasure(1000));

        Assert.Equal([false, true], cut.FindAll("[data-part=grip] [role=menuitem]")
            .Select(item => item.GetAttribute("aria-disabled") == "true"));
    }

    [Fact]
    public void MinPixelsAndMaxPixels_ShouldLimitThePanesInCss_WhenNoLengthIsKnownYet()
    {
        var cut = RenderSplitter(new Pane("Left", 20, MinPixels: 240, MaxPixels: 400), new Pane("Right", MinSize: 25));
        var plain = RenderSplitter(new Pane("Left", 20, MinSize: 10), new Pane("Right"));

        Assert.Equal(["flex-grow: 2000; min-inline-size: max(calc((100% - 1px) * 0), min(240px, calc((100% - 1px) * 0.75)));"
                + " max-inline-size: 400px; ",
            "flex-grow: 8000; min-inline-size: calc((100% - 1px) * 0.25); "],
            cut.FindAll("[data-part=pane]").Select(pane => pane.GetAttribute("style")));
        Assert.Equal("flex-grow: 20; ", plain.Find("[data-part=pane]").GetAttribute("style"));

        cut.Render(parameters => parameters.Add(splitter => splitter.Vertical, true));
        Assert.Contains("max-block-size: 400px", cut.Find("[data-part=pane]").GetAttribute("style"));
    }

    private sealed class MapPane : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbSplitterPane>(0);
            builder.AddComponentParameter(1, nameof(TbSplitterPane.Label), "Map");
            builder.CloseComponent();
        }
    }

    // The component has no parameters, so Blazor doesn't render it again along with the splitter.
    [Fact]
    public async Task Resize_ShouldReachThePanes_WhenTheyAreInAnotherComponent()
    {
        var module = SetUpScript();
        var cut = Render<TbSplitter>(parameters => parameters.AddChildContent<MapPane>().AddChildContent<MapPane>());
        var report = (DotNetObjectReference<SplitterReport>)module.Invocations["attachSplitter"].Single().Arguments[1]!;

        await cut.InvokeAsync(() => report.Value.OnResize(PaneIds(cut), [70, 30], 1));

        Assert.Equal("70", cut.Find("[role=separator]").GetAttribute("aria-valuenow"));
    }

    [Fact]
    public async Task Order_ShouldPutAPaneAddedLaterInItsPlace_WhenTheBrowserReportsTheMarkupOrder()
    {
        var module = SetUpScript();
        var showOutline = false;
        var cut = Render<TbSplitter>(parameters => parameters.Add(splitter => splitter.ChildContent, builder =>
        {
            if (showOutline)
            {
                AddPane(builder, new Pane("Outline", 20));
            }

            AddPane(builder, new Pane("Editor"));
            AddPane(builder, new Pane("Preview", 30));
        }));
        var report = (DotNetObjectReference<SplitterReport>)module.Invocations["attachSplitter"].Single().Arguments[1]!;
        showOutline = true;
        cut.Render();

        await cut.InvokeAsync(() => report.Value.OnOrder(PaneIds(cut)));

        Assert.Equal(["Resize Outline", "Resize Editor"],
            cut.FindAll("[role=separator]").Select(separator => separator.GetAttribute("aria-label")));
    }

    [Fact]
    public void Attach_ShouldApplyTheSavedLayout_WhenTheScriptHandsOneBack()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/splitter.js");
        var handle = module.SetupModule("attachSplitter", _ => true);
        handle.Setup<SplitterLayout?>("saved", "trip").SetResult(new([40, 60], [false, false]));
        handle.SetupVoid("save", _ => true);

        var cut = Render<TbSplitter>(parameters => parameters.Add(splitter => splitter.PersistenceKey, "trip")
            .Add(splitter => splitter.ChildContent, builder =>
            {
                AddPane(builder, new Pane("Left", 30));
                AddPane(builder, new Pane("Right"));
            }));

        Assert.Equal("40", cut.Find("[role=separator]").GetAttribute("aria-valuenow"));
        Assert.Equal("trip", handle.Invocations["saved"].Single().Arguments[0]);
    }

    [Fact]
    public void PersistenceKey_ShouldReadAndSaveUnderTheNewKey_WhenTheKeyArrivesOrChangesLater()
    {
        var handle = JSInterop.SetupModule("./_content/Trailblazor/splitter.js")
            .SetupModule("attachSplitter", _ => true);
        handle.Mode = JSRuntimeMode.Loose;
        handle.Setup<SplitterLayout?>("saved", "walk").SetResult(new([40, 60], [false, false]));
        var cut = RenderSplitter(new Pane("Left", 30, Collapsible: true), new Pane("Right"));
        Assert.Empty(handle.Invocations["saved"]);

        // The key arrives after the splitter attached, as one read from the user's profile does.
        cut.Render(parameters => parameters.Add(splitter => splitter.PersistenceKey, "trip"));
        MenuItem(cut, "Collapse Left").Click();
        Assert.NotEmpty(handle.Invocations["save"]);
        Assert.All(handle.Invocations["save"], call => Assert.Equal("trip", call.Arguments[0]));

        // A layout is saved under the next key, so it shows, and what the user does next is saved under that key.
        cut.Render(parameters => parameters.Add(splitter => splitter.PersistenceKey, "walk"));
        Assert.Equal("40", cut.Find("[role=separator]").GetAttribute("aria-valuenow"));
        MenuItem(cut, "Collapse Left").Click();

        Assert.Equal(["trip", "walk"], handle.Invocations["saved"].Select(call => call.Arguments[0]));
        Assert.Equal("walk", handle.Invocations["save"][^1].Arguments[0]);
    }

    [Fact]
    public void Render_ShouldGiveEachSeparatorAGripMenuOutOfTheTabOrder_WhenGivenPanes()
    {
        var cut = RenderSplitter(new Pane("Trails", 25, Collapsible: true), new Pane("Map"), new Pane("Details", 25));

        var grips = cut.FindAll("[data-part=grip] > [data-part=trigger]");
        Assert.Equal(["Size of Trails", "Size of Map"], grips.Select(grip => grip.GetAttribute("aria-label")));
        Assert.All(grips, grip => Assert.Equal("-1", grip.GetAttribute("tabindex")));
        Assert.Equal(["Make Trails larger", "Make Trails smaller", "Collapse Trails"], MenuItems(cut, 0));
        Assert.Equal(["Make Map larger", "Make Map smaller"], MenuItems(cut, 1));
    }

    [Theory]
    [InlineData(false, "Hide section 1")]
    [InlineData(true, "Show section 1")]
    public void Labels_ShouldWordTheSeparatorsAndTheirMenus_WhenGiven(bool collapsed, string toggle)
    {
        var labels = new SplitterLabels
        {
            Resize = "Drag {0}", Menu = "Menu for {0}", Larger = "Grow {0}", Smaller = "Shrink {0}", Collapse = "Hide {0}",
            Restore = "Show {0}", Pane = "section {0}",
        };
        var cut = Render<TbSplitter>(parameters => parameters.Add(splitter => splitter.Labels, labels)
            .Add(splitter => splitter.ChildContent, builder =>
            {
                AddPane(builder, new Pane(null, 30, Collapsible: true, Collapsed: collapsed));
                AddPane(builder, new Pane("Map"));
            }));

        Assert.Equal("Drag section 1", cut.Find("[role=separator]").GetAttribute("aria-label"));
        Assert.Equal("Menu for section 1",
            cut.Find("[data-part=grip] > [data-part=trigger]").GetAttribute("aria-label"));
        Assert.Equal(["Grow section 1", "Shrink section 1", toggle], MenuItems(cut, 0));
    }

    [Theory]
    [InlineData(10, "Make Left larger")]
    [InlineData(-10, "Make Left smaller")]
    public void Grip_ShouldStepTheSeparatorBy10_WhenItsMenuResizes(double delta, string item)
    {
        var handle = JSInterop.SetupModule("./_content/Trailblazor/splitter.js")
            .SetupModule("attachSplitter", _ => true);
        handle.Mode = JSRuntimeMode.Loose;
        var cut = RenderSplitter(new Pane("Left", 30), new Pane("Right"));

        MenuItem(cut, item).Click();

        var step = handle.Invocations["step"].Single();
        Assert.IsType<ElementReference>(step.Arguments[0]);
        Assert.Equal(delta, step.Arguments[1]);
    }

    [Theory]
    [InlineData(true, false, "Left", 0)]
    [InlineData(false, true, "Right", 1)]
    public void Grip_ShouldCollapseAndRestoreThePaneBeforeOrElseAfter_WhenItsMenuToggles(bool first, bool second,
        string name, int collapsed)
    {
        SetUpScript();
        var cut = RenderSplitter(new Pane("Left", 30, Collapsible: first), new Pane("Right", Collapsible: second));
        var pane = () => cut.FindAll("[data-part=pane]")[collapsed];

        MenuItem(cut, $"Collapse {name}").Click();
        Assert.True(pane().HasAttribute("data-collapsed"));
        MenuItem(cut, $"Restore {name}").Click();

        Assert.False(pane().HasAttribute("data-collapsed"));
    }

    [Fact]
    public void Grip_ShouldRestoreTheLastPane_WhenThePaneBeforeItCanCollapseToo()
    {
        SetUpScript();
        var cut = RenderSplitter(new Pane("Left", 30, Collapsible: true),
            new Pane("Right", Collapsible: true, Collapsed: true));

        MenuItem(cut, "Restore Right").Click();

        Assert.False(cut.FindAll("[data-part=pane]")[1].HasAttribute("data-collapsed"));
    }

    [Theory]
    [InlineData(40, false, "true", null)]
    [InlineData(15, false, null, "true")]
    [InlineData(30, true, "true", "true")]
    public void Render_ShouldDisableTheGripsSteps_WhenAPaneIsAtItsLimitOrCollapsed(double size, bool collapsed,
        string? larger, string? smaller)
    {
        var cut = RenderSplitter(new Pane("Left", size, Collapsible: true, Collapsed: collapsed, MinSize: 15,
            MaxSize: 40), new Pane("Right", MinSize: 10));

        Assert.Equal(larger, MenuItem(cut, "Make Left larger").GetAttribute("aria-disabled"));
        Assert.Equal(smaller, MenuItem(cut, "Make Left smaller").GetAttribute("aria-disabled"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenAPanesLimitsAreOutOfRange()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        const string sizes = "both have to be from 0 to 100, with MinSize no larger than MaxSize.";
        const string pixels = "both have to be more than 0, with MinPixels no larger than MaxPixels.";

        Assert.Equal($"TbSplitterPane \"Left\" has a MinSize of 60.5 and a MaxSize of 40; {sizes}",
            ErrorOf(new Pane("Left", MinSize: 60.5, MaxSize: 40)));
        Assert.Equal($"TbSplitterPane \"Left\" has a MinPixels of 0 and a MaxPixels of null; {pixels}",
            ErrorOf(new Pane("Left", MinPixels: 0)));
        Assert.Equal($"TbSplitterPane \"Left\" has a MinPixels of 300 and a MaxPixels of 200; {pixels}",
            ErrorOf(new Pane("Left", MinPixels: 300, MaxPixels: 200)));

        string ErrorOf(Pane pane) => Assert.Throws<InvalidOperationException>(() => RenderSplitter(pane)).Message;
    }

    [Fact]
    public void Render_ShouldThrow_WhenAPaneIsOutsideASplitter()
    {
        Assert.Throws<InvalidOperationException>(() => Render<TbSplitterPane>());
    }

    [Fact]
    public async Task TelemetryName_ShouldCountResizingAndCollapsing_WhenGiven()
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var module = SetUpScript();
        var cut = RenderSplitter(new Pane("Left", 30, Collapsible: true), new Pane("Right"));
        cut.Render(parameters => parameters.Add(splitter => splitter.TelemetryName, "map-and-list"));
        var report = (DotNetObjectReference<SplitterReport>)module.Invocations["attachSplitter"].Single().Arguments[1]!;

        await cut.InvokeAsync(() => report.Value.OnResize(PaneIds(cut), [45, 55], 1));
        await cut.Tb().Splitter("Resize Left").CollapseAsync();

        Assert.Equal(["resize", "collapse"],
            used.GetMeasurementSnapshot().Select(measurement => measurement.Tags["trailblazor.action"]));
    }

    // The script's handle answers with defaults, so the splitter finds no saved layout.
    private BunitJSModuleInterop SetUpScript()
    {
        var module = JSInterop.SetupModule("./_content/Trailblazor/splitter.js");
        module.SetupModule("attachSplitter", _ => true).Mode = JSRuntimeMode.Loose;
        return module;
    }

    private static IEnumerable<string> MenuItems(IRenderedComponent<TbSplitter> cut, int grip) =>
        cut.FindAll("[data-part=grip]")[grip].QuerySelectorAll("[role=menuitem]")
            .Select(item => item.TextContent.Trim());

    private static AngleSharp.Dom.IElement MenuItem(IRenderedComponent<TbSplitter> cut, string text) =>
        cut.FindAll("[data-part=grip] [role=menuitem]").Single(item => item.TextContent.Trim() == text);

    private static string[] PaneIds(IRenderedComponent<TbSplitter> cut) =>
        [.. cut.FindAll(".tb-splitter > [data-part=pane]").Select(pane => pane.Id!)];

    [Theory]
    [InlineData(null, null)]
    [InlineData(Breakpoint.Xs, null)]
    [InlineData(Breakpoint.Sm, "640")]
    [InlineData(Breakpoint.Xl, "1280")]
    public void Render_ShouldGiveTheScriptTheBreakpointsWidth_WhenGivenStackBelow(Breakpoint? below, string? width)
    {
        var cut = Render<TbSplitter>(parameters => parameters.Add(splitter => splitter.StackBelow, below));

        Assert.Equal(width, cut.Find("[data-part=splitter]").GetAttribute("data-stack-below"));
    }

    private IRenderedComponent<TbSplitter> RenderSplitter(params Pane[] panes) =>
        Render<TbSplitter>(parameters => parameters.Add(splitter => splitter.ChildContent, builder =>
        {
            foreach (var pane in panes)
            {
                AddPane(builder, pane);
            }
        }));

    private void AddPane(RenderTreeBuilder builder, Pane pane)
    {
        builder.OpenComponent<TbSplitterPane>(0);
        builder.AddAttribute(1, nameof(TbSplitterPane.Label), pane.Label);
        builder.AddAttribute(2, nameof(TbSplitterPane.Size), pane.Size);
        builder.AddAttribute(3, nameof(TbSplitterPane.Collapsible), pane.Collapsible);
        builder.AddAttribute(4, nameof(TbSplitterPane.Collapsed), pane.Collapsed);
        builder.AddAttribute(5, nameof(TbSplitterPane.MinSize), pane.MinSize);
        builder.AddAttribute(6, nameof(TbSplitterPane.MaxSize), pane.MaxSize);
        builder.AddAttribute(7, nameof(TbSplitterPane.MinPixels), pane.MinPixels);
        builder.AddAttribute(8, nameof(TbSplitterPane.MaxPixels), pane.MaxPixels);
        builder.AddAttribute(9, nameof(TbSplitterPane.SizeChanged),
            EventCallback.Factory.Create<double?>(this, size => pane.OnSize?.Invoke(size)));
        builder.AddAttribute(10, nameof(TbSplitterPane.CollapsedChanged),
            EventCallback.Factory.Create<bool>(this, collapsed => pane.OnCollapsed?.Invoke(collapsed)));
        builder.CloseComponent();
    }

    // Two panes bound as @bind-Size binds them, so each size change renders this host, and the splitter with it.
    private sealed class BoundPanes : ComponentBase
    {
        private double? _left = 30;
        private double? _right = 70;

        [Parameter]
        public Action? OnRightSize { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TbSplitter>(0);
            builder.AddAttribute(1, nameof(TbSplitter.ChildContent), (RenderFragment)(content =>
            {
                content.OpenComponent<TbSplitterPane>(2);
                content.AddAttribute(3, nameof(TbSplitterPane.Label), "Left");
                content.AddAttribute(4, nameof(TbSplitterPane.Size), _left);
                content.AddAttribute(5, nameof(TbSplitterPane.SizeChanged),
                    EventCallback.Factory.Create<double?>(this, size => _left = size));
                content.CloseComponent();
                content.OpenComponent<TbSplitterPane>(6);
                content.AddAttribute(7, nameof(TbSplitterPane.Label), "Right");
                content.AddAttribute(8, nameof(TbSplitterPane.Size), _right);
                content.AddAttribute(9, nameof(TbSplitterPane.SizeChanged), EventCallback.Factory.Create<double?>(this,
                    size =>
                    {
                        OnRightSize?.Invoke();
                        _right = size;
                    }));
                content.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    private sealed record Pane(string? Label, double? Size = null, bool Collapsible = false, bool Collapsed = false,
        double MinSize = 0, double MaxSize = 100, Action<double?>? OnSize = null, Action<bool>? OnCollapsed = null,
        double? MinPixels = null, double? MaxPixels = null);
}
