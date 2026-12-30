namespace Trailblazor;

/// <summary>Every row that matches a request, less the rows the user unchecked after selecting them all: what the
/// header's checkbox of a <see cref="TbDataGrid{TItem}"/> with a <see cref="TbDataGrid{TItem}.DataProvider"/> selects,
/// through <see cref="TbDataGrid{TItem}.AllMatching"/>, including rows on other pages and rows not loaded yet. Run the
/// request as the provider would, without paging, and leave out the rows whose keys are in <see cref="Except"/>, such
/// as in a server query that deletes or exports them.</summary>
/// <param name="Request">The rows selected: those that meet its <see cref="GridRequest.Filters"/>,
/// <see cref="GridRequest.Search"/> and <see cref="GridRequest.Query"/>, from the first, with no <see cref="GridRequest.Count"/>. Its
/// <see cref="GridRequest.Sorts"/> are those of when the rows were selected; a later sort keeps the selection without
/// changing them.</param>
/// <param name="Except">The keys of the rows the user unchecked after selecting them all, as the grid's
/// <see cref="TbDataGrid{TItem}.KeySelector"/> gives them, or the items themselves without one.</param>
public sealed record GridSelection(GridRequest Request, IReadOnlyCollection<object> Except)
{
    /// <summary>How many rows were selected when the selection last changed: the rows the provider had counted as
    /// matching, less <see cref="Except"/>, or null while a provider that doesn't count its rows had more to give.
    /// Rows that <see cref="TbDataGrid{TItem}.RowSelectable"/> returns false for are counted too.</summary>
    public int? Count { get; init; }
}
