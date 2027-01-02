using Microsoft.Playwright;

namespace Trailblazor.Testing.Playwright;

/// <summary>A <c>TbKanban</c>, found by its <c>AriaLabel</c>, or the only one in the scope. Each column is a sortable
/// list named by its title, or with lanes each lane's cell of it is, named "{column}, {lane}". On a board with
/// <c>Virtualize</c>, a column's cards are those drawn near the view, so <c>CardsAsync</c> and
/// <c>MoveToColumnAsync</c> see only those, though <c>MoveAsync</c> on a column takes a place among all its cards.
/// </summary>
public sealed class TbKanbanLocator(ILocator scope, string? name)
{
    /// <summary>The board's region.</summary>
    public ILocator Element => Scope.ByRole(scope, AriaRole.Region, name).And(scope.Locator("section.tb-kanban"));

    private ILocator ColumnTitles =>
        Element.Locator(":scope > [data-part=column] > [data-part=header] > [data-part=title]");

    private ILocator LaneTitles => Element.Locator(":scope > [data-part=lanes] > [data-part=lane]");

    /// <summary>The columns' titles, left to right.</summary>
    public async Task<IReadOnlyList<string>> ColumnsAsync()
    {
        await Ready.FoundAsync(Element);
        return await Lookup.NamesAsync(ColumnTitles);
    }

    /// <summary>The names of the cards in the column titled <paramref name="column"/>, top first, or none while it's
    /// collapsed. Throws when the board has no such column, or when it has lanes, which need
    /// <see cref="CardsAsync(string, string)"/>.</summary>
    public async Task<IReadOnlyList<string>> CardsAsync(string column)
    {
        if ((await LanesAsync()).Count > 0)
        {
            throw LanesNamed();
        }

        return await IsCollapsedAsync(column) ? [] : await Column(column).ItemsAsync();
    }

    private static InvalidOperationException LanesNamed() =>
        new("This board has lanes, so name the lane too, as CardsAsync(column, lane) or Cell(column, lane) do.");

    /// <summary>Moves the card named <paramref name="card"/> to the end of the list labeled <paramref name="list"/> in
    /// the board's <c>MoveGroup</c>, such as a sortable list, a data grid, another column or a tree view, through its
    /// handle's menu as a user would, and waits for the app's answer. Throws when the board has no such card drawn,
    /// the card can't move, or no other list in the group has that label.</summary>
    public async Task MoveCardToListAsync(string card, string list)
    {
        var from = await ListOfAsync(card);
        await HandleMoves.ChooseListAsync(from, await HandleAsync(from, card), card, list);
    }

    /// <summary>Drags the card named <paramref name="card"/> by its handle into the list labeled
    /// <paramref name="list"/> in the board's <c>MoveGroup</c>, such as a sortable list, a data grid, another column or
    /// a tree view, onto the first half of the item <paramref name="before"/> (in a grid, the row with a cell that
    /// reads it) to land just before it, or past that list's last item when <paramref name="before"/> is null, and
    /// waits for the app's answer. Throws when the board has no such card drawn, when the card can't move, when either
    /// list is disabled, when no other list in the group has that label, or when the item <paramref name="before"/>
    /// isn't there.</summary>
    public async Task DragCardToListAsync(string card, string list, string? before = null)
    {
        var from = await ListOfAsync(card);
        await HandleMoves.DragToListAsync(scope, from.Locator("xpath=.."), from, from, await HandleAsync(from, card),
            card, list, before);
    }

    // The column, or lane's cell, that holds the card, found by its label, so it stays found once the card has moved.
    private async Task<ILocator> ListOfAsync(string card)
    {
        var label = await (await CardAsync(card)).Locator("xpath=..").GetAttributeAsync("aria-label");
        return Scope.ByRole(Element, AriaRole.List, label).And(Element.Locator("[data-sortable]"));
    }

    private async Task<ILocator> CardAsync(string card)
    {
        await Ready.FoundAsync(Element);
        var found = TbSortableLocator.Named(Element, "[data-sortable] > [data-part=item]", card);
        return await found.CountAsync() is var count and not 1
            ? throw new InvalidOperationException($"Expected one card named \"{card}\", found {count}.") : found;
    }

    private static Task<ILocator> HandleAsync(ILocator list, string card) => TbSortableLocator.HandleAsync(
        TbSortableLocator.Named(list, ":scope > [data-part=item]", card), card);

    /// <summary>The lanes' titles, top to bottom, or none on a board without lanes.</summary>
    public async Task<IReadOnlyList<string>> LanesAsync()
    {
        await Ready.FoundAsync(Element);
        return await Lookup.NamesAsync(LaneTitles);
    }

