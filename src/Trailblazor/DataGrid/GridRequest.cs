using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Trailblazor;

/// <summary>The rows a <see cref="TbDataGrid{TItem}"/> asks its <see cref="TbDataGrid{TItem}.DataProvider"/> for.
/// </summary>
/// <param name="StartIndex">How many filtered and sorted rows come before the first one asked for.</param>
/// <param name="Count">How many rows to give, or null for every row.</param>
/// <param name="Sorts">The columns to sort by, in order.</param>
public sealed partial record GridRequest(int StartIndex, int? Count, IReadOnlyList<GridSort> Sorts)
{
    /// <summary>The conditions a row must meet to be counted and given: every column's filters, each joined to those
    /// before it on its column by its <see cref="GridFilter.Join"/>, which a filter menu's second condition can set to
    /// <see cref="FilterJoin.Or"/>.</summary>
    public IReadOnlyList<GridFilter> Filters { get; init; } = [];

    /// <summary>The grid's <see cref="TbDataGrid{TItem}.SearchText"/>, trimmed: text the rows must hold in any shown
    /// filterable column, ignoring case, or null for no search. It applies on top of <see cref="Filters"/>.</summary>
    public string? Search { get; init; }

    /// <summary>The keys of the columns <see cref="Search"/> looks in: the grid's shown filterable columns, in the
    /// order they show.</summary>
    public IReadOnlyList<string> SearchColumns { get; init; } = [];

    /// <summary>The grid's <see cref="TbDataGrid{TItem}.Query"/>, which a row must also match, or null for none. Its
    /// conditions name columns by their <see cref="TbColumnBase{TItem}.Id"/>, as <see cref="Filters"/> do; for columns
    /// named after the item's properties, <see cref="QueryGroup.ToExpression{T}"/> turns it into a filter for an EF
    /// Core query.</summary>
    public QueryGroup? Query { get; init; }

    /// <summary>The totals to give back in <see cref="GridResult{TItem}.Totals"/>, one for each column with a
    /// <see cref="TbColumnBase{TItem}.Aggregate"/>, worked out over every row that meets the filters.</summary>
    public IReadOnlyList<GridAggregate> Aggregates { get; init; } = [];

    /// <summary>The columns the user groups the rows by, by key, outermost first; empty when the rows aren't grouped.
    /// When it isn't empty, the grid asks for a level of groups or one group's rows, as <see cref="Group"/> says.
    /// </summary>
    public IReadOnlyList<string> Groups { get; init; } = [];

    /// <summary>With <see cref="Groups"/>, the group asked for, as the values of the groups it sits in followed by
    /// its own, outermost first, each a <see cref="GridGroup.Value"/> the provider gave; empty asks for the
    /// top-level groups. While it holds fewer values than <see cref="Groups"/>, give the next level of groups in
    /// <see cref="GridResult{TItem}.Groups"/>, sorted by <see cref="Sorts"/> when one of them sorts their column; once
    /// it holds a value for each, give the group's rows. Either way, give them all, without paging.</summary>
    public IReadOnlyList<object?> Group { get; init; } = [];

    /// <summary>The page asked for, counted from 1, when <see cref="StartIndex"/> falls at the start of a page of
    /// <see cref="Count"/> rows, as it always does for a grid with a pager; otherwise null, as when every row is asked
    /// for, or when a scrolling grid's rows start partway into a page. For an API that takes a page and a size, send
    /// it with <see cref="PageSize"/>. It isn't written to JSON, since it follows from <see cref="StartIndex"/> and
    /// <see cref="Count"/>.</summary>
    [JsonIgnore]
    public int? Page => Count is > 0 and var size && StartIndex % size == 0 ? StartIndex / size + 1 : null;

    /// <summary>The rows in a page, <see cref="Count"/>, while <see cref="Page"/> isn't null; otherwise null. It isn't
    /// written to JSON.</summary>
    [JsonIgnore]
    public int? PageSize => Page is null ? null : Count;

    /// <summary>The JSON metadata for a request, generated at build time, so a trimmed WebAssembly app can send one to
    /// its server without reflection, such as with <c>Http.PostAsJsonAsync(url, request, GridRequest.Json)</c>, and the
    /// server can read it with <c>ReadFromJsonAsync(GridRequest.Json)</c>. A filter's and a group's values are written
    /// as text, numbers, true or false, ISO 8601 dates and times, enum names, or lists of those, and read back as
    /// <see cref="System.Text.Json.JsonElement"/>s, which <see cref="ApplyTo{T, TKey}"/> and
    /// <see cref="ToResultAsync{T, TKey}"/> turn into their members' types.</summary>
    public static JsonTypeInfo<GridRequest> Json => GridRequestJson.Default.GridRequest;
}
