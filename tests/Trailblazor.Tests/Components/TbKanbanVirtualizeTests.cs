using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Trailblazor.Testing;

namespace Trailblazor.Tests.Components;

public class TbKanbanVirtualizeTests : BunitContext
{
    // Backlog holds two thousand cards, Card 1 to Card 2000.
    private readonly Dictionary<string, List<string>> _cards = new()
    {
        ["todo"] = ["Clear the ridge path", "Mark the river ford"],
        ["backlog"] = [.. Enumerable.Range(1, 2000).Select(number => $"Card {number}")],
        ["done"] = [],
    };

    public TbKanbanVirtualizeTests() => this.AddTrailblazor();

    [Fact]
    public void Virtualize_ShouldDrawTheFirstCardsAndASpacerForTheRest_WhenAColumnIsLong()
    {
        var cut = RenderBoard();

        var cards = Cards(cut, "Backlog");
        Assert.Equal(40, cards.Count);
        Assert.Equal(["40", "2000"],
            [cards[^1].GetAttribute("aria-posinset")!, cards[^1].GetAttribute("aria-setsize")!]);
        Assert.Equal(["--_tb-sortable-skipped: 1960"], Spacers(cut, "Backlog"));
        Assert.Equal(["2", "2"], Cards(cut, "To do").Select(card => card.GetAttribute("aria-setsize")!));
        Assert.Contains("--_tb-sortable-item-size: 64px", List(cut, "Backlog").ParentElement!.GetAttribute("style"));
    }

    [Fact]
    public void Render_ShouldDrawEveryCardWithoutPlaces_WhenNotVirtualized()
    {
        var cut = RenderBoard(virtualize: false);

        var cards = Cards(cut, "Backlog");
        Assert.Equal(2000, cards.Count);
        Assert.Null(cards[0].GetAttribute("aria-posinset"));
        Assert.Empty(Spacers(cut, "Backlog"));
        Assert.Empty(cut.FindAll(".tb-sortable--virtual"));
    }

    [Fact]
    public void Virtualize_ShouldDrawEveryCard_WhenThePageIsStatic()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = RenderBoard();