    /// <summary>The names of the cards in the lane titled <paramref name="lane"/> of the column titled
    /// <paramref name="column"/>, top first, or none while the column is collapsed. Throws when the board has no such
    /// column or lane.</summary>
    public async Task<IReadOnlyList<string>> CardsAsync(string column, string lane)
    {
        await FoundLaneAsync(lane);
        return await IsCollapsedAsync(column) ? [] : await Cell(column, lane).ItemsAsync();
    }

    private Task FoundLaneAsync(string lane) => Lookup.FoundAsync(
        LaneTitles.Filter(new() { HasTextRegex = Lookup.Whole(lane) }), LaneTitles, "lane", lane);

    /// <summary>The lane titled <paramref name="lane"/>'s cell of the column titled <paramref name="column"/>, as a
    /// sortable list named "{column}, {lane}".</summary>
    public TbSortableLocator Cell(string column, string lane) => new(Element, $"{column}, {lane}");

    /// <summary>Moves the card named <paramref name="card"/> to the end of the lane titled <paramref name="lane"/> in
    /// the column titled <paramref name="column"/>, through its handle's menu as a user would. Throws when the board
    /// has no such card, the card can't move, or it is in a collapsed column.</summary>
    public async Task MoveToColumnAsync(string card, string column, string lane)
    {
        if ((await LanesAsync()).Count == 0)
        {
            throw new InvalidOperationException("This board has no lanes, so name only the column.");
        }

        foreach (var from in await ColumnsAsync())
        {
            foreach (var fromLane in await LanesAsync())
            {
                if ((await CardsAsync(from, fromLane)).Contains(card))
                {
                    await Cell(from, fromLane).MoveToListAsync(card, $"{column}, {lane}");
                    return;
                }
            }
        }

        throw new InvalidOperationException($"This board has no card \"{card}\".");
    }

    /// <summary>The column titled <paramref name="column"/>, as a sortable list: its cards move within it with
    /// <c>MoveAsync</c> or a drag, or to another column with <c>MoveToListAsync</c> or <c>DragToListAsync</c>. On a
    /// board with lanes, use <see cref="Cell"/>.</summary>
    public TbSortableLocator Column(string column) => new(Element, column);

    /// <summary>Whether the column titled <paramref name="column"/> is collapsed.</summary>
    public Task<bool> IsCollapsedAsync(string column) => IsMarkedAsync(column, "data-collapsed");

    private async Task<bool> IsMarkedAsync(string column, string mark)
    {
        await Lookup.FoundAsync(ColumnElement(column), ColumnTitles, "column", column);
        return await ColumnElement(column).GetAttributeAsync(mark) is not null;
    }

    /// <summary>Whether the column titled <paramref name="column"/> holds its <c>Limit</c> of cards or more.
    /// </summary>
    public Task<bool> IsFullAsync(string column) => IsMarkedAsync(column, "data-full");

    /// <summary>Whether the column titled <paramref name="column"/> holds fewer cards than its <c>MinLimit</c>.
    /// </summary>
    public Task<bool> IsUnderMinimumAsync(string column) => IsMarkedAsync(column, "data-under");

    /// <summary>Whether the lane titled <paramref name="lane"/>'s cell of the column titled <paramref name="column"/>
    /// holds the <c>Max</c> of cards its lane's <c>Limits</c> give for the column, or more. False when they give none.
    /// </summary>
    public Task<bool> IsFullAsync(string column, string lane) => IsMarkedAsync(column, lane, "data-full");

    private async Task<bool> IsMarkedAsync(string column, string lane, string mark)
    {
        await FoundLaneAsync(lane);
        return await IsCollapsedAsync(column) ? throw new InvalidOperationException(
                $"The column \"{column}\" is collapsed, so it shows no cards; open it with ExpandAsync first.")
            : await CellElement(column, lane).GetAttributeAsync(mark) is not null;
    }

    /// <summary>Whether the lane titled <paramref name="lane"/>'s cell of the column titled <paramref name="column"/>
    /// holds fewer cards than the <c>Min</c> its lane's <c>Limits</c> give for the column. False when they give none.
    /// </summary>
    public Task<bool> IsUnderMinimumAsync(string column, string lane) => IsMarkedAsync(column, lane, "data-under");

    private ILocator CellElement(string column, string lane) => Element.Locator("[data-part=cell]").Filter(new()
    {
        Has = Element.Page.GetByRole(AriaRole.List, new() { Name = $"{column}, {lane}", Exact = true }),
    });

    /// <summary>The names of the selected cards drawn, column by column and, with lanes, lane by lane in each.
    /// </summary>
    public async Task<IReadOnlyList<string>> SelectedCardsAsync()
    {
        await Ready.FoundAsync(Element);
        return await Element.Locator("[data-sortable] > [data-part=item]:has([data-part=select]:checked)")
            .EvaluateAllAsync<string[]>($"cards => cards.map({TbSortableLocator.NameOfItem})");
    }

