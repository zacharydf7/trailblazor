namespace Trailblazor;

/// <summary>A move the user asked for in a <see cref="TbTreeView{TItem, TKey}"/>, or in a tree grid through the
/// <see cref="TbDataGrid{TItem}"/>'s <c>OnTreeMove</c>, by dragging or with the keyboard: the items to move and where
/// to put them. The tree doesn't move them; the app does.</summary>
/// <param name="Items">The rows being moved, in the tree's order: the dragged row, or, when a tree view's selected row
/// is dragged, every selected row that shows, apart from any inside another that moves with it. A tree grid moves one
/// row at a time, and so does a move from another list of a tree view's <c>MoveGroup</c>.</param>
/// <param name="Target">The row the items go beside or into. A move from another list into an empty tree has no row to
/// name, so this is null and <paramref name="Position"/> is <see cref="TreeMovePosition.Inside"/>, even when the
/// tree's <c>MovePositions</c> leaves out Inside: the item becomes the tree's first root.</param>
/// <param name="Position">Whether they go before, after or inside <paramref name="Target"/>.</param>
public sealed record TreeMove<TItem>(IReadOnlyList<TItem> Items, TItem? Target, TreeMovePosition Position)
{
    /// <summary>The <see cref="TbTreeView{TItem, TKey}.MoveListId"/> of the tree the items leave, or the
    /// <c>ListId</c> or <c>MoveListId</c> of the other list they leave, or a Kanban column's
    /// <c>{MoveListId}/{column id}</c>, or null for a tree without one. It differs from
    /// <see cref="ToList"/> when an item comes from another list of the tree's
    /// <see cref="TbTreeView{TItem, TKey}.MoveGroup"/>: remove it from that list as you put it in the tree.</summary>
    public string? FromList { get; init; }

    /// <summary>The <see cref="TbTreeView{TItem, TKey}.MoveListId"/> of the tree the items go to, or null for a tree
    /// without one.</summary>
    public string? ToList { get; init; }
}
