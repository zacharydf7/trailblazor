namespace Trailblazor;

/// <summary>The words a <see cref="TbDropZone{TItem}"/> shows and says to screen readers. Each one left null uses the
/// app's text.</summary>
public sealed record DropZoneLabels
{
    /// <summary>Read out after an item moves into the zone, with <c>{0}</c> for the item's text and <c>{1}</c> for the
    /// zone's <see cref="TbDropZone{TItem}.Label"/>. Leave it null for the app's text for
    /// <see cref="TbStrings.DropZoneMoved"/>.</summary>
    public string? Moved { get; init; }

    /// <summary>Names the handle of the item the zone holds, with <c>{0}</c> for the item's text. Leave it null for the
    /// app's text for <see cref="TbStrings.SortableHandle"/>.</summary>
    public string? Handle { get; init; }

    /// <summary>Describes the handle of the item the zone holds. Leave it null for the app's text for
    /// <see cref="TbStrings.DropZoneHint"/>.</summary>
    public string? Hint { get; init; }

    /// <summary>The handle's menu item that moves the item the zone holds to the end of another list of its group,
    /// with <c>{0}</c> for that list's label. Leave it null for the app's text for
    /// <see cref="TbStrings.SortableMoveToList"/>.</summary>
    public string? MoveToList { get; init; }

    /// <summary>Read out after the item the zone holds moves to a sortable list or data grid of its group, with
    /// <c>{0}</c> for the item's text, <c>{1}</c> for its position there, <c>{2}</c> for the number of items there and
    /// <c>{3}</c> for that list's label. Leave it null for the app's text for
    /// <see cref="TbStrings.SortableMovedToList"/>.</summary>
    public string? MovedToList { get; init; }
}
