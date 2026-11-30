namespace Trailblazor;

/// <summary>The words a Kanban board shows and says to screen readers. Leave any of them null for the app's text for
/// the matching <see cref="TbStrings"/> key.</summary>
public sealed record KanbanLabels
{
    /// <summary>A column's count against its <see cref="KanbanColumn{TItem}.Limit"/>, or a lane's cell's against its
    /// own <see cref="KanbanLimit.Max"/>, with <c>{0}</c> for the cards in it and <c>{1}</c> for the limit, for
    /// <see cref="TbStrings.KanbanCount"/>.</summary>
    public string? Count { get; init; }

    /// <summary>Why a card can't move into a full column, with <c>{0}</c> for the column's title, or for a lane's cell
    /// with its own limits, its name, such as "Doing, Urgent", and <c>{1}</c> for its limit, for
    /// <see cref="TbStrings.KanbanFull"/>.</summary>
    public string? Full { get; init; }

    /// <summary>Why a card can't move out of a column at or under its <see cref="KanbanColumn{TItem}.MinLimit"/>, with
    /// <c>{0}</c> for the column's title, or for a lane's cell with its own limits, its name, such as "Doing, Urgent",
    /// and <c>{1}</c> for the minimum, for <see cref="TbStrings.KanbanAtMinimum"/>.</summary>
    public string? AtMinimum { get; init; }

    /// <summary>Shown in the header of a column that holds fewer cards than its
    /// <see cref="KanbanColumn{TItem}.MinLimit"/>, with <c>{0}</c> for the minimum, for
    /// <see cref="TbStrings.KanbanUnder"/>.</summary>
    public string? Under { get; init; }

    /// <summary>Read out when a card moves into a full column, with <c>{0}</c> for the column's title, or for a lane's
    /// cell with its own limits, its name, such as "Doing, Urgent", and <c>{1}</c> for its limit, for
    /// <see cref="TbStrings.KanbanOverLimit"/>.</summary>
    public string? OverLimit { get; init; }

    /// <summary>Read out when a card moves out of a column at or under its <see cref="KanbanColumn{TItem}.MinLimit"/>,
    /// with <c>{0}</c> for the column's title, or for a lane's cell with its own limits, its name, such as "Doing,
    /// Urgent", and <c>{1}</c> for the minimum, for <see cref="TbStrings.KanbanUnderMinimum"/>.</summary>
    public string? UnderMinimum { get; init; }

    /// <summary>Names each card's checkbox while cards can be selected, with <c>{0}</c> for the card's
    /// <c>CardLabel</c>, for <see cref="TbStrings.KanbanSelect"/>.</summary>
    public string? Select { get; init; }

    /// <summary>Read out when Space or a click with Ctrl or Cmd on a card's body selects the card, with <c>{0}</c> for
    /// its <c>CardLabel</c>, for <see cref="TbStrings.KanbanSelected"/>.</summary>
    public string? Selected { get; init; }

    /// <summary>Read out when Space or a click with Ctrl or Cmd on a card's body deselects the card, with <c>{0}</c>
    /// for its <c>CardLabel</c>, for <see cref="TbStrings.KanbanDeselected"/>.</summary>
    public string? Deselected { get; init; }

    /// <summary>Names the button that collapses a column and opens it again, with <c>{0}</c> for its title, for
    /// <see cref="TbStrings.KanbanCards"/>. Its <c>aria-expanded</c> says whether the column is open.</summary>
    public string? Cards { get; init; }

    /// <summary>The words each column's move handles show and say: their names, hint and menu, and what is read out
    /// after a move.</summary>
    public SortableLabels Moves { get; init; } = new();
}
