namespace Trailblazor;

/// <summary>One column of a <see cref="TbKanban{TItem}"/>, such as "In progress", with its cards in order.</summary>
/// <param name="Id">Tells the column apart in a move's <see cref="SortableMove{TItem}.FromList"/> and
/// <see cref="SortableMove{TItem}.ToList"/>, or with lanes in its cells' <see cref="KanbanLane{TItem}.CellId"/>s.
/// Unique within the board.</param>
/// <param name="Title">The column's heading, which also names its list of cards, or with lanes each of its cells.
/// </param>
/// <param name="Cards">The column's cards, top first. With lanes, the lanes hold the cards and these aren't shown.
/// </param>
public sealed record KanbanColumn<TItem>(string Id, string Title, IReadOnlyList<TItem> Cards)
{
    /// <summary>The most cards the column takes, such as a limit on work in progress. The header shows the count
    /// against it. A move into a full column from another is refused, with the reason read out, unless the board's
    /// <see cref="TbKanban{TItem}.AllowOverLimit"/> lets it in and reads out that the column is over its limit.
    /// </summary>
    public int? Limit { get; init; }

    /// <summary>The fewest cards the column should hold, such as work ready to start. While it holds fewer, its header
    /// says so in words, which screen readers hear with the count, and the column carries <c>data-under</c>. A move
    /// that takes it under is read out but not refused.</summary>
    public int? MinLimit { get; init; }
}
