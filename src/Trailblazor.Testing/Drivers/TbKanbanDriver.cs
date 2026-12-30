using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Trailblazor.Testing;

/// <summary>A <c>TbKanban</c>, found by its <c>AriaLabel</c>. Each column is a sortable list named by its title, or
/// with lanes each lane's cell of it is, named "{column}, {lane}". On a board with <c>Virtualize</c>, a column's cards
/// are those drawn near the view, so <c>Cards</c> and <c>MoveToColumnAsync</c> see only those, though
/// <c>MoveAsync</c> on a column takes a place among all its cards.</summary>
public sealed class TbKanbanDriver
{
    private readonly Func<IElement> _find;
    private readonly Func<string, IReadOnlyList<IElement>> _findAll;
    private readonly ScriptCalls _scripts;

    internal TbKanbanDriver(Func<IElement> find, Func<string, IReadOnlyList<IElement>> findAll, ScriptCalls scripts)
        => (_find, _findAll, _scripts) = (find, findAll, scripts);

    /// <summary>The board.</summary>
    public IElement Element => _find();

    /// <summary>The columns' titles, left to right.</summary>
    public IReadOnlyList<string> Columns => [.. ColumnElements().Select(TitleOf)];

    /// <summary>The names of the cards in the column titled <paramref name="column"/>, top first, or none while it's
    /// collapsed. On a board with lanes, this throws: name the lane.</summary>
    public IReadOnlyList<string> Cards(string column) =>
        Lanes.Count > 0 ? throw LanesNamed() : IsCollapsed(column) ? [] : Column(column).Items;

    /// <summary>The column titled <paramref name="column"/>, as a sortable list: its cards move within it with
    /// <c>MoveAsync</c>, or to another column with <c>MoveToListAsync</c>. Throws when the board has no such column,
    /// the column is collapsed, or the board has lanes, whose cells <c>Cell</c> gives.</summary>
    public TbSortableDriver Column(string column) => Lanes.Count > 0 ? throw LanesNamed() : new(() =>
        ColumnElement(column).QuerySelector("[data-part=list][data-sortable]") ?? throw new InvalidOperationException(
            $"The column \"{column}\" is collapsed, so it shows no cards; open it with ExpandAsync first."),
        _findAll, _scripts);

    /// <summary>Whether the column titled <paramref name="column"/> is collapsed.</summary>
    public bool IsCollapsed(string column) => ColumnElement(column).HasAttribute("data-collapsed");

    /// <summary>Whether the column titled <paramref name="column"/> holds its <c>Limit</c> of cards or more.
    /// </summary>
    public bool IsFull(string column) => ColumnElement(column).HasAttribute("data-full");

    /// <summary>Whether the column titled <paramref name="column"/> holds fewer cards than its <c>MinLimit</c>.
    /// </summary>
    public bool IsUnderMinimum(string column) => ColumnElement(column).HasAttribute("data-under");

    /// <summary>Whether the lane titled <paramref name="lane"/>'s cell of the column titled <paramref name="column"/>
    /// holds the <c>Max</c> of cards its lane's <c>Limits</c> give for the column, or more. False when they give none.
    /// </summary>
    public bool IsFull(string column, string lane) => CellElement(column, lane).HasAttribute("data-full");

    /// <summary>Whether the lane titled <paramref name="lane"/>'s cell of the column titled <paramref name="column"/>
    /// holds fewer cards than the <c>Min</c> its lane's <c>Limits</c> give for the column. False when they give none.
    /// </summary>
    public bool IsUnderMinimum(string column, string lane) =>
        CellElement(column, lane).HasAttribute("data-under");

    /// <summary>Whether the user can move the card named <paramref name="card"/>. False when the board's
    /// <c>ItemMovable</c> returns false for it, or the board is disabled. Throws when the board has no such card drawn.
    /// </summary>
    public bool IsMovable(string card) => TbSortableDriver.CanMove(Card(card));

    /// <summary>The names of the selected cards drawn, column by column and, with lanes, lane by lane in each.
    /// </summary>
    public IReadOnlyList<string> SelectedCards => [.. CardElements()
        .Where(card => SelectOf(card)?.HasAttribute("checked") == true).Select(TbSortableDriver.NameOf)];

