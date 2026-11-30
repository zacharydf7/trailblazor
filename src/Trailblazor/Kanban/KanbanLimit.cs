namespace Trailblazor;

/// <summary>The fewest and most cards one lane's cell of a column takes, from its lane's
/// <see cref="KanbanLane{TItem}.Limits"/>. Either can be left out.</summary>
/// <param name="Min">The fewest cards the cell should hold, as <see cref="KanbanColumn{TItem}.MinLimit"/> is for a
/// column.</param>
/// <param name="Max">The most cards the cell takes, as <see cref="KanbanColumn{TItem}.Limit"/> is for a column.</param>
public sealed record KanbanLimit(int? Min = null, int? Max = null);
