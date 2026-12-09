using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Trailblazor.Tests.Components;

public class TbDockManagerChangeGuardTests : BunitContext
{
    private static readonly DockLayout Hike = new(new DockSplit(new DockGroup("trails", "map"), new DockGroup("notes")));

    private readonly BunitJSModuleInterop _module;
    private readonly List<DockLayout> _changes = [];
    private readonly List<DockLayoutChange> _asked = [];
    private Func<Task<bool>> _answer = () => Task.FromResult(false);
    private string? _keptInView;
    private Func<Task<bool>>? _canCloseTrails;

    public TbDockManagerChangeGuardTests()
    {
        this.AddTrailblazor();
        _module = JSInterop.SetupModule("./_content/Trailblazor/dock-manager.js");
        _module.SetupModule("attachDock", _ => true).Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData("select")]
    [InlineData("close")]
    [InlineData("move")]
    [InlineData("maximize")]
    [InlineData("auto-hide")]
    [InlineData("resize")]
    [InlineData("float")]
    public async Task CanChangeLayout_ShouldKeepTheLayout_WhenItAnswersNoToAChangeTheUserMakes(string change)
    {
        var cut = RenderDock(Hike);

        await ChangeAsync(cut, change);

        Assert.Single(_asked);
        Assert.Empty(_changes);
        Assert.Same(Hike, _asked[0].From);
        Assert.Equal(["Trails", "Notes"], cut.Tb().Dock().Showing);
        Assert.Equal([["Trails", "Map"], ["Notes"]], cut.FindAll("[data-part=group]")
            .Select(group => group.QuerySelectorAll("[role=tab]").Select(tab => tab.TextContent.Trim())));
    }

    [Theory]
    [InlineData("move window")]
    [InlineData("resize window")]
    [InlineData("slide out")]
    [InlineData("resize slid-out")]
    [InlineData("restore")]
    public async Task CanChangeLayout_ShouldKeepTheLayout_WhenItAnswersNoToAChangeOfAWindowAStripOrAFilledDock(
        string change)
    {
        var start = change switch
        {
            "move window" or "resize window" => Hike.FloatAt("notes", 20, 20, 40, 40),
            "slide out" => Hike.AutoHide("notes", DockPosition.Start),
            "resize slid-out" => Hike.AutoHide("notes", DockPosition.Start).Open("notes"),
            _ => Hike.Maximize("trails"),
        };
        var cut = RenderDock(start);

        await (change switch
        {
            "move window" => cut.InvokeAsync(() => Report().OnFloat("notes", 30, 25, 40, 40, false, 1)),
            "resize window" => cut.InvokeAsync(() => Report().OnFloat("notes", 20, 20, 50, 45, true, 1)),
            "slide out" => cut.Find("[data-part=strip-button]").ClickAsync(),
            "resize slid-out" => cut.InvokeAsync(() => Report().OnSlide("notes", 40, 1)),
            _ => cut.InvokeAsync(() => Report().OnMaximize("trails")),
        });

        Assert.Same(start, Assert.Single(_asked).From);
        Assert.Empty(_changes);
    }

    [Fact]
    public async Task CanChangeLayout_ShouldNotBeAsked_WhenASlidOutPanelSlidesBack()
    {
        var cut = RenderDock(Hike.AutoHide("notes", DockPosition.Start).Open("notes"));

        await cut.Find("[data-part=strip-button]").ClickAsync();

        Assert.Empty(_asked);
        Assert.Null(Assert.Single(_changes).Revealed);
    }

    [Fact]
    public async Task CanChangeLayout_ShouldGetBothLayoutsAndLetTheChangeThrough_WhenItAnswersYes()
    {
        _answer = () => Task.FromResult(true);
        var cut = RenderDock(Hike);

        await ChangeAsync(cut, "close");

        var asked = Assert.Single(_asked);
        Assert.Same(Hike, asked.From);
        Assert.Equal(Hike.Close("trails"), asked.To);
        Assert.Equal(asked.To, Assert.Single(_changes));
        Assert.Equal(["Map", "Notes"], cut.Tb().Dock().Panels);
    }

    [Fact]
    public void CanChangeLayout_ShouldNotBeAsked_WhenTheAppChangesTheLayout()
    {
        var cut = RenderDock(Hike);

        cut.Render(parameters => parameters.Add(dock => dock.Layout, Hike.Close("trails")));

        Assert.Empty(_asked);
        Assert.Equal(["Map", "Notes"], cut.Tb().Dock().Panels);
    }

    [Fact]
    public async Task CanChangeLayout_ShouldDropAnotherChange_WhenTheUserMakesItWhileTheFirstIsBeingAnswered()
    {
        var answer = new TaskCompletionSource<bool>();
        _answer = () => answer.Task;
        var cut = RenderDock(Hike);
        var first = ChangeAsync(cut, "close");

        await ChangeAsync(cut, "select");

        Assert.Single(_asked);
        answer.SetResult(true);
        await first;
        Assert.Equal([Hike.Close("trails")], _changes);
    }

    [Fact]
    public async Task Dock_ShouldCountTheChangesItDrops_WhenCanChangeLayoutRefusesOneAndAnotherComesWhileItAnswers()
    {
        var answer = new TaskCompletionSource<bool>();
        _answer = () => answer.Task;
        var cut = RenderDock(Hike);
        var first = ChangeAsync(cut, "close");

        await ChangeAsync(cut, "select");
        answer.SetResult(false);
        await first;

        Assert.Equal("2", cut.Find("[data-part=dock]").GetAttribute("data-refused"));
    }

