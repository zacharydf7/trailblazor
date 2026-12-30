using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbDataGridMoveGroupTests : BunitContext
{
    private readonly List<string> _todo = ["Pack food", "Check weather"];
    private readonly List<string> _assigned = ["Book campsite", "Fill water"];
    private readonly List<string> _done = ["Buy maps"];
    private readonly List<SortableMove<string>> _moves = [];
    private Func<SortableMove<string>, Task<MoveCheck>>? _canMoveToAssigned;
    private bool _doneTakesRows = true;

    public TbDataGridMoveGroupTests() => this.AddTrailblazor();

    private FakeAnnouncer Announcer => Services.GetRequiredService<FakeAnnouncer>();

    [Fact]
    public void Render_ShouldNameWhatIsMissing_WhenAMoveGroupHasNoMoveListId()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbDataGrid<string>>(parameters => parameters
            .Add(grid => grid.Items, _assigned).Add(grid => grid.AriaLabel, "Assigned")
            .Add(grid => grid.MoveGroup, "work")));

        Assert.Contains("needs a MoveListId", error.Message);
    }

    [Fact]
    public void Render_ShouldNameWhatIsMissing_WhenAMoveGroupHasNoAriaLabel()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbDataGrid<string>>(parameters => parameters
            .Add(grid => grid.Items, _assigned).Add(grid => grid.MoveGroup, "work")
            .Add(grid => grid.MoveListId, "assigned")));

        Assert.Contains("needs an AriaLabel", error.Message);
    }

    [Fact]
    public void Render_ShouldThrow_WhenATreeGridJoinsAMoveGroup()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Render<TbDataGrid<string>>(parameters => parameters
            .Add(grid => grid.Items, _assigned).Add(grid => grid.AriaLabel, "Assigned")
            .Add(grid => grid.MoveGroup, "work").Add(grid => grid.MoveListId, "assigned")
            .Add(grid => grid.ChildrenSelector, _ => Array.Empty<string>())));

        Assert.Contains("can't join a MoveGroup", error.Message);
    }

    [Fact]
    public void Render_ShouldThrow_WhenTheGridSharesItsMoveListIdWithASortableListOfTheGroup()
    {
        Render<TbSortable<string>>(parameters => parameters.Add(list => list.Items, _todo)
            .Add(list => list.Label, "To do").Add(list => list.MoveGroup, "work").Add(list => list.MoveListId, "todo")
            .Add(list => list.ItemTemplate, task => content => content.AddContent(0, task)));

        var error = Assert.Throws<InvalidOperationException>(() => Render<TbDataGrid<string>>(parameters => parameters
            .Add(grid => grid.Items, _assigned).Add(grid => grid.AriaLabel, "Assigned")
            .Add(grid => grid.MoveGroup, "work").Add(grid => grid.MoveListId, "todo")));

        Assert.Contains("shares its MoveListId", error.Message);
    }

    [Theory]
    [InlineData("Check weather", TreeMovePosition.Before, 1)]
    [InlineData("Check weather", TreeMovePosition.After, 2)]
    [InlineData(null, TreeMovePosition.After, 2)]
    public async Task DropList_ShouldMoveTheRowIntoTheSortableListAndNameIt_WhenDroppedThere(string? target,
        TreeMovePosition position, int expected)
    {
        var cut = RenderLists();

        var check = await cut.InvokeAsync(() => Events("Assigned").OnDragOverList("Book campsite", "todo", target,
            position));
        await cut.InvokeAsync(() => Events("Assigned").OnDropList("Book campsite", "todo", target, position));

        Assert.True(check.Allowed);
        Assert.Equal([new("Book campsite", 0, expected) { FromList = "assigned", ToList = "todo" }], _moves);
        Assert.Equal(expected, _todo.IndexOf("Book campsite"));
        Assert.Equal(["Fill water"], Names(cut, "Assigned"));
        Assert.Equal($"Book campsite moved to To do, position {expected + 1} of 3.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task DropList_ShouldMoveTheItemIntoTheGridAndDrawItsRow_WhenDroppedFromTheSortableList()
    {
        var cut = RenderLists();

        await cut.InvokeAsync(() => Events("To do").OnDropList("Check weather", "assigned", "Fill water",
            TreeMovePosition.Before));

        Assert.Equal([new("Check weather", 1, 1) { FromList = "todo", ToList = "assigned" }], _moves);
        Assert.Equal(["Book campsite", "Check weather", "Fill water"], Names(cut, "Assigned"));
        Assert.Equal(["Pack food"], cut.Tb().Sortable("To do").Items);
        Assert.Equal("Check weather moved to Assigned, position 2 of 3.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task DropList_ShouldMoveTheRowToTheOtherGrid_WhenDroppedOnIt()
    {
        var cut = RenderLists();

        await cut.Tb().Grid("Assigned").DragRowToListAsync("Fill water", "Done", before: "Buy maps");

        Assert.Equal([new("Fill water", 1, 0) { FromList = "assigned", ToList = "done" }], _moves);
        Assert.Equal(["Fill water", "Buy maps"], Names(cut, "Done"));
        Assert.Equal(["Book campsite"], Names(cut, "Assigned"));
        Assert.Equal("Fill water moved to Done, position 1 of 2.", Announcer.Polite[^1]);
    }

    [Fact]
    public async Task CanMove_ShouldBeAskedOnTheGridTheItemGoesToAndRefuseWithItsReason_WhenThatGridRefuses()
    {
        using var telemetry = this.CollectTelemetry();
        List<SortableMove<string>> asked = [];
        _canMoveToAssigned = move =>
        {
            asked.Add(move);
            return Task.FromResult(move.FromList == "todo" ? MoveCheck.Refuse("Assign it from the board.")
                : MoveCheck.Allow);
        };
        var cut = RenderLists();

        var check = await cut.InvokeAsync(() => Events("To do").OnDragOverList("Pack food", "assigned", null,
            TreeMovePosition.After));
        await cut.Tb().Sortable("To do").DragToListAsync("Pack food", "Assigned");
        await cut.Tb().Grid("Done").MoveRowToListAsync("Buy maps", "Assigned");

        Assert.Equal(MoveCheck.Refuse("Assign it from the board."), check);
        Assert.Equal([new SortableMove<string>("Pack food", 0, 2) { FromList = "todo", ToList = "assigned" },
            new("Buy maps", 0, 2) { FromList = "done", ToList = "assigned" }], asked.Distinct());
        Assert.Equal([new("Buy maps", 0, 2) { FromList = "done", ToList = "assigned" }], _moves);
        Assert.Contains("Assign it from the board.", Announcer.Polite);
        Assert.Equal(["Pack food", "Check weather"], _todo);
        Assert.Equal([("refuse", null)], telemetry.Used("todo").Select(use => (use.Action, use.Input)));
        Assert.Equal([("move", "pointer")], telemetry.Used("done").Select(use => (use.Action, use.Input)));
    }

    [Fact]
    public async Task TransferRow_ShouldCountARefusalOnTheGridItLeft_WhenTheOtherListRefuses()
    {
        using var telemetry = this.CollectTelemetry();
        _canMoveToAssigned = move => Task.FromResult(MoveCheck.Refuse("Assigned is full."));
        var cut = RenderLists();

        await cut.Tb().Grid("Done").DragRowToListAsync("Buy maps", "Assigned");

        Assert.Equal([("refuse", null)], telemetry.Used("done").Select(use => (use.Action, use.Input)));
        Assert.Equal("Assigned is full.", Announcer.Polite[^1]);
        Assert.Equal(["Buy maps"], _done);
        Assert.Empty(_moves);
    }

    [Fact]
    public async Task TransferRow_ShouldAskAndTellOnlyTheListItGoesTo_WhenEachListHasItsOwnHandlers()
    {
        List<string> heard = [];
        var cut = Render(builder =>
        {
            builder.OpenComponent<TbSortable<string>>(0);
            builder.AddComponentParameter(1, nameof(TbSortable<string>.Items), _todo);
            builder.AddComponentParameter(2, nameof(TbSortable<string>.Label), "To do");
            builder.AddComponentParameter(3, nameof(TbSortable<string>.MoveGroup), "work");
            builder.AddComponentParameter(4, nameof(TbSortable<string>.MoveListId), "todo");
            builder.AddComponentParameter(5, nameof(TbSortable<string>.ItemTemplate),
                (RenderFragment<string>)(task => content => content.AddContent(0, task)));
            builder.AddComponentParameter(6, nameof(TbSortable<string>.OnMove), OnMoveOf("todo"));
            builder.AddComponentParameter(7, nameof(TbSortable<string>.CanMove), CanMoveOf("todo"));
            builder.CloseComponent();
            Grid(builder, 10, "assigned", "Assigned", _assigned, CanMoveOf("assigned"), true, OnMoveOf("assigned"));
            Grid(builder, 30, "done", "Done", _done, CanMoveOf("done"), true, OnMoveOf("done"));
        });

        await cut.Tb().Grid("Assigned").MoveRowToListAsync("Fill water", "To do");
        await cut.Tb().Grid("Assigned").DragRowToListAsync("Book campsite", "Done", before: "Buy maps");

        Assert.Equal(["todo CanMove Fill water", "todo OnMove Fill water", "done CanMove Book campsite",
            "done OnMove Book campsite"], heard.Distinct());
        Assert.Equal(["Pack food", "Check weather", "Fill water"], _todo);
        Assert.Equal(["Book campsite", "Buy maps"], _done);
        Assert.Empty(_assigned);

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
    public async Task Menu_ShouldOfferEveryOtherListAndMoveTheRowToTheEndOfTheOneChosen_WhenARowsHandleIsUsed()
    {
        var cut = RenderLists();
        var handle = cut.DrawMenus().Tb().Grid("Assigned").Row("Fill water").QuerySelector("[data-part=handle]")!;

        Assert.Equal(["To do", "Done"], handle.QuerySelectorAll("[role=menuitem][data-list]")
            .Select(choice => choice.GetAttribute("data-list")));
        await handle.QuerySelectorAll("[role=menuitem]").Single(choice => choice.TextContent.Trim() == "Move to To do")
            .ClickAsync(new MouseEventArgs { Detail = 1 });

        Assert.Equal(["Pack food", "Check weather", "Fill water"], _todo);
        Assert.Contains(cut.Find("ul[aria-label='To do']").QuerySelectorAll("[role=menuitem]"),
            choice => choice.TextContent.Trim() == "Move to Assigned");
    }

    [Fact]
    public async Task Menu_ShouldOfferAGridTurnedOffAndRefuseDrops_WhenItsRowsCantMove()
    {
        _doneTakesRows = false;
        var cut = RenderLists();

        var check = await cut.InvokeAsync(() => Events("To do").OnDragOverList("Pack food", "done", null,
            TreeMovePosition.After));

        Assert.False(check.Allowed);
        Assert.Contains(cut.DrawMenus().FindAll("ul[aria-label='To do'] [role=menuitem][data-list=Done]"),
            choice => choice.HasAttribute("disabled") || choice.GetAttribute("aria-disabled") == "true");
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Sortable("To do").DragToListAsync("Pack food", "Done"));
        Assert.Empty(_moves);
    }

    [Fact]
    public async Task Keys_ShouldNameTheGridAsBothEnds_WhenARowMovesWithinIt()
    {
        var cut = RenderLists();

        await cut.InvokeAsync(() => Events("Assigned").OnKey("Book campsite", "ArrowDown"));

        Assert.Equal([new("Book campsite", 0, 1) { FromList = "assigned", ToList = "assigned" }], _moves);
    }

    [Fact]
    public void Menu_ShouldOfferAGrid_WhenItJoinsTheGroupAfterTheListRendered()
    {
        // Two roots, as two parts of a page that render at different times.
        var todo = Render<TbSortable<string>>(parameters => parameters.Add(list => list.Items, _todo)
            .Add(list => list.Label, "To do").Add(list => list.MoveGroup, "work").Add(list => list.MoveListId, "todo")
            .Add(list => list.ItemTemplate, task => content => content.AddContent(0, task)));
        todo.DrawMenus();

        var grid = Render(builder => Grid(builder, 0, "assigned", "Assigned", _assigned, null, true));

        Assert.Contains(todo.FindAll("[role=menuitem]"), choice => choice.TextContent.Trim() == "Move to Assigned");
        Assert.Contains(grid.DrawMenus().FindAll("[role=menuitem]"),
            choice => choice.TextContent.Trim() == "Move to To do");
    }

    [Fact]
    public async Task Helpers_ShouldThrow_WhenTheListIsntAnotherOfTheGroup()
    {
        var cut = RenderLists();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Grid("Assigned").MoveRowToListAsync("Fill water", "Archive"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Grid("Assigned").DragRowToListAsync("Fill water", "Assigned"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => cut.Tb().Grid("Assigned").DragRowToListAsync("Fill water", "To do", before: "Nothing"));
        Assert.Empty(_moves);
    }

    private IRenderedComponent<IComponent> RenderLists() => Render(builder =>
    {
        builder.OpenComponent<TbSortable<string>>(0);
        builder.AddComponentParameter(1, nameof(TbSortable<string>.Items), _todo);
        builder.AddComponentParameter(2, nameof(TbSortable<string>.Label), "To do");
        builder.AddComponentParameter(3, nameof(TbSortable<string>.MoveGroup), "work");
        builder.AddComponentParameter(4, nameof(TbSortable<string>.MoveListId), "todo");
        builder.AddComponentParameter(5, nameof(TbSortable<string>.ItemTemplate),
            (RenderFragment<string>)(task => content => content.AddContent(0, task)));
        builder.AddComponentParameter(6, nameof(TbSortable<string>.OnMove), OnMove);
        builder.AddComponentParameter(7, nameof(TbSortable<string>.TelemetryName), "todo");
        builder.CloseComponent();
        Grid(builder, 10, "assigned", "Assigned", _assigned, _canMoveToAssigned, true);
        Grid(builder, 30, "done", "Done", _done, null, _doneTakesRows);
    });

    private void Grid(RenderTreeBuilder builder, int sequence, string id, string label, List<string> tasks,
        Func<SortableMove<string>, Task<MoveCheck>>? canMove, bool takesRows,
        EventCallback<SortableMove<string>>? onMove = null)
    {
        builder.OpenComponent<TbDataGrid<string>>(sequence);
        builder.AddComponentParameter(sequence + 1, nameof(TbDataGrid<string>.Items), tasks);
        builder.AddComponentParameter(sequence + 2, nameof(TbDataGrid<string>.AriaLabel), label);
        builder.AddComponentParameter(sequence + 3, nameof(TbDataGrid<string>.MoveGroup), "work");
        builder.AddComponentParameter(sequence + 4, nameof(TbDataGrid<string>.MoveListId), id);
        builder.AddComponentParameter(sequence + 5, nameof(TbDataGrid<string>.CanMove), canMove);
        builder.AddComponentParameter(sequence + 6, nameof(TbDataGrid<string>.TelemetryName), id);
        if (takesRows)
        {
            builder.AddComponentParameter(sequence + 7, nameof(TbDataGrid<string>.OnMove), onMove ?? OnMove);
        }

        builder.AddComponentParameter(sequence + 8, nameof(TbDataGrid<string>.ChildContent), (RenderFragment)(columns =>
        {
            columns.OpenComponent<TbColumn<string, object?>>(0);
            columns.AddComponentParameter(1, nameof(TbColumn<string, object?>.Field),
                (Expression<Func<string, object?>>)(task => task));
            columns.AddComponentParameter(2, nameof(TbColumn<string, object?>.Title), "Task");
            columns.CloseComponent();
        }));
        builder.CloseComponent();
    }

    // One handler for every list of the group, as an app would write it.
    private EventCallback<SortableMove<string>> OnMove => EventCallback.Factory.Create<SortableMove<string>>(this,
        move =>
        {
            _moves.Add(move);
            move.ApplyBetween(ListOf(move.FromList), ListOf(move.ToList));
        });

    private List<string> ListOf(string? id) => id switch
    {
        "todo" => _todo,
        "assigned" => _assigned,
        _ => _done,
    };

    private static List<string> Names(IRenderedComponent<IComponent> cut, string grid) =>
        [.. cut.Tb().Grid(grid).Rows.Select(row => row.Single())];

    private SortableEvents Events(string name) => JSInterop.Invocations["attachSortable"]
        .Select(call => ((DotNetObjectReference<SortableEvents>)call.Arguments[1]!).Value)
        .Last(events => events.Name() == name);
}
