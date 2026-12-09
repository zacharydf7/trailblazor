using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbDataGridTreeMoveTests : BunitContext
{
    public TbDataGridTreeMoveTests()
    {
        this.AddTrailblazor();
    }

    public sealed record Folder(string Name, List<Folder> Children);

    // Docs holds Notes and Plans, which holds Draft; Photos holds Trips; Music holds nothing.
    private readonly List<Folder> _folders =
    [
        Of("Docs", Of("Notes"), Of("Plans", Of("Draft"))),
        Of("Photos", Of("Trips")),
        Of("Music"),
    ];

    private List<TreeMove<Folder>> Moves { get; } = [];

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    private static Folder Of(string name, params Folder[] children) => new(name, [.. children]);

    private Folder Named(string name)
    {
        return Find(_folders)!;

        Folder? Find(List<Folder> folders) => folders.FirstOrDefault(folder => folder.Name == name)
            ?? folders.Select(folder => Find(folder.Children)).FirstOrDefault(found => found is not null);
    }

    private IRenderedComponent<TbDataGrid<Folder>> RenderFolders(
        Action<ComponentParameterCollectionBuilder<TbDataGrid<Folder>>>? configure = null, params string[] open) =>
        Render<TbDataGrid<Folder>>(parameters =>
        {
            parameters.Add(grid => grid.Items, _folders).Add(grid => grid.AriaLabel, "Folders")
                .Add(grid => grid.KeySelector, folder => folder.Name)
                .Add(grid => grid.ChildrenSelector, folder => folder.Children)
                .Add(grid => grid.ExpandedParents, [.. open.Select(Named)])
                .Add(grid => grid.OnTreeMove, (TreeMove<Folder> move) => Apply(move))
                .AddChildContent<TbColumn<Folder, object?>>(column => column.Add(name => name.Field,
                    folder => folder.Name)
                    .Add(name => name.Sortable, true).Add(name => name.Filterable, true));
            configure?.Invoke(parameters);
        });

    // Moves the folder as an app would, out of its list and beside or into the target.
    private void Apply(TreeMove<Folder> move)
    {
        Moves.Add(move);
        var folder = move.Items.Single();
        var target = move.Target ?? throw new InvalidOperationException("A tree grid's move names its target row.");
        ListOf(folder).Remove(folder);
        if (move.Position == TreeMovePosition.Inside)
        {
            target.Children.Add(folder);
            return;
        }

        var list = ListOf(target);
        list.Insert(list.IndexOf(target) + (move.Position == TreeMovePosition.After ? 1 : 0), folder);
    }

    private List<Folder> ListOf(Folder folder)
    {
        return Find(_folders)!;

        List<Folder>? Find(List<Folder> folders) => folders.Contains(folder) ? folders
            : folders.Select(each => Find(each.Children)).FirstOrDefault(found => found is not null);
    }

    // Each row as its level and name, such as "2 Notes".
    private static List<string> Lines(IRenderedComponent<TbDataGrid<Folder>> cut) =>
        [.. cut.FindAll("tbody tr[data-part=row]").Select(row =>
            $"{row.GetAttribute("aria-level")} {row.QuerySelector("td[data-column=Name]")!.TextContent.Trim()}")];

    private static (string Item, string? Target, TreeMovePosition Position) Shape(TreeMove<Folder> move) =>
        (string.Join(", ", move.Items.Select(folder => folder.Name)), move.Target?.Name, move.Position);

    // Opens the row's move menu as its script would, and returns the menu's events.
    private async Task<MenuEvents> OpenMoveMenuAsync(IRenderedComponent<TbDataGrid<Folder>> cut, string row)
    {
        RowNamed(cut, row).QuerySelector("td.tb-data-grid__handle [aria-haspopup=menu]")!
            .TriggerEvent("onpointerenter", new());
        var events = ((DotNetObjectReference<MenuEvents>)JSInterop.Invocations["createMenu"].Single()
            .Arguments[3]!).Value;
        await cut.InvokeAsync(() => events.OnToggle(true));
        return events;
    }

    private static string? Disabled(IRenderedComponent<TbDataGrid<Folder>> cut, string row, string move) =>
        RowNamed(cut, row).QuerySelector($"[role=menuitem][data-move={move}]")!.GetAttribute("aria-disabled");

    private static AngleSharp.Dom.IElement RowNamed(IRenderedComponent<TbDataGrid<Folder>> cut, string name) =>
        cut.FindAll("tbody tr[data-part=row]")
            .Single(row => row.QuerySelector("td[data-column=Name]")!.TextContent.Trim() == name);

    private SortableEvents MoveEvents() =>
        ((DotNetObjectReference<SortableEvents>)JSInterop.Invocations["attachSortable"].Single().Arguments[1]!).Value;

    [Fact]
    public void Render_ShouldGiveEachRowAMoveHandleAndNameTheDropPlaces_WhenTheGridHasAnOnTreeMove()
    {
        var cut = RenderFolders();

        Assert.Equal("before inside after", cut.Find("tbody").GetAttribute("data-move-positions"));
        var trigger = cut.Tb().Grid("Folders").Row("Docs").QuerySelector("[data-part=handle] [aria-haspopup=menu]")!;
        Assert.Equal("Move Docs", trigger.GetAttribute("aria-label"));
        Assert.Equal("Up and Down move it past its neighbors, and Alt+Shift with the side arrows moves it into the "
            + "row above or out one level. Enter opens a menu of moves.",
            cut.Find($"[id='{trigger.GetAttribute("aria-describedby")}']").TextContent);
        Assert.Equal(["up", "down", "in", "out"], cut.DrawMenus().Tb().Grid("Folders").Row("Docs")
            .QuerySelectorAll("[role=menuitem]").Select(item => item.GetAttribute("data-move")));
    }

    [Fact]
    public void Render_ShouldTurnTheHandlesOff_WhenTheTreeGridIsSorted()
    {
        var cut = RenderFolders(parameters =>
            parameters.Add(grid => grid.Sorts, [new GridSort("Name", SortDirection.Ascending)]));

        Assert.NotEmpty(cut.FindAll("[data-part=handle]"));
        Assert.All(cut.FindAll("[data-part=handle] [aria-haspopup=menu]"),
            trigger => Assert.Equal("true", trigger.GetAttribute("aria-disabled")));
        Assert.Null(cut.Find("tbody").GetAttribute("data-move-positions"));
    }

    [Theory]
    [InlineData("flat")]
    [InlineData("load")]
    public void Render_ShouldThrow_WhenOnTreeMoveIsGivenWithoutAChildrenSelector(string grid)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbDataGrid<Folder>>(parameters =>
        {
            parameters.Add(tree => tree.Items, _folders).Add(tree => tree.OnTreeMove, (TreeMove<Folder> _) => { });
            if (grid == "load")
            {
                parameters.Add(tree => tree.LoadChildren,
                    (folder, _) => Task.FromResult<IEnumerable<Folder>>(folder.Children));
            }
        }));

        Assert.Contains("ChildrenSelector", error.Message);
    }

    [Fact]
    public async Task DragRowBeforeAsync_ShouldRaiseOnTreeMoveBeforeTheTargetAndSaySo_WhenDroppedOnItsTopEdge()
    {
        var cut = RenderFolders();

        await cut.Tb().Grid("Folders").DragRowBeforeAsync("Music", "Photos");

        Assert.Equal(("Music", "Photos", TreeMovePosition.Before), Shape(Assert.Single(Moves)));
        Assert.Equal(["1 Docs", "1 Music", "1 Photos"], Lines(cut));
        Assert.Equal("Music moved before Photos.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task DragRowAfterAsync_ShouldRaiseOnTreeMoveAfterTheTarget_WhenDroppedOnAClosedRowsBottomEdge()
    {
        var cut = RenderFolders();

        await cut.Tb().Grid("Folders").DragRowAfterAsync("Docs", "Photos");

        Assert.Equal(("Docs", "Photos", TreeMovePosition.After), Shape(Assert.Single(Moves)));
        Assert.Equal(["1 Photos", "1 Docs", "1 Music"], Lines(cut));
        Assert.Equal("Docs moved after Photos.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task DragRowAfterAsync_ShouldMoveTheRowAboveTheFirstChild_WhenDroppedOnAnOpenRowsBottomEdge()
    {
        var cut = RenderFolders(open: "Photos");

        await cut.Tb().Grid("Folders").DragRowAfterAsync("Music", "Photos");

        Assert.Equal(("Music", "Trips", TreeMovePosition.Before), Shape(Assert.Single(Moves)));
        Assert.Equal(["1 Docs", "1 Photos", "2 Music", "2 Trips"], Lines(cut));
    }

    [Fact]
    public async Task DragRowIntoAsync_ShouldMoveTheRowIntoTheTargetAndOpenIt_WhenDroppedOnItsMiddle()
    {
        List<IReadOnlyCollection<Folder>> opened = [];
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.ExpandedParentsChanged,
            (IReadOnlyCollection<Folder> open) => opened.Add(open)));

        await cut.Tb().Grid("Folders").DragRowIntoAsync("Music", "Photos");

        Assert.Equal(("Music", "Photos", TreeMovePosition.Inside), Shape(Assert.Single(Moves)));
        Assert.Equal(["1 Docs", "1 Photos", "2 Trips", "2 Music"], Lines(cut));
        Assert.Equal(["Photos"], opened.Single().Select(folder => folder.Name));
        Assert.Equal("Music moved into Photos.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task DragRowIntoAsync_ShouldRefuseWithoutAskingTheApp_WhenTheTargetIsUnderTheRow()
    {
        var asked = 0;
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.CanTreeMove, _ =>
        {
            asked++;
            return Task.FromResult(MoveCheck.Allow);
        }), "Docs", "Plans");

        var check = await cut.InvokeAsync(() => MoveEvents().OnTreeDragOver("Docs", "Draft", TreeMovePosition.Inside));
        await cut.Tb().Grid("Folders").DragRowIntoAsync("Docs", "Draft");
        await cut.Tb().Grid("Folders").DragRowBeforeAsync("Docs", "Notes");

        Assert.Equal((false, "An item can't move into itself."), (check.Allowed, check.Reason));
        Assert.Empty(Moves);
        Assert.Equal(0, asked);
        Assert.Equal("An item can't move into itself.", Announcer.Polite[^1]);
        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "3 Draft", "1 Photos", "1 Music"], Lines(cut));
    }

    [Fact]
    public async Task CanTreeMove_ShouldRefuseTheMoveAndReadOutItsReason_WhenTheAppRefuses()
    {
        using var telemetry = this.CollectTelemetry();
        List<TreeMove<Folder>> asked = [];
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.TelemetryName, "folders")
            .Add(grid => grid.CanTreeMove, move =>
            {
                asked.Add(move);
                return Task.FromResult(move.Target?.Name == "Music" ? MoveCheck.Refuse("Music holds no folders.")
                    : MoveCheck.Allow);
            }));

        var check = await cut.InvokeAsync(() => MoveEvents().OnTreeDragOver("Photos", "Music",
            TreeMovePosition.Inside));
        await cut.Tb().Grid("Folders").DragRowIntoAsync("Photos", "Music");
        await cut.Tb().Grid("Folders").DragRowIntoAsync("Music", "Docs");

        Assert.Equal((false, "Music holds no folders."), (check.Allowed, check.Reason));
        Assert.Equal([("Photos", "Music", TreeMovePosition.Inside), ("Music", "Docs", TreeMovePosition.Inside)],
            asked.Select(Shape).Distinct());
        Assert.Equal(("Music", "Docs", TreeMovePosition.Inside), Shape(Assert.Single(Moves)));
        Assert.Contains("Music holds no folders.", Announcer.Polite);
        Assert.Equal(["refuse", "move"], telemetry.Used("folders").Select(use => use.Action));
    }

    [Fact]
    public async Task MoveRowUpAsync_ShouldMoveTheRowBeforeItsNeighbor_WhenChosenFromItsHandleMenu()
    {
        var cut = RenderFolders();

        await cut.Tb().Grid("Folders").MoveRowUpAsync("Music");

        Assert.Equal(("Music", "Photos", TreeMovePosition.Before), Shape(Assert.Single(Moves)));
        Assert.Equal(["1 Docs", "1 Music", "1 Photos"], Lines(cut));
    }

    [Fact]
    public async Task MoveRowDownAsync_ShouldMoveTheRowAfterItsNeighbor_WhenChosenFromItsHandleMenu()
    {
        var cut = RenderFolders();

        await cut.Tb().Grid("Folders").MoveRowDownAsync("Docs");

        Assert.Equal(("Docs", "Photos", TreeMovePosition.After), Shape(Assert.Single(Moves)));
    }

    [Fact]
    public async Task MoveRowInAsync_ShouldMoveTheRowIntoTheRowAbove_WhenChosenFromItsHandleMenu()
    {
        var cut = RenderFolders();

        await cut.Tb().Grid("Folders").MoveRowInAsync("Photos");

        Assert.Equal(("Photos", "Docs", TreeMovePosition.Inside), Shape(Assert.Single(Moves)));
        Assert.Equal(["1 Docs", "2 Notes", "2 Plans", "2 Photos", "1 Music"], Lines(cut));
    }

    [Fact]
    public async Task MoveRowOutAsync_ShouldMoveTheRowAfterItsParent_WhenChosenFromItsHandleMenu()
    {
        var cut = RenderFolders(open: "Docs");

        await cut.Tb().Grid("Folders").MoveRowOutAsync("Notes");

        Assert.Equal(("Notes", "Docs", TreeMovePosition.After), Shape(Assert.Single(Moves)));
        Assert.Equal(["1 Docs", "2 Plans", "1 Notes", "1 Photos", "1 Music"], Lines(cut));
    }

    [Fact]
    public async Task MoveRowUpAsync_ShouldThrow_WhenTheRowIsFirstAmongItsSiblings()
    {
        var cut = RenderFolders(open: "Docs");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Grid("Folders").MoveRowUpAsync("Notes"));

        Assert.Contains("disabled", error.Message);
        Assert.Empty(Moves);
    }

    [Fact]
    public async Task Menu_ShouldTurnOffTheMovesCanTreeMoveRefuses_WhenItOpens()
    {
        // Docs stays first and alone at the top, so nothing may go beside it.
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.CanTreeMove, move => Task.FromResult(
            move.Target?.Name == "Docs" && move.Position != TreeMovePosition.Inside
                ? MoveCheck.Refuse("Docs stays alone.") : MoveCheck.Allow)));

        await OpenMoveMenuAsync(cut, "Photos");

        // Up would put Photos before Docs, and Out has nowhere to go.
        Assert.Equal(["true", null, null, "true"], RowNamed(cut, "Photos").QuerySelectorAll("[role=menuitem]")
            .Select(item => item.GetAttribute("aria-disabled")));
    }

    [Fact]
    public async Task Menu_ShouldKeepAMoveOn_WhenCanTreeMoveRefusesOnlySomeOfItsPlaces()
    {
        // With only Inside, Move up tries Photos and then Docs, and Move in tries Photos alone.
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.TreeMovePositions, TreeMovePositions.Inside)
            .Add(grid => grid.CanTreeMove, move => Task.FromResult(move.Target?.Name == "Photos"
                ? MoveCheck.Refuse("Photos is full.") : MoveCheck.Allow)));

        await OpenMoveMenuAsync(cut, "Music");

        Assert.Null(Disabled(cut, "Music", "up"));
        Assert.Equal("true", Disabled(cut, "Music", "in"));
    }

    [Fact]
    public async Task Menu_ShouldForgetWhatCanTreeMoveRefused_WhenItCloses()
    {
        var answer = Task.FromResult(MoveCheck.Refuse("Folders are read only."));
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.CanTreeMove, _ => answer));
        var events = await OpenMoveMenuAsync(cut, "Docs");
        Assert.Equal("true", Disabled(cut, "Docs", "down"));
        await cut.InvokeAsync(() => events.OnToggle(false));

        // The next opening waits for the app, so only an answer kept from before could turn the move off meanwhile.
        var pending = new TaskCompletionSource<MoveCheck>();
        answer = pending.Task;
        var opening = cut.InvokeAsync(() => events.OnToggle(true));

        Assert.Null(Disabled(cut, "Docs", "down"));
        pending.SetResult(MoveCheck.Allow);
        await opening;
    }

    [Fact]
    public async Task Menu_ShouldStopAskingForAnOpeningAndKeepNoneOfItsAnswers_WhenTheMenuClosesAndOpensAgainFirst()
    {
        // Only the first question waits, and its answer refuses; the rest are allowed at once.
        var asked = 0;
        var held = new TaskCompletionSource<MoveCheck>();
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.CanTreeMove,
            _ => ++asked == 1 ? held.Task : Task.FromResult(MoveCheck.Allow)));
        RowNamed(cut, "Photos").QuerySelector("td.tb-data-grid__handle [aria-haspopup=menu]")!
            .TriggerEvent("onpointerenter", new());
        var events = ((DotNetObjectReference<MenuEvents>)JSInterop.Invocations["createMenu"].Single()
            .Arguments[3]!).Value;
        string?[] TurnedOff() => [.. RowNamed(cut, "Photos").QuerySelectorAll("[role=menuitem]")
            .Select(item => item.GetAttribute("aria-disabled"))];
        var first = cut.InvokeAsync(() => events.OnToggle(true));
        await cut.InvokeAsync(() => events.OnToggle(false));
        await cut.InvokeAsync(() => events.OnToggle(true));
        var (askedBefore, turnedOffBefore) = (asked, TurnedOff());

        held.SetResult(MoveCheck.Refuse("Folders are locked."));
        await first;

        Assert.Equal(askedBefore, asked);
        Assert.Equal(turnedOffBefore, TurnedOff());
    }

    [Fact]
    public async Task MoveRowDownAsync_ShouldThrowAndMoveNothing_WhenCanTreeMoveRefusesTheMove()
    {
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.CanTreeMove,
            _ => Task.FromResult(MoveCheck.Refuse("Folders are read only."))));

        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().Grid("Folders").MoveRowDownAsync("Docs"));

        Assert.Empty(Moves);
    }

    [Fact]
    public async Task MoveRowAsync_ShouldThrowNamingTheTreeHelpers_WhenTheGridIsATreeGrid()
    {
        var cut = RenderFolders();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Grid("Folders").MoveRowAsync("Music", 0));

        Assert.Contains("OnTreeMove", error.Message);
        Assert.Empty(Moves);
    }

    [Fact]
    public async Task MoveRowInAsync_ShouldThrow_WhenTreeMovePositionsLeavesOutInside()
    {
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.TreeMovePositions,
            TreeMovePositions.Before | TreeMovePositions.After));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Grid("Folders").MoveRowInAsync("Photos"));

        Assert.Contains("TreeMovePositions", error.Message);
        Assert.Equal("before after", cut.Find("tbody").GetAttribute("data-move-positions"));
    }

    [Fact]
    public async Task MoveRowUpAsync_ShouldFileTheRowIntoTheNearestRowAbove_WhenOnlyInsideIsAllowed()
    {
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.TreeMovePositions,
            TreeMovePositions.Inside));

        await cut.Tb().Grid("Folders").MoveRowUpAsync("Music");

        Assert.Equal(("Music", "Photos", TreeMovePosition.Inside), Shape(Assert.Single(Moves)));
    }

    [Fact]
    public async Task Keys_ShouldDoNothing_WhenOnlyInsideIsAllowedAndOutdentHasNoRowTwoLevelsUp()
    {
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.TreeMovePositions,
            TreeMovePositions.Inside), "Photos");

        await cut.InvokeAsync(() => MoveEvents().OnKey("Trips", "Outdent"));

        Assert.Empty(Moves);
        Assert.Equal(["1 Docs", "1 Photos", "2 Trips", "1 Music"], Lines(cut));
    }

    [Theory]
    [InlineData("Outdent", "Draft", "Docs")]
    [InlineData("MoveDown", "Docs", "Photos")]
    public async Task Keys_ShouldFileTheRowIntoTheRowTheTreeViewWould_WhenOnlyInsideIsAllowed(string key, string row,
        string target)
    {
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.TreeMovePositions,
            TreeMovePositions.Inside), "Docs", "Plans");

        await cut.InvokeAsync(() => MoveEvents().OnKey(row, key));

        Assert.Equal((row, target, TreeMovePosition.Inside), Shape(Assert.Single(Moves)));
    }

    [Fact]
    public async Task MoveRowUpAsync_ShouldFindNoPlace_WhenASearchHidesTheRowsOnlySiblingAbove()
    {
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.SearchText, "Plans"), "Docs");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Grid("Folders").MoveRowUpAsync("Plans"));
        await cut.InvokeAsync(() => MoveEvents().OnKey("Plans", "MoveUp"));

        Assert.Equal(["1 Docs", "2 Plans"], Lines(cut));
        Assert.Contains("disabled", error.Message);
        Assert.Empty(Moves);
    }

    [Theory]
    [InlineData("MoveUp", "Photos", "Docs", TreeMovePosition.Before)]
    [InlineData("MoveDown", "Photos", "Music", TreeMovePosition.After)]
    [InlineData("Indent", "Photos", "Docs", TreeMovePosition.Inside)]
    [InlineData("Outdent", "Trips", "Photos", TreeMovePosition.After)]
    public async Task Keys_ShouldMoveTheRowAsTheTreeViewsKeysDo_WhenGivenAMoveKeyOnItsHandle(string key, string row,
        string target, TreeMovePosition position)
    {
        var cut = RenderFolders(open: "Photos");

        await cut.InvokeAsync(() => MoveEvents().OnKey(row, key));

        Assert.Equal((row, target, position), Shape(Assert.Single(Moves)));
    }

    // A folder with folders in it takes every move; an empty one takes none into it.
    private static TreeMovePositions AroundEmpty(Folder folder) => folder.Children.Count == 0
        ? TreeMovePositions.Before | TreeMovePositions.After : TreeMovePositions.All;

    [Fact]
    public void Render_ShouldGiveEachRowThePlacesItAndTheGridAllow_WhenTreeRowMovePositionsIsGiven()
    {
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.TreeMovePositions,
            TreeMovePositions.Before | TreeMovePositions.Inside));
        Assert.Null(RowNamed(cut, "Music").GetAttribute("data-move-positions"));

        cut.Render(parameters => parameters.Add(grid => grid.TreeRowMovePositions, AroundEmpty));

        Assert.Equal(("before inside", "before", "before inside"), (RowNamed(cut, "Docs").GetAttribute(
            "data-move-positions"), RowNamed(cut, "Music").GetAttribute("data-move-positions"),
            cut.Find("tbody").GetAttribute("data-move-positions")));
    }

    [Fact]
    public async Task DragRowIntoAsync_ShouldDropWhereTheRowAllows_WhenTreeRowMovePositionsDiffer()
    {
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.TreeRowMovePositions, AroundEmpty));
        var grid = cut.Tb().Grid("Folders");

        await grid.DragRowIntoAsync("Photos", "Music");
        await grid.DragRowIntoAsync("Music", "Docs");

        Assert.Equal([("Photos", "Music", TreeMovePosition.After), ("Music", "Docs", TreeMovePosition.Inside)],
            Moves.Select(Shape));
    }

    [Theory]
    [InlineData(TreeMovePositions.All, true)]
    [InlineData(TreeMovePositions.Before | TreeMovePositions.After, false)]
    public async Task DragRowAfterAsync_ShouldGoIntoAnOpenRowOrNowhere_WhenTreeRowMovePositionsRefuseTheRowBelowIt(
        TreeMovePositions photos, bool moves)
    {
        // Photos is open, so its bottom edge is above Trips, which takes nothing.
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.TreeRowMovePositions, folder => folder.Name
            switch { "Trips" => TreeMovePositions.None, "Photos" => photos, _ => TreeMovePositions.All }), "Photos");

        await cut.Tb().Grid("Folders").DragRowAfterAsync("Music", "Photos");

        (string, string?, TreeMovePosition)[] expected = moves ? [("Music", "Photos", TreeMovePosition.Inside)] : [];
        Assert.Equal(expected, Moves.Select(Shape));
    }

    [Theory]
    [InlineData("Music", TreeMovePositions.All, false)]
    [InlineData("Docs", TreeMovePositions.All, true)]
    [InlineData("Docs", TreeMovePositions.Before, false)]
    public async Task Drop_ShouldMoveOnlyToAPlaceBothAllow_WhenTreeRowMovePositionsNarrowTreeMovePositions(
        string target, TreeMovePositions whole, bool moves)
    {
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.TreeMovePositions, whole)
            .Add(grid => grid.TreeRowMovePositions, AroundEmpty));

        var check = await cut.InvokeAsync(() => MoveEvents().OnTreeDragOver("Photos", target,
            TreeMovePosition.Inside));
        await cut.InvokeAsync(() => MoveEvents().OnTreeDrop("Photos", target, TreeMovePosition.Inside));

        Assert.Equal((moves, moves ? 1 : 0), (check.Allowed, Moves.Count));
    }

    [Theory]
    [InlineData("Photos", "Indent", "in", true)]
    [InlineData("Video", "Indent", "in", false)]
    [InlineData("Video", "MoveUp", "up", true)]
    public async Task KeysAndMenu_ShouldMoveOnlyWhereTheRowAllows_WhenTreeRowMovePositionsDiffer(string row, string key,
        string move, bool moves)
    {
        // Docs holds folders, so Photos can move into it; Music holds none, so Video can't.
        _folders.Add(Of("Video"));
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.TreeRowMovePositions, AroundEmpty));
        await OpenMoveMenuAsync(cut, row);
        var turnedOff = Disabled(cut, row, move);

        await cut.InvokeAsync(() => MoveEvents().OnKey(row, key));

        Assert.Equal((moves, moves ? 1 : 0), (turnedOff != "true", Moves.Count));
    }

    [Fact]
    public async Task Menu_ShouldTurnOffEveryMove_WhenNoRowTakesTheRow()
    {
        // Without TreeRowMovePositions, Photos could go into Plans above it, into Music below it or into Docs.
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.TreeMovePositions, TreeMovePositions.Inside)
            .Add(grid => grid.TreeRowMovePositions, _ => TreeMovePositions.None), "Docs");

        await OpenMoveMenuAsync(cut, "Photos");

        var moves = RowNamed(cut, "Photos").QuerySelectorAll("[role=menuitem][data-move]");
        Assert.NotEmpty(moves);
        Assert.All(moves, move => Assert.Equal("true", move.GetAttribute("aria-disabled")));
    }

    [Theory]
    [InlineData("Cove", "MoveUp", "Lake", TreeMovePosition.After)]
    [InlineData("Lake", "MoveDown", "Cove", TreeMovePosition.Before)]
    [InlineData("Ridge", "Outdent", "Cove", TreeMovePosition.Before)]
    public async Task Keys_ShouldReachThePlaceFromItsOtherSide_WhenTreeRowMovePositionsLeaveItOutOnTheNearestRow(
        string row, string key, string target, TreeMovePosition position)
    {
        // North, which takes rows only into it, sits between two that take rows only before or after them.
        _folders.Clear();
        _folders.AddRange([Of("Lake"), Of("North", Of("Ridge")), Of("Cove")]);
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.TreeRowMovePositions,
            folder => folder.Children.Count == 0 ? TreeMovePositions.Before | TreeMovePositions.After
                : TreeMovePositions.Inside), "North");

        await cut.InvokeAsync(() => MoveEvents().OnKey(row, key));

        Assert.Equal((row, target, position), Shape(Assert.Single(Moves)));
    }

    [Fact]
    public async Task Keys_ShouldMoveNothing_WhenTreeMovePositionsLeavesOutTheKeysOwnPlace()
    {
        // After Docs is the same place as before Photos, but Up moves a row before its neighbor, which isn't allowed.
        var cut = RenderFolders(parameters => parameters.Add(grid => grid.TreeMovePositions,
            TreeMovePositions.After | TreeMovePositions.Inside));

        await cut.InvokeAsync(() => MoveEvents().OnKey("Music", "MoveUp"));

        Assert.Empty(Moves);
    }
}
