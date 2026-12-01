namespace Trailblazor;

/// <summary>The words a <see cref="TbTreeView{TItem, TKey}"/> shows and says to screen readers.</summary>
public sealed record TreeViewLabels
{
    /// <summary>Shown in place of children that are loading. Leave it null for the app's text for <see
    /// cref="TbStrings.TreeViewLoading"/>.</summary>
    public string? Loading { get; init; }

    /// <summary>Shown in place of children that couldn't load. Leave it null for the app's text for <see
    /// cref="TbStrings.TreeViewLoadFailed"/>.</summary>
    public string? LoadFailed { get; init; }

    /// <summary>The button that loads children again after a failure. Leave it null for the app's text for <see
    /// cref="TbStrings.TreeViewRetry"/>.</summary>
    public string? Retry { get; init; }

    /// <summary>Shown when the tree has no rows, unless <c>EmptyContent</c> says otherwise. Leave it null for the app's
    /// text for <see cref="TbStrings.TreeViewEmpty"/>.</summary>
    public string? Empty { get; init; }

    /// <summary>Read out after a move before a row, with {0} what moved and {1} the row, as in "{0} moved before
    /// {1}." Leave it null for the app's text for <see cref="TbStrings.TreeViewMovedBefore"/>.</summary>
    public string? MovedBefore { get; init; }

    /// <summary>Read out after a move after a row, with {0} what moved and {1} the row, as in "{0} moved after {1}."
    /// Leave it null for the app's text for <see cref="TbStrings.TreeViewMovedAfter"/>.</summary>
    public string? MovedAfter { get; init; }

    /// <summary>Read out after a move into a row, with {0} what moved and {1} the row, as in "{0} moved into {1}."
    /// Leave it null for the app's text for <see cref="TbStrings.TreeViewMovedInside"/>.</summary>
    public string? MovedInside { get; init; }

    /// <summary>Describes a movable row with the keys that move it. Leave it null for the app's text for
    /// <see cref="TbStrings.TreeViewMoveHint"/>.</summary>
    public string? MoveHint { get; init; }

    /// <summary>Shown beside the drop place and read out when a row would move into itself or a row under it. Leave
    /// it null for the app's text for <see cref="TbStrings.TreeViewCantMoveIntoItself"/>.</summary>
    public string? CantMoveIntoItself { get; init; }

    /// <summary>Names several rows moved together, with <c>{0}</c> for how many, as in "3 items". Leave it null for the
    /// app's text for <see cref="TbStrings.TreeViewItemCount"/>.</summary>
    public string? ItemCount { get; init; }

    /// <summary>Names a movable row's move handle, with <c>{0}</c> for the row's text, as in "Move {0}". Leave it null
    /// for the app's text for <see cref="TbStrings.SortableHandle"/>.</summary>
    public string? Handle { get; init; }

    /// <summary>The move handle's menu item that moves the row up past its neighbor. Leave it null for the app's text
    /// for <see cref="TbStrings.SortableMoveUp"/>.</summary>
    public string? MoveUp { get; init; }

    /// <summary>The move handle's menu item that moves the row down past its neighbor. Leave it null for the app's
    /// text for <see cref="TbStrings.SortableMoveDown"/>.</summary>
    public string? MoveDown { get; init; }

    /// <summary>The move handle's menu item that moves the row into the row above it. Leave it null for the app's text
    /// for <see cref="TbStrings.TreeViewMoveIn"/>.</summary>
    public string? MoveIn { get; init; }

    /// <summary>The move handle's menu item that moves the row out of its parent. Leave it null for the app's text for
    /// <see cref="TbStrings.TreeViewMoveOut"/>.</summary>
    public string? MoveOut { get; init; }

    /// <summary>The move handle's menu item that moves the row to the end of another list of the tree's
    /// <c>MoveGroup</c>, with <c>{0}</c> for that list's label. Leave it null for the app's text for
    /// <see cref="TbStrings.SortableMoveToList"/>.</summary>
    public string? MoveToList { get; init; }

    /// <summary>Read out after a row moves to a sortable list, data grid or Kanban column of the tree's
    /// <c>MoveGroup</c>, or an item from another list goes into this tree while it's empty, with <c>{0}</c> for the
    /// item's text, <c>{1}</c> for its position there, <c>{2}</c> for the number of items there and <c>{3}</c> for the
    /// label of the list it went to. Leave it null for the app's text for
    /// <see cref="TbStrings.SortableMovedToList"/>.</summary>
    public string? MovedToList { get; init; }

    /// <summary>Read out after an item from another list of the tree's <c>MoveGroup</c> moves before a row, with
    /// <c>{0}</c> for the item, <c>{1}</c> for the row and <c>{2}</c> for the tree's label, as in "{0} moved to {2},
    /// before {1}." Leave it null for the app's text for <see cref="TbStrings.TreeViewMovedToListBefore"/>.</summary>
    public string? MovedToListBefore { get; init; }

    /// <summary>Read out after an item from another list of the tree's <c>MoveGroup</c> moves after a row, with
    /// <c>{0}</c> for the item, <c>{1}</c> for the row and <c>{2}</c> for the tree's label, as in "{0} moved to {2},
    /// after {1}." Leave it null for the app's text for <see cref="TbStrings.TreeViewMovedToListAfter"/>.</summary>
    public string? MovedToListAfter { get; init; }

    /// <summary>Read out after an item from another list of the tree's <c>MoveGroup</c> moves into a row, with
    /// <c>{0}</c> for the item, <c>{1}</c> for the row and <c>{2}</c> for the tree's label, as in "{0} moved to {2},
    /// into {1}." Leave it null for the app's text for <see cref="TbStrings.TreeViewMovedToListInside"/>.</summary>
    public string? MovedToListInside { get; init; }

    /// <summary>Names a row's rename box, with <c>{0}</c> for the row's text, as in "Rename {0}". Leave it null for the
    /// app's text for <see cref="TbStrings.TreeViewRename"/>.</summary>
    public string? Rename { get; init; }

    /// <summary>Read out after a rename, with <c>{0}</c> for the old text and <c>{1}</c> for the new, as in
    /// "{0} renamed to {1}." Leave it null for the app's text for <see cref="TbStrings.TreeViewRenamed"/>.</summary>
    public string? Renamed { get; init; }

    /// <summary>Describes a row that can be renamed with the key that renames it. Leave it null for the app's text
    /// for <see cref="TbStrings.TreeViewRenameHint"/>.</summary>
    public string? RenameHint { get; init; }
    /// <summary>Read out when one change selects or unselects several rows, such as Ctrl+A or a Shift+click, with
    /// <c>{0}</c> for how many are selected now, as in "{0} selected". Leave it null for the app's text for
    /// <see cref="TbStrings.TreeViewSelectedCount"/>.</summary>
    public string? SelectedCount { get; init; }
}
