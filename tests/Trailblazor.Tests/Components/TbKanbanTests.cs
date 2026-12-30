using System.Diagnostics.Metrics;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbKanbanTests : BunitContext
{
    private readonly Dictionary<string, List<string>> _cards = new()
    {
        ["todo"] = ["Clear the ridge path", "Mark the river ford"],
        ["doing"] = ["Fix the footbridge"],
        ["done"] = [],
    };
    private readonly List<SortableMove<string>> _moves = [];
    private int? _doneLimit;
    private int? _todoMinimum;

    public TbKanbanTests() => this.AddTrailblazor();

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    [Fact]
    public void Render_ShouldShowEachColumnAsAGroupNamedByItsTitleWithItsCount_WhenGivenColumns()
    {
        var cut = RenderBoard();

        var columns = cut.FindAll("[data-part=column]");
        Assert.Equal(["To do", "Doing", "Done"], cut.Tb().Kanban("Trail work").Columns);
        Assert.Equal(("group", "To do", "2"), (columns[0].GetAttribute("role"),
            cut.Find($"#{columns[0].GetAttribute("aria-labelledby")}").TextContent,
            cut.Find($"#{columns[0].GetAttribute("aria-describedby")}").TextContent));
        Assert.Equal(["Clear the ridge path", "Mark the river ford"], cut.Tb().Kanban().Cards("To do"));
    }

    [Fact]
    public void Collapse_ShouldMirrorItsChevron_WhenTheColumnIsOpenOrCollapsed()
    {
        var cut = RenderBoard(parameters => parameters.Add(board => board.Collapsible, true)
            .Add(board => board.CollapsedColumns, ["done"]));

        var icons = cut.FindAll("[data-part=collapse] .tb-icon");
        Assert.Equal(3, icons.Count);
        Assert.All(icons, icon => Assert.Contains("tb-icon--mirrored", icon.ClassList));
    }

    [Fact]
    public async Task MoveToColumn_ShouldRaiseOnMoveBetweenTheColumns_WhenACardMovesToAnother()
    {
        var cut = RenderBoard();

        await cut.Tb().Kanban().MoveToColumnAsync("Mark the river ford", "Doing");

        Assert.Equal(new SortableMove<string>("Mark the river ford", 1, 1) { FromList = "todo", ToList = "doing" },
            _moves.Single());
        Assert.Equal(["Fix the footbridge", "Mark the river ford"], cut.Tb().Kanban().Cards("Doing"));
        Assert.Equal("1", cut.FindAll("[data-part=count]")[0].TextContent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ItemMovable_ShouldKeepOnlyThoseCardsWithoutAHandle_WhenItLeavesThemOut(bool lanes)
    {
        const string Locked = "Clear the ridge path";
        Func<string, bool> movable = card => card != Locked;
        var cut = lanes ? RenderLanes(movable: movable)
            : RenderBoard(parameters => parameters.Add(board => board.ItemMovable, movable));
        var board = cut.Tb().Kanban();

        Assert.False(board.IsMovable(Locked));
        Assert.True(board.IsMovable("Fix the footbridge"));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => lanes
            ? board.MoveToColumnAsync(Locked, "Doing", "North crew") : board.MoveToColumnAsync(Locked, "Doing"));
        Assert.Contains("ItemMovable leaves it out", error.Message);
    }

    // Records have no text of their own to use as a key, so each gets a made-up one.
    private sealed record Job(string Name);

    [Fact]
    public void TryGetItem_ShouldFindTheCardOfAContextKey_WhenTheCardsOfTwoColumnsHaveNoKeySelector()
    {
        Job[] jobs = [new("Clear the path"), new("Fix the bridge")];
        var cut = Render<TbKanban<Job>>(parameters => parameters.Add(board => board.AriaLabel, "Jobs")
            .Add(board => board.Columns, [new("todo", "To do", [jobs[0]]), new("doing", "Doing", [jobs[1]])])
            .Add(board => board.CardTemplate, job => builder => builder.AddContent(0, job.Name)));
        var keys = cut.FindAll("[data-part=item]").Select(card => card.GetAttribute("data-context-key")).ToList();

        Assert.Equal(jobs, keys.Select(key => cut.Instance.TryGetItem(key, out var job) ? job : null));
        Assert.False(cut.Instance.TryGetItem("gone", out _));
        Assert.False(cut.Instance.TryGetItem(null, out _));
    }

    [Fact]
    public async Task MinLimit_ShouldSayInTheHeaderAndItsDescription_WhenTheColumnFallsUnderIt()
    {
        _todoMinimum = 2;
        var cut = RenderBoard();
        Assert.False(cut.Tb().Kanban().IsUnderMinimum("To do"));
        Assert.Empty(cut.FindAll("[data-part=under]"));

        await cut.Tb().Kanban().MoveToColumnAsync("Mark the river ford", "Doing");

        var column = cut.FindAll("[data-part=column]")[0];
        var described = column.GetAttribute("aria-describedby")!.Split(' ')
            .Select(id => cut.Find($"#{id}").TextContent);
        Assert.True(cut.Tb().Kanban().IsUnderMinimum("To do"));
        Assert.Equal(["1", "Under the minimum of 2"], described);
        Assert.Single(_moves);
    }

    [Fact]
    public async Task MoveToColumn_ShouldLetTheCardInAndSayTheColumnIsOver_WhenTheColumnIsFull()
    {
        _cards["done"].Add("Paint the trail blazes");
        _doneLimit = 1;
        var cut = RenderBoard();

        await cut.Tb().Kanban().MoveToColumnAsync("Fix the footbridge", "Done");

        Assert.Single(_moves);
        Assert.Equal(["Paint the trail blazes", "Fix the footbridge"], cut.Tb().Kanban().Cards("Done"));
        Assert.Equal("2 of 1", cut.Find("[data-key=done] [data-part=count]").TextContent);
        Assert.True(cut.Tb().Kanban().IsFull("Done"));
        Assert.Equal("Done is over its limit of 1.", Announcer.Polite[^2]);
    }

    [Fact]
    public async Task MinLimit_ShouldSayTheColumnIsUnder_WhenAMoveOutTakesItUnderButNotWhenACardMovesWithinIt()
    {
        _todoMinimum = 2;
        var cut = RenderBoard();

        await cut.Tb().Kanban().Column("To do").MoveAsync("Mark the river ford", 0);
        Assert.DoesNotContain(Announcer.Polite, message => message.Contains("minimum", StringComparison.Ordinal));
        await cut.Tb().Kanban().MoveToColumnAsync("Mark the river ford", "Doing");

        Assert.Contains("To do is under its minimum of 2.", Announcer.Polite);
    }

    [Fact]
    public async Task Labels_ShouldWordTheLimitsAndWhatMovesReadOut_WhenTheyAreGiven()
    {
        _todoMinimum = 3;
        _cards["done"].Add("Paint the trail blazes");
        _doneLimit = 1;
        var cut = RenderBoard(parameters => parameters.Add(board => board.Labels,
            new KanbanLabels { Under = "Needs {0}", OverLimit = "{0} past {1}", UnderMinimum = "{0} short of {1}" }));
        _todoMinimum = 2;
        cut.Render(parameters => parameters.Add(board => board.Columns, Columns()));

        await cut.Tb().Kanban().MoveToColumnAsync("Mark the river ford", "Done");

        Assert.Equal("Needs 2", cut.Find("[data-part=under]").TextContent);
        Assert.Contains("Done past 1", Announcer.Polite);
        Assert.Contains("To do short of 2", Announcer.Polite);
    }

    [Fact]
    public async Task MinLimit_ShouldSayTheColumnIsStillUnder_WhenACardMovesOutOfAColumnAlreadyUnder()
    {
        _todoMinimum = 3;
        var cut = RenderBoard();

        await cut.Tb().Kanban().MoveToColumnAsync("Mark the river ford", "Doing");

        Assert.Single(_moves);
        Assert.Contains("To do is under its minimum of 3.", Announcer.Polite);
    }

    [Fact]
    public async Task LimitMode_ShouldRefuseAMoveOutOfAColumnAtItsMinimumAndSayWhy_WhenRefuse()
    {
        _todoMinimum = 2;
        var cut = RenderBoard(parameters => parameters.Add(board => board.LimitMode, KanbanLimitMode.Refuse)
            .Add(board => board.Labels, new KanbanLabels { AtMinimum = "{0} keeps {1}" }));

        await cut.Tb().Kanban().Column("To do").MoveAsync("Mark the river ford", 0);
        await cut.Tb().Kanban().MoveToColumnAsync("Mark the river ford", "Doing");

        Assert.Equal([("todo", "todo")], _moves.Select(move => (move.FromList, move.ToList)));
        Assert.Equal(["Mark the river ford", "Clear the ridge path"], cut.Tb().Kanban().Cards("To do"));
        Assert.Equal("To do keeps 2", Announcer.Polite[^1]);
        Assert.False(cut.Tb().Kanban().IsUnderMinimum("To do"));
    }

    [Fact]
    public async Task LimitMode_ShouldCheckTheLimitsBeforeCanMove_WhenRefuse()
    {
        var asked = 0;
        _cards["done"].Add("Paint the trail blazes");
        _doneLimit = 1;
        var cut = RenderBoard(parameters => parameters.Add(board => board.LimitMode, KanbanLimitMode.Refuse)
            .Add(board => board.CanMove, (SortableMove<string> _) =>
            {
                asked++;
                return Task.FromResult(MoveCheck.Allow);
            }));

        await cut.Tb().Kanban().MoveToColumnAsync("Fix the footbridge", "Done");
        await cut.Tb().Kanban().MoveToColumnAsync("Fix the footbridge", "To do");

        Assert.Equal(1, asked);
        Assert.Equal([("doing", "todo")], _moves.Select(move => (move.FromList, move.ToList)));
    }

    [Fact]
    public async Task LimitMode_ShouldCountEachRefusedMoveOnce_WhenTheBoardHasATelemetryName()
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        _cards["done"].Add("Paint the trail blazes");
        _doneLimit = 1;
        var cut = RenderBoard(parameters => parameters.Add(board => board.LimitMode, KanbanLimitMode.Refuse)
            .Add(board => board.TelemetryName, "trail-work"));

        // The drag asks first while the card is over Done, and again as it's dropped there.
        await cut.Tb().Kanban().Column("Doing").DragToListAsync("Fix the footbridge", "Done");
        await cut.Tb().Kanban().MoveToColumnAsync("Fix the footbridge", "Done");

        Assert.Empty(_moves);
        Assert.Equal(["refuse", "refuse"], used.GetMeasurementSnapshot().Select(measurement =>
            measurement.Tags["trailblazor.action"]));
    }

    [Fact]
    public async Task Column_ShouldReorderItsCards_WhenACardMovesWithinIt()
    {
        var cut = RenderBoard();

        await cut.Tb().Kanban().Column("To do").MoveAsync("Mark the river ford", 0);

        Assert.Equal(["Mark the river ford", "Clear the ridge path"], cut.Tb().Kanban().Cards("To do"));
    }

    [Fact]
    public async Task Column_ShouldTurnOffAMoveWithinItThatCanMoveRefuses_WhenACardsMenuOpens()
    {
        var cut = RenderBoard(parameters => parameters.Add(board => board.CanMove, (SortableMove<string> move) =>
            Task.FromResult(move.To == 0 ? MoveCheck.Refuse("The first card stays first.") : MoveCheck.Allow)));
        var column = cut.Tb().Kanban().Column("To do");

        // The helper opens the card's menu first, as a user does, and throws for a move the menu has turned off.
        await Assert.ThrowsAsync<InvalidOperationException>(() => column.MoveAsync("Mark the river ford", 0));

        Assert.Equal(["Clear the ridge path", "Mark the river ford"], cut.Tb().Kanban().Cards("To do"));
        Assert.Empty(_moves);
    }

    [Fact]
    public async Task LimitMode_ShouldRefuseAMoveIntoAFullColumnAndReadItOut_WhenRefuse()
    {
        _cards["done"].Add("Paint the trail blazes");
        _doneLimit = 1;
        var cut = RenderBoard(parameters => parameters.Add(board => board.LimitMode, KanbanLimitMode.Refuse));

        await cut.Tb().Kanban().MoveToColumnAsync("Fix the footbridge", "Done");

        Assert.Empty(_moves);
        Assert.Equal("Done is full: its limit is 1.", Announcer.Polite[^1]);
        var done = cut.FindAll("[data-part=column]")[2];
        Assert.Equal(("1 of 1", true), (done.QuerySelector("[data-part=count]")!.TextContent,
            done.HasAttribute("data-full")));
        Assert.True(cut.Tb().Kanban().IsFull("Done"));
        Assert.False(cut.Tb().Kanban().IsFull("Doing"));
    }

    [Fact]
    public void CardLabel_ShouldNameEachCardAndItsHandle_WhenGiven()
    {
        var cut = RenderBoard(parameters => parameters.Add(board => board.CardLabel, card => $"Task: {card}"));

        Assert.Contains("Task: Clear the ridge path",
            cut.Find("[data-key=todo] [data-part=handle] > [data-part=trigger]").GetAttribute("aria-label"));
        Assert.Equal(["Task: Clear the ridge path", "Task: Mark the river ford"], cut.Tb().Kanban().Cards("To do"));
    }

    [Fact]
    public async Task Labels_ShouldReplaceTheCountFullCollapseAndMoveWords_WhenGiven()
    {
        _cards["done"].Add("Paint the trail blazes");
        _doneLimit = 1;
        var cut = RenderBoard(parameters => parameters.Add(board => board.Collapsible, true)
            .Add(board => board.LimitMode, KanbanLimitMode.Refuse)
            .Add(board => board.Labels, new KanbanLabels
            {
                Count = "{0}/{1}", Full = "No room in {0} ({1})", Cards = "Fold {0}",
                Moves = new() { Handle = "Drag {0}" },
            }));
        var handle = cut.Find("[data-key=todo] [data-part=handle] > [data-part=trigger]").GetAttribute("aria-label");

        await cut.Tb().Kanban().MoveToColumnAsync("Fix the footbridge", "Done");

        var done = cut.Find("[data-key=done]");
        Assert.Equal("1/1", done.QuerySelector("[data-part=count]")!.TextContent);
        Assert.Equal("No room in Done (1)", Announcer.Polite[^1]);
        Assert.Equal("Fold Done", done.QuerySelector("[data-part=collapse]")!.GetAttribute("aria-label"));
        Assert.Equal("Drag Clear the ridge path", handle);
    }

    [Fact]
    public async Task Column_ShouldStillReorderItsCards_WhenTheColumnIsFull()
    {
        _cards["done"].AddRange(["Paint the trail blazes", "Mow the meadow loop"]);
        _doneLimit = 2;
        var cut = RenderBoard();

        await cut.Tb().Kanban().Column("Done").MoveAsync("Mow the meadow loop", 0);

        Assert.Equal(["Mow the meadow loop", "Paint the trail blazes"], cut.Tb().Kanban().Cards("Done"));
    }

    [Fact]
    public void Render_ShouldNameEachColumn_WhenItsIdHasSpaces()
    {
        var cut = Render<TbKanban<string>>(parameters => parameters.Add(board => board.AriaLabel, "Trail work")
            .Add(board => board.Columns, [new KanbanColumn<string>("in progress", "In progress", ["Fix the bridge"])])
            .Add(board => board.CardTemplate, card => builder => builder.AddContent(0, card)));

        var column = cut.Find("[data-part=column]");
        Assert.Equal(("In progress", "1"), (cut.Find($"#{column.GetAttribute("aria-labelledby")}").TextContent,
            cut.Find($"#{column.GetAttribute("aria-describedby")}").TextContent));
    }

    [Fact]
    public async Task Moves_ShouldBeCounted_WhenTheBoardHasATelemetryName()
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var cut = RenderBoard(parameters => parameters.Add(board => board.TelemetryName, "trail-work"));

        await cut.Tb().Kanban().MoveToColumnAsync("Fix the footbridge", "Done");

        Assert.Equal(["move"], used.GetMeasurementSnapshot().Select(measurement =>
            measurement.Tags["trailblazor.action"]));
    }

    [Fact]
    public async Task CanMove_ShouldBeAsked_WhenTheColumnHasRoom()
    {
        var cut = RenderBoard(parameters => parameters.Add(board => board.CanMove,
            (SortableMove<string> move) => Task.FromResult(move.ToList == "done"
                ? MoveCheck.Refuse("Only a reviewer moves cards to Done.") : MoveCheck.Allow)));

        await cut.Tb().Kanban().MoveToColumnAsync("Fix the footbridge", "Done");

        Assert.Empty(_moves);
        Assert.Equal("Only a reviewer moves cards to Done.", Announcer.Polite[^1]);
    }

    [Fact]
    public void ColumnFooterTemplate_ShouldShowUnderEachColumn_WhenGiven()
    {
        var cut = RenderBoard(parameters => parameters.Add(board => board.ColumnFooterTemplate,
            column => builder => builder.AddContent(0, $"Add to {column.Title}")));

        Assert.Equal(["Add to To do", "Add to Doing", "Add to Done"],
            cut.FindAll("[data-part=footer]").Select(footer => footer.TextContent));
    }

    [Fact]
    public async Task ColumnFooterTemplate_ShouldBeHidden_WhenItsColumnIsCollapsed()
    {
        var cut = RenderBoard(parameters => parameters.Add(board => board.Collapsible, true)
            .Add(board => board.ColumnFooterTemplate,
                column => builder => builder.AddContent(0, $"Add to {column.Title}")));

        await cut.Tb().Kanban("Trail work").CollapseAsync("To do");

        Assert.Equal(["Add to Doing", "Add to Done"],
            cut.FindAll("[data-part=footer]").Select(footer => footer.TextContent));
    }

    [Fact]
    public async Task MoveToColumn_ShouldThrow_WhenTheBoardIsDisabled()
    {
        var cut = RenderBoard(parameters => parameters.Add(board => board.Disabled, true));

        await Assert.ThrowsAnyAsync<InvalidOperationException>(
            () => cut.Tb().Kanban().MoveToColumnAsync("Fix the footbridge", "Done"));

        Assert.Empty(_moves);
    }

    [Fact]
    public async Task MoveToColumn_ShouldOfferOnlyItsOwnBoardsColumns_WhenTwoBoardsShowAtOnce()
    {
        var cut = RenderBoard();
        var other = Render<TbKanban<string>>(parameters => parameters.Add(board => board.AriaLabel, "Camp chores")
            .Add(board => board.Columns, [new KanbanColumn<string>("later", "Later", ["Stack firewood"])])
            .Add(board => board.CardTemplate, card => builder => builder.AddContent(0, card)));

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Kanban("Trail work").Column("Doing").MoveToListAsync("Fix the footbridge", "Later"));

        Assert.Contains("no other list in its group has that label", thrown.Message);
        Assert.Equal(["Stack firewood"], other.Tb().Kanban("Camp chores").Cards("Later"));
    }

    [Fact]
    public void Render_ShouldThrow_WhenItHasNoAriaLabel()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => Render<TbKanban<string>>(parameters =>
            parameters.Add(board => board.CardTemplate, card => builder => builder.AddContent(0, card))));

        Assert.Equal("TbKanban needs an AriaLabel.", thrown.Message);
    }

    [Fact]
    public async Task Collapse_ShouldHideTheCardsAndKeepTheTitleAndCount_WhenTheColumnsButtonIsPressed()
    {
        IReadOnlyCollection<string>? reported = null;
        var cut = RenderBoard(parameters => parameters.Add(board => board.Collapsible, true)
            .Add(board => board.CollapsedColumnsChanged, (IReadOnlyCollection<string> ids) => reported = ids));
        var board = cut.Tb().Kanban("Trail work");
        var button = cut.Find("[data-key=todo] [data-part=collapse]");
        var before = (button.GetAttribute("aria-label"), button.GetAttribute("aria-expanded"));
        var controlsCards = cut.Find($"[id='{button.GetAttribute("aria-controls")}']").ClassList
            .Contains("tb-kanban__cards");

        await board.CollapseAsync("To do");

        var todo = cut.Find("[data-key=todo]");
        Assert.Equal(("Cards in To do", "true"), before);
        Assert.True(controlsCards);
        Assert.True(board.IsCollapsed("To do"));
        Assert.Null(todo.QuerySelector("[data-part=list]"));
        Assert.Equal("2", todo.QuerySelector("[data-part=count]")!.TextContent);
        var collapse = todo.QuerySelector("[data-part=collapse]")!;
        Assert.Equal(("Cards in To do", "false", null), (collapse.GetAttribute("aria-label"),
            collapse.GetAttribute("aria-expanded"), collapse.GetAttribute("aria-controls")));
        Assert.Empty(board.Cards("To do"));
        Assert.Equal(["todo"], reported);
        await board.ExpandAsync("To do");
        Assert.Equal(["Clear the ridge path", "Mark the river ford"], board.Cards("To do"));
    }

    [Fact]
    public void CollapsedColumns_ShouldCollapseTheColumnsGiven_WhenSet()
    {
        var cut = RenderBoard(parameters => parameters.Add(board => board.Collapsible, true)
            .Add(board => board.CollapsedColumns, ["done"]));

        Assert.Equal((false, true), (cut.Tb().Kanban("Trail work").IsCollapsed("To do"),
            cut.Tb().Kanban("Trail work").IsCollapsed("Done")));
        Assert.Contains("tb-kanban__column--collapsed", cut.Find("[data-key=done]").ClassList);
    }

    [Fact]
    public async Task CollapsedColumns_ShouldKeepTheUsersToggles_WhenTheParentRendersTheSameOnes()
    {
        IReadOnlyCollection<string> given = ["done"];
        var cut = RenderBoard(parameters => parameters.Add(board => board.Collapsible, true)
            .Add(board => board.CollapsedColumns, given));
        await cut.Tb().Kanban("Trail work").ExpandAsync("Done");

        cut.Render(parameters => parameters.Add(board => board.CollapsedColumns, given));

        Assert.False(cut.Tb().Kanban("Trail work").IsCollapsed("Done"));
    }

    [Fact]
    public async Task Expand_ShouldOfferTheColumnInTheBoardsOrder_WhenItStartedCollapsed()
    {
        var cut = RenderBoard(parameters => parameters.Add(board => board.Collapsible, true)
            .Add(board => board.CollapsedColumns, ["todo"]));

        await cut.Tb().Kanban("Trail work").ExpandAsync("To do");

        var group = cut.Find("[data-key=doing] [data-part=list]").GetAttribute("data-group")!;
        Assert.Equal(["todo", "doing", "done"],
            Services.GetRequiredService<SortableGroups>().Lists<ISortableGroupMember>(group)
                .Select(list => list.ListId));
    }

    [Fact]
    public async Task MoveToColumn_ShouldNotOfferACollapsedColumn_WhenOneIsCollapsed()
    {
        var cut = RenderBoard(parameters => parameters.Add(board => board.Collapsible, true)
            .Add(board => board.CollapsedColumns, ["done"]));

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Kanban("Trail work").MoveToColumnAsync("Fix the footbridge", "Done"));
        Assert.Contains("Done", refused.Message);
        Assert.Empty(_moves);
    }

    [Fact]
    public async Task MoveToColumn_ShouldMoveTheCard_WhenAColumnBeforeItsOwnIsCollapsed()
    {
        var cut = RenderBoard(parameters => parameters.Add(board => board.Collapsible, true)
            .Add(board => board.CollapsedColumns, ["todo"]));

        await cut.Tb().Kanban("Trail work").MoveToColumnAsync("Fix the footbridge", "Done");

        Assert.Equal(("doing", "done"), (_moves.Single().FromList, _moves.Single().ToList));
    }

    [Fact]
    public async Task Collapse_ShouldBeCounted_WhenTheBoardHasATelemetryName()
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var cut = RenderBoard(parameters => parameters.Add(board => board.TelemetryName, "trail-work")
            .Add(board => board.Collapsible, true));

        await cut.Tb().Kanban().CollapseAsync("Doing");
        await cut.Tb().Kanban().ExpandAsync("Doing");

        Assert.Equal(["collapse", "expand"], used.GetMeasurementSnapshot().Select(measurement =>
            measurement.Tags["trailblazor.action"]));
    }

    [Fact]
    public async Task Collapse_ShouldThrow_WhenTheBoardIsNotCollapsible()
    {
        var cut = RenderBoard();

        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.Tb().Kanban("Trail work").CollapseAsync("Done"));
        Assert.Empty(cut.FindAll("[data-part=collapse]"));
    }

    private readonly Dictionary<string, List<string>> _cells = new()
    {
        ["north/todo"] = ["Clear the ridge path"],
        ["north/doing"] = ["Fix the footbridge"],
        ["north/done"] = [],
        ["south/todo"] = ["Mark the river ford"],
        ["south/doing"] = ["Paint the signs"],
        ["south/done"] = [],
    };

    private IRenderedComponent<TbKanban<string>> RenderLanes(int? doingLimit = null,
        KanbanLimitMode mode = KanbanLimitMode.Warn, KanbanLimit? northDoing = null,
        Func<string, bool>? movable = null) =>
        Render<TbKanban<string>>(parameters => parameters.Add(board => board.AriaLabel, "Crew board")
            .Add(board => board.LimitMode, mode).Add(board => board.ItemMovable, movable)
            .Add(board => board.Columns, [new("todo", "To do", []), new("doing", "Doing", []) { Limit = doingLimit },
                new("done", "Done", [])])
            .Add(board => board.Lanes, [Lane("north", "North crew") with
            {
                Limits = northDoing is null ? null : new Dictionary<string, KanbanLimit> { ["doing"] = northDoing },
            }, Lane("south", "South crew")])
            .Add(board => board.CardTemplate, card => builder => builder.AddContent(0, card))
            .Add(board => board.OnMove, (SortableMove<string> move) =>
            {
                _moves.Add(move);
                move.ApplyBetween(_cells[move.FromList!], _cells[move.ToList!]);
            }));

    private KanbanLane<string> Lane(string id, string title) => new(id, title,
        new Dictionary<string, IReadOnlyList<string>>
    {
        ["todo"] = _cells[$"{id}/todo"],
        ["doing"] = _cells[$"{id}/doing"],
        ["done"] = _cells[$"{id}/done"],
    });

    [Fact]
    public void Lanes_ShouldShowEachLanesCellInEachColumn_WhenGiven()
    {
        var cut = RenderLanes();
        var board = cut.Tb().Kanban("Crew board");

        Assert.Equal(["North crew", "South crew"], board.Lanes);
        Assert.Equal(["Fix the footbridge"], board.Cards("Doing", "North crew"));
        Assert.Throws<InvalidOperationException>(() => board.Cards("Doing"));
        Assert.Equal("2", cut.Find("[data-key=doing] [data-part=count]").TextContent);
        Assert.Equal(["To do, North crew", "To do, South crew"], cut.FindAll("[data-key=todo] [data-part=list]")
            .Select(list => list.GetAttribute("aria-label")));
        Assert.Contains("tb-kanban--lanes", cut.Find("section").ClassList);
    }

    [Fact]
    public void ColumnsAndLanes_ShouldReadAndFindTitlesAsOneLine_WhenATitleHoldsLineBreaks()
    {
        var cut = Render<TbKanban<string>>(parameters => parameters.Add(board => board.AriaLabel, "Crew board")
            .Add(board => board.Columns, [new("todo", "To\n    do", []), new("done", "Done", [])])
            .Add(board => board.Lanes, [new KanbanLane<string>("north", "North\n    crew",
                new Dictionary<string, IReadOnlyList<string>>())])
            .Add(board => board.CardTemplate, card => builder => builder.AddContent(0, card)));
        var board = cut.Tb().Kanban("Crew board");

        Assert.Equal(["To do", "Done"], board.Columns);
        Assert.Equal(["North crew"], board.Lanes);
        Assert.False(board.IsCollapsed("To do"));
    }

    [Fact]
    public async Task Cells_ShouldBeFoundAndTakeCardsByTheirTitlesAsOneLine_WhenTheTitlesHoldLineBreaks()
    {
        Dictionary<string, List<string>> cells = new() { ["north/todo"] = ["Map the ford"], ["north/done"] = [] };
        var cut = Render<TbKanban<string>>(parameters => parameters.Add(board => board.AriaLabel, "Crew board")
            .Add(board => board.Columns, [new("todo", "\n    To\n    do\n", []), new("done", "Done", [])])
            .Add(board => board.Lanes, [new KanbanLane<string>("north", "North\n    crew",
                new Dictionary<string, IReadOnlyList<string>>
                {
                    ["todo"] = cells["north/todo"], ["done"] = cells["north/done"],
                })])
            .Add(board => board.CardTemplate, card => builder => builder.AddContent(0, card))
            .Add(board => board.OnMove, (SortableMove<string> move) =>
                move.ApplyBetween(cells[move.FromList!], cells[move.ToList!])));
        var board = cut.Tb().Kanban("Crew board");

        await board.MoveToColumnAsync("Map the ford", "Done", "North crew");
        var moved = board.Cards("Done", "North crew");
        await board.DragCardToListAsync("Map the ford", "To do, North crew");

        Assert.Equal(["Map the ford"], moved);
        Assert.Equal(["Map the ford"], board.Cards("To do", "North crew"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => board.MoveCardToListAsync("Map the ford", "Done,  North crew"));
    }

    [Fact]
    public void Lanes_ShouldShowTheColumnsAsABoardWithoutLanes_WhenEmpty()
    {
        var cut = RenderBoard(parameters => parameters.Add(board => board.Lanes, []));

        Assert.Equal(["Clear the ridge path", "Mark the river ford"], cut.Tb().Kanban("Trail work").Cards("To do"));
        Assert.DoesNotContain("tb-kanban--lanes", cut.Find("section").ClassList);
    }

    [Fact]
    public void Lanes_ShouldThrow_WhenAnIdHoldsASlash()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => Render<TbKanban<string>>(parameters => parameters
            .Add(board => board.AriaLabel, "Crew board").Add(board => board.Columns, [new("to/do", "To do", [])])
            .Add(board => board.Lanes, [new KanbanLane<string>("north", "North crew",
                new Dictionary<string, IReadOnlyList<string>>())])
            .Add(board => board.CardTemplate, card => builder => builder.AddContent(0, card))));

        Assert.Contains("to/do", thrown.Message);
    }

    [Fact]
    public async Task MoveToColumn_ShouldMoveTheCardToAnotherLanesCell_WhenTheBoardHasLanes()
    {
        var cut = RenderLanes();

        await cut.Tb().Kanban("Crew board").MoveToColumnAsync("Fix the footbridge", "Done", "South crew");

        Assert.Equal(("north/doing", "south/done"), (_moves.Single().FromList, _moves.Single().ToList));
        Assert.Equal(["Fix the footbridge"], cut.Tb().Kanban("Crew board").Cards("Done", "South crew"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Kanban("Crew board").MoveToColumnAsync("Paint the signs", "Done"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => RenderBoard().Tb().Kanban("Trail work")
                .MoveToColumnAsync("Fix the footbridge", "Done", "North crew"));
    }

    [Fact]
    public async Task Lanes_ShouldRefuseAMoveIntoAFullColumnButNotWithinIt_WhenTheColumnHasALimit()
    {
        var cut = RenderLanes(doingLimit: 2, KanbanLimitMode.Refuse);
        var board = cut.Tb().Kanban("Crew board");

        await board.MoveToColumnAsync("Fix the footbridge", "Doing", "South crew");
        await board.MoveToColumnAsync("Clear the ridge path", "Doing", "North crew");

        Assert.Equal(["north/doing"], _moves.Select(move => move.FromList));
        Assert.Equal(["Paint the signs", "Fix the footbridge"], board.Cards("Doing", "South crew"));
    }

    [Fact]
    public async Task Lanes_ShouldLetAMoveIntoAFullColumnAndSaySo_WhenTheBoardWarns()
    {
        var cut = RenderLanes(doingLimit: 2);
        var board = cut.Tb().Kanban("Crew board");

        await board.MoveToColumnAsync("Fix the footbridge", "Doing", "South crew");
        Assert.DoesNotContain(Announcer.Polite, message => message.Contains("limit", StringComparison.Ordinal));
        await board.MoveToColumnAsync("Clear the ridge path", "Doing", "North crew");

        Assert.Equal(2, _moves.Count);
        Assert.Contains("Doing is over its limit of 2.", Announcer.Polite);
    }

    [Fact]
    public void LaneLimits_ShouldShowTheCellsCountAndMarkIt_WhenTheLaneHasLimitsForTheColumn()
    {
        var cut = RenderLanes(northDoing: new(Min: 2, Max: 1));
        var board = cut.Tb().Kanban("Crew board");

        var cell = cut.Find("[data-key=doing] [data-part=cell][data-lane=north]");
        var described = cell.GetAttribute("aria-describedby")!.Split(' ').Select(id => cut.Find($"#{id}").TextContent);
        Assert.Equal(("group", "Doing, North crew"), (cell.GetAttribute("role"), cell.GetAttribute("aria-label")));
        Assert.Equal(["1 of 1", "Under the minimum of 2"], described);
        Assert.Equal((true, true), (board.IsFull("Doing", "North crew"), board.IsUnderMinimum("Doing", "North crew")));
        Assert.False(board.IsFull("Doing", "South crew") || board.IsUnderMinimum("Doing", "South crew"));
        var plain = cut.Find("[data-key=doing] [data-part=cell][data-lane=south]");
        Assert.Null(plain.GetAttribute("role"));
        Assert.Null(plain.QuerySelector("[data-part=cell-header]"));
    }

    [Fact]
    public async Task LaneLimits_ShouldNarrowTheColumnsLimitsInTheCell_WhenRefuse()
    {
        var cut = RenderLanes(doingLimit: 3, KanbanLimitMode.Refuse, northDoing: new(Max: 1));
        var board = cut.Tb().Kanban("Crew board");

        // Doing has room, but North crew's own limit is already reached there.
        await board.MoveToColumnAsync("Clear the ridge path", "Doing", "North crew");
        await board.MoveToColumnAsync("Mark the river ford", "Doing", "South crew");
        await board.MoveToColumnAsync("Clear the ridge path", "Doing", "South crew");

        Assert.Equal(["south/todo"], _moves.Select(move => move.FromList));
        Assert.Equal(["Fix the footbridge"], board.Cards("Doing", "North crew"));
        Assert.Equal("Doing, North crew is full: its limit is 1.", Announcer.Polite[^3]);
        Assert.Equal("Doing is full: its limit is 3.", Announcer.Polite[^1]);
    }

    [Theory]
    [InlineData(KanbanLimitMode.Refuse)]
    [InlineData(KanbanLimitMode.Warn)]
    public async Task LaneLimits_ShouldStillHoldTheColumnToItsLimit_WhenACellWithRoomWouldTakeTheColumnOver(
        KanbanLimitMode mode)
    {
        var cut = RenderLanes(doingLimit: 2, mode, northDoing: new(Max: 2));

        await cut.Tb().Kanban("Crew board").MoveToColumnAsync("Clear the ridge path", "Doing", "North crew");

        Assert.Equal(mode == KanbanLimitMode.Warn ? 1 : 0, _moves.Count);
        Assert.Contains(
            mode == KanbanLimitMode.Warn ? "Doing is over its limit of 2." : "Doing is full: its limit is 2.",
            Announcer.Polite);
        Assert.DoesNotContain(Announcer.Polite,
            message => message.StartsWith("Doing, North crew", StringComparison.Ordinal));
    }

    [Fact]
    public async Task LaneLimits_ShouldSayTheCellIsUnder_WhenACardMovesToAnotherLaneOfTheColumn()
    {
        var cut = RenderLanes(northDoing: new(Min: 1));
        var board = cut.Tb().Kanban("Crew board");

        await board.MoveToColumnAsync("Fix the footbridge", "Doing", "South crew");

        Assert.Single(_moves);
        Assert.Contains("Doing, North crew is under its minimum of 1.", Announcer.Polite);
        Assert.True(board.IsUnderMinimum("Doing", "North crew"));
        Assert.Equal("Under the minimum of 1",
            cut.Find("[data-key=doing] [data-lane=north] [data-part=under]").TextContent);
    }

    [Fact]
    public void Render_ShouldGiveTheCardsNoBodyOrCheckbox_WhenTheBoardHasNeitherOnCardActivateNorSelectedCards()
    {
        var cut = RenderBoard();

        Assert.Empty(cut.FindAll("[data-part=body], [data-part=select]"));
        Assert.Empty(cut.FindAll(".tb-kanban [tabindex='0']"));
    }

    [Fact]
    public async Task SelectedCards_ShouldGiveEachCardACheckboxNamedByTheCard_WhenBound()
    {
        IReadOnlyCollection<string> selected = [];
        var cut = RenderBoard(parameters => parameters.Add(board => board.CardLabel, card => $"Task {card}")
            .Add(board => board.Labels, new KanbanLabels { Select = "Pick {0}" })
            .Add(board => board.SelectedCardsChanged, (IReadOnlyCollection<string> cards) => selected = cards));

        var box = cut.Find("[data-key=doing] [data-part=select]");
        await box.ChangeAsync(new ChangeEventArgs { Value = true });

        Assert.Equal(("checkbox", "Pick Task Fix the footbridge"), (box.GetAttribute("type"),
            box.GetAttribute("aria-label")));
        Assert.Equal(["Fix the footbridge"], selected);
        Assert.True(cut.Find("[data-key=doing] [data-part=select]").HasAttribute("checked"));
        Assert.Empty(cut.FindAll("[data-part=body][role=button]"));
        await cut.Find("[data-key=doing] [data-part=select]").ChangeAsync(new ChangeEventArgs { Value = false });
        Assert.Empty(selected);
        Assert.Equal("Select Clear the ridge path", RenderBoard(parameters => parameters
            .Add(board => board.SelectedCardsChanged, (IReadOnlyCollection<string> _) => { }))
            .Find("[data-key=todo] [data-part=select]").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task OnCardActivate_ShouldBeRaisedWithTheCard_WhenItsBodyIsClickedOrEnterOrSpaceIsPressedOnIt()
    {
        List<string> opened = [];
        var cut = RenderBoard(parameters => parameters.Add(board => board.OnCardActivate, card => opened.Add(card)));
        var body = cut.Find("[data-key=doing] [data-part=body]");

        await body.ClickAsync(new MouseEventArgs { Detail = 1 });
        await cut.Find("[data-key=doing] [data-part=body]").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });
        await cut.Find("[data-key=doing] [data-part=body]").KeyDownAsync(new KeyboardEventArgs { Key = " " });
        await cut.Tb().Kanban().ActivateCardAsync("Clear the ridge path");

        Assert.Equal(["Fix the footbridge", "Fix the footbridge", "Fix the footbridge", "Clear the ridge path"],
            opened);
        Assert.Equal(("button", "0", null), (body.GetAttribute("role"), body.GetAttribute("tabindex"),
            body.GetAttribute("aria-pressed")));
    }

    [Fact]
    public async Task OnCardActivate_ShouldNotBeRaised_WhenTheHandleMovesTheCardOrOtherKeysArePressedOnTheBody()
    {
        List<string> opened = [];
        var cut = RenderBoard(parameters => parameters.Add(board => board.OnCardActivate, card => opened.Add(card)));

        var body = cut.Find("[data-key=todo] [data-part=body]");
        await body.KeyDownAsync(new KeyboardEventArgs { Key = "ArrowDown" });
        await body.KeyDownAsync(new KeyboardEventArgs { Key = "Enter", Repeat = true });
        await body.KeyDownAsync(new KeyboardEventArgs { Key = "Enter", ShiftKey = true });
        Assert.Empty(_moves);
        await cut.Tb().Kanban().Column("To do").MoveAsync("Clear the ridge path", 1);

        Assert.Empty(opened);
        Assert.Single(_moves);
        Assert.Null(body.QuerySelector("[data-part=handle]"));
    }

    [Fact]
    public async Task SelectedCards_ShouldToggleACard_WhenSpaceIsPressedOnItsBodyOrItIsClickedWithCtrlOrCmd()
    {
        IReadOnlyCollection<string> selected = [];
        List<string> opened = [];
        var cut = RenderBoard(parameters => parameters.Add(board => board.OnCardActivate, card => opened.Add(card))
            .Add(board => board.SelectedCards, selected)
            .Add(board => board.SelectedCardsChanged, (IReadOnlyCollection<string> cards) => selected = cards));
        var board = cut.Tb().Kanban();

        await cut.Find("[data-key=todo] [data-part=body]").KeyDownAsync(new KeyboardEventArgs { Key = " " });
        await cut.FindAll("[data-key=todo] [data-part=body]")[1].ClickAsync(new MouseEventArgs { CtrlKey = true });
        await cut.Find("[data-key=doing] [data-part=body]").ClickAsync(new MouseEventArgs { MetaKey = true });
        Assert.Equal(["Clear the ridge path", "Mark the river ford", "Fix the footbridge"], selected);
        await cut.FindAll("[data-key=todo] [data-part=body]")[1].ClickAsync(new MouseEventArgs { CtrlKey = true });
        await cut.Find("[data-key=doing] [data-part=body]").ClickAsync(new MouseEventArgs { Detail = 1 });

        Assert.Equal(["Clear the ridge path", "Fix the footbridge"], selected);
        Assert.Equal(["Clear the ridge path", "Fix the footbridge"], board.SelectedCards);
        Assert.Equal(["Fix the footbridge"], opened);
        Assert.Equal([true, false], cut.FindAll("[data-key=todo] [data-part=select]")
            .Select(box => box.HasAttribute("checked")));
    }

    [Fact]
    public async Task SelectedCards_ShouldAnnounceTheChange_WhenAShortcutOnTheBodyTogglesItButNotWhenTheCheckboxDoes()
    {
        var cut = RenderBoard(parameters => parameters.Add(board => board.OnCardActivate, (string _) => { })
            .Add(board => board.SelectedCardsChanged, (IReadOnlyCollection<string> _) => { })
            .Add(board => board.Labels, new KanbanLabels { Deselected = "{0} dropped" }));

        await cut.Find("[data-key=doing] [data-part=body]").KeyDownAsync(new KeyboardEventArgs { Key = " " });
        await cut.Find("[data-key=doing] [data-part=body]").ClickAsync(new MouseEventArgs { CtrlKey = true });
        await cut.Find("[data-key=todo] [data-part=select]").ChangeAsync(new ChangeEventArgs { Value = true });

        Assert.Equal(["Fix the footbridge selected.", "Fix the footbridge dropped"], Announcer.Polite);
        Assert.Equal(["Clear the ridge path"], cut.Tb().Kanban().SelectedCards);
    }

    [Fact]
    public async Task SelectedCards_ShouldShowTheCardsGivenAndKeepTheUsersChoices_WhenTheParentPassesTheSameOnes()
    {
        IReadOnlyCollection<string> given = ["Mark the river ford"];
        var cut = RenderBoard(parameters => parameters.Add(board => board.SelectedCards, given)
            .Add(board => board.SelectedCardsChanged, (IReadOnlyCollection<string> _) => { }));
        var board = cut.Tb().Kanban();
        Assert.Equal(["Mark the river ford"], board.SelectedCards);

        await board.SelectCardAsync("Fix the footbridge");
        cut.Render(parameters => parameters.Add(board => board.SelectedCards, given));

        Assert.Equal(["Mark the river ford", "Fix the footbridge"], board.SelectedCards);
        await board.DeselectCardAsync("Mark the river ford");
        Assert.Equal(["Fix the footbridge"], board.SelectedCards);
    }

    [Fact]
    public async Task SelectCardAsync_ShouldThrow_WhenTheCardsCantBeSelectedOrIsAlreadySelected()
    {
        var plain = RenderBoard().Tb().Kanban();
        var opening = RenderBoard(parameters => parameters.Add(board => board.OnCardActivate, (string _) => { }))
            .Tb().Kanban();

        var noBody = await Assert.ThrowsAsync<InvalidOperationException>(
            () => plain.ActivateCardAsync("Fix the footbridge"));
        var notBound = await Assert.ThrowsAsync<InvalidOperationException>(
            () => opening.SelectCardAsync("Fix the footbridge"));
        var selecting = RenderBoard(parameters => parameters
            .Add(board => board.SelectedCardsChanged, (IReadOnlyCollection<string> _) => { })).Tb().Kanban();
        await selecting.SelectCardAsync("Fix the footbridge");
        var already = await Assert.ThrowsAsync<InvalidOperationException>(
            () => selecting.SelectCardAsync("Fix the footbridge"));

        Assert.Contains("OnCardActivate", noBody.Message);
        Assert.Contains("SelectedCards", notBound.Message);
        Assert.Contains("already selected", already.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => selecting.DeselectCardAsync("Clear the ridge path"));
    }

    [Fact]
    public async Task OnCardActivateAndSelectedCards_ShouldBeCounted_WhenTheBoardHasATelemetryName()
    {
        using var used = new MetricCollector<long>(Services.GetRequiredService<IMeterFactory>(), "Trailblazor",
            "trailblazor.control.used");
        var cut = RenderBoard(parameters => parameters.Add(board => board.TelemetryName, "trail-work")
            .Add(board => board.OnCardActivate, (string _) => { })
            .Add(board => board.SelectedCardsChanged, (IReadOnlyCollection<string> _) => { }));

        await cut.Tb().Kanban().ActivateCardAsync("Fix the footbridge");
        await cut.Tb().Kanban().SelectCardAsync("Fix the footbridge");
        await cut.Tb().Kanban().DeselectCardAsync("Fix the footbridge");

        Assert.Equal(["activate", "select", "select"], used.GetMeasurementSnapshot().Select(measurement =>
            measurement.Tags["trailblazor.action"]));
    }

    private IReadOnlyList<KanbanColumn<string>> Columns() =>
    [
        new("todo", "To do", _cards["todo"]) { MinLimit = _todoMinimum },
        new("doing", "Doing", _cards["doing"]),
        new("done", "Done", _cards["done"]) { Limit = _doneLimit },
    ];

    // The columns hold the test's own lists, so a move applied to them shows once the board renders again.
    private IRenderedComponent<TbKanban<string>> RenderBoard(
        Action<ComponentParameterCollectionBuilder<TbKanban<string>>>? configure = null) =>
        Render<TbKanban<string>>(parameters =>
        {
            parameters.Add(board => board.AriaLabel, "Trail work").Add(board => board.Columns, Columns())
                .Add(board => board.CardTemplate, card => builder => builder.AddContent(0, card))
                .Add(board => board.OnMove, (SortableMove<string> move) =>
                {
                    _moves.Add(move);
                    move.ApplyBetween(_cards[move.FromList!], _cards[move.ToList!]);
                });
            configure?.Invoke(parameters);
        });
}