    /// <summary>Opens the card named <paramref name="card"/>, as a click on its body does, which raises the board's
    /// <c>OnCardActivate</c>. Throws when the board has no such card drawn, or its cards have no body because it has
    /// no <c>OnCardActivate</c>.</summary>
    public async Task ActivateCardAsync(string card) =>
        await (Card(card).QuerySelector(":scope > .tb-sortable__content [data-part=body]")
            ?? throw new InvalidOperationException("This board's cards can't be opened: give it an OnCardActivate."))
        .ClickAsync(new MouseEventArgs { Detail = 1 });

    /// <summary>Selects the card named <paramref name="card"/> with its checkbox. Throws when the board has no such
    /// card drawn, its cards can't be selected because <c>SelectedCards</c> isn't bound, or the card is already
    /// selected.</summary>
    public async Task SelectCardAsync(string card) => await ToggleCardAsync(card, select: true);

    /// <summary>Deselects the card named <paramref name="card"/> with its checkbox. Throws as
    /// <see cref="SelectCardAsync"/> does, or when the card isn't selected.</summary>
    public async Task DeselectCardAsync(string card) => await ToggleCardAsync(card, select: false);

    private async Task ToggleCardAsync(string card, bool select)
    {
        var box = SelectOf(Card(card))
            ?? throw new InvalidOperationException("This board's cards can't be selected: bind its SelectedCards.");
        if (box.HasAttribute("checked") == select)
        {
            throw new InvalidOperationException(
                $"The card \"{card}\" is {(select ? "already selected" : "not selected")}.");
        }

        await box.ChangeAsync(new ChangeEventArgs { Value = select });
    }

    private List<IElement> CardElements() =>
        [.. _find().QuerySelectorAll("[data-part=list][data-sortable] > [data-part=item]")];

    private static IElement? SelectOf(IElement card) =>
        card.QuerySelector(":scope > .tb-sortable__content [data-part=select]");

    private IElement Card(string card)
    {
        var found = CardElements().Where(each => TbSortableDriver.NameOf(each) == card).ToList();
        return found.Count == 1 ? found[0]
            : throw new InvalidOperationException($"Expected one card named \"{card}\", found {found.Count}.");
    }

    /// <summary>Collapses the column titled <paramref name="column"/>, as its header's button does. Throws when the
    /// board isn't <c>Collapsible</c>, or the column is already collapsed.</summary>
    public async Task CollapseAsync(string column) => await ToggleAsync(column, collapse: true);

    /// <summary>Opens the collapsed column titled <paramref name="column"/>, as its header's button does. Throws when
    /// the board isn't <c>Collapsible</c>, or the column is already open.</summary>
    public async Task ExpandAsync(string column) => await ToggleAsync(column, collapse: false);

    private async Task ToggleAsync(string column, bool collapse)
    {
        var element = ColumnElement(column);
        if (element.HasAttribute("data-collapsed") == collapse)
        {
            throw new InvalidOperationException(
                $"The column \"{column}\" is already {(collapse ? "collapsed" : "open")}.");
        }

        var button = element.QuerySelector(":scope > [data-part=header] > [data-part=collapse]")
            ?? throw new InvalidOperationException("This board isn't Collapsible, so its columns can't collapse.");
        await button.ClickAsync(new MouseEventArgs());
    }

    /// <summary>Moves the card named <paramref name="card"/> to the end of the column titled <paramref name="column"/>,
    /// through its handle's menu as a user would. Throws when the board has no such card or column, the card can't
    /// move, the card is in a collapsed column, or the column is collapsed. On a board with lanes, name the lane too.
    /// </summary>
    public async Task MoveToColumnAsync(string card, string column)
    {
        ColumnElement(column);
        if (Lanes.Count > 0)
        {
            throw LanesNamed();
        }

        var from = Columns.FirstOrDefault(title => Cards(title).Contains(card))
            ?? throw new InvalidOperationException($"This board has no card \"{card}\".");
        await Column(from).MoveToListAsync(card, column);
    }

    private static InvalidOperationException LanesNamed() =>
        new("This board has lanes, so name the lane too, as Cards(column, lane) or Cell(column, lane) do.");