    [Fact]
    public async Task CanChangeLayout_ShouldDropTheChange_WhenTheAppChangedTheLayoutWhileItWasBeingAnswered()
    {
        var answer = new TaskCompletionSource<bool>();
        _answer = () => answer.Task;
        var cut = RenderDock(Hike);
        var closing = ChangeAsync(cut, "close");

        var theApps = Hike.Close("notes");
        cut.Render(parameters => parameters.Add(dock => dock.Layout, theApps));
        answer.SetResult(true);
        await closing;

        Assert.Empty(_changes);
        Assert.Equal(["Trails", "Map"], cut.Tb().Dock().Panels);
    }

    [Fact]
    public async Task CanChangeLayout_ShouldDropTheChange_WhenItWouldCoverAPanelKeptInViewWhileItWasBeingAnswered()
    {
        var answer = new TaskCompletionSource<bool>();
        _answer = () => answer.Task;
        var cut = RenderDock(Hike);
        var selecting = ChangeAsync(cut, "select");

        _keptInView = "trails";
        cut.Render(parameters => parameters.Add(dock => dock.ChildContent, Panels()));
        await cut.InvokeAsync(() => answer.SetResult(true));
        await selecting;

        Assert.Empty(_changes);
    }

    [Fact]
    public async Task CanChangeLayout_ShouldBeAskedBeforeCanCloseAndAgain_WhenTheLayoutChangesWhileCanCloseIsAnswered()
    {
        var mayClose = new TaskCompletionSource<bool>();
        _canCloseTrails = () => mayClose.Task;
        _answer = () => Task.FromResult(true);
        var cut = RenderDock(Hike);
        var closing = ChangeAsync(cut, "close");
        Assert.Single(_asked);

        await cut.InvokeAsync(() => Report().OnClose("notes", false));
        await cut.InvokeAsync(() => mayClose.SetResult(true));
        await closing;

        Assert.Equal(3, _asked.Count);
        Assert.Same(_changes[0], _asked[2].From);
        Assert.Equal([Hike.Close("notes"), Hike.Close("notes").Close("trails")], _changes);
    }

    [Fact]
    public async Task CanChangeLayout_ShouldDropAMove_WhenTheAppLocksTheDockWhileItIsBeingAnswered()
    {
        var answer = new TaskCompletionSource<bool>();
        _answer = () => answer.Task;
        var cut = RenderDock(Hike);
        var moving = ChangeAsync(cut, "move");

        cut.Render(parameters => parameters.Add(dock => dock.Locked, true));
        await cut.InvokeAsync(() => answer.SetResult(true));
        await moving;

        Assert.Empty(_changes);
    }

    [Fact]
    public async Task CanChangeLayout_ShouldCountARefusalButNoFailure_WhenItAnswersNoInADockWithATelemetryName()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderDock(Hike);
        cut.Render(parameters => parameters.Add(dock => dock.TelemetryName, "hike-planner"));

        await ChangeAsync(cut, "maximize");

        Assert.Equal(["refuse"], telemetry.Used("hike-planner").Select(use => use.Action));
        Assert.Empty(telemetry.Failed("hike-planner"));
    }

    private Task ChangeAsync(IRenderedComponent<TbDockManager> cut, string change)
    {
        var report = Report();
        return cut.InvokeAsync(change switch
        {
            "select" => () => report.OnSelect("map"),
            "close" => () => report.OnClose("trails", false),
            "move" => () => report.OnMove("trails", "notes", "Top"),
            "maximize" => () => report.OnMaximize("trails"),
            "auto-hide" => () => report.OnAutoHide("trails", "Start"),
            "resize" => () => report.OnResize(0, 0.3, 1),
            _ => () => report.OnPullOut("trails", 40, 40, 300, 200),
        });
    }

    private DockReport Report() =>
        ((DotNetObjectReference<DockReport>)_module.Invocations["attachDock"].Single().Arguments[1]!).Value;

    private IRenderedComponent<TbDockManager> RenderDock(DockLayout layout) =>
        Render<TbDockManager>(parameters => parameters.Add(dock => dock.Layout, layout)
            .Add(dock => dock.LayoutChanged, _changes.Add).Add(dock => dock.CanChangeLayout, AskAsync)
            .Add(dock => dock.ChildContent, Panels()));

    private RenderFragment Panels() => builder =>
    {
        foreach (var (id, title) in new[] { ("trails", "Trails"), ("map", "Map"), ("notes", "Notes") })
        {
            builder.OpenComponent<TbDockPanel>(0);
            builder.SetKey(id);
            builder.AddComponentParameter(1, nameof(TbDockPanel.Id), id);
            builder.AddComponentParameter(2, nameof(TbDockPanel.Title), title);
            builder.AddComponentParameter(3, nameof(TbDockPanel.KeepInView), id == _keptInView);
            builder.AddComponentParameter(4, nameof(TbDockPanel.CanClose), id == "trails" ? _canCloseTrails : null);
            builder.CloseComponent();
        }
    };

    private Task<bool> AskAsync(DockLayoutChange change)
    {
        _asked.Add(change);
        return _answer();
    }
}
