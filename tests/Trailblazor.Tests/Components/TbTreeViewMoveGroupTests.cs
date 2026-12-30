using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Trailblazor.Internal.Events;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbTreeViewMoveGroupTests : BunitContext
{
    // Trails holds North, with Ridge and Pass, and South, with Lake; Archive holds Old Mill.
    private readonly List<Trail> _trails =
        [new("North", new Trail("Ridge"), new Trail("Pass")), new("South", new Trail("Lake"))];
    private readonly List<Trail> _archive = [new("Old Mill")];
    private readonly List<Trail> _inbox = [new("Creek"), new("Falls")];
    private readonly List<Trail> _wishlist = [new("Summit"), new("Canyon")];
    private readonly List<Trail> _todo = [new("Bridge")];
    private readonly List<Trail> _done = [];
    private readonly List<object> _moves = [];
    private Func<TreeMove<Trail>, Task<MoveCheck>>? _canMoveToTrails;
    private Func<SortableMove<Trail>, Task<MoveCheck>>? _canMoveToInbox;
    private TreeMovePositions _trailPositions = TreeMovePositions.All;
    private Func<Trail, TreeMovePositions>? _itemPositions;
    private bool _archiveTakesRows = true;

    public TbTreeViewMoveGroupTests() => this.AddTrailblazor();

    private sealed class Trail(string name, params Trail[] children)
    {
        public string Name { get; } = name;

        public List<Trail> Children { get; } = [.. children];

        public override string ToString() => Name;
    }

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    [Fact]
    public void Render_ShouldNameWhatIsMissing_WhenAMoveGroupHasNoMoveListId()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbTreeView<Trail, string>>(parameters =>
            parameters.Add(tree => tree.Items, _trails).Add(tree => tree.KeySelector, trail => trail.Name)
                .Add(tree => tree.AriaLabel, "Trails").Add(tree => tree.MoveGroup, "hikes")));

        Assert.Contains("needs a MoveListId", error.Message);
    }

    [Fact]
    public void Render_ShouldNameWhatIsMissing_WhenAMoveGroupHasNoAriaLabel()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbTreeView<Trail, string>>(parameters =>
            parameters.Add(tree => tree.Items, _trails).Add(tree => tree.KeySelector, trail => trail.Name)
                .Add(tree => tree.MoveGroup, "hikes").Add(tree => tree.MoveListId, "trails")));

        Assert.Contains("needs an AriaLabel", error.Message);
    }

    [Fact]
    public void Render_ShouldThrow_WhenTheTreeSharesItsMoveListIdWithAnotherListOfTheGroup()
    {
        Render(builder => Grid(builder, 0, "trails", "Inbox", _inbox, null));

        var error = Assert.Throws<InvalidOperationException>(() => Render(builder =>
            Tree(builder, 0, "trails", "Trails", _trails, ApplyTree, null)));

        Assert.Contains("shares its MoveListId", error.Message);
    }

    [Fact]
    public async Task Render_ShouldKeepTheTreeOutOfAnyGroup_WhenItHasNoMoveGroup()
    {
        TreeMove<Trail>? moved = null;
        var cut = Render<TbTreeView<Trail, string>>(parameters => parameters.Add(tree => tree.Items, _trails)
            .Add(tree => tree.KeySelector, trail => trail.Name).Add(tree => tree.ChildrenSelector, t => t.Children)
            .Add(tree => tree.AriaLabel, "Trails").Add(tree => tree.OnMove, (TreeMove<Trail> move) => moved = move));

        Assert.Null(cut.Find(".tb-tree").GetAttribute("data-group"));
        Assert.Empty(cut.DrawMenus().FindAll("[role=menuitem][data-list]"));
        await cut.Find(".tb-tree").TriggerEventAsync("ontbtreedrop", new TreeDropEventArgs
        {
            Rows = ["Pass"],
            Target = "South",
            Position = TreeMovePosition.Inside,
        });
        Assert.Equal((null, null), (moved!.FromList, moved.ToList));
    }

    [Fact]
    public async Task DropList_ShouldMoveTheRowIntoTheOtherTreesRowAndRaiseOnlyItsOnMove_WhenDroppedInside()
    {
        var cut = RenderLists();

        var check = await cut.InvokeAsync(() => TreeEvents("Trails").OnDragOverList("Pass", "archive", "Old Mill",
            TreeMovePosition.Inside));
        await cut.InvokeAsync(() => TreeEvents("Trails").OnDropList("Pass", "archive", "Old Mill",
            TreeMovePosition.Inside));

        Assert.True(check.Allowed);
        var move = Assert.IsType<TreeMove<Trail>>(Assert.Single(_moves));
        Assert.Equal(("Pass", "Old Mill", TreeMovePosition.Inside, "trails", "archive"),
            (Assert.Single(move.Items).Name, move.Target?.Name, move.Position, move.FromList, move.ToList));
        Assert.Equal(["Old Mill", "Pass"], cut.Tb().Tree("Archive").Texts);
        Assert.DoesNotContain("Pass", cut.Tb().Tree("Trails").Texts);
        Assert.Equal("Pass moved to Archive, into Old Mill.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task MoveToList_ShouldPutTheRowAtTheEndOfTheOtherTreeAndFocusIt_WhenChosenFromItsMenu()
    {
        var cut = RenderLists();

        await cut.Tb().Tree("Archive").MoveToListAsync(["Old Mill"], "Trails");

        var move = Assert.IsType<TreeMove<Trail>>(Assert.Single(_moves));
        Assert.Equal(("South", TreeMovePosition.After, "archive", "trails"),
            (move.Target?.Name, move.Position, move.FromList, move.ToList));
        Assert.Equal(["North", "South", "Old Mill"], _trails.Select(trail => trail.Name));
        Assert.Equal("0", cut.Tb().Tree("Trails").Row("Old Mill").GetAttribute("tabindex"));
        Assert.Equal("Old Mill moved to Trails, after South.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task MoveToList_ShouldMakeTheItemTheFirstRoot_WhenTheTreeIsEmpty()
    {
        _archive.Clear();
        var cut = RenderLists();

        await cut.Tb().Grid("Inbox").MoveRowToListAsync("Creek", "Archive");

        var move = Assert.IsType<TreeMove<Trail>>(Assert.Single(_moves));
        Assert.Null(move.Target);
        Assert.Equal((TreeMovePosition.Inside, "inbox", "archive"), (move.Position, move.FromList, move.ToList));
        Assert.Equal(["Creek"], cut.Tb().Tree("Archive").Texts);
        Assert.Equal("Creek moved to Archive, position 1 of 1.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task DragToList_ShouldMoveTheRowIntoTheGridAtItsPlace_WhenDroppedBeforeARow()
    {
        var cut = RenderLists();

        await cut.Tb().Tree("Trails").DragToListAsync(["South", "Lake"], "Inbox", before: "Falls");

        var move = Assert.IsType<SortableMove<Trail>>(Assert.Single(_moves));
        Assert.Equal(("Lake", 0, 1, "trails", "inbox"), (move.Item.Name, move.From, move.To, move.FromList,
            move.ToList));
        Assert.Equal(["Creek", "Lake", "Falls"], cut.Tb().Grid("Inbox").Rows.Select(row => row.Single()));
        Assert.Empty(_trails[1].Children);
        Assert.Equal(["North", "Ridge", "Pass", "South"], cut.Tb().Tree("Trails").Texts);
        Assert.Equal("Lake moved to Inbox, position 2 of 3.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task DropList_ShouldMoveTheGridsRowIntoTheTreesRowAndOpenIt_WhenDroppedInside()
    {
        var cut = RenderLists();
        var falls = cut.Tb().Grid("Inbox").Row("Falls").GetAttribute("data-key")!;

        var check = await cut.InvokeAsync(() => SortableEvents("Inbox").OnDragOverList(falls, "trails", "South",
            TreeMovePosition.Inside));
        await cut.InvokeAsync(() => SortableEvents("Inbox").OnDropList(falls, "trails", "South",
            TreeMovePosition.Inside));

        Assert.True(check.Allowed);
        var move = Assert.IsType<TreeMove<Trail>>(Assert.Single(_moves));
        Assert.Equal(("South", TreeMovePosition.Inside, "inbox", "trails"),
            (move.Target?.Name, move.Position, move.FromList, move.ToList));
        Assert.Equal(["North", "Ridge", "Pass", "South", "Lake", "Falls"], cut.Tb().Tree("Trails").Texts);
        Assert.Equal(["Creek"], cut.Tb().Grid("Inbox").Rows.Select(row => row.Single()));
        Assert.Equal("Falls moved to Trails, into South.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task DragToList_ShouldMoveAnItemFromTheSortableListBeforeTheTreesRow_WhenDroppedOnItsTopEdge()
    {
        var cut = RenderLists();

        await cut.Tb().Sortable("Wishlist").DragToListAsync("Summit", "Trails", before: "Ridge");

        var move = Assert.IsType<TreeMove<Trail>>(Assert.Single(_moves));
        Assert.Equal(("Ridge", TreeMovePosition.Before, "wishlist", "trails"),
            (move.Target?.Name, move.Position, move.FromList, move.ToList));
        Assert.Equal(["Summit", "Ridge", "Pass"], _trails[0].Children.Select(trail => trail.Name));
        Assert.Equal(["Canyon"], cut.Tb().Sortable("Wishlist").Items);
        Assert.Equal("Summit moved to Trails, before Ridge.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task MoveToList_ShouldMoveTheRowToTheEndOfTheSortableList_WhenChosenFromItsMenu()
    {
        var cut = RenderLists();

        await cut.Tb().Tree("Trails").MoveToListAsync(["North", "Pass"], "Wishlist");

        var move = Assert.IsType<SortableMove<Trail>>(Assert.Single(_moves));
        Assert.Equal(("Pass", 1, 2, "trails", "wishlist"), (move.Item.Name, move.From, move.To, move.FromList,
            move.ToList));
        Assert.Equal(["Summit", "Canyon", "Pass"], cut.Tb().Sortable("Wishlist").Items);
        Assert.Equal(["Ridge"], _trails[0].Children.Select(trail => trail.Name));
        Assert.Equal("Pass moved to Wishlist, position 3 of 3.", Announcer.Polite[^1]);
    }

    [Fact]
    public void Menu_ShouldOfferEachOtherListAfterTheTreesOwnMoves_WhenTheTreeHasAMoveGroup()
    {
        var cut = RenderLists();

        var choices = cut.DrawMenus().Tb().Tree("Trails").Row("Ridge").QuerySelectorAll("[role=menuitem]")
            .Select(choice => choice.GetAttribute("data-list") ?? choice.GetAttribute("data-move")).ToList();

        Assert.Equal(["up", "down", "in", "out", "Archive", "Inbox", "Wishlist"], choices);
        Assert.Contains(cut.Tb().Grid("Inbox").Row("Creek").QuerySelectorAll("[role=menuitem]"),
            choice => choice.TextContent.Trim() == "Move to Trails");
        Assert.NotEmpty(cut.FindAll("ul[aria-label=Wishlist] [role=menuitem][data-list=Trails]"));
    }

    [Fact]
    public async Task MoveToList_ShouldPutTheItemBeforeTheLastTopLevelRow_WhenTheTreeAllowsOnlyBefore()
    {
        _trailPositions = TreeMovePositions.Before;
        var cut = RenderLists();

        await cut.Tb().Grid("Inbox").MoveRowToListAsync("Creek", "Trails");

        var move = Assert.IsType<TreeMove<Trail>>(Assert.Single(_moves));
        Assert.Equal(("South", TreeMovePosition.Before), (move.Target?.Name, move.Position));
        Assert.Equal(["North", "Creek", "South"], _trails.Select(trail => trail.Name));
    }

    [Fact]
    public async Task Item_ShouldLandWhereTheRowAllows_WhenItemMovePositionsLimitIt()
    {
        _itemPositions = trail => trail.Name == "South" ? TreeMovePositions.Inside : TreeMovePositions.All;
        var cut = RenderLists();
        var creek = cut.Tb().Grid("Inbox").Row("Creek").GetAttribute("data-key")!;

        await cut.InvokeAsync(() => SortableEvents("Inbox").OnDropList(creek, "trails", "South",
            TreeMovePosition.Before));
        Assert.Empty(_moves);
        await cut.Tb().Grid("Inbox").MoveRowToListAsync("Creek", "Trails");

        var move = Assert.IsType<TreeMove<Trail>>(Assert.Single(_moves));
        Assert.Equal(("South", TreeMovePosition.Inside), (move.Target?.Name, move.Position));
    }

    [Fact]
    public async Task Item_ShouldLandByTheLastRowThatTakesIt_WhenMovedFromAMenu()
    {
        _itemPositions = trail => trail.Name == "South" ? TreeMovePositions.None : TreeMovePositions.All;
        var cut = RenderLists();

        await cut.Tb().Grid("Inbox").MoveRowToListAsync("Creek", "Trails");

        var move = Assert.IsType<TreeMove<Trail>>(Assert.Single(_moves));
        Assert.Equal(("North", TreeMovePosition.After), (move.Target?.Name, move.Position));
    }

    [Fact]
    public async Task Item_ShouldOpenTheRowItWentInto_WhenThatRowThenTakesNoMore()
    {
        _itemPositions = trail => trail.Children.Count == 0 ? TreeMovePositions.Inside : TreeMovePositions.None;
        var cut = RenderLists();
        var creek = cut.Tb().Grid("Inbox").Row("Creek").GetAttribute("data-key")!;

        await cut.InvokeAsync(() => SortableEvents("Inbox").OnDropList(creek, "trails", "Ridge",
            TreeMovePosition.Inside));

        Assert.Equal("true", cut.Tb().Tree("Trails").Row("Ridge").GetAttribute("aria-expanded"));
    }

    [Fact]
    public async Task Item_ShouldMoveIn_WhenTheTreeIsEmptyAndItsItemsAreStructs()
    {
        List<Stop> done = [];
        var cut = RenderStops(done, null, move => done.AddRange(move.Items));

        await cut.Tb().Sortable("Planned").MoveToListAsync("Creek", "Done");

        Assert.Equal("Creek", cut.Find("[role=treeitem]").GetAttribute("data-key"));
    }

    [Fact]
    public async Task Item_ShouldLandByTheLastRowWithAValue_WhenMovedFromAMenu()
    {
        List<TreeMove<Stop>> moves = [];
        var cut = RenderStops([], builder =>
        {
            builder.OpenComponent<TbTreeItem<Stop>>(0);
            builder.AddComponentParameter(1, nameof(TbTreeItem<Stop>.Value), new Stop("Lake"));
            builder.CloseComponent();
            builder.OpenComponent<TbTreeItem<Stop>>(2);
            builder.AddComponentParameter(3, nameof(TbTreeItem<Stop>.Text), "Someday");
            builder.CloseComponent();
        }, moves.Add);

        await cut.Tb().Sortable("Planned").MoveToListAsync("Creek", "Done");

        var move = Assert.Single(moves);
        Assert.Equal(("Lake", TreeMovePosition.After), (move.Target.Id, move.Position));
    }

    private IRenderedComponent<IComponent> RenderStops(List<Stop> done, RenderFragment? rows,
        Action<TreeMove<Stop>> onMove) =>
        Render(builder =>
        {
            builder.OpenComponent<TbSortable<Stop>>(0);
            builder.AddComponentParameter(1, nameof(TbSortable<Stop>.Items), new Stop[] { new("Creek") });
            builder.AddComponentParameter(2, nameof(TbSortable<Stop>.Label), "Planned");
            builder.AddComponentParameter(3, nameof(TbSortable<Stop>.MoveGroup), "stops");
            builder.AddComponentParameter(4, nameof(TbSortable<Stop>.MoveListId), "planned");
            builder.AddComponentParameter(5, nameof(TbSortable<Stop>.ItemLabel), (Func<Stop, string>)(stop => stop.Id));
            builder.AddComponentParameter(6, nameof(TbSortable<Stop>.ItemTemplate),
                (RenderFragment<Stop>)(stop => content => content.AddContent(0, stop.Id)));
            builder.AddComponentParameter(7, nameof(TbSortable<Stop>.OnMove),
                EventCallback.Factory.Create<SortableMove<Stop>>(this, _ => { }));
            builder.CloseComponent();
            builder.OpenComponent<TbTreeView<Stop, string>>(8);
            builder.AddComponentParameter(9, nameof(TbTreeView<Stop, string>.Items), done);
            builder.AddComponentParameter(10, nameof(TbTreeView<Stop, string>.AriaLabel), "Done");
            builder.AddComponentParameter(11, nameof(TbTreeView<Stop, string>.KeySelector),
                (Func<Stop, string>)(stop => stop.Id));
            builder.AddComponentParameter(12, nameof(TbTreeView<Stop, string>.MoveGroup), "stops");
            builder.AddComponentParameter(13, nameof(TbTreeView<Stop, string>.MoveListId), "done");
            builder.AddComponentParameter(14, nameof(TbTreeView<Stop, string>.OnMove),
                EventCallback.Factory.Create(this, onMove));
            builder.AddComponentParameter(15, nameof(TbTreeView<Stop, string>.ChildContent), rows);
            builder.CloseComponent();
        });

    private readonly record struct Stop(string Id);

    [Fact]
    public async Task CanMove_ShouldAskTheTreeAndCountARefusalOnTheListTheItemLeft_WhenTheTreeRefuses()
    {
        using var telemetry = this.CollectTelemetry();
        List<TreeMove<Trail>> asked = [];
        _canMoveToTrails = move =>
        {
            asked.Add(move);
            return Task.FromResult(move.FromList == "trails" ? MoveCheck.Allow
                : MoveCheck.Refuse("Trails come from surveys."));
        };
        var cut = RenderLists();

        await cut.Tb().Grid("Inbox").DragRowToListAsync("Creek", "Trails", before: "Lake");

        Assert.Equal([("Lake", TreeMovePosition.Before, "inbox")],
            asked.Select(move => (move.Target?.Name, move.Position, move.FromList)).Distinct());
        Assert.Empty(_moves);
        Assert.Equal("Trails come from surveys.", Announcer.Polite[^1]);
        Assert.Equal(["Creek", "Falls"], _inbox.Select(trail => trail.Name));
        Assert.Equal([("refuse", null)], telemetry.Used("inbox").Select(use => (use.Action, use.Input)));
        Assert.Empty(telemetry.Used("trails"));
    }

    [Fact]
    public async Task CanMove_ShouldAskTheGridAndCountARefusalOnTheTree_WhenTheGridRefusesARow()
    {
        using var telemetry = this.CollectTelemetry();
        _canMoveToInbox = move => Task.FromResult(move.FromList == "trails" ? MoveCheck.Refuse("The inbox is full.")
            : MoveCheck.Allow);
        var cut = RenderLists();

        var check = await cut.InvokeAsync(() => TreeEvents("Trails").OnDragOverList("Ridge", "inbox", null,
            TreeMovePosition.After));
        await cut.Tb().Tree("Trails").MoveToListAsync(["North", "Ridge"], "Inbox");

        Assert.Equal(MoveCheck.Refuse("The inbox is full."), check);
        Assert.Empty(_moves);
        Assert.Equal("The inbox is full.", Announcer.Polite[^1]);
        Assert.Equal(["Ridge", "Pass"], _trails[0].Children.Select(trail => trail.Name));
        Assert.Equal([("refuse", null)], telemetry.Used("trails").Select(use => (use.Action, use.Input)));
    }

    [Fact]
    public async Task DragOverList_ShouldRefuseWithoutAskingOrCounting_WhenTheTreeDoesntAllowThatPlace()
    {
        using var telemetry = this.CollectTelemetry();
        _trailPositions = TreeMovePositions.Before | TreeMovePositions.After;
        var asked = 0;
        _canMoveToTrails = _ =>
        {
            asked++;
            return Task.FromResult(MoveCheck.Allow);
        };
        var cut = RenderLists();
        var creek = cut.Tb().Grid("Inbox").Row("Creek").GetAttribute("data-key")!;

        var check = await cut.InvokeAsync(() => SortableEvents("Inbox").OnDragOverList(creek, "trails", "South",
            TreeMovePosition.Inside));
        await cut.InvokeAsync(() => SortableEvents("Inbox").OnDropList(creek, "trails", "South",
            TreeMovePosition.Inside));

        Assert.Equal(new MoveCheck(false), check);
        Assert.Equal(0, asked);
        Assert.Empty(_moves);
        Assert.Empty(telemetry.Used("inbox"));
    }

    [Fact]
    public async Task Menu_ShouldOfferATreeTurnedOffAndRefuseDrops_WhenItTakesNoItems()
    {
        _archiveTakesRows = false;
        var cut = RenderLists();

        var check = await cut.InvokeAsync(() => TreeEvents("Trails").OnDragOverList("Pass", "archive", null,
            TreeMovePosition.After));

        Assert.False(check.Allowed);
        Assert.Contains(cut.DrawMenus().Tb().Tree("Trails").Row("Pass")
            .QuerySelectorAll("[role=menuitem][data-list=Archive]"),
            choice => choice.HasAttribute("disabled") || choice.GetAttribute("aria-disabled") == "true");
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Tree("Trails").DragToListAsync(["North", "Pass"], "Archive"));
        Assert.Empty(_moves);
    }

    [Fact]
    public async Task Move_ShouldAskAndTellOnlyTheListItGoesTo_WhenEachListHasItsOwnHandlers()
    {
        List<string> heard = [];
        var cut = Render(builder =>
        {
            Tree(builder, 0, "trails", "Trails", _trails, Heard<TreeMove<Trail>>("trails", MoveInTree),
                CanMoveOf<TreeMove<Trail>>("trails"));
            Tree(builder, 20, "archive", "Archive", _archive, Heard<TreeMove<Trail>>("archive", MoveInTree),
                CanMoveOf<TreeMove<Trail>>("archive"));
            Grid(builder, 40, "inbox", "Inbox", _inbox, CanMoveOf<SortableMove<Trail>>("inbox"),
                Heard<SortableMove<Trail>>("inbox", MoveInList));
            Wishlist(builder, 60, Heard<SortableMove<Trail>>("wishlist", MoveInList),
                CanMoveOf<SortableMove<Trail>>("wishlist"));
        });

        await cut.Tb().Tree("Trails").MoveToListAsync(["North", "Ridge"], "Inbox");
        await cut.Tb().Grid("Inbox").MoveRowToListAsync("Creek", "Archive");
        await cut.Tb().Sortable("Wishlist").DragToListAsync("Canyon", "Trails", before: "Lake");
        await cut.Tb().Tree("Archive").DragToListAsync(["Old Mill"], "Trails", before: "North");
        await cut.Tb().Tree("Trails").DragToListAsync(["South", "Canyon"], "Wishlist");

        Assert.Equal(["inbox CanMove Ridge", "inbox OnMove Ridge", "archive CanMove Creek", "archive OnMove Creek",
            "trails CanMove Canyon", "trails OnMove Canyon", "trails CanMove Old Mill", "trails OnMove Old Mill",
            "wishlist CanMove Canyon", "wishlist OnMove Canyon"], heard.Distinct());
        Assert.Equal(["Old Mill", "North", "South"], _trails.Select(trail => trail.Name));
        Assert.Equal(["Creek"], _archive.Select(trail => trail.Name));
        Assert.Equal(["Falls", "Ridge"], _inbox.Select(trail => trail.Name));
        Assert.Equal(["Summit", "Canyon"], _wishlist.Select(trail => trail.Name));

        Func<TMove, Task<MoveCheck>> CanMoveOf<TMove>(string list) => move =>
        {
            heard.Add($"{list} CanMove {NameOf(move!)}");
            return Task.FromResult(MoveCheck.Allow);
        };

        EventCallback<TMove> Heard<TMove>(string list, Action<TMove> apply) =>
            EventCallback.Factory.Create<TMove>(this, move =>
            {
                heard.Add($"{list} OnMove {NameOf(move!)}");
                apply(move);
            });

        static string NameOf(object move) => move is TreeMove<Trail> tree ? tree.Items[0].Name
            : ((SortableMove<Trail>)move).Item.Name;
    }

    [Fact]
    public async Task CanMove_ShouldRefuseWithoutAskingTheTree_WhenACardWouldTakeItsColumnUnderItsMinimum()
    {
        var asked = 0;
        _canMoveToTrails = _ =>
        {
            asked++;
            return Task.FromResult(MoveCheck.Allow);
        };
        var cut = Render(builder =>
        {
            Tree(builder, 0, "trails", "Trails", _trails, ApplyTree, _canMoveToTrails);
            Board(builder, 20, ApplyFlat);
        });
        var bridge = cut.Find("[data-sortable][aria-label='To do'] > [data-part=item]").GetAttribute("data-key")!;

        var check = await cut.InvokeAsync(() => SortableEvents("To do").OnDragOverList(bridge, "trails", "South",
            TreeMovePosition.Inside));
        await cut.InvokeAsync(() => SortableEvents("To do").OnDropList(bridge, "trails", "South",
            TreeMovePosition.Inside));
        await cut.Tb().Kanban().MoveCardToListAsync("Bridge", "Trails");

        Assert.Equal(MoveCheck.Refuse("To do can't go under its minimum of 1."), check);
        Assert.Equal(0, asked);
        Assert.Empty(_moves);
        Assert.Equal(["Bridge"], _todo.Select(trail => trail.Name));
        Assert.Equal("To do can't go under its minimum of 1.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task MoveToList_ShouldRaiseOnlyTheBoardsOnMove_WhenARowMovesToAColumn()
    {
        List<string> heard = [];
        var cut = Render(builder =>
        {
            Tree(builder, 0, "trails", "Trails", _trails, EventCallback.Factory.Create<TreeMove<Trail>>(this,
                (TreeMove<Trail> _) => heard.Add("trails OnMove")), null);
            Board(builder, 20, EventCallback.Factory.Create<SortableMove<Trail>>(this, (SortableMove<Trail> move) =>
            {
                heard.Add($"board OnMove {move.Item.Name} {move.FromList} {move.ToList}");
                MoveInList(move);
            }));
        });

        await cut.Tb().Tree("Trails").MoveToListAsync(["North", "Ridge"], "Done");

        Assert.Equal(["board OnMove Ridge trails board/done"], heard);
        Assert.Equal(["Ridge"], _done.Select(trail => trail.Name));
        Assert.Equal(["Pass"], _trails[0].Children.Select(trail => trail.Name));
    }

    [Fact]
    public async Task Moves_ShouldBeCountedOnTheListTheItemLeft_WhenRowsMoveInAndOut()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderLists();

        await cut.Tb().Tree("Trails").MoveToListAsync(["North", "Ridge"], "Inbox");
        await cut.Tb().Tree("Trails").DragToListAsync(["North", "Pass"], "Archive");
        await cut.Tb().Grid("Inbox").MoveRowToListAsync("Creek", "Trails");
        await cut.Tb().Tree("Trails").DragIntoAsync(["Creek"], ["South"]);

        Assert.Equal([("move", "pointer"), ("move", "pointer"), ("move", "pointer")],
            telemetry.Used("trails").Select(use => (use.Action, use.Input)));
        Assert.Equal([("move", "pointer")], telemetry.Used("inbox").Select(use => (use.Action, use.Input)));
        Assert.Empty(telemetry.Used("archive"));
    }

    [Fact]
    public async Task Drop_ShouldNameTheTreeAsBothEnds_WhenARowMovesWithinIt()
    {
        var cut = RenderLists();

        await cut.Tb().Tree("Trails").DragIntoAsync(["North", "Pass"], ["South"]);

        var move = Assert.IsType<TreeMove<Trail>>(Assert.Single(_moves));
        Assert.Equal(("trails", "trails"), (move.FromList, move.ToList));
        Assert.Equal("Pass moved into South.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task Helpers_ShouldThrow_WhenTheRowOrTheListIsntThere()
    {
        var cut = RenderLists();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Tree("Trails").MoveToListAsync(["North", "Ridge"], "Elsewhere"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Tree("Trails").DragToListAsync(["North", "Ridge"], "Trails"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Tree("Trails").DragToListAsync(["North", "Ridge"], "Archive", before: "Nowhere"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Grid("Inbox").DragRowToListAsync("Creek", "Trails", before: "Nowhere"));
        Assert.Empty(_moves);
    }

    private IRenderedComponent<IComponent> RenderLists() => Render(builder =>
    {
        Tree(builder, 0, "trails", "Trails", _trails, ApplyTree, _canMoveToTrails, _trailPositions);
        Tree(builder, 20, "archive", "Archive", _archive, _archiveTakesRows ? ApplyTree : null, null);
        Grid(builder, 40, "inbox", "Inbox", _inbox, _canMoveToInbox);
        Wishlist(builder, 60, ApplyFlat, null);
    });

    private void Tree(RenderTreeBuilder builder, int sequence, string id, string label, List<Trail> trails,
        EventCallback<TreeMove<Trail>>? onMove, Func<TreeMove<Trail>, Task<MoveCheck>>? canMove,
        TreeMovePositions positions = TreeMovePositions.All)
    {
        builder.OpenComponent<TbTreeView<Trail, string>>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbTreeView<Trail, string>.Items), trails);
        builder.AddComponentParameter(sequence + 2, nameof(TbTreeView<Trail, string>.KeySelector),
            (Func<Trail, string>)(trail => trail.Name));
        builder.AddComponentParameter(sequence + 3, nameof(TbTreeView<Trail, string>.ChildrenSelector),
            (Func<Trail, IEnumerable<Trail>?>)(trail => trail.Children));
        builder.AddComponentParameter(sequence + 4, nameof(TbTreeView<Trail, string>.AriaLabel), label);
        builder.AddComponentParameter(sequence + 5, nameof(TbTreeView<Trail, string>.MoveGroup), "hikes");
        builder.AddComponentParameter(sequence + 6, nameof(TbTreeView<Trail, string>.MoveListId), id);
        builder.AddComponentParameter(sequence + 7, nameof(TbTreeView<Trail, string>.CanMove), canMove);
        builder.AddComponentParameter(sequence + 8, nameof(TbTreeView<Trail, string>.MovePositions), positions);
        builder.AddComponentParameter(sequence + 9, nameof(TbTreeView<Trail, string>.TelemetryName), id);
        builder.AddComponentParameter(sequence + 10, nameof(TbTreeView<Trail, string>.InitialExpandDepth), 1);
        builder.AddComponentParameter(sequence + 11, nameof(TbTreeView<Trail, string>.ItemMovePositions), _itemPositions);
        if (onMove is { } handler)
        {
            builder.AddComponentParameter(sequence + 12, nameof(TbTreeView<Trail, string>.OnMove), handler);
        }

        builder.CloseComponent();
    }

    private void Grid(RenderTreeBuilder builder, int sequence, string id, string label, List<Trail> trails,
        Func<SortableMove<Trail>, Task<MoveCheck>>? canMove, EventCallback<SortableMove<Trail>>? onMove = null)
    {
        builder.OpenComponent<TbDataGrid<Trail>>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbDataGrid<Trail>.Items), trails);
        builder.AddComponentParameter(sequence + 2, nameof(TbDataGrid<Trail>.AriaLabel), label);
        builder.AddComponentParameter(sequence + 3, nameof(TbDataGrid<Trail>.MoveGroup), "hikes");
        builder.AddComponentParameter(sequence + 4, nameof(TbDataGrid<Trail>.MoveListId), id);
        builder.AddComponentParameter(sequence + 5, nameof(TbDataGrid<Trail>.CanMove), canMove);
        builder.AddComponentParameter(sequence + 6, nameof(TbDataGrid<Trail>.TelemetryName), id);
        builder.AddComponentParameter(sequence + 7, nameof(TbDataGrid<Trail>.OnMove), onMove ?? ApplyFlat);
        builder.AddComponentParameter(sequence + 8, nameof(TbDataGrid<Trail>.ChildContent), (RenderFragment)(columns =>
        {
            columns.OpenComponent<TbColumn<Trail, object?>>(0);
            columns.AddComponentParameter(1, nameof(TbColumn<Trail, object?>.Field),
                (Expression<Func<Trail, object?>>)(trail => trail.Name));
            columns.AddComponentParameter(2, nameof(TbColumn<Trail, object?>.Title), "Trail");
            columns.CloseComponent();
        }));
        builder.CloseComponent();
    }

    private void Wishlist(RenderTreeBuilder builder, int sequence, EventCallback<SortableMove<Trail>> onMove,
        Func<SortableMove<Trail>, Task<MoveCheck>>? canMove)
    {
        builder.OpenComponent<TbSortable<Trail>>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbSortable<Trail>.Items), _wishlist);
        builder.AddComponentParameter(sequence + 2, nameof(TbSortable<Trail>.Label), "Wishlist");
        builder.AddComponentParameter(sequence + 3, nameof(TbSortable<Trail>.MoveGroup), "hikes");
        builder.AddComponentParameter(sequence + 4, nameof(TbSortable<Trail>.MoveListId), "wishlist");
        builder.AddComponentParameter(sequence + 5, nameof(TbSortable<Trail>.ItemLabel),
            (Func<Trail, string>)(trail => trail.Name));
        builder.AddComponentParameter(sequence + 6, nameof(TbSortable<Trail>.ItemTemplate),
            (RenderFragment<Trail>)(trail => content => content.AddContent(0, trail.Name)));
        builder.AddComponentParameter(sequence + 7, nameof(TbSortable<Trail>.OnMove), onMove);
        builder.AddComponentParameter(sequence + 8, nameof(TbSortable<Trail>.CanMove), canMove);
        builder.AddComponentParameter(sequence + 9, nameof(TbSortable<Trail>.TelemetryName), "wishlist");
        builder.CloseComponent();
    }

    private EventCallback<TreeMove<Trail>> ApplyTree => EventCallback.Factory.Create<TreeMove<Trail>>(this,
        (TreeMove<Trail> move) =>
        {
            _moves.Add(move);
            MoveInTree(move);
        });

    private EventCallback<SortableMove<Trail>> ApplyFlat => EventCallback.Factory.Create<SortableMove<Trail>>(this,
        (SortableMove<Trail> move) =>
        {
            _moves.Add(move);
            MoveInList(move);
        });

    // A board whose To do column keeps at least one card, refusing a move that would take it under.
    private void Board(RenderTreeBuilder builder, int sequence, EventCallback<SortableMove<Trail>> onMove)
    {
        builder.OpenComponent<TbKanban<Trail>>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbKanban<Trail>.AriaLabel), "Trail work");
        builder.AddComponentParameter(sequence + 2, nameof(TbKanban<Trail>.Columns),
            (IReadOnlyList<KanbanColumn<Trail>>)
            [new("todo", "To do", _todo) { MinLimit = 1 }, new("done", "Done", _done)]);
        builder.AddComponentParameter(sequence + 3, nameof(TbKanban<Trail>.CardTemplate),
            (RenderFragment<Trail>)(trail => content => content.AddContent(0, trail.Name)));
        builder.AddComponentParameter(sequence + 4, nameof(TbKanban<Trail>.CardLabel),
            (Func<Trail, string>)(trail => trail.Name));
        builder.AddComponentParameter(sequence + 5, nameof(TbKanban<Trail>.OnMove), onMove);
        builder.AddComponentParameter(sequence + 6, nameof(TbKanban<Trail>.LimitMode), KanbanLimitMode.Refuse);
        builder.AddComponentParameter(sequence + 7, nameof(TbKanban<Trail>.MoveGroup), "hikes");
        builder.AddComponentParameter(sequence + 8, nameof(TbKanban<Trail>.MoveListId), "board");
        builder.CloseComponent();
    }

    // An app's handler for moves into a tree: the items leave whichever list holds them and go beside or into the
    // target, or become the roots of an empty tree.
    private void MoveInTree(TreeMove<Trail> move)
    {
        foreach (var item in move.Items)
        {
            Holder(item).Remove(item);
        }

        var (into, at) = move.Target is null ? (RootsOf(move.ToList), 0) : move.Position switch
        {
            TreeMovePosition.Inside => (move.Target.Children, move.Target.Children.Count),
            TreeMovePosition.Before => (Holder(move.Target), Holder(move.Target).IndexOf(move.Target)),
            _ => (Holder(move.Target), Holder(move.Target).IndexOf(move.Target) + 1),
        };
        into.InsertRange(at, move.Items);
    }

    // An app's handler for moves into a flat list, which takes a tree's row out of its siblings at From.
    private void MoveInList(SortableMove<Trail> move) => move.ApplyBetween(Holder(move.Item), RootsOf(move.ToList));

    private List<Trail> RootsOf(string? list) => list switch
    {
        "trails" => _trails,
        "archive" => _archive,
        "inbox" => _inbox,
        "board/todo" => _todo,
        "board/done" => _done,
        _ => _wishlist,
    };

    // The list that holds the trail: one of the flat lists, a tree's roots or a row's children.
    private List<Trail> Holder(Trail trail)
    {
        foreach (var list in new[] { _trails, _archive, _inbox, _wishlist, _todo, _done })
        {
            if (Find(list) is { } found)
            {
                return found;
            }
        }

        throw new InvalidOperationException($"No list holds {trail}.");

        List<Trail>? Find(List<Trail> list) => list.Contains(trail) ? list
            : list.Select(each => Find(each.Children)).FirstOrDefault(found => found is not null);
    }

    private TreeViewEvents TreeEvents(string name) => JSInterop.Invocations["createTreeView"]
        .Select(call => ((DotNetObjectReference<TreeViewEvents>)call.Arguments[1]!).Value)
        .Last(events => events.Name() == name);

    private SortableEvents SortableEvents(string name) => JSInterop.Invocations["attachSortable"]
        .Select(call => ((DotNetObjectReference<SortableEvents>)call.Arguments[1]!).Value)
        .Last(events => events.Name() == name);
}