    /// <summary>Moves the card named <paramref name="card"/> to the end of the list labeled <paramref name="list"/> in
    /// the board's <c>MoveGroup</c>, such as a sortable list, a data grid, another column or a tree view, through its
    /// handle's menu as a user would. Throws when the board has no such card drawn, the card can't move, or no other
    /// list in the group has that label.</summary>
    public async Task MoveCardToListAsync(string card, string list) => await ListOf(card).MoveToListAsync(card, list);

    /// <summary>Drags the card named <paramref name="card"/> by its handle into the list labeled
    /// <paramref name="list"/> in the board's <c>MoveGroup</c>, such as a sortable list, a data grid, another column or
    /// a tree view, onto the first half of the item <paramref name="before"/> (in a grid, the row with a cell that
    /// reads it) to land just before it, or past that list's last item when <paramref name="before"/> is null,
    /// reporting the drag and the drop as the board's script would. Throws when the board has no such card drawn, when
    /// the card can't move, when either list is disabled, when no other list in the group has that label, or when the
    /// item <paramref name="before"/> isn't there.</summary>
    public async Task DragCardToListAsync(string card, string list, string? before = null) =>
        await ListOf(card).DragToListAsync(card, list, before);

    // The column, or lane's cell, that holds the card, found by its label.
    private TbSortableDriver ListOf(string card)
    {
        var label = Card(card).ParentElement!.GetAttribute("aria-label");
        return new(() => _find().QuerySelectorAll("[data-part=list][data-sortable]")
            .First(list => list.GetAttribute("aria-label") == label), _findAll, _scripts);
    }

    /// <summary>The lanes' titles, top to bottom, or none on a board without lanes.</summary>
    public IReadOnlyList<string> Lanes => [.. _find().QuerySelectorAll(":scope > [data-part=lanes] > [data-part=lane]")
        .Select(Choices.NameOf)];

    /// <summary>The names of the cards in the lane titled <paramref name="lane"/> of the column titled
    /// <paramref name="column"/>, top first, or none while the column is collapsed.</summary>
    public IReadOnlyList<string> Cards(string column, string lane) =>
        IsCollapsed(column) ? [] : Cell(column, lane).Items;

    /// <summary>The lane titled <paramref name="lane"/>'s cell of the column titled <paramref name="column"/>, as a
    /// sortable list. Throws when the board has no such column or lane, or the column is collapsed.</summary>
    public TbSortableDriver Cell(string column, string lane) => new(() => CellElement(column, lane)
        .QuerySelector("[data-part=list][data-sortable]")!, _findAll, _scripts);

    private IElement CellElement(string column, string lane) => ColumnElement(column)
        .QuerySelectorAll("[data-part=cell]")
        .FirstOrDefault(cell =>
            Choices.AriaLabel(cell.QuerySelector("[data-part=list]")) == $"{column}, {lane}")
        ?? throw new InvalidOperationException(IsCollapsed(column)
            ? $"The column \"{column}\" is collapsed, so it shows no cards; open it with ExpandAsync first."
            : $"This board has no lane \"{lane}\" in the column \"{column}\".");

    /// <summary>Moves the card named <paramref name="card"/> to the end of the lane titled <paramref name="lane"/> in
    /// the column titled <paramref name="column"/>, through its handle's menu as a user would. Throws when the board
    /// has no such card, column or lane, the card can't move, or either column is collapsed.</summary>
    public async Task MoveToColumnAsync(string card, string column, string lane)
    {
        ColumnElement(column);
        if (Lanes.Count == 0)
        {
            throw new InvalidOperationException("This board has no lanes, so name only the column.");
        }

        var from = Columns.SelectMany(title => Lanes.Select(other => (Column: title, Lane: other)))
            .FirstOrDefault(cell => Cards(cell.Column, cell.Lane).Contains(card));
        if (from == default)
        {
            throw new InvalidOperationException($"This board has no card \"{card}\".");
        }

        await Cell(from.Column, from.Lane).MoveToListAsync(card, $"{column}, {lane}");
    }

    private List<IElement> ColumnElements() => [.. _find().QuerySelectorAll(":scope > [data-part=column]")];

    private static string TitleOf(IElement column) =>
        Choices.NameOf(column.QuerySelector(":scope > [data-part=header] > [data-part=title]")!);

    private IElement ColumnElement(string title) => ColumnElements().FirstOrDefault(column => TitleOf(column) == title)
        ?? throw new InvalidOperationException($"This board has no column \"{title}\".");
}
