using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbKanbanMoveGroupTests : BunitContext
{
    private readonly List<string> _backlog = ["Survey the north loop", "Order gravel"];
    private readonly Dictionary<string, List<string>> _cards = new()
    {
        ["todo"] = ["Clear the ridge path", "Mark the river ford"],
        ["doing"] = ["Fix the footbridge"],
        ["done"] = [],
    };
    private readonly List<string> _crew = ["Paint the trail blazes"];
    private readonly List<SortableMove<string>> _moves = [];
    private Func<SortableMove<string>, Task<MoveCheck>>? _backlogCanMove;
    private Func<SortableMove<string>, Task<MoveCheck>>? _boardCanMove;
    private KanbanLimitMode _limitMode;
    private int? _todoMinimum;
    private int? _doingLimit;

    public TbKanbanMoveGroupTests() => this.AddTrailblazor();

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    [Fact]
    public void Render_ShouldNameWhatIsMissing_WhenAMoveGroupHasNoMoveListId()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbKanban<string>>(parameters => parameters
            .Add(board => board.AriaLabel, "Trail work").Add(board => board.Columns, Columns())
            .Add(board => board.CardTemplate, card => builder => builder.AddContent(0, card))
            .Add(board => board.MoveGroup, "work")));

        Assert.Contains("needs a MoveListId", error.Message);
    }

    [Fact]
    public void Render_ShouldThrow_WhenAColumnsListSharesItsIdWithAnotherListOfTheGroup()
    {
        Render(builder => Backlog(builder, 0, listId: "board/doing"));

        var error = Assert.Throws<InvalidOperationException>(() => Render(builder => Board(builder, 0)));

        Assert.Contains("column \"doing\" would join the group \"work\" as \"board/doing\", from its MoveListId",
            error.Message);
    }

    [Fact]
    public void Render_ShouldNameTheColumn_WhenTwoBoardsOfAGroupShareAMoveListId()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render(builder =>
        {
            Board(builder, 0);
            Board(builder, 20);
        }));

        Assert.Contains("column \"todo\" would join the group \"work\" as \"board/todo\", from its MoveListId",
            error.Message);
    }

    [Fact]
    public async Task MoveToColumn_ShouldNameTheColumnsAfterTheBoard_WhenTheBoardHasAMoveGroup()
    {
        var cut = RenderLists();

        await cut.Tb().Kanban().MoveToColumnAsync("Mark the river ford", "Doing");

        Assert.Equal([new("Mark the river ford", 1, 1) { FromList = "board/todo", ToList = "board/doing" }], _moves);
        Assert.Equal(["Fix the footbridge", "Mark the river ford"], cut.Tb().Kanban().Cards("Doing"));
        Assert.Equal("Mark the river ford moved to Doing, position 2 of 2.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task MoveToList_ShouldMoveTheItemIntoTheColumnAndRaiseTheBoardsOnMove_WhenChosenFromTheListsMenu()
    {
        var cut = RenderLists();

        await cut.Tb().Sortable("Backlog").MoveToListAsync("Order gravel", "Doing");

        Assert.Equal([new("Order gravel", 1, 1) { FromList = "backlog", ToList = "board/doing" }], _moves);
        Assert.Equal(["Fix the footbridge", "Order gravel"], cut.Tb().Kanban().Cards("Doing"));
        Assert.Equal(["Survey the north loop"], cut.Tb().Sortable("Backlog").Items);
        Assert.Equal("2", cut.Find("[data-key=doing] [data-part=count]").TextContent);
        Assert.Equal("Order gravel moved to Doing, position 2 of 2.", Announcer.Polite[^1]);
    }

    [Theory]
    [InlineData("Survey the north loop", 0)]
    [InlineData(null, 2)]
    public async Task DragCardToList_ShouldMoveTheCardIntoTheListAndRaiseItsOnMove_WhenDroppedThere(string? before,
        int expected)
    {
        var cut = RenderLists();

        await cut.Tb().Kanban().DragCardToListAsync("Clear the ridge path", "Backlog", before);

        Assert.Equal([new("Clear the ridge path", 0, expected) { FromList = "board/todo", ToList = "backlog" }],
            _moves);
        Assert.Equal(expected, _backlog.IndexOf("Clear the ridge path"));
        Assert.Equal(["Mark the river ford"], cut.Tb().Kanban().Cards("To do"));
        Assert.Equal($"Clear the ridge path moved to Backlog, position {expected + 1} of 3.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task Move_ShouldAskAndTellOnlyTheListItGoesTo_WhenEachListHasItsOwnHandlers()
    {
        List<string> heard = [];
        var cut = Render(builder =>
        {
            Backlog(builder, 0, CanMoveOf("backlog"), OnMoveOf("backlog"));
            Board(builder, 20, CanMoveOf("board"), OnMoveOf("board"));
        });

        await cut.Tb().Kanban().MoveCardToListAsync("Fix the footbridge", "Backlog");
        await cut.Tb().Sortable("Backlog").DragToListAsync("Order gravel", "Done");
        await cut.Tb().Kanban().MoveToColumnAsync("Mark the river ford", "Done");

        Assert.Equal(["backlog CanMove Fix the footbridge", "backlog OnMove Fix the footbridge",
            "board CanMove Order gravel", "board OnMove Order gravel", "board CanMove Mark the river ford",
            "board OnMove Mark the river ford"], heard.Distinct());
        Assert.Equal(["Survey the north loop", "Fix the footbridge"], _backlog);
        Assert.Equal(["Order gravel", "Mark the river ford"], _cards["done"]);

        Func<SortableMove<string>, Task<MoveCheck>> CanMoveOf(string list) => move =>
        {
            heard.Add($"{list} CanMove {move.Item}");
            return Task.FromResult(MoveCheck.Allow);
        };

        EventCallback<SortableMove<string>> OnMoveOf(string list) =>
            EventCallback.Factory.Create<SortableMove<string>>(this, move =>
            {
                heard.Add($"{list} OnMove {move.Item}");
                move.ApplyBetween(ListOf(move.FromList), ListOf(move.ToList));
            });
    }

    [Fact]
    public async Task CanMove_ShouldRefuseACardLeavingTheBoardAndCountItOnTheBoard_WhenTheListItGoesToRefuses()
    {
        using var telemetry = this.CollectTelemetry();
        _backlogCanMove = move => Task.FromResult(MoveCheck.Refuse("The backlog takes new work only."));
        var cut = RenderLists();

        var check = await cut.InvokeAsync(() => Events("Doing").OnDragOverList("Fix the footbridge", "backlog", null,
            TreeMovePosition.After));
        await cut.Tb().Kanban().MoveCardToListAsync("Fix the footbridge", "Backlog");

        Assert.Equal(MoveCheck.Refuse("The backlog takes new work only."), check);
        Assert.Empty(_moves);
        Assert.Equal(["Fix the footbridge"], cut.Tb().Kanban().Cards("Doing"));
        Assert.Equal("The backlog takes new work only.", Announcer.Polite[^1]);
        Assert.Equal([("refuse", null)], telemetry.Used("trail-work").Select(use => (use.Action, use.Input)));
        Assert.Empty(telemetry.Used("backlog"));
    }

    [Fact]
    public async Task CanMove_ShouldRefuseAnItemComingInAndCountItOnTheListItLeft_WhenTheBoardRefuses()
    {
        using var telemetry = this.CollectTelemetry();
        _boardCanMove = move => Task.FromResult(move.FromList == "backlog"
            ? MoveCheck.Refuse("Plan it before it joins the board.") : MoveCheck.Allow);
        var cut = RenderLists();

        var check = await cut.InvokeAsync(() => Events("Backlog").OnDragOverList("Order gravel", "board/todo", null,
            TreeMovePosition.After));
        await cut.Tb().Sortable("Backlog").MoveToListAsync("Order gravel", "To do");

        Assert.Equal(MoveCheck.Refuse("Plan it before it joins the board."), check);
        Assert.Empty(_moves);
        Assert.Equal(["Survey the north loop", "Order gravel"], _backlog);
        Assert.Equal("Plan it before it joins the board.", Announcer.Polite[^1]);
        Assert.Equal([("refuse", null)], telemetry.Used("backlog").Select(use => (use.Action, use.Input)));
        Assert.Empty(telemetry.Used("trail-work"));
    }

    [Fact]
    public async Task Moves_ShouldBeCountedOnTheListTheCardLeft_WhenCardsMoveInAndOut()
    {
        using var telemetry = this.CollectTelemetry();
        var cut = RenderLists();

        await cut.Tb().Kanban().MoveCardToListAsync("Fix the footbridge", "Backlog");
        await cut.Tb().Sortable("Backlog").MoveToListAsync("Order gravel", "Done");
        await cut.Tb().Kanban().DragCardToListAsync("Clear the ridge path", "Done");
        await cut.InvokeAsync(() => Events("To do").OnListKey("Mark the river ford", "backlog"));

        Assert.Equal([("move", "pointer"), ("move", "pointer"), ("move", "keyboard")], telemetry.Used("trail-work")
            .Select(use => (use.Action, use.Input)));
        Assert.Equal([("move", "pointer")], telemetry.Used("backlog").Select(use => (use.Action, use.Input)));
    }

    [Fact]
    public async Task LimitMode_ShouldRefuseACardLeavingAColumnAtItsMinimumWithoutAskingTheList_WhenRefuse()
    {
        using var telemetry = this.CollectTelemetry();
        var asked = 0;
        _todoMinimum = 2;
        _limitMode = KanbanLimitMode.Refuse;
        _backlogCanMove = _ =>
        {
            asked++;
            return Task.FromResult(MoveCheck.Allow);
        };
        var cut = RenderLists();

        var check = await cut.InvokeAsync(() => Events("To do").OnDragOverList("Clear the ridge path", "backlog",
            null, TreeMovePosition.After));
        await cut.Tb().Kanban().MoveCardToListAsync("Clear the ridge path", "Backlog");

        Assert.Equal(MoveCheck.Refuse("To do can't go under its minimum of 2."), check);
        Assert.Equal(0, asked);
        Assert.Empty(_moves);
        Assert.Equal("To do can't go under its minimum of 2.", Announcer.Polite[^1]);
        Assert.Equal([("refuse", null)], telemetry.Used("trail-work").Select(use => (use.Action, use.Input)));
    }

    [Fact]
    public async Task LimitMode_ShouldRefuseAnItemComingIntoAFullColumn_WhenRefuse()
    {
        _doingLimit = 1;
        _limitMode = KanbanLimitMode.Refuse;
        var cut = RenderLists();

        await cut.Tb().Sortable("Backlog").MoveToListAsync("Order gravel", "Doing");

        Assert.Empty(_moves);
        Assert.Equal("Doing is full: its limit is 1.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task Limits_ShouldBeReadOutAroundTheMove_WhenACardLeavesUnderAMinimumOrOneComesInOverALimit()
    {
        _todoMinimum = 2;
        _doingLimit = 1;
        var cut = RenderLists();

        await cut.Tb().Kanban().MoveCardToListAsync("Clear the ridge path", "Backlog");
        Assert.Equal(["Clear the ridge path moved to Backlog, position 3 of 3.", "To do is under its minimum of 2."],
            Announcer.Polite.TakeLast(2));
        await cut.Tb().Sortable("Backlog").MoveToListAsync("Order gravel", "Doing");

        Assert.Equal(["Doing is over its limit of 1.", "Order gravel moved to Doing, position 2 of 2."],
            Announcer.Polite.TakeLast(2));
        Assert.Equal(2, _moves.Count);
    }

    [Fact]
    public void Menu_ShouldOfferTheOtherListsAndTheBoardsOpenColumnsInOrder_WhenTheyShareAGroup()
    {
        var cut = Render(builder =>
        {
            Backlog(builder, 0);
            Board(builder, 20, collapsed: ["done"]);
            Crew(builder, 60);
        });

        cut.DrawMenus();
        Assert.Equal(["To do", "Doing", "Crew"], Choices(cut.Find("ul[aria-label=Backlog]")));
        Assert.Equal(["Backlog", "To do", "Crew"], Choices(cut.Find("ul[aria-label=Doing]")));
        Assert.Equal(["Backlog", "To do", "Doing"], Choices(cut.Find("table[aria-label=Crew]")));

        static List<string?> Choices(AngleSharp.Dom.IElement list) => [.. list.QuerySelectorAll("[data-list]")
            .Select(choice => choice.GetAttribute("data-list")).Distinct()];
    }

    [Fact]
    public async Task Grid_ShouldTradeRowsAndCardsWithTheBoard_WhenTheyShareAGroup()
    {
        var cut = Render(builder =>
        {
            Board(builder, 0);
            Crew(builder, 40);
        });

        await cut.Tb().Kanban().DragCardToListAsync("Fix the footbridge", "Crew", before: "Paint the trail blazes");
        await cut.Tb().Grid("Crew").MoveRowToListAsync("Paint the trail blazes", "Done");

        Assert.Equal([new SortableMove<string>("Fix the footbridge", 0, 0) { FromList = "board/doing",
            ToList = "crew" }, new("Paint the trail blazes", 1, 0) { FromList = "crew", ToList = "board/done" }],
            _moves);
        Assert.Equal(["Paint the trail blazes"], cut.Tb().Kanban().Cards("Done"));
        Assert.Equal(["Fix the footbridge"], _crew);
        Assert.Equal("Paint the trail blazes moved to Done, position 1 of 1.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task Lanes_ShouldNameEachCellAfterTheBoardAndOfferItToTheOtherLists_WhenTheBoardHasAMoveGroup()
    {
        List<string> north = ["Clear the ridge path"];
        var cut = Render(builder =>
        {
            Backlog(builder, 0);
            builder.OpenComponent<TbKanban<string>>(20);
            builder.AddComponentParameter(21, nameof(TbKanban<string>.AriaLabel), "Trail work");
            builder.AddComponentParameter(22, nameof(TbKanban<string>.Columns),
                (IReadOnlyList<KanbanColumn<string>>)[new("todo", "To do", []), new("done", "Done", [])]);
            builder.AddComponentParameter(23, nameof(TbKanban<string>.Lanes), (IReadOnlyList<KanbanLane<string>>)
                [new("north", "North", new Dictionary<string, IReadOnlyList<string>> { ["todo"] = north })]);
            builder.AddComponentParameter(24, nameof(TbKanban<string>.CardTemplate),
                (RenderFragment<string>)(card => content => content.AddContent(0, card)));
            builder.AddComponentParameter(25, nameof(TbKanban<string>.OnMove), EventCallback.Factory
                .Create<SortableMove<string>>(this, move => _moves.Add(move)));
            builder.AddComponentParameter(26, nameof(TbKanban<string>.MoveGroup), "work");
            builder.AddComponentParameter(27, nameof(TbKanban<string>.MoveListId), "board");
            builder.CloseComponent();
        });

        await cut.Tb().Kanban().MoveCardToListAsync("Clear the ridge path", "Backlog");

        Assert.Equal([new("Clear the ridge path", 0, 2) { FromList = "board/north/todo", ToList = "backlog" }],
            _moves);
        Assert.Contains(cut.DrawMenus().FindAll("ul[aria-label=Backlog] [data-list]"),
            choice => choice.GetAttribute("data-list") == "Done, North");
    }

    [Fact]
    public async Task MoveCardToList_ShouldReadOutBothLimitsAndCountOnTheBoardItLeft_WhenACardMovesToAnotherBoard()
    {
        using var telemetry = this.CollectTelemetry();
        _todoMinimum = 2;
        Dictionary<string, List<string>> crew = new() { ["ready"] = [], ["underway"] = ["Patch the boardwalk"] };
        var cut = Render(builder =>
        {
            Board(builder, 0);
            builder.OpenComponent<TbKanban<string>>(20);
            builder.AddComponentParameter(21, nameof(TbKanban<string>.AriaLabel), "Crew work");
            builder.AddComponentParameter(22, nameof(TbKanban<string>.Columns), (IReadOnlyList<KanbanColumn<string>>)
                [new("ready", "Ready", crew["ready"]), new("underway", "Underway", crew["underway"]) { Limit = 1 }]);
            builder.AddComponentParameter(23, nameof(TbKanban<string>.CardTemplate),
                (RenderFragment<string>)(card => content => content.AddContent(0, card)));
            builder.AddComponentParameter(24, nameof(TbKanban<string>.OnMove), EventCallback.Factory
                .Create<SortableMove<string>>(this, move =>
                {
                    _moves.Add(move);
                    move.ApplyBetween(ListOf(move.FromList), crew[move.ToList!.Split('/')[^1]]);
                }));
            builder.AddComponentParameter(25, nameof(TbKanban<string>.MoveGroup), "work");
            builder.AddComponentParameter(26, nameof(TbKanban<string>.MoveListId), "crew");
            builder.AddComponentParameter(27, nameof(TbKanban<string>.TelemetryName), "crew-work");
            builder.CloseComponent();
        });

        await cut.Tb().Kanban("Trail work").MoveCardToListAsync("Mark the river ford", "Underway");

        Assert.Equal([new("Mark the river ford", 1, 1) { FromList = "board/todo", ToList = "crew/underway" }], _moves);
        Assert.Equal(["Underway is over its limit of 1.", "Mark the river ford moved to Underway, position 2 of 2.",
            "To do is under its minimum of 2."], Announcer.Polite.TakeLast(3));
        Assert.Equal([("move", "pointer")], telemetry.Used("trail-work").Select(use => (use.Action, use.Input)));
        Assert.Empty(telemetry.Used("crew-work"));
    }

    [Fact]
    public async Task Helpers_ShouldThrow_WhenTheCardOrTheListIsntThere()
    {
        var cut = RenderLists();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Kanban().MoveCardToListAsync("Order gravel", "Backlog"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Kanban().MoveCardToListAsync("Fix the footbridge", "Archive"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Kanban().DragCardToListAsync("Fix the footbridge", "Backlog", before: "Nothing"));
        Assert.Empty(_moves);
    }

    [Fact]
    public async Task Expand_ShouldKeepTheGroupsOtherListsInPlace_WhenAColumnOpensBesideThem()
    {
        var cut = Render(builder =>
        {
            Backlog(builder, 0);
            Board(builder, 20, collapsed: ["done"]);
            Crew(builder, 60);
        });

        await cut.Tb().Kanban().ExpandAsync("Done");

        Assert.Equal(["backlog", "board/todo", "board/doing", "board/done", "crew"],
            Services.GetRequiredService<SortableGroups>().Lists<ISortableGroupMember>("work")
                .Select(list => list.ListId));
    }

    private IRenderedComponent<IComponent> RenderLists() => Render(builder =>
    {
        Backlog(builder, 0, _backlogCanMove);
        Board(builder, 20, _boardCanMove);
    });

    private void Backlog(RenderTreeBuilder builder, int sequence,
        Func<SortableMove<string>, Task<MoveCheck>>? canMove = null, EventCallback<SortableMove<string>>? onMove = null,
        string listId = "backlog")
    {
        builder.OpenComponent<TbSortable<string>>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbSortable<string>.Items), _backlog);
        builder.AddComponentParameter(sequence + 2, nameof(TbSortable<string>.Label), "Backlog");
        builder.AddComponentParameter(sequence + 3, nameof(TbSortable<string>.MoveGroup), "work");
        builder.AddComponentParameter(sequence + 4, nameof(TbSortable<string>.MoveListId), listId);
        builder.AddComponentParameter(sequence + 5, nameof(TbSortable<string>.ItemTemplate),
            (RenderFragment<string>)(task => content => content.AddContent(0, task)));
        builder.AddComponentParameter(sequence + 6, nameof(TbSortable<string>.OnMove), onMove ?? OnMove);
        builder.AddComponentParameter(sequence + 7, nameof(TbSortable<string>.CanMove), canMove);
        builder.AddComponentParameter(sequence + 8, nameof(TbSortable<string>.TelemetryName), "backlog");
        builder.CloseComponent();
    }

    private void Board(RenderTreeBuilder builder, int sequence,
        Func<SortableMove<string>, Task<MoveCheck>>? canMove = null, EventCallback<SortableMove<string>>? onMove = null,
        IReadOnlyCollection<string>? collapsed = null)
    {
        builder.OpenComponent<TbKanban<string>>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbKanban<string>.AriaLabel), "Trail work");
        builder.AddComponentParameter(sequence + 2, nameof(TbKanban<string>.Columns), Columns());
        builder.AddComponentParameter(sequence + 3, nameof(TbKanban<string>.CardTemplate),
            (RenderFragment<string>)(card => content => content.AddContent(0, card)));
        builder.AddComponentParameter(sequence + 4, nameof(TbKanban<string>.OnMove), onMove ?? OnMove);
        builder.AddComponentParameter(sequence + 5, nameof(TbKanban<string>.CanMove), canMove);
        builder.AddComponentParameter(sequence + 6, nameof(TbKanban<string>.MoveGroup), "work");
        builder.AddComponentParameter(sequence + 7, nameof(TbKanban<string>.MoveListId), "board");
        builder.AddComponentParameter(sequence + 8, nameof(TbKanban<string>.LimitMode), _limitMode);
        builder.AddComponentParameter(sequence + 9, nameof(TbKanban<string>.TelemetryName), "trail-work");
        builder.AddComponentParameter(sequence + 10, nameof(TbKanban<string>.Collapsible), collapsed is not null);
        builder.AddComponentParameter(sequence + 11, nameof(TbKanban<string>.CollapsedColumns), collapsed);
        builder.CloseComponent();
    }

    private void Crew(RenderTreeBuilder builder, int sequence)
    {
        builder.OpenComponent<TbDataGrid<string>>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbDataGrid<string>.Items), _crew);
        builder.AddComponentParameter(sequence + 2, nameof(TbDataGrid<string>.AriaLabel), "Crew");
        builder.AddComponentParameter(sequence + 3, nameof(TbDataGrid<string>.MoveGroup), "work");
        builder.AddComponentParameter(sequence + 4, nameof(TbDataGrid<string>.MoveListId), "crew");
        builder.AddComponentParameter(sequence + 5, nameof(TbDataGrid<string>.OnMove), OnMove);
        builder.AddComponentParameter(sequence + 6, nameof(TbDataGrid<string>.ChildContent), (RenderFragment)(columns =>
        {
            columns.OpenComponent<TbColumn<string, object?>>(0);
            columns.AddComponentParameter(1, nameof(TbColumn<string, object?>.Field),
                (Expression<Func<string, object?>>)(task => task));
            columns.AddComponentParameter(2, nameof(TbColumn<string, object?>.Title), "Task");
            columns.CloseComponent();
        }));
        builder.CloseComponent();
    }

    private IReadOnlyList<KanbanColumn<string>> Columns() =>
    [
        new("todo", "To do", _cards["todo"]) { MinLimit = _todoMinimum },
        new("doing", "Doing", _cards["doing"]) { Limit = _doingLimit },
        new("done", "Done", _cards["done"]),
    ];

    // One handler for every list of the group, as an app would write it.
    private EventCallback<SortableMove<string>> OnMove => EventCallback.Factory.Create<SortableMove<string>>(this,
        move =>
        {
            _moves.Add(move);
            move.ApplyBetween(ListOf(move.FromList), ListOf(move.ToList));
        });

    private List<string> ListOf(string? id) => id switch
    {
        "backlog" => _backlog,
        "crew" => _crew,
        _ => _cards[id!.Split('/')[^1]],
    };

    private SortableEvents Events(string name) => JSInterop.Invocations["attachSortable"]
        .Select(call => ((DotNetObjectReference<SortableEvents>)call.Arguments[1]!).Value)
        .Last(events => events.Name() == name);
}
