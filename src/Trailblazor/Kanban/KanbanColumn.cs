namespace Trailblazor;

/// <summary>One column of a <see cref="TbKanban{TItem}"/>, such as "In progress", with its cards in order.</summary>
/// <param name="Id">Tells the column apart in a move's <see cref="SortableMove{TItem}.FromList"/> and
/// <see cref="SortableMove{TItem}.ToList"/>, or with lanes in its cells' <see cref="KanbanLane{TItem}.CellId"/>s, after
/// the board's <see cref="TbKanban{TItem}.MoveListId"/> and a slash on a board with a
/// <see cref="TbKanban{TItem}.MoveGroup"/>. Unique within the board.</param>
/// <param name="Title">The column's heading, which also names its list of cards, or with lanes each of its cells.
/// </param>
/// <param name="Cards">The column's cards, top first. With lanes, the lanes hold the cards and these aren't shown.
/// </param>
public sealed record KanbanColumn<TItem>(string Id, string Title, IReadOnlyList<TItem> Cards)
{
    /// <summary>The most cards the column takes, such as a limit on work in progress. The header shows the count
    /// against it. A move into a full column from another reads out that the column is over its limit or, with the
    /// board's <see cref="TbKanban{TItem}.LimitMode"/> set to <see cref="KanbanLimitMode.Refuse"/>, is refused with the
    /// reason read out.</summary>
    public int? Limit { get; init; }

    /// <summary>The fewest cards the column should hold, such as work ready to start. While it holds fewer, its header
    /// says so in words, which screen readers hear with the count, and the column carries <c>data-under</c>. A move
    /// out of a column at or under it reads out that the column is under its minimum or, with the board's
    /// <see cref="TbKanban{TItem}.LimitMode"/> set to <see cref="KanbanLimitMode.Refuse"/>, is refused with the reason
    /// read out.</summary>
    public int? MinLimit { get; init; }
}