        Assert.Equal(2000, Cards(cut, "Backlog").Count);
        Assert.Empty(Spacers(cut, "Backlog"));
    }

    [Fact]
    public async Task OnView_ShouldDrawTheCardsInViewBesideTheHeldOne_WhenTheBrowserReportsThem()
    {
        var cut = RenderBoard();
        await cut.InvokeAsync(() => Events(1).OnHold(Key(cut, "Backlog", "Card 1")));

        await cut.InvokeAsync(() => Events(1).OnView(500, 20));

        Assert.Equal([0, 1, .. Enumerable.Range(500, 20)], Places(cut, "Backlog"));
        Assert.Equal(["--_tb-sortable-skipped: 498", "--_tb-sortable-skipped: 1480"], Spacers(cut, "Backlog"));
    }

    [Fact]
    public async Task OnKey_ShouldDrawTheCardWhereItLands_WhenEndMovesItPastTheCardsDrawn()
    {
        var cut = RenderBoard();

        await cut.InvokeAsync(() => Events(1).OnKey(Key(cut, "Backlog", "Card 2"), "End"));

        Assert.Equal("Card 2", _cards["backlog"][^1]);
        Assert.Equal("2000", Card(cut, "Backlog", "Card 2").GetAttribute("aria-posinset"));
    }

    [Fact]
    public async Task OnListKey_ShouldDrawTheCardInTheNextColumn_WhenItLandsWhereThatColumnIsntDrawn()
    {
        var cut = RenderBoard();
        await cut.InvokeAsync(() => Events(1).OnView(1500, 20));

        await cut.InvokeAsync(() => Events(0).OnListKey(Key(cut, "To do", "Mark the river ford"), "backlog"));

        Assert.Equal("2", Card(cut, "Backlog", "Mark the river ford").GetAttribute("aria-posinset"));
        Assert.Equal([0, 1, 2, .. Enumerable.Range(1500, 20)], Places(cut, "Backlog"));
    }

    [Fact]
    public async Task MoveToColumn_ShouldDrawTheCardAtTheEndOfTheLongColumn_WhenItsMenuIsUsedFromTheKeyboard()
    {
        var cut = RenderBoard();
        var choice = Card(cut.DrawMenus(), "To do", "Mark the river ford")
            .QuerySelector("[role=menuitem][data-list=Backlog]")!;

        // A menu item chosen with Enter or Space clicks with no count of presses.
        await choice.ClickAsync(new MouseEventArgs());

        Assert.Equal("Mark the river ford", _cards["backlog"][^1]);
        Assert.Equal("2001", Card(cut, "Backlog", "Mark the river ford").GetAttribute("aria-posinset"));
    }

    [Fact]
    public async Task MoveToColumn_ShouldDrawTheCardAtTheEndOfTheLongColumn_WhenItsMenuIsClicked()
    {
        var cut = RenderBoard();

        await cut.Tb().Kanban().MoveToColumnAsync("Clear the ridge path", "Backlog");

        Assert.Equal("Clear the ridge path", _cards["backlog"][^1]);
        Assert.Equal("2001", cut.FindAll("[data-part=count]")[1].TextContent);
        Assert.Equal("2001", Card(cut, "Backlog", "Clear the ridge path").GetAttribute("aria-posinset"));
    }

    [Fact]
    public async Task Column_ShouldDrawTheCardWhereItLands_WhenItsMenuMovesItWellPastTheCardsDrawn()
    {
        var cut = RenderBoard();

        await cut.Tb().Kanban().Column("Backlog").MoveAsync("Card 5", 100);

        Assert.Equal(100, _cards["backlog"].IndexOf("Card 5"));
        Assert.Equal("101", Card(cut, "Backlog", "Card 5").GetAttribute("aria-posinset"));
    }

    [Fact]
    public async Task DragToList_ShouldPutTheCardBeforeTheCardDroppedOn_WhenTheLongColumnIsScrolled()
    {
        var cut = RenderBoard();
        await cut.InvokeAsync(() => Events(1).OnView(1000, 20));

        await cut.Tb().Kanban().Column("To do").DragToListAsync("Mark the river ford", "Backlog", before: "Card 1005");

        Assert.Equal(1004, _cards["backlog"].IndexOf("Mark the river ford"));
    }

    [Fact]
    public async Task Column_ShouldMoveACardToAPlaceAmongAllItsCards_WhenTheColumnDrawsOnlySome()
    {
        var cut = RenderBoard();
        await cut.InvokeAsync(() => Events(1).OnView(1000, 20));
        var backlog = cut.Tb().Kanban().Column("Backlog");

        await backlog.MoveAsync("Card 1005", 1003);
        await backlog.MoveAsync("Card 1010", 1999);

        Assert.Equal(1003, _cards["backlog"].IndexOf("Card 1005"));
        Assert.Equal("Card 1010", _cards["backlog"][^1]);
    }

    [Fact]
    public async Task Expand_ShouldKeepTheColumnVirtualized_WhenEveryColumnWasCollapsed()
    {
        var cut = RenderBoard(collapsible: true);
        var board = cut.Tb().Kanban();
        foreach (var column in board.Columns)
        {
            await board.CollapseAsync(column);
        }

        await board.ExpandAsync("Backlog");

        Assert.Equal(40, Cards(cut, "Backlog").Count);
    }

    [Fact]
    public void Lanes_ShouldDrawOnlyTheFirstCardsOfALongCell_WhenVirtualized()
    {
        var north = new Dictionary<string, IReadOnlyList<string>>
        {
            ["todo"] = _cards["todo"],
            ["backlog"] = _cards["backlog"],
        };
        var cut = Render<TbKanban<string>>(parameters => parameters.Add(board => board.AriaLabel, "Crew board")
            .Add(board => board.Virtualize, true).Add(board => board.CardSize, 48)
            .Add(board => board.Columns, [new("todo", "To do", []), new("backlog", "Backlog", [])])
            .Add(board => board.Lanes, [new KanbanLane<string>("north", "North crew", north)])
            .Add(board => board.CardLabel, card => card)
            .Add(board => board.CardTemplate, card => builder => builder.AddContent(0, card)));

        Assert.Equal(40, Cards(cut, "Backlog, North crew").Count);
        Assert.Equal(["--_tb-sortable-skipped: 1960"], Spacers(cut, "Backlog, North crew"));
        Assert.Contains("--_tb-sortable-item-size: 48px",
            List(cut, "Backlog, North crew").ParentElement!.GetAttribute("style"));
    }

    private IRenderedComponent<TbKanban<string>> RenderBoard(bool virtualize = true, bool collapsible = false) =>
        Render<TbKanban<string>>(parameters => parameters.Add(board => board.AriaLabel, "Trail work")
            .Add(board => board.Virtualize, virtualize).Add(board => board.Collapsible, collapsible)
            .Add(board => board.Columns, [new("todo", "To do", _cards["todo"]),
                new("backlog", "Backlog", _cards["backlog"]), new("done", "Done", _cards["done"])])
            .Add(board => board.CardLabel, card => card)
            .Add(board => board.CardTemplate, card => builder => builder.AddContent(0, card))
            .Add(board => board.OnMove, (SortableMove<string> move) =>
                move.ApplyBetween(_cards[move.FromList!], _cards[move.ToList!])));

    // The columns' lists attach in the board's order, so 0 is To do and 1 is Backlog.
    private SortableEvents Events(int list) =>
        ((DotNetObjectReference<SortableEvents>)JSInterop.Invocations["attachSortable"][list].Arguments[1]!).Value;

    private static IElement List(IRenderedComponent<TbKanban<string>> cut, string label) =>
        cut.FindAll("[data-part=list][data-sortable]").Single(list => list.GetAttribute("aria-label") == label);

    private static List<IElement> Cards(IRenderedComponent<TbKanban<string>> cut, string list) =>
        [.. List(cut, list).Children.Where(child => child.GetAttribute("data-part") == "item")];

    private static IElement Card(IRenderedComponent<TbKanban<string>> cut, string list, string card) =>
        Cards(cut, list).Single(item => item.GetAttribute("data-text") == card);

    private static string Key(IRenderedComponent<TbKanban<string>> cut, string list, string card) =>
        Card(cut, list, card).GetAttribute("data-key")!;

    private static IEnumerable<int> Places(IRenderedComponent<TbKanban<string>> cut, string list) =>
        Cards(cut, list).Select(card => int.Parse(card.GetAttribute("aria-posinset")!) - 1);

    private static IEnumerable<string> Spacers(IRenderedComponent<TbKanban<string>> cut, string list) =>
        List(cut, list).Children.Where(child => child.GetAttribute("data-part") == "spacer")
            .Select(spacer => spacer.GetAttribute("style")!);
}
