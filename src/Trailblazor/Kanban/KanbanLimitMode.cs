namespace Trailblazor;

/// <summary>What a <see cref="TbKanban{TItem}"/> does with a move that would take a column, or a lane's cell, over its
/// <see cref="KanbanColumn{TItem}.Limit"/> or under its <see cref="KanbanColumn{TItem}.MinLimit"/>.</summary>
public enum KanbanLimitMode
{
    /// <summary>The card moves, the column shows it's over or under, and the move reads out which limit it broke.
    /// </summary>
    Warn,

    /// <summary>The card stays where it was, and the reason is read out and shown beside a drop.</summary>
    Refuse,
}
