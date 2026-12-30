namespace Trailblazor;

/// <summary>A move the user asked for in a <see cref="TbSortable{TItem}"/> or a reorderable
/// <see cref="TbDataGrid{TItem}"/>, by dragging or with the keyboard. The component doesn't move the item; the app
/// does, as <see cref="ApplyTo"/> shows.</summary>
/// <param name="Item">The item being moved.</param>
/// <param name="From">Its index before the move. For a row that leaves a <see cref="TbTreeView{TItem, TKey}"/>, its
/// index among its siblings, the children of its parent row or the tree's roots. A tree whose items aren't nested
/// lists, as with a <c>ParentKeySelector</c> or <c>TbTreeItem</c>s, can't use that index, so remove
/// <paramref name="Item"/> itself rather than call <see cref="ApplyBetween"/>.</param>
/// <param name="To">The index it ends up at, once the move is made.</param>
public sealed record SortableMove<TItem>(TItem Item, int From, int To)
{
    /// <summary>The <c>MoveListId</c> of the list, data grid, tree view or drop zone the item leaves, or null for one
    /// without it. For a <see cref="TbKanban{TItem}"/>, it's the id of the column or cell, after the board's
    /// <c>MoveListId</c> and a slash when the board has a <c>MoveGroup</c>. <see cref="From"/> is 0 for an item that
    /// leaves a drop zone.</summary>
    public string? FromList { get; init; }

    /// <summary>The <c>MoveListId</c> of the list, data grid or drop zone the item goes to, or a Kanban column's
    /// or cell's id as in <see cref="FromList"/>. It differs from <see cref="FromList"/> when the item moves to another
    /// list, and <see cref="To"/> is then its index in that list, or 0 in a drop zone.</summary>
    public string? ToList { get; init; }

    /// <summary>Makes the move in <paramref name="items"/>, the list the component shows. Throws for a move between
    /// lists, whose indexes belong to two lists; apply that with <see cref="ApplyBetween"/>.</summary>
    public void ApplyTo(IList<TItem> items)
    {
        if (FromList != ToList)
        {
            throw new InvalidOperationException($"This move goes from the list \"{FromList}\" to \"{ToList}\"; apply "
                + $"it to both with {nameof(ApplyBetween)}.");
        }

        items.RemoveAt(From);
        items.Insert(To, Item);
    }

    /// <summary>Makes a move between lists: takes the item out of <paramref name="from"/>, the list it leaves, and
    /// puts it in <paramref name="to"/>, the list it goes to.</summary>
    public void ApplyBetween(IList<TItem> from, IList<TItem> to)
    {
        from.RemoveAt(From);
        to.Insert(To, Item);
    }
}
