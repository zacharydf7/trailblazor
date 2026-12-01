namespace Trailblazor;

/// <summary>The words a <see cref="TbSortable{TItem}"/>'s move handles show and say to screen readers. A
/// <see cref="TbDataGrid{TItem}"/> uses them for its row handles through <see cref="DataGridLabels.RowHandles"/>.
/// </summary>
public sealed record SortableLabels
{
    /// <summary>Names an item's handle, with <c>{0}</c> for the item's text. Leave it null for the app's text for
    /// <see cref="TbStrings.SortableHandle"/>.</summary>
    public string? Handle { get; init; }

    /// <summary>Describes a handle, telling screen reader users how to move the item. Leave it null for the app's text
    /// for <see cref="TbStrings.SortableHint"/>, or <see cref="TbStrings.SortableRowHint"/> in a list with
    /// <see cref="TbSortable{TItem}.Row"/>. In a list with a group, <see cref="GroupHint"/> replaces it when
    /// set.</summary>
    public string? Hint { get; init; }

    /// <summary>The handle's menu item that moves the item up one place. Leave it null for the app's text for
    /// <see cref="TbStrings.SortableMoveUp"/>.</summary>
    public string? MoveUp { get; init; }

    /// <summary>The handle's menu item that moves the item down one place. Leave it null for the app's text for
    /// <see cref="TbStrings.SortableMoveDown"/>.</summary>
    public string? MoveDown { get; init; }

    /// <summary>The handle's menu item that moves the item to the start. Leave it null for the app's text for
    /// <see cref="TbStrings.SortableMoveToStart"/>.</summary>
    public string? MoveToStart { get; init; }

    /// <summary>The handle's menu item that moves the item to the end. Leave it null for the app's text for
    /// <see cref="TbStrings.SortableMoveToEnd"/>.</summary>
    public string? MoveToEnd { get; init; }

    /// <summary>Read out after a move, with <c>{0}</c> for the item's text, <c>{1}</c> for its new position and
    /// <c>{2}</c> for the number of items. Leave it null for the app's text for <see cref="TbStrings.SortableMoved"/>.
    /// </summary>
    public string? Moved { get; init; }

    /// <summary>The handle's menu item that moves the item to the end of another list in its group, with <c>{0}</c>
    /// for that list's label. Leave it null for the app's text for <see cref="TbStrings.SortableMoveToList"/>.
    /// </summary>
    public string? MoveToList { get; init; }

    /// <summary>Read out after an item moves to another list in its group, except a tree view, whose own labels word a
    /// move into it, with <c>{0}</c> for the item's text, <c>{1}</c> for its position there, <c>{2}</c> for the number
    /// of items there and <c>{3}</c> for that list's label. Leave it null for the app's text for
    /// <see cref="TbStrings.SortableMovedToList"/>.</summary>
    public string? MovedToList { get; init; }

    /// <summary>Describes each item's handle in a list that shares a group, with the keys that move the item within
    /// the list and to the others. Leave it null for <see cref="Hint"/>, or for the app's text for
    /// <see cref="TbStrings.SortableGroupHint"/>, or <see cref="TbStrings.SortableRowGroupHint"/> in a list with
    /// <see cref="TbSortable{TItem}.Row"/>.</summary>
    public string? GroupHint { get; init; }
}