    /// <summary>Whether the user can move the card named <paramref name="card"/>. False when the board's
    /// <c>ItemMovable</c> returns false for it, or the board is disabled. Throws when the board has no such card drawn.
    /// </summary>
    public async Task<bool> IsMovableAsync(string card) =>
        await TbSortableLocator.CanMoveAsync(await CardAsync(card), card);

    /// <summary>Opens the card named <paramref name="card"/> with a click on its body, which raises the board's
    /// <c>OnCardActivate</c>, and waits until the app has run it. Throws when the board has no such card drawn, or its
    /// cards have no body because it has no <c>OnCardActivate</c>.</summary>
    public async Task ActivateCardAsync(string card) => await Commit.ClickedAsync(await PartAsync(card, "body",
        "This board's cards can't be opened: give it an OnCardActivate."));

    /// <summary>Selects the card named <paramref name="card"/> with its checkbox, and waits until the app's
    /// <c>SelectedCardsChanged</c> has run. Throws when the board has no such card drawn, its cards can't be selected
    /// because <c>SelectedCards</c> isn't bound, or the card is already selected.</summary>
    public Task SelectCardAsync(string card) => ToggleCardAsync(card, select: true);

    /// <summary>Deselects the card named <paramref name="card"/> with its checkbox, as
    /// <see cref="SelectCardAsync"/> selects it. Throws as that does, or when the card isn't selected.</summary>
    public Task DeselectCardAsync(string card) => ToggleCardAsync(card, select: false);

    private async Task ToggleCardAsync(string card, bool select)
    {
        var box = await PartAsync(card, "select", "This board's cards can't be selected: bind its SelectedCards.");
        if (await box.IsCheckedAsync() == select)
        {
            throw new InvalidOperationException(
                $"The card \"{card}\" is {(select ? "already selected" : "not selected")}.");
        }

        await Commit.ClickedAsync(box);
    }

    // The card's body or checkbox, or the reason it has none.
    private async Task<ILocator> PartAsync(string card, string part, string missing)
    {
        var found = await CardAsync(card);
        var element = found.Locator($":scope > .tb-sortable__content [data-part={part}]");
        return await element.CountAsync() == 1 ? element : throw new InvalidOperationException(missing);
    }

    /// <summary>Collapses the column titled <paramref name="column"/>, as its header's button does, and waits until
    /// the app's <c>CollapsedColumnsChanged</c> has run. Throws when the board isn't <c>Collapsible</c>, or the column
    /// is already collapsed.</summary>
    public Task CollapseAsync(string column) => ToggleAsync(column, collapse: true);

    /// <summary>Opens the collapsed column titled <paramref name="column"/>, as its header's button does, and waits
    /// until the app's <c>CollapsedColumnsChanged</c> has run. Throws when the board isn't <c>Collapsible</c>, or the
    /// column is already open.</summary>
    public Task ExpandAsync(string column) => ToggleAsync(column, collapse: false);

    private async Task ToggleAsync(string column, bool collapse)
    {
        if (await IsCollapsedAsync(column) == collapse)
        {
            throw new InvalidOperationException(
                $"The column \"{column}\" is already {(collapse ? "collapsed" : "open")}.");
        }

        var button = ColumnElement(column).Locator(":scope > [data-part=header] > [data-part=collapse]");
        if (await button.CountAsync() == 0)
        {
            throw new InvalidOperationException("This board isn't Collapsible, so its columns can't collapse.");
        }

        await Commit.ClickedAsync(button);
    }

    private ILocator ColumnElement(string column) => Element.Locator(":scope > [data-part=column]")
        .And(Element.GetByRole(AriaRole.Group, new() { Name = column, Exact = true }));

    /// <summary>Moves the card named <paramref name="card"/> to the end of the column titled <paramref name="column"/>,
    /// through its handle's menu as a user would. Throws when the board has no such card or column, the card can't
    /// move, the card is in a collapsed column, or the column is collapsed.</summary>
    public async Task MoveToColumnAsync(string card, string column)
    {
        if ((await LanesAsync()).Count > 0)
        {
            throw LanesNamed();
        }

        var columns = await ColumnsAsync();
        if (!columns.Contains(column))
        {
            throw new InvalidOperationException($"This board has no column \"{column}\".");
        }

        foreach (var from in columns)
        {
            if ((await CardsAsync(from)).Contains(card))
            {
                await Column(from).MoveToListAsync(card, column);
                return;
            }
        }

        throw new InvalidOperationException($"This board has no card \"{card}\".");
    }
}
