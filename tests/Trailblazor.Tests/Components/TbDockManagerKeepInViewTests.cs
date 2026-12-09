using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbDockManagerKeepInViewTests : BunitContext
{
    // The editor, which is kept in view, and the draft share a group beside the notes and the map.
    private static readonly DockLayout Desk =
        new(new DockSplit(new DockGroup("editor", "draft"), new DockGroup("notes", "map")));

    private readonly BunitJSModuleInterop _module;
    private readonly List<DockLayout> _changes = [];
    private Func<Task<bool>>? _canClose;

    public TbDockManagerKeepInViewTests()
    {
        this.AddTrailblazor();
        _module = JSInterop.SetupModule("./_content/Trailblazor/dock-manager.js");
        _module.SetupModule("attachDock", _ => true).Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData("select draft")]
    [InlineData("maximize notes")]
    [InlineData("close editor")]
    [InlineData("hide editor")]
    [InlineData("move notes editor")]
    [InlineData("move draft editor")]
    [InlineData("move draft editor before")]
    public async Task KeepInView_ShouldRefuseTheChange_WhenItWouldCoverThePanel(string change)
    {
        var cut = RenderDock(Desk);

        await DoAsync(cut, change);

        Assert.Empty(_changes);
        Assert.Equal(["Editor", "Notes"], cut.Tb().Dock().Showing);
    }

    [Theory]
    [InlineData("select map")]
    [InlineData("maximize editor")]
    [InlineData("close notes")]
    [InlineData("close draft")]
    [InlineData("hide notes")]
    [InlineData("move editor notes")]
    [InlineData("move draft notes")]
    public async Task KeepInView_ShouldAllowTheChange_WhenThePanelStillShows(string change)
    {
        var cut = RenderDock(Desk);

        await DoAsync(cut, change);

        Assert.Single(_changes);
        Assert.Contains("Editor", cut.Tb().Dock().Showing);
    }

    [Fact]
    public async Task KeepInView_ShouldLimitNothing_WhenThePanelIsHiddenAlready()
    {
        var cut = RenderDock(Desk.Open("draft"));

        await DoAsync(cut, "maximize notes");

        Assert.Equal(["Notes"], cut.Tb().Dock().Showing);
    }

    [Fact]
    public void KeepInView_ShouldNotLimitTheApp_WhenItSetsALayoutThatCoversThePanel()
    {
        var cut = RenderDock(Desk);

        cut.Render(parameters => parameters.Add(dock => dock.Layout, Desk.Open("draft")));

        Assert.Equal(["Draft", "Notes"], cut.Tb().Dock().Showing);
    }

    [Fact]
    public async Task KeepInView_ShouldKeepASlidOutPanelOut_WhenThePressGoesElsewhere()
    {
        var cut = RenderDock(Desk.AutoHide("editor", DockPosition.Start).Open("editor"));

        await cut.InvokeAsync(() => Report().OnConceal(false));
        await cut.Find("[data-part=strip-button]").ClickAsync();

        Assert.Empty(_changes);
    }

    [Fact]
    public async Task KeepInView_ShouldKeepThePanelInFront_WhenTheDockIsCompact()
    {
        var cut = RenderDock(Desk);
        await cut.InvokeAsync(() => Report().OnNarrow(true, "editor", false));

        await DoAsync(cut, "select notes");

        Assert.Equal(["Editor"], cut.Tb().Dock().Showing);
    }

    [Fact]
    public void Render_ShouldDisableWhatWouldCoverThePanel_WhenItIsKeptInView()
    {
        var cut = RenderDock(Desk);

        Assert.Equal(["draft"], cut.FindAll("[role=tab][aria-disabled=true]")
            .Select(tab => tab.GetAttribute("data-panel")));
        Assert.Empty(cut.FindAll("[role=tab][data-panel=editor] [data-part=close]"));
        var menus = cut.DrawMenus().FindAll("[data-part=group-menu]");
        string[] Disabled(int menu, string item) => [.. menus[menu].QuerySelectorAll($"[{item}]")
            .Where(each => each.GetAttribute("aria-disabled") == "true").Select(each => each.GetAttribute(item)!)];
        // The editor's own menu can't close it or put it away; Move tab back is off because it's the first tab.
        Assert.Equal(["back"], Disabled(0, "data-move"));
        Assert.Equal(["draft"], Disabled(0, "data-go-to"));
        Assert.Equal(["start", "end", "top", "bottom"], Disabled(0, "data-move-hide"));
        Assert.Null(menus[0].QuerySelector("[data-move=close]"));
        Assert.Equal(["back", "maximize"], Disabled(1, "data-move"));
        Assert.Equal(["1"], Disabled(1, "data-move-group"));
        Assert.Empty(Disabled(1, "data-go-to"));
    }

    [Fact]
    public async Task Render_ShouldDisableMovingTheDraftsTab_WhenThatWouldShowTheDraft()
    {
        var cut = RenderDock(Desk);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Dock().ChooseFromTabMenuAsync("Draft", "Move tab back"));

        Assert.Empty(_changes);
    }

    [Fact]
    public async Task KeepInView_ShouldKeepAFloatingPanelInView_WhenTheMapWouldJoinItsWindow()
    {
        var cut = RenderDock(Desk.Float("editor").Float("map"));

        await DoAsync(cut, "move map editor");

        Assert.Empty(_changes);
    }

    [Fact]
    public void Render_ShouldDisableDock_WhenItWouldCoverThePanel()
    {
        var cut = RenderDock(new DockLayout(new DockGroup("editor")).Place("draft").Float("draft"));

        Assert.Equal("true", cut.DrawMenus().Find("[data-move=dock]").GetAttribute("aria-disabled"));
    }

    [Fact]
    public async Task KeepInView_ShouldShowThePanelAgain_WhenAnotherComesBackFromItsWindowInFrontOfIt()
    {
        var cut = RenderDock(Desk.Open("draft"));
        await cut.Tb().Dock().PopOutAsync("Draft");
        Assert.Equal(["Editor", "Notes", "Draft"], [.. cut.Tb().Dock().Showing, .. cut.Tb().Dock().PoppedOut]);

        await cut.Tb().Dock().ReturnAsync("Draft");

        Assert.Equal(["Editor", "Notes"], cut.Tb().Dock().Showing);
        Assert.Equal("editor", _changes[^1].GroupOf("draft")!.Active);
    }

    [Fact]
    public async Task KeepInView_ShouldShowThePanelAgain_WhenItComesBackFromItsWindowToItsStrip()
    {
        var cut = RenderDock(Desk.AutoHide("editor", DockPosition.Start).Open("editor"));
        await cut.Tb().Dock().PopOutAsync("Editor");
        await DoAsync(cut, "select map");

        await cut.Tb().Dock().ReturnAsync("Editor");

        Assert.Equal("editor", _changes[^1].Revealed);
    }

    [Fact]
    public async Task KeepInView_ShouldShowThePanelAgain_WhenTheDockNarrows()
    {
        var cut = RenderDock(Desk);
        await DoAsync(cut, "select map");

        // The tab of the draft, which can't be selected, has the focus.
        await cut.InvokeAsync(() => Report().OnNarrow(true, "draft", true));

        Assert.Equal(["Editor"], cut.Tb().Dock().Showing);
    }

    [Fact]
    public async Task KeepInView_ShouldShowThePanelAgain_WhenTheDockWidensToAnotherGroupThatFillsIt()
    {
        var cut = RenderDock(Desk.Maximize("notes"));
        await cut.InvokeAsync(() => Report().OnNarrow(true, null, false));
        await DoAsync(cut, "select editor");

        await cut.InvokeAsync(() => Report().OnNarrow(false, null, false));

        Assert.Equal(["Editor", "Notes"], cut.Tb().Dock().Showing);
        Assert.Equal([Desk], _changes);
    }

    [Fact]
    public async Task KeepInView_ShouldKeepTheFrontPanel_WhenTheDockNarrowsWithTwoOfThem()
    {
        var cut = RenderDock(Desk, "editor", "notes");

        await cut.InvokeAsync(() => Report().OnNarrow(true, "editor", false));

        Assert.Equal(["Editor"], cut.Tb().Dock().Showing);
    }

    [Fact]
    public async Task KeepInView_ShouldStopAClose_WhenItTurnsOnWhileTheAppIsAsked()
    {
        var answer = new TaskCompletionSource<bool>();
        _canClose = () => answer.Task;
        var cut = RenderDock(Desk, []);
        var closing = DoAsync(cut, "close editor");

        cut.Render(parameters => Fill(parameters, Desk, ["editor"]));
        await cut.InvokeAsync(() => answer.SetResult(true));
        await closing;

        Assert.Empty(_changes);
    }

    [Fact]
    public async Task Driver_ShouldSayWhyItCannotAct_WhenAPanelWouldBeCovered()
    {
        var dock = RenderDock(Desk).Tb().Dock();

        await ThrowsAsync("Draft", () => dock.SelectAsync("Draft"));
        await ThrowsAsync("Draft", () => dock.FloatAsync("Draft"));
        await ThrowsAsync("Editor", () => dock.AutoHideAsync("Editor", DockPosition.Start));
        await ThrowsAsync("Notes", () => dock.MaximizeAsync("Notes"));
        await ThrowsAsync("Notes", () => dock.MoveToGroupAsync("Notes", 1));
        Assert.Equal("The tab of \"Editor\" is at the start of its row.",
            (await Assert.ThrowsAsync<InvalidOperationException>(() => dock.MoveTabAsync("Editor", -1))).Message);
        Assert.Empty(_changes);
    }

    [Fact]
    public async Task Driver_ShouldSayWhyItCannotAct_WhenASlidOutPanelWouldGoBack()
    {
        var cut = RenderDock(Desk.AutoHide("editor", DockPosition.Start).AutoHide("map", DockPosition.End).Open("editor"));
        var dock = cut.Tb().Dock();

        Assert.Equal(["true", "true"],
            cut.FindAll("[data-part=strip-button]").Select(button => button.GetAttribute("aria-disabled")));
        await ThrowsAsync("Editor", dock.ConcealAsync);
        await ThrowsAsync("Map", () => dock.RevealAsync("Map"));
        Assert.Empty(_changes);
    }

    private static async Task ThrowsAsync(string panel, Func<Task> act) => Assert.Equal(
        $"The dock doesn't allow this for \"{panel}\", since it would take a panel with KeepInView out of view.",
        (await Assert.ThrowsAsync<InvalidOperationException>(act)).Message);

    private Task DoAsync(IRenderedComponent<TbDockManager> cut, string change) => cut.InvokeAsync(() =>
        change.Split(' ') switch
        {
            ["select", var panel] => Report().OnSelect(panel),
            ["maximize", var panel] => Report().OnMaximize(panel),
            ["close", var panel] => Report().OnClose(panel, false),
            ["hide", var panel] => Report().OnAutoHide(panel, "start"),
            ["move", var panel, var target] => Report().OnMove(panel, target, "After"),
            ["move", var panel, var target, "before"] => Report().OnMove(panel, target, "Before"),
            _ => throw new ArgumentException(change),
        });

    private DockReport Report() =>
        ((DotNetObjectReference<DockReport>)_module.Invocations["attachDock"].Single().Arguments[1]!).Value;

    private IRenderedComponent<TbDockManager> RenderDock(DockLayout layout) => RenderDock(layout, "editor");

    private IRenderedComponent<TbDockManager> RenderDock(DockLayout layout, params string[] kept) =>
        Render<TbDockManager>(parameters => Fill(parameters, layout, kept));

    private void Fill(ComponentParameterCollectionBuilder<TbDockManager> parameters, DockLayout layout, string[] kept)
    {
        parameters.Add(dock => dock.Layout, layout).Add(dock => dock.LayoutChanged, _changes.Add)
            .Add(dock => dock.AllowPopOut, true).AddChildContent(builder =>
            {
                foreach (var title in (string[])["Editor", "Draft", "Notes", "Map"])
                {
                    var id = title.ToLowerInvariant();
                    builder.OpenComponent<TbDockPanel>(0);
                    builder.SetKey(id);
                    builder.AddComponentParameter(1, nameof(TbDockPanel.Id), id);
                    builder.AddComponentParameter(2, nameof(TbDockPanel.Title), title);
                    builder.AddComponentParameter(3, nameof(TbDockPanel.KeepInView), kept.Contains(id));
                    builder.AddComponentParameter(4, nameof(TbDockPanel.CanClose), _canClose);
                    builder.CloseComponent();
                }
            });
    }
}
